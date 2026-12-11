using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace RotkMyriad;

/// <summary>
/// 第一章地图场景。地图数据/地标/战斗触发点/对话框几何/文案全部来自配置（禁止硬编码）。
/// 底图：ROM 自行导出的世界地图数据（world_map_data.json，TileMap 化进行中；当前过渡用参照整图）。
/// </summary>
public partial class Chapter1Map : Node2D
{
    private const int Tile = 16;
    private const int LogicW = 256, LogicH = 240;
    private int MoveSpeed => GameConfig.Num("map.move_speed");

    private Sprite2D? _map;
    private Node2D? _player;
    private Sprite2D? _playerBody;
    private Camera2D? _cam;
    private Label? _hint;
    private bool _hintVisible; // 1:1 默认无 HUD；F1 切换（调试用）
    private double _animAcc;
    private int _frameIdx;

    private Node2D? _dialogSprites;
    private CanvasLayer? _dialogLayer;
    private bool _dialogOpen;
    private MenuSystem? _menu;
    private bool _menuOpen;
    private double _menuCooldown;
    private bool _storyActive = true;
    private Vector2 _playerLogic;

    private bool _chenDengShown;
    // 0=纪灵战未打 1=袁术战未打 2=章节点完成
    private int _battleStage;
    private bool _battleDone;

    private List<(string name, float x, float y)> _landmarks = new();

    public override void _Ready()
    {
        // 地标与触发点来自 map_config（禁止硬编码）
        foreach (var lm in GameConfig.M("landmarks").EnumerateArray())
            _landmarks.Add((lm.GetProperty("name").GetString()!, lm.GetProperty("x").GetSingle(), lm.GetProperty("y").GetSingle()));

        // 底图（asset_manifest 索引；TileMap 化后替换为数据驱动渲染）
        _map = new Sprite2D
        {
            Texture = GameConfig.Tex("world_map"),
            Centered = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        AddChild(_map);

        // 玩家：ROM 真实行走精灵（2 姿态横排）
        var start = GameConfig.M("player_start");
        _playerLogic = new Vector2(start.GetProperty("x").GetSingle(), start.GetProperty("y").GetSingle());
        _player = new Node2D { Position = _playerLogic };
        _playerBody = new Sprite2D
        {
            Texture = GameConfig.Tex("player_sprite"),
            Centered = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, 16, 16),
            Position = new Vector2(-8, -16),
        };
        _player.AddChild(_playerBody);
        AddChild(_player);

        _cam = new Camera2D { Enabled = true, Zoom = Vector2.One };
        _player.AddChild(_cam);

        var layer = new CanvasLayer();
        AddChild(layer);
        _hint = new Label { Position = new Vector2(16, 16) };
        _hint.AddThemeFontSizeOverride("font_size", 20);
        layer.AddChild(_hint);

        var story = new StoryPlayer();
        story.StoryFinished += () =>
        {
            _storyActive = false;
            AutoSave();
        };
        AddChild(story);
        _storyActive = true;
        UpdateHint();
        _hint!.Visible = _hintVisible;
    }

