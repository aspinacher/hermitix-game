using System;
using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Systems;
using Tstd.Ui;

namespace Tstd.Ui;

/// <summary>
/// 素材编辑台面板（用户定调 2026-11-23：编辑游戏素材数据，非玩法）：
/// 字段表驱动（Tstd.Core.FaceParamOps.Field）四类素材通用——↑↓选行/←→调整（Int 钳制·Enum 循环·Bool 翻转）；
/// Text 字段 Z/Enter 进入文本编辑（IME Unicode 输入·Backspace 删·Enter 提交·Esc 取消）；
/// S 或 Ctrl+S 保存（先校验后由调用方落盘 user://gen 并合并查表）；X 离开回图鉴。
/// 键位提示常驻顶行；所有提示走 GameLog，失败走 Ui.ShowMessages（不阻断编辑）。
/// </summary>
public partial class AssetEditUi : Control
{
    private readonly UiLayer? _layer;   // null=独立停靠（素材工作台·无模态栈）
    private readonly Tstd.Core.FaceParamOps.Field[] _fields;
    private readonly Func<Tstd.Core.FaceParamOps.Field, string> _show;
    private readonly Func<Tstd.Core.FaceParamOps.Field, int> _raw;
    private readonly Action<Tstd.Core.FaceParamOps.Field, int> _adjust;
    private readonly Action<string, string> _setText;
    private readonly Func<string> _validate;
    private readonly Func<bool> _save;          // 返回是否落盘成功
    private readonly Action _onDone;
    private readonly List<Label> _rows = new();
    private readonly Label _msg;
    private int _row;
    private bool _textMode;
    private string _textBuf = "";

    public AssetEditUi(UiLayer? layer, string title, Tstd.Core.FaceParamOps.Field[] fields,
        Func<Tstd.Core.FaceParamOps.Field, string> show, Func<Tstd.Core.FaceParamOps.Field, int> raw,
        Action<Tstd.Core.FaceParamOps.Field, int> adjust, Action<string, string> setText,
        Func<string> validate, Func<bool> save, Action onDone,
        Func<bool>? canReroll = null, Action? onReroll = null,
        Func<string, bool>? isLocked = null, Func<string, bool>? toggleLock = null)
    {
        _layer = layer; _fields = fields;
        _show = show; _raw = raw; _adjust = adjust; _setText = setText;
        _validate = validate; _save = save; _onDone = onDone;
        Position = Vector2.Zero;
        Size = new Vector2(960, 720);
        _canReroll = canReroll; _onReroll = onReroll; _isLocked = isLocked; _toggleLock = toggleLock;
        AddChild(UiKit.Panel(new Vector2(8, 8), new Vector2(944, 704), UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(8, 8), new Vector2(944, 3), UiKit.PanelBorder));
        AddChild(UiKit.Label(title, 20, new Vector2(24, 20), UiKit.Accent));
        AddChild(UiKit.Label("↑↓选字段 ←→调整 | Text字段Z编辑" + (_onReroll != null ? " | R重掷 L锁定" : "") + " | S保存 X离开", 14, new Vector2(24, 52), UiKit.TextDim));
        _msg = UiKit.Label("", 14, new Vector2(24, 78), UiKit.TextDim);
        AddChild(_msg);
        for (int i = 0; i < fields.Length; i++)
        {
            var l = UiKit.Label("", 18, new Vector2(44, 116 + i * 38));
            _rows.Add(l);
            AddChild(l);
        }
        Refresh();
    }

