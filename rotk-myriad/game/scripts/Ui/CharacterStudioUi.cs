using System;
using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Scenes;
using Tstd.Systems;
using Tstd.Ui;

namespace Tstd.Ui;

/// <summary>
/// 角色工坊（用户 2026-11-23 定调：角色生成与捏脸合并为同一功能·看得见+可微调）：
/// 左=画像实时预览（FaceGen 大图）+右=分页字段（数值/容貌/出身）+底=动作条。
/// 生成即掷骰并展示（不再只给一句文字）；微调与生成同屏连续：数值页走 AssetEditOps.CharFields、
/// 容貌页走 FaceParamOps.Fields、出身页为文本/开关；Z 保存=角色入库 user://gen + 容貌配方
/// user://faces/<角色Id> 联动落盘（合并查表后行囊/装备/存档均可见）。
/// 参考范式（2026-11-23 联网核对成熟项目）：预览常驻左+参数分页右+动作条置底
/// （Flynsarmy/gd-character-creation、Grumoth/godot-character-creator、Configura、V-ktor）。
/// </summary>
public partial class CharacterStudioUi : Control
{
    private readonly Main _main;
    private readonly UiLayer _layer;
    private readonly int _charIdx;                 // Gen.Characters 中的下标（面板常驻按索引取对象）
    private readonly FaceParam _face;              // 容貌工作副本（Z 保存时随角色落盘）
    private readonly FaceGenLive _preview;
    private readonly List<Label> _rows = new();
    private readonly Label _msg;
    private readonly Label _pageLabel;
    private int _page;                             // 0 数值 1 容貌 2 出身
    private int _row;
    private bool _textMode;
    private string _textBuf = "";
    private bool _rPrev, _tPrev, _sPrev, _enterPrev, _qPrev, _upPrev, _downPrev, _leftPrev, _rightPrev;
    private readonly int _hireCost;   // >0=召募流（Q 聘入扣金）；0=工具模式

    // 三页字段（出身页从 CharFields 抽 Name/Leader/Enemy/Weapon/Armor/Bio；数值页取前 8）
    private static readonly string[] OriginNames = { "Name", "Leader", "Enemy", "Weapon", "Armor", "Bio" };
    private static readonly string[] StatNames = { "Str", "Int", "Speed", "Hp", "GrowHp", "GrowStr", "GrowInt" };
    private static readonly string[] PageTitles = { "数值", "容貌", "出身" };

    public CharacterStudioUi(Main main, UiLayer layer, int charIdx, FaceParam face, Action onDone, int hireCost = 0)
    {
        _main = main; _layer = layer; _charIdx = charIdx; _face = face;
        _onDone = onDone; _hireCost = hireCost;
        Position = Vector2.Zero;
        Size = new Vector2(960, 720);
        AddChild(UiKit.Panel(new Vector2(8, 8), new Vector2(944, 704), UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(8, 8), new Vector2(944, 3), UiKit.PanelBorder));
        AddChild(UiKit.Label("角色工坊 · 生成与微调同屏", 20, new Vector2(24, 18), UiKit.Accent));
        AddChild(UiKit.Label("←→调整 ↑↓选行 C翻页 | Z改字 | R全随 T仅容貌 | S保存 Q聘入 X离开", 14, new Vector2(24, 50), UiKit.TextDim));

        // 左：画像预览（FaceGen 大图 440 格）
        AddChild(UiKit.Panel(new Vector2(24, 86), new Vector2(452, 560), UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(24, 86), new Vector2(452, 3), UiKit.PanelBorder));
        _preview = new FaceGenLive(() => _face);
        _preview.Position = new Vector2(30, 92);
        _preview.Scale = new Vector2(452f / 420f, 452f / 420f);
        AddChild(_preview);
        AddChild(UiKit.Label("容貌：Z 进入文本/←→调整；R 重掷全角色·T 仅重掷容貌", 13, new Vector2(24, 652), UiKit.TextDim));

        // 右：分页字段
        AddChild(UiKit.Panel(new Vector2(496, 86), new Vector2(440, 560), UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(496, 86), new Vector2(440, 3), UiKit.PanelBorder));
        _pageLabel = UiKit.Label("", 18, new Vector2(516, 100), UiKit.Accent);
        AddChild(_pageLabel);
        for (int i = 0; i < 16; i++)
        {
            var l = UiKit.Label("", 16, new Vector2(516, 140 + i * 30));
            _rows.Add(l);
            AddChild(l);
        }
        _msg = UiKit.Label("", 14, new Vector2(516, 620), UiKit.TextDim);
        AddChild(_msg);
        Refresh();
    }

