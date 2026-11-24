using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Tstd.Core;
using Tstd.Systems;
using Tstd.Ui;

namespace Tstd.Ui;

/// <summary>
/// 遭遇区精修面板（G4·EncounterDef 按字符触发）：字符集（当前格字符+可加入图中其它可走字符）·
/// 敌将 Id 串（逗号分隔）·概率%·经验·赏金。字段表驱动（MapEncounterOps.Upsert 直写）。
/// ↑↓选行/←→调整/Z 文本编辑·Esc 回编辑器；保存仍走地图编辑器 S。
/// </summary>
public partial class EncounterEditUi : Control
{
    private readonly UiLayer _layer;
    private readonly Tstd.Core.MapDef _map;
    private readonly char _ch;
    private readonly System.Action _onDone;
    private readonly List<Label> _rows = new();
    private readonly Label _msg;
    private int _row;
    private bool _textMode;
    private string _textBuf = "";
    private bool _lPrev, _r2Prev, _uPrev, _dPrev;

    // 行：0=字符集(仅展示+左减右增·循环切换当前格周边可走字符) 1=敌将串 2=概率 3=经验 4=赏金 5=战名
    private const int RowChars = 0, RowEnemies = 1, RowRate = 2, RowExp = 3, RowGold = 4, RowName = 5;

    public EncounterEditUi(UiLayer layer, Tstd.Core.MapDef map, char ch, System.Action onDone)
    {
        _layer = layer; _map = map; _ch = ch; _onDone = onDone;
        Position = new Vector2(180, 130);
        Size = new Vector2(600, 430);
        AddChild(UiKit.Panel(new Vector2(0, 0), Size, UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(0, 0), new Vector2(Size.X, 3), UiKit.PanelBorder));
        AddChild(UiKit.Label("遭遇区精修 · 格符 '" + ch + "'", 18, new Vector2(20, 12), UiKit.Accent));
        AddChild(UiKit.Label("↑↓选行 ←→调整 Z改字 Esc返回（保存走编辑器 S）", 13, new Vector2(20, 40), UiKit.TextDim));
        for (int i = 0; i < 6; i++)
        {
            var l = UiKit.Label("", 16, new Vector2(24, 78 + i * 38));
            _rows.Add(l);
            AddChild(l);
        }
        _msg = UiKit.Label("", 13, new Vector2(24, Size.Y - 40), UiKit.TextDim);
        AddChild(_msg);
        Refresh();
    }

    private Tstd.Core.EncounterDef Ensure()
    {
        var e = MapEncounterOps.Of(_map, _ch);
        if (e == null)
            e = MapEncounterOps.Upsert(_map, _ch, "野遭遇", new List<string> { DefaultEnemy() }, 10, 30, 20);
        return e;
    }

    private static string DefaultEnemy()
    {
        // 低阶敌兜底（赛钱校验时 Db 才有·UI 层用固定 Id·保存前 Validate 卡存在性由调用方）
        return "huangJinBing";
    }

    private void Refresh()
    {
        var e = MapEncounterOps.Of(_map, _ch);
        string chars = e == null ? "（未配置）" : string.Join("/", e.Chars.Select(c2 => "'" + c2 + "'"));
        _rows[RowChars].Text = (_row == RowChars ? "▶ " : "　") + "触发字符集：" + chars + "［←→增/减周边字符］";
        _rows[RowEnemies].Text = (_row == RowEnemies ? "▶ " : "　") + "敌将 Id 串：" + (e == null ? "" : string.Join(",", e.Enemies)) + "［Z改字］";
        _rows[RowRate].Text = (_row == RowRate ? "▶ " : "　") + "触发概率：" + (e?.Rate ?? 0) + "%［1~100］";
        _rows[RowExp].Text = (_row == RowExp ? "▶ " : "　") + "经验：" + (e?.Exp ?? 0) + "［0~9999］";
        _rows[RowGold].Text = (_row == RowGold ? "▶ " : "　") + "赏金：" + (e?.Gold ?? 0) + "［0~9999］";
        _rows[RowName].Text = (_row == RowName ? "▶ " : "　") + "遭遇名：" + (e?.Name ?? "") + "［Z改字］";
        for (int i = 0; i < _rows.Count; i++)
            _rows[i].AddThemeColorOverride("font_color", i == _row ? UiKit.Accent : UiKit.TextDim);
        if (_textMode) _msg.Text = "文本编辑中（Enter 提交/Esc 取消）：" + _textBuf + "▌";
    }