    public override void _Process(double delta)
    {
        if (_player is null || _cam is null) return;

        if (Input.IsKeyPressed(Key.F5)) { AutoSave(); }
        if (Input.IsKeyPressed(Key.F9)) { ApplyLoadedSave(); }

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
                // 行走动画：2 姿态事件驱动（每移动 8px 换姿态）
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

            if (Input.IsKeyPressed(Key.Z))
            {
                foreach (var lm in _landmarks)
                {
                    if (_playerLogic.DistanceTo(new Vector2(lm.x, lm.y)) < GameConfig.Num("map.landmark_radius"))
                    {
                        OpenDialogue(lm.name);
                        break;
                    }
                }
            }

            if (Input.IsKeyPressed(Key.X))
            {
                if (_battleStage == 0 && NearTrigger("battle_triggers.jiling")) TriggerBattle("jiling");
                else if (_battleStage == 1 && NearTrigger("battle_triggers.yuanshu")) TriggerBattle("yuanshu");
            }
        }
        else if (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Enter) || Input.IsKeyPressed(Key.Escape))
        {
            CloseDialogue();
        }

        if (Input.IsKeyPressed(Key.F1) && _menuCooldown <= 0) { _hintVisible = !_hintVisible; _menuCooldown = 0.3; }
        UpdateHint();
        if (_hint is not null) _hint.Visible = _hintVisible;
    }

    private bool NearTrigger(string path)
    {
        var t = GameConfig.M(path);
        return _playerLogic.DistanceTo(new Vector2(t.GetProperty("x").GetSingle(), t.GetProperty("y").GetSingle()))
               < GameConfig.Num("map.battle_radius");
    }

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
        _playerLogic = new Vector2(d.PlayerX, d.PlayerY);
        if (_player is not null) _player.Position = _playerLogic;
        _battleDone = d.BattleWon;
        _battleStage = d.BattleStage;
    }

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
        if (SpecialDialogFor(place) is string ev && !_chenDengShown)
        {
            _chenDengShown = true;
            ShowEventDialog(EventRaw(ev));
            return;
        }
        ShowEventDialog(GameConfig.FmtN(GameConfig.S("map.fmt_here"), new() { ["place"] = place }));
    }

    private string? SpecialDialogFor(string place)
    {
        var sp = GameConfig.M("special_dialogs");
        foreach (var p in sp.EnumerateObject())
            if (p.Name == place) return p.Value.GetString();
        return null;
    }

    private string EventRaw(string key)
    {
        var ev = RomData.Chapter1Script.GetProperty("events");
        return ev.GetProperty(key).GetProperty("raw").GetString() ?? "";
    }

    /// <summary>显示一段 ROM 原文事件对话框。框图/几何来自 map_config。</summary>
    private void ShowEventDialog(string raw)
    {
        _dialogOpen = true;
        ClearDialogue();
        var box = GameConfig.M("dialog_box_map");
        _dialogSprites = new Node2D { Position = new Vector2(box.GetProperty("x").GetSingle(), box.GetProperty("y").GetSingle()) };
        AddChild(_dialogSprites);

        var texBox = new Sprite2D
        {
            Texture = GameConfig.Tex("dialog_box_palace"),
            Centered = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        _dialogSprites.AddChild(texBox);

        RomFont.DrawText(_dialogSprites, raw, box.GetProperty("text_inset").GetSingle(), box.GetProperty("text_inset").GetSingle(), 1f,
                         new Color(1, 1, 1), RomData.CharToIdx, maxWidth: box.GetProperty("text_max_width").GetSingle());
    }

    private void ClearDialogue()
    {
        if (_dialogLayer is not null) { _dialogLayer.QueueFree(); _dialogLayer = null; }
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
        string suffix = GameConfig.S("map.suffix_menu");
        string pos = GameConfig.FmtN(GameConfig.S("map.fmt_position"), new()
        {
            ["x"] = ((int)_playerLogic.X).ToString(),
            ["y"] = ((int)_playerLogic.Y).ToString(),
        });

        bool atBattle = (_battleStage == 0 && NearTrigger("battle_triggers.jiling"))
                     || (_battleStage == 1 && NearTrigger("battle_triggers.yuanshu"));
        string near = "";
        foreach (var lm in _landmarks)
            if (_playerLogic.DistanceTo(new Vector2(lm.x, lm.y)) < GameConfig.Num("map.landmark_radius")) { near = lm.name; break; }

        if (atBattle)
        {
            string bname = _battleStage == 0 ? GameConfig.S("map.hint_battle_jiling") : GameConfig.S("map.hint_battle_yuanshu");
            _hint.Text = GameConfig.FmtN(GameConfig.S("map.fmt_hint_battle"), new() { ["pos"] = pos, ["name"] = bname, ["suffix"] = suffix });
        }
        else if (near.Length > 0)
        {
            _hint.Text = GameConfig.FmtN(GameConfig.S("map.fmt_hint_near"), new() { ["pos"] = pos, ["near"] = near, ["suffix"] = suffix });
        }
        else
        {
            _hint.Text = GameConfig.FmtN(GameConfig.S("map.fmt_hint_move"), new() { ["pos"] = pos, ["suffix"] = suffix });
        }
    }
}