    private readonly Action _onDone;

    private Tstd.Core.GeneralDef Ch => _main.Gen.Characters[_charIdx];

    private static Tstd.Core.FaceParamOps.Field[] PageFields(int page) => page switch
    {
        0 => System.Array.FindAll(AssetEditOps.CharFields, f => Array.IndexOf(StatNames, f.Name) >= 0),
        1 => FaceParamOps.Fields,
        _ => System.Array.FindAll(AssetEditOps.CharFields, f => Array.IndexOf(OriginNames, f.Name) >= 0),
    };

    private string FieldShow(Tstd.Core.FaceParamOps.Field f)
    {
        if (_page == 1)
        {
            var ff = f;   // FaceParamOps 字段
            return FaceParamOps.Display(ff, FaceParamOps.Get(_face, ff.Name));
        }
        return AssetEditOps.Show(f, Ch);
    }

    private void FieldAdjust(Tstd.Core.FaceParamOps.Field f, int dir)
    {
        if (_page == 1) { FaceParamOps.Adjust(_face, f.Name, dir); return; }
        var c = Ch;
        AssetEditOps.Adjust(ref c, f, dir);
    }

    private void FieldSetText(string name, string v)
    {
        if (_page == 1) return;   // 容貌页无 Text 字段（16 维全 Int/Enum）·文本仅出身页
        var c = Ch;
        AssetEditOps.SetText(ref c, name, v);
    }

    private void Refresh()
    {
        var fields = PageFields(_page);
        _pageLabel.Text = "〈 " + PageTitles[_page] + " 〉 " + (_page + 1) + "/3";
        if (_row >= fields.Length) _row = fields.Length - 1;
        for (int i = 0; i < _rows.Count; i++)
        {
            if (i < fields.Length)
            {
                var f = fields[i];
                bool sel = i == _row;
                string tag = f.Kind switch
                {
                    Tstd.Core.FaceParamOps.Kind.Int => "［" + f.Min + "~" + f.Max + "］",
                    Tstd.Core.FaceParamOps.Kind.Enum => "［←→选］",
                    Tstd.Core.FaceParamOps.Kind.Bool => "［←→翻］",
                    _ => "［Z改字］",
                };
                _rows[i].Text = (sel ? "▶ " : "　") + f.Label + "：" + FieldShow(f) + tag;
                _rows[i].AddThemeColorOverride("font_color", sel ? UiKit.Accent : UiKit.TextDim);
                _rows[i].Visible = true;
            }
            else _rows[i].Visible = false;
        }
        _preview.QueueRedraw();
        if (_textMode) _msg.Text = "文本编辑中（Enter 提交/Esc 取消）：" + _textBuf + "▌";
    }

