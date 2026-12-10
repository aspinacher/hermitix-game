using Godot;
using System;
using System.Collections.Generic;

namespace RotkMyriad;

/// <summary>
/// 第一章地图场景。
/// 底图：tstd2 从 ROM 提取拼接的真实世界地图（6656×5280，逐 tile 像素）。
/// 逻辑视口 256×240 → 4x 整数放大显示。
/// </summary>
public partial class Chapter1Map : Node2D
{
    private const int Tile = 16;
    private const int LogicW = 256, LogicH = 240;
    private const int MoveSpeed = 96; // 逻辑像素/秒

    private Sprite2D? _map;
    private Node2D? _player;
    private Sprite2D? _playerBody;
    private Camera2D? _cam;
    private Label? _hint;
    private double _animAcc;
    private int _frameIdx;
    private bool _dialogOpen;
    private bool _storyActive = true;
    private Vector2 _playerLogic; // 地图像素坐标（未放大）

    // 第一章标志点（地图像素坐标，来自 tstd2 data.js；名称用繁体配合 ROM 字库）
    private static readonly (string name, float x, float y)[] Landmarks = new[]
    {
        ("新野城", 3224f, 2010f),
        ("博望坡", 2967f, 2339f),
        ("荊州城", 3289f, 2315f),
        ("襄陽城", 2743f, 2458f),
        ("樊城",   3348f, 3449f),
        ("徐州城", 4629f, 1659f),
    };

    private bool _chenDengShown;

    public override void _Ready()
    {
        // 底图
        _map = new Sprite2D
        {
            Texture = GD.Load<Texture2D>("res://assets/world_map.png"),
            Centered = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,   // 4x 放大保持硬边像素
        };
        AddChild(_map);

        // 玩家：ROM 真实行走精灵（img-extract-2 精修版：2 行走姿态横排 32x16，
        // k118 背景真值抠图 + 合成零不匹配，见 tools/dump_work/player_extract_report.json）
        _player = new Node2D();
        _playerBody = new Sprite2D
        {
            Texture = GD.Load<Texture2D>("res://assets/player_real_1x.png"),
            Centered = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, 16, 16),
            Position = new Vector2(-8, -16), // 脚底对齐逻辑点
        };
        _player.AddChild(_playerBody);
        AddChild(_player);

        // 摄像机：SubViewport 已是 256×240 原生逻辑分辨率，相机 zoom=1（1:1 地图像素）
        // 整数 4x 放大由外层 PixelPerfectRoot 的 TextureRect 完成
        _cam = new Camera2D { Enabled = true, Zoom = Vector2.One };
        _player.AddChild(_cam);

        // HUD：用 CanvasLayer 固定在屏幕
        var layer = new CanvasLayer();
        AddChild(layer);
        _hint = new Label { Position = new Vector2(16, 16) };
        _hint.AddThemeFontSizeOverride("font_size", 20);
        layer.AddChild(_hint);

        // 初始位置：新野城附近
        _playerLogic = new Vector2(3224, 2010);
        _player.Position = _playerLogic;