    public override void _Input(InputEvent e2)
    {
        if (!_textMode || _layer.Top != this) return;
        if (e2 is InputEventKey k && k.Pressed)
        {
            if (k.Unicode != 0) { _textBuf += (char)k.Unicode; GetViewport().SetInputAsHandled(); }
            else if (k.Keycode == Key.Backspace) { if (_textBuf.Length > 0) _textBuf = _textBuf.Substring(0, _textBuf.Length - 1); GetViewport().SetInputAsHandled(); }
            else if (k.Keycode == Key.Enter || k.Keycode == Key.KpEnter)
            {
                var enc = Ensure();
                if (_row == RowEnemies) enc.Enemies = _textBuf.Split(',', System.StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).Where(t => t.Length > 0).ToList();
                if (_row == RowName) enc.Name = _textBuf;
                _textMode = false;
                _msg.Text = "已填写";
                Refresh();
                GetViewport().SetInputAsHandled();
            }
            else if (k.Keycode == Key.Escape) { _textMode = false; _msg.Text = "取消填写"; Refresh(); GetViewport().SetInputAsHandled(); }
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
        int n = _rows.Count;
        if (KeyEdge(Key.Up, ref _uPrev)) { _row = (_row - 1 + n) % n; Refresh(); }
        else if (KeyEdge(Key.Down, ref _dPrev)) { _row = (_row + 1) % n; Refresh(); }
        else if (KeyEdge(Key.Left, ref _lPrev) || KeyEdge(Key.Right, ref _r2Prev))
        {
            int dir = Input.IsKeyPressed(Key.Right) ? 1 : -1;
            var enc = Ensure();
            switch (_row)
            {
                case RowChars:
                {
                    // 整组触发字符切到上/下一个可走字符（v1 单符口径·多符合并走 MapEncounterOps.AddChar API）
                    var walk = MapEncounterOps.WalkableChars(_map);
                    if (walk.Count == 0) { _msg.Text = "图上没有可走字符"; break; }
                    char cur = enc.Chars.Count > 0 ? enc.Chars[0][0] : _ch;
                    int idx = walk.IndexOf(cur);
                    if (idx < 0) idx = walk.IndexOf(_ch);
                    if (idx < 0) idx = 0;
                    char nx = walk[((idx + dir) % walk.Count + walk.Count) % walk.Count];
                    var cfg = (enc.Name, enc.Enemies, enc.Rate, enc.Exp, enc.Gold);
                    MapEncounterOps.RemoveChar(_map, cur);
                    MapEncounterOps.Upsert(_map, nx, cfg.Name, cfg.Enemies ?? new List<string>(), cfg.Rate, cfg.Exp, cfg.Gold);
                    _msg.Text = "触发字符已切换为 '" + nx + "'";
                    break;
                }
                case RowRate: enc.Rate = Math.Clamp(enc.Rate + dir * 5, 1, 100); break;
                case RowExp: enc.Exp = Math.Clamp(enc.Exp + dir * 50, 0, 9999); break;
                case RowGold: enc.Gold = Math.Clamp(enc.Gold + dir * 50, 0, 9999); break;
                default: _msg.Text = "文字字段请按 Z 编辑"; break;
            }
            Refresh();
        }
        else if (GameInput.JustPressed(GAct.Confirm))
        {
            if (_row == RowEnemies || _row == RowName)
            {
                _textMode = true;
                var e3 = MapEncounterOps.Of(_map, _ch);
                _textBuf = _row == RowEnemies ? (e3 == null ? "" : string.Join(",", e3.Enemies)) : (e3?.Name ?? "");
                Refresh();
            }
            else { _msg.Text = "数值/集合字段用 ←→ 调整"; Refresh(); }
        }
        else if (GameInput.JustPressed(GAct.Cancel)) { _layer.Pop(); _onDone(); }
    }
}