    public override void _Input(InputEvent e)
    {
        if (!_textMode || _layer.Top != this) return;
        if (e is InputEventKey k && k.Pressed)
        {
            if (k.Unicode != 0)
            {
                _textBuf += (char)k.Unicode;
                GetViewport().SetInputAsHandled();
            }
            else if (k.Keycode == Key.Backspace)
            {
                if (_textBuf.Length > 0) _textBuf = _textBuf.Substring(0, _textBuf.Length - 1);
                GetViewport().SetInputAsHandled();
            }
            else if (k.Keycode == Key.Enter || k.Keycode == Key.KpEnter)
            {
                FieldSetText(PageFields(_page)[_row].Name, _textBuf);
                _textMode = false;
                _msg.Text = "已填写";
                Refresh();
                GetViewport().SetInputAsHandled();
            }
            else if (k.Keycode == Key.Escape)
            {
                _textMode = false;
                _msg.Text = "取消填写";
                Refresh();
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private static bool KeyEdge(Key k, ref bool prev)
    {
        bool now = Input.IsKeyPressed(k);
        bool edge = now && !prev;
        prev = now;
        return edge;
    }

    public override void _Process(double delta)
    {
        if (_layer.Top != this) return;
        if (_textMode) return;
        var fields = PageFields(_page);

        // 导航只用方向键（工作台约定：WASD 让位给 S=保存等动作键，见下）
        if (KeyEdge(Key.Up, ref _upPrev))
        {
            _row = (_row - 1 + fields.Length) % fields.Length;
            Refresh();
        }
        else if (KeyEdge(Key.Down, ref _downPrev))
        {
            _row = (_row + 1) % fields.Length;
            Refresh();
        }
        else if (KeyEdge(Key.Left, ref _leftPrev) || KeyEdge(Key.Right, ref _rightPrev))
        {
            var f = fields[_row];
            if (f.Kind == Tstd.Core.FaceParamOps.Kind.Text)
            {
                _msg.Text = "文字字段请按 Z 进入编辑";
                Refresh();
                return;
            }
            FieldAdjust(f, Input.IsKeyPressed(Key.Right) ? 1 : -1);
            _msg.Text = "";
            Refresh();
        }
        else if (GameInput.JustPressed(GAct.Menu))   // Menu 键（Esc/C）=翻页（数值→容貌→出身）
        {
            _page = (_page + 1) % 3;
            _row = 0;
            Refresh();
        }
        else if (GameInput.JustPressed(GAct.Confirm))   // Z/Enter/Space（勿再叠 KeyEdge(Enter)：Confirm 已含 Enter，双触发会重复进文本态）
        {
            var f = fields[_row];
            if (f.Kind == Tstd.Core.FaceParamOps.Kind.Text)
            {
                _textMode = true;
                _textBuf = FieldShow(f);
                Refresh();
            }
            else { _msg.Text = "数值/枚举字段用 ←→ 调整"; Refresh(); }
        }
        else if (KeyEdge(Key.R, ref _rPrev))         // 全随：新种子重掷角色+容貌
        {
            Reroll(true);
        }
        else if (KeyEdge(Key.T, ref _tPrev))         // 仅容貌
        {
            Reroll(false);
        }
        else if (KeyEdge(Key.S, ref _sPrev))         // 保存：角色+容貌联动落盘
        {
            Save();
        }
        else if (KeyEdge(Key.Q, ref _qPrev))         // Q 聘入（仅召募流·带聘金价）
        {
            if (_hireCost <= 0) { _msg.Text = "工具模式：S 保存入库即完成素材登记。"; Refresh(); return; }
            if (_main.State.Gold < _hireCost) { _msg.Text = "聘金 " + _hireCost + " 文不足（金 " + _main.State.Gold + "）。"; Refresh(); return; }
            _main.State.AddGeneral(Ch);   // 满编自动入后备
            _main.State.Gold -= _hireCost;
            _main.Gen.SaveAll("user://gen");
            Tstd.Core.FaceLibrary.Save(_face, Ch.Id, "user://faces");
            _msg.Text = Ch.Name + " 已收入麾下（金 -" + _hireCost + "）。";
            GameLog.Log("[STUDIO] " + _msg.Text);
            Refresh();
        }
        else if (GameInput.JustPressed(GAct.Cancel))
        {
            _layer.Pop();
            _onDone();
        }
    }

    private void Reroll(bool full)
    {
        int seed = (int)(Time.GetUnixTimeFromSystem() * 1000.0 % int.MaxValue) & 0x7fffffff;
        if (full)
        {
            // stats 走 CharacterGen 同款架构型重掷（按当前敌我标志），容貌另起种子
            var c = Ch;
            var rngNew = new GenRng(seed);
            var def = CharacterGen.Create(rngNew, c.Id, new CharacterGen.Options
            {
                Archetype = (CharacterGen.Archetype)(Math.Abs(c.Name.GetHashCode()) % 5),
                Tier = 2,
                Enemy = c.Enemy,
                Leader = c.Leader,
            }, GenManager.BuildTakenNames(_main.Db));
            if (def != null)
            {
                // 仅替换数值/生平，保留 Id/敌我（链接不断）
                def.Id = c.Id; def.Enemy = c.Enemy; def.Leader = c.Leader;
                _main.Gen.Characters[_charIdx] = def;
            }
            FaceParamOps.Random(_face, seed ^ 0x5f5f);
        }
        else FaceParamOps.Random(_face, seed);
        _face.Name = Ch.Name;
        _face.Id = Ch.Id;
        _msg.Text = (full ? "已重掷角色+容貌" : "已重掷容貌") + "（seed=" + seed + "）";
        GameLog.Log("[STUDIO] " + _msg.Text);
        Refresh();
    }

    private void Save()
    {
        string err = AssetEditOps.Validate(Ch);
        if (err.Length > 0) { _msg.Text = "校验未过：" + err; Refresh(); return; }
        bool ok = _main.Gen.SaveAll("user://gen");
        string fid = FaceLibrary.Save(_face, Ch.Id, "user://faces");
        if (ok && fid.Length > 0)
        {
            _main.Gen.MergeToData(_main.Db);
            _msg.Text = "已保存：角色入库 user://gen + 容貌配方 " + fid;
        }
        else _msg.Text = "保存失败（user://gen 或 user://faces 不可写）";
        GameLog.Log("[STUDIO] " + _msg.Text);
        Refresh();
    }
}