    private void Refresh()
    {
        for (int i = 0; i < _fields.Length; i++)
        {
            var f = _fields[i];
            bool sel = i == _row;
            string tag = f.Kind switch
            {
                Tstd.Core.FaceParamOps.Kind.Int => "［" + f.Min + "~" + f.Max + "］",
                Tstd.Core.FaceParamOps.Kind.Enum => "［←→选］",
                Tstd.Core.FaceParamOps.Kind.Bool => "［←→翻］",
                _ => "［Z改字］",
            };
            string lk = (_isLocked != null && _isLocked(f.Name)) ? "[锁]" : "";
            _rows[i].Text = (sel ? "▶ " : "　") + f.Label + "：" + _show(f) + tag + lk;
            _rows[i].AddThemeColorOverride("font_color", sel ? UiKit.Accent : UiKit.TextDim);
        }
        if (_textMode) _msg.Text = "文本编辑中（Enter 提交/Esc 取消/Backspace 删）：" + _textBuf + "▌";
    }

    public override void _Input(InputEvent e)
    {
        if (!_textMode || _layer == null || _layer.Top != this) return;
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
                _setText(_fields[_row].Name, _textBuf);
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

    private bool _sPrev, _enterPrev, _upPrev, _downPrev, _leftPrev, _rightPrev, _rPrev, _lPrev;
    // G6 装备词条扩展（仅物品类传入）：重掷/锁定
    private readonly Func<bool>? _canReroll;
    private readonly Action? _onReroll;
    private readonly Func<string, bool>? _isLocked;
    private readonly Func<string, bool>? _toggleLock;

    public override void _Process(double delta)
    {
        if (_layer != null && _layer.Top != this) return;
        if (_textMode) return;   // 文本编辑交给 _Input

        // 导航只用方向键（工作台约定：WASD 让位给动作键，Avoid S=保存 与 Down 绑定相撞）
        if (KeyEdge(Key.Up, ref _upPrev))
        {
            _row = (_row - 1 + _fields.Length) % _fields.Length;
            Refresh();
        }
        else if (KeyEdge(Key.Down, ref _downPrev))
        {
            _row = (_row + 1) % _fields.Length;
            Refresh();
        }
        else if (KeyEdge(Key.Left, ref _leftPrev) || KeyEdge(Key.Right, ref _rightPrev))
        {
            var f = _fields[_row];
            if (f.Kind == Tstd.Core.FaceParamOps.Kind.Text) { _msg.Text = "文字字段请按 Z 进入编辑"; Refresh(); return; }
            _adjust(f, Input.IsKeyPressed(Key.Right) ? 1 : -1);
            _msg.Text = "";
            Refresh();
        }
        else if (GameInput.JustPressed(GAct.Confirm))   // 勿叠 KeyEdge(Enter)（Confirm 已含 Enter·双触发会重复进文本态）
        {
            var f = _fields[_row];
            if (f.Kind == Tstd.Core.FaceParamOps.Kind.Text)
            {
                _textMode = true;
                _textBuf = _show(f);
                Refresh();
            }
            else _msg.Text = "数值字段用 ←→ 调整";
            Refresh();
        }
        else if (_onReroll != null && KeyEdge(Key.R, ref _rPrev))
        {
            if (_canReroll == null || _canReroll()) { _onReroll(); _msg.Text = "已重掷未锁定字段"; }
            else _msg.Text = "全部可掷字段已锁定";
            Refresh();
        }
        else if (_toggleLock != null && KeyEdge(Key.L, ref _lPrev))
        {
            string fn = _fields[_row].Name;
            bool now = _toggleLock(fn);
            _msg.Text = now ? ("已锁定 " + fn + "（重掷时保留）") : ("已解锁 " + fn);
            Refresh();
        }
        else if (KeyEdge(Key.S, ref _sPrev))   // 保存（校验→落盘）
        {
            string err = _validate();
            if (err.Length > 0)
            {
                _msg.Text = "校验未过：" + err;
                Refresh();
                return;
            }
            _msg.Text = _save() ? "已保存并合并查表（user://gen）" : "保存失败：user://gen 不可写";
            GameLog.Log("[EDIT] 保存素材：" + _msg.Text);
            Refresh();
        }
        else if (GameInput.JustPressed(GAct.Cancel))
        {
            if (_layer != null) _layer.Pop();
            _onDone();
        }
    }
}