        // 开场自动播放第一章剧情
        var story = new StoryPlayer();
        story.StoryFinished += () =>
        {
            _storyActive = false;
            AutoSave();
        };
        AddChild(story);
        _storyActive = true;
        UpdateHint();
    }

    public override void _Process(double delta)
    {
        if (_player is null || _cam is null) return;

        // F5 存档 / F9 读档
        if (Input.IsKeyPressed(Key.F5)) { AutoSave(); }
        if (Input.IsKeyPressed(Key.F9)) { ApplyLoadedSave(); }

        // 主菜单：ESC / M 开关（剧情与对话期间不响应）
        if (_menuCooldown > 0) _menuCooldown -= delta;
        bool menuKey = Input.IsKeyPressed(Key.Escape) || Input.IsKeyPressed(Key.M);
        if (!_dialogOpen && !_storyActive && menuKey && _menuCooldown <= 0)
        {
            _menuCooldown = 0.3;
            if (_menuOpen) CloseMenu();
            else
            {
                _menu = new MenuSystem { OnCommand = HandleMenuCommand };
                AddChild(_menu);
                _menuOpen = true;
            }
        }

        if (!_dialogOpen && !_storyActive && !_menuOpen)
        {
            var dir = Vector2.Zero;
            if (Input.IsKeyPressed(Key.Left)) dir.X -= 1;
            if (Input.IsKeyPressed(Key.Right)) dir.X += 1;
            if (Input.IsKeyPressed(Key.Up)) dir.Y -= 1;
            if (Input.IsKeyPressed(Key.Down)) dir.Y += 1;
            if (dir != Vector2.Zero)
            {
                dir = dir.Normalized();
                _playerLogic += dir * (float)(MoveSpeed * delta);
                var tex = _map?.Texture;
                if (tex is not null)
                {
                    _playerLogic.X = Mathf.Clamp(_playerLogic.X, 0, tex.GetWidth());
                    _playerLogic.Y = Mathf.Clamp(_playerLogic.Y, 0, tex.GetHeight());
                }
                _player.Position = _playerLogic;
                // 行走动画：2 姿态事件驱动（img-extract-2 实测非定时器；近似=每移动 8px 换姿态）
                _animAcc += delta * MoveSpeed;
                if (_animAcc >= 8.0)
                {
                    _animAcc = 0;
                    _frameIdx = (_frameIdx + 1) % 2;
                    if (_playerBody is not null)
                        _playerBody.RegionRect = new Rect2(_frameIdx * 16, 0, 16, 16);
                }
            }
            else if (_playerBody is not null)
            {
                _frameIdx = 0;
                _animAcc = 0;
                _playerBody.RegionRect = new Rect2(0, 0, 16, 16);
            }
            // 注：img-extract-2 实测 ROM 行走序列为原地演出（镜头不动），自由地图移动速度沿用 MoveSpeed=96，待 ROM 实走数据校准
            // 对话触发：靠近标志点按 Z/Enter
            if (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Enter))
            {
                foreach (var lm in Landmarks)
                {
                    if (_playerLogic.DistanceTo(new Vector2(lm.x, lm.y)) < 60)
                    {
                        OpenDialogue(lm.name);
                        break;
                    }
                }
            }
            // 战斗触发：纪灵岗哨（编成番号0）→ 胜后袁术洞穴（番号2）
            if (Input.IsKeyPressed(Key.X))
            {
                if (_battleStage == 0 && _playerLogic.DistanceTo(JiLingPost) < 100) TriggerBattle("jiling");
                else if (_battleStage == 1 && _playerLogic.DistanceTo(YuanShuPost) < 100) TriggerBattle("yuanshu");
            }
        }
        else if (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Enter) || Input.IsKeyPressed(Key.Escape))
        {
            CloseDialogue();
        }

        UpdateHint();
    }

    private Node2D? _dialogSprites;
    private MenuSystem? _menu;
    private bool _menuOpen;
    private double _menuCooldown;

    // 第一章战斗触发点：讨伐袁术路上（纪灵把守）
    private static readonly Vector2 JiLingPost = new(3400f, 2450f);
    // 袁术洞穴（徐州城东南，msg1 L10「城東南の山洞」；精确坐标待 ROM 地图事件数据，此为游戏性过渡布置）
    private static readonly Vector2 YuanShuPost = new(5100f, 2200f);
    // 0=纪灵战未打 1=袁术战未打 2=章节点完成
    private int _battleStage;
    private bool _battleDone;

    private void TriggerBattle(string battleKey)
    {
        _dialogOpen = true;
        var battle = new BattleSystem();
        battle.SetBattle(battleKey);
        battle.BattleFinished += (bool victory) =>
        {
            battle.QueueFree();
            if (victory)
            {
                _battleStage++;
                if (_battleStage >= 2)
                {
                    _battleDone = true;
                    ShowEventDialog(EventRaw("battle_won")); // msg1 L17 戰後原文（袁术战胜利后）
                }
            }
            else _dialogOpen = false;
            AutoSave();
        };
        AddChild(battle);
    }

    private void AutoSave()
    {
        SaveSystem.Save(!_storyActive, _battleDone, _playerLogic, 120, _battleStage);
    }

    private void ApplyLoadedSave()
    {
        var d = SaveSystem.Load();
        if (d is null) return;
        _playerLogic = new Vector2(d.playerX, d.playerY);
        if (_player is not null) _player.Position = _playerLogic;
        _battleDone = d.battleWon;
        _battleStage = d.battleStage;
    }

    // ---- 主菜单 ----

    private void HandleMenuCommand(string cmd)
    {
        switch (cmd)
        {
            case "save": AutoSave(); CloseMenu(); break;
            case "load": ApplyLoadedSave(); CloseMenu(); break;
            default: CloseMenu(); break;
        }
    }

    private void CloseMenu()
    {
        _menu?.QueueFree();
        _menu = null;
        _menuOpen = false;
        _menuCooldown = 0.3;
    }

    private void OpenDialogue(string place)
    {
        // 徐州城首次对话 = 陳登警告（msg1 L18 原文）；其余城池暂用地名框
        if (place == "徐州城" && !_chenDengShown)
        {
            _chenDengShown = true;
            ShowEventDialog(EventRaw("chen_deng"));
            return;
        }
        ShowEventDialog("「這裏是" + place + "！");
    }

    private string EventRaw(string key)
    {
        var ev = RomData.Chapter1Script.GetProperty("events");
        return ev.GetProperty(key).GetProperty("raw").GetString() ?? "";
    }

    /// <summary>显示一段 ROM 原文事件对话框（Z/Enter/ESC 关闭）。框图=img-extract-2 宫殿底框真值（白 2px 边+圆角缺口），@ (17,145) 158×78。</summary>
    private void ShowEventDialog(string raw)
    {
        _dialogOpen = true;
        ClearDialogue();
        _dialogSprites = new Node2D { Position = new Vector2(17, 145) };
        AddChild(_dialogSprites);

        var box = new Sprite2D
        {
            Texture = GD.Load<Texture2D>("res://assets/palace_dialog_box_truth.png"),
            Centered = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        _dialogSprites.AddChild(box);

        RomFont.DrawText(_dialogSprites, raw, 6, 6, 1f,
                         new Color(1, 1, 1), RomData.CharToIdx, maxWidth: 146f);
    }

    private void ClearDialogue()
    {
        if (_dialogSprites is null) return;
        _dialogSprites.QueueFree();
        _dialogSprites = null;
    }

    private void CloseDialogue()
    {
        _dialogOpen = false;
        ClearDialogue();
    }

    private void UpdateHint()
    {
        if (_hint is null) return;
        string near = "";
        foreach (var lm in Landmarks)
            if (_playerLogic.DistanceTo(new Vector2(lm.x, lm.y)) < 60) { near = lm.name; break; }
        bool atBattle = (_battleStage == 0 && _playerLogic.DistanceTo(JiLingPost) < 100)
                     || (_battleStage == 1 && _playerLogic.DistanceTo(YuanShuPost) < 100);
        string suffix = "  ESC 菜单";
        string battleHint = _battleStage == 0 ? "纪灵岗哨" : "袁术洞穴";
        _hint.Text = atBattle
            ? $"位置: ({_playerLogic.X:0},{_playerLogic.Y:0})  {battleHint}  [X] 战斗" + suffix
            : (near.Length > 0
                ? $"位置: ({_playerLogic.X:0},{_playerLogic.Y:0})  附近: {near}  [Z] 对话" + suffix
                : $"位置: ({_playerLogic.X:0},{_playerLogic.Y:0})  方向键移动" + suffix);
        if (near == "徐州城" && !_chenDengShown) _hint.Text = $"位置: ({_playerLogic.X:0},{_playerLogic.Y:0})  徐州城  [Z] 对话" + suffix;
    }
}
