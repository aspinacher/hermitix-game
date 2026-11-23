using System;
using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Systems;
using Tstd.Ui;

namespace Tstd.Ui;

/// <summary>
/// POI 精修面板（G4·NPC/宝箱/固定战/告示 字段检查器）：字段表驱动（MapPoiDetailOps），
/// ↑↓选行/←→调整（Int 钳制·Enum 循环·Bool 翻转）·Z 文本编辑（IME Unicode）·Esc 回地图编辑器。
/// 写操作直改清单内 POI 对象（无需回写按钮）·保存由地图编辑器 S 统一落盘。
/// </summary>
public partial class PoiEditUi : Control
{
    private readonly UiLayer _layer;
    private readonly MapPoiDetailOps.Detail _detail;
    private readonly System.Action _onDone;
    private readonly List<Label> _rows = new();
    private readonly Label _msg;
    private int _row;
    private bool _textMode;
    private string _textBuf = "";
    private bool _lPrev, _r2Prev, _uPrev, _dPrev;

    public PoiEditUi(UiLayer layer, MapPoiDetailOps.Detail detail, System.Action onDone)
    {
        _layer = layer; _detail = detail; _onDone = onDone;
        Position = new Vector2(180, 120);
        Size = new Vector2(600, 480);
        AddChild(UiKit.Panel(new Vector2(0, 0), Size, UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(0, 0), new Vector2(Size.X, 3), UiKit.PanelBorder));
        AddChild(UiKit.Label("POI 精修 · " + detail.Title + "（" + detail.X + "," + detail.Y + "）", 18, new Vector2(20, 12), UiKit.Accent));
        AddChild(UiKit.Label("↑↓选行 ←→调整 Z改字 Esc返回（保存由编辑器 S 统一落盘）", 13, new Vector2(20, 40), UiKit.TextDim));
        for (int i = 0; i < detail.Fields.Count; i++)
        {
            var l = UiKit.Label("", 16, new Vector2(24, 78 + i * 40));
            _rows.Add(l);
            AddChild(l);
        }
        _msg = UiKit.Label("", 13, new Vector2(24, Size.Y - 40), UiKit.TextDim);
        AddChild(_msg);
        Refresh();
    }

    private void Refresh()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            var a = _detail.Fields[i];
            bool sel = i == _row;
            string tag = a.Field.Kind switch
            {
                FaceParamOps.Kind.Int => "［" + a.Field.Min + "~" + a.Field.Max + "］",
                FaceParamOps.Kind.Enum => "［←→选］",
                FaceParamOps.Kind.Bool => "［←→翻］",
                _ => "［Z改字］",
            };
            _rows[i].Text = (sel ? "▶ " : "　") + a.Field.Label + "：" + ValueOf(a) + tag;
            _rows[i].AddThemeColorOverride("font_color", sel ? UiKit.Accent : UiKit.TextDim);
        }
        if (_textMode) _msg.Text = "文本编辑中（Enter 提交/Esc 取消）：" + _textBuf + "▌";
    }

    private string ValueOf(MapPoiDetailOps.Accessor a)
    {
        if (a.Field.Kind == FaceParamOps.Kind.Enum || a.Field.Kind == FaceParamOps.Kind.Bool)
        {
            int idx = int.TryParse(a.Get(), out var v) ? v : 0;
            var opts = a.Field.Options;
            if (opts.Length == 0) return a.Get();
            return opts[System.Math.Clamp(idx, 0, opts.Length - 1)];
        }
        return a.Get();
    }

    public override void _Input(InputEvent e)
    {
        if (!_textMode || _layer.Top != this) return;
        if (e is InputEventKey k && k.Pressed)
        {
            if (k.Unicode != 0) { _textBuf += (char)k.Unicode; GetViewport().SetInputAsHandled(); }
            else if (k.Keycode == Key.Backspace) { if (_textBuf.Length > 0) _textBuf = _textBuf.Substring(0, _textBuf.Length - 1); GetViewport().SetInputAsHandled(); }
            else if (k.Keycode == Key.Enter || k.Keycode == Key.KpEnter)
            {
                _detail.Fields[_row].SetText(_textBuf);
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
        int n = _detail.Fields.Count;

        if (KeyEdge(Key.Up, ref _uPrev)) { _row = (_row - 1 + n) % n; Refresh(); }
        else if (KeyEdge(Key.Down, ref _dPrev)) { _row = (_row + 1) % n; Refresh(); }
        else if (KeyEdge(Key.Left, ref _lPrev) || KeyEdge(Key.Right, ref _r2Prev))
        {
            var a = _detail.Fields[_row];
            if (a.Field.Kind == FaceParamOps.Kind.Text) { _msg.Text = "文字字段请按 Z 进入编辑"; Refresh(); return; }
            a.Adj(Input.IsKeyPressed(Key.Right) ? 1 : -1);
            _msg.Text = "";
            Refresh();
        }
        else if (GameInput.JustPressed(GAct.Confirm))
        {
            if (_detail.Fields[_row].Field.Kind == FaceParamOps.Kind.Text)
            {
                _textMode = true;
                _textBuf = _detail.Fields[_row].Get();
                Refresh();
            }
            else { _msg.Text = "数值/枚举字段用 ←→ 调整"; Refresh(); }
        }
        else if (GameInput.JustPressed(GAct.Cancel))
        {
            _layer.Pop();
            _onDone();
        }
    }
}
