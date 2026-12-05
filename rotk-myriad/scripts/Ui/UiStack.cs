using System;
using System.Collections.Generic;
using Godot;
using Wanxiang.Core;
using Input = Wanxiang.Core.Input;

namespace Wanxiang.Ui;

/// <summary>
/// 模态 UI 栈：消息框 / 菜单窗口。栈非空时场景侧暂停输入（原作式交互归属）。
/// 布局基准=Rules.ViewportW×H（CL-30，默认 1440×900）：消息窗=FC 实证文本框几何（CL-62-C：x153-614/y441-662 等比=288/551/864×277，与序章文字框同口径，修复「文字挤在左侧」）；菜单窗调用方指定。
/// </summary>
public partial class UiStack : CanvasLayer
{
    private readonly List<Control> _stack = new();

    public bool IsBlocked => _stack.Count > 0;
    public Control? Top => _stack.Count > 0 ? _stack[^1] : null;

    public void Push(Control c) { AddChild(c); _stack.Add(c); }

    public void Pop()
    {
        if (_stack.Count == 0) return;
        var c = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        if (GodotObject.IsInstanceValid(c)) { RemoveChild(c); c.QueueFree(); }
    }

    public void ShowMessages(List<string> lines, Action? onDone = null,
                             Vector2? pos = null, Vector2? size = null)
    {
        if (lines == null || lines.Count == 0) { onDone?.Invoke(); return; }
        Push(new MsgBox(this, lines, onDone, pos, size));
    }

    /// <param name="skipRows">组头行索引（不可选，导航跳过）——CL-07 兵法菜单按 school 分组用。</param>
    public void ShowMenu(string title, List<string> options, Action<int> onPick, Action? onCancel = null,
                         Vector2? pos = null, Vector2? size = null, HashSet<int>? skipRows = null)
    {
        var p = pos ?? new Vector2(440, 220);
        var s = size ?? new Vector2(560, 120 + 64 * options.Count);
        Push(new MenuWindow(this, title, options, onPick, onCancel, p, s, skipRows));
    }
}

/// <summary>FC 式双线窗口：白外框 2px → 深蓝内框 2px → 蓝黑底 + 标题栏。</summary>
public static class FcWin
{
    public static void Box(CanvasItem d, Rect2 r, float lineW = 2f)
    {
        d.DrawRect(r, Pal.WinBg, true);
        d.DrawRect(r, Pal.WinFrame, false, lineW);
        var outer = new Rect2(r.Position - new Vector2(lineW, lineW), r.Size + new Vector2(lineW * 2, lineW * 2));
        d.DrawRect(outer, Pal.White, false, lineW);
        d.DrawLine(r.Position + new Vector2(lineW, lineW + 5), new Vector2(r.End.X - lineW, r.Position.Y + lineW + 5),
            new Color(1, 1, 1, 0.15f), 1.5f);
    }

    public static void BoxWithTitle(CanvasItem d, Rect2 r, string title, Font font, float lineW = 2f, int titleH = 44)
    {
        Box(d, r, lineW);
        d.DrawRect(new Rect2(r.Position + new Vector2(lineW, lineW), new Vector2(r.Size.X - lineW * 2, titleH)), Pal.WinTitle, true);
        d.DrawRect(new Rect2(r.Position + new Vector2(lineW, lineW + titleH), new Vector2(r.Size.X - lineW * 2, lineW)), Pal.WinFrame, true);
        d.DrawString(font, r.Position + new Vector2(18, lineW + 4), title, HorizontalAlignment.Left, -1, 24, new Color(0.95f, 0.97f, 1f));
    }
}

/// <summary>底部消息框：逐字机显示，确认键推进/整段跳过，取消键跳过本段。</summary>
public partial class MsgBox : Control
{
    private readonly UiStack _layer;
    private readonly List<string> _lines;
    private readonly Action? _done;
    private int _idx;
    private float _chars;

    public MsgBox(UiStack layer, List<string> lines, Action? done,
                  Vector2? pos = null, Vector2? size = null)
    {
        _layer = layer; _lines = lines; _done = done;
        // CL-62-C：默认=FC 实证文本框几何（与 IntroSequence 文字框同口径：x153-614/y441-662 of 768×720 等比；
        // 战斗等场景由调用方显式传底部通栏几何，保持原风貌）
        Position = pos ?? new Vector2(288, 551);
        Size = size ?? new Vector2(864, 277);
    }

    public override void _Draw()
    {
        FcWin.Box(this, new Rect2(Vector2.Zero, Size));
        var font = FontService.Resolve();
        string text = _lines[_idx];
        int shown = Math.Min(text.Length, (int)_chars);
        // CL-62-C：文字水平居中 + 按字体度量垂直居中（原左对齐 36,34 在宽框中全挤左侧——用户报障）
        const int TEXT_SIZE = 30;
        float cx = Size.X * 0.5f;
        float baseline = (Size.Y - font.GetHeight(TEXT_SIZE)) * 0.5f + font.GetAscent(TEXT_SIZE);
        DrawString(font, new Vector2(cx, baseline), text.Substring(0, shown), HorizontalAlignment.Center, -1, TEXT_SIZE, Pal.TextMain);
        if (shown >= text.Length)
            DrawString(font, new Vector2(Size.X - 60, Size.Y - 26), T2.T("msg.more"), HorizontalAlignment.Left, -1, 26, Pal.Accent);
    }

    public override void _Process(double delta)
    {
        if (_layer.Top != this) return;
        string text = _lines[_idx];
        if ((int)_chars < text.Length)
        {
            _chars += (float)delta * Rules.CharsPerSecond;   // CL-30：打字节奏走 rules.text.charsPerSecond
            QueueRedraw();
            return;
        }
        if (Input.JustPressed(Wanxiang.Core.GAct.Confirm))
        {
            if (_idx + 1 < _lines.Count) { _idx++; _chars = 0f; QueueRedraw(); }
            else { _layer.Pop(); _done?.Invoke(); }
        }
        else if (Input.JustPressed(Wanxiang.Core.GAct.Cancel))
        {
            _layer.Pop();
            _done?.Invoke();
        }
    }
}

/// <summary>通用菜单窗口：上下选择，确认执行，取消返回（FC 指令菜单式样）。</summary>
public partial class MenuWindow : Control
{
    private readonly UiStack _layer;
    private readonly List<string> _options;
    private readonly Action<int> _onPick;
    private readonly Action? _onCancel;
    private readonly string _title;
    private readonly HashSet<int> _skip;   // 组头行：不可选、导航跳过、置灰渲染
    private int _index;
    private int _scroll;

    public MenuWindow(UiStack layer, string title, List<string> options, Action<int> onPick,
                      Action? onCancel, Vector2 pos, Vector2 size, HashSet<int>? skipRows = null)
    {
        _layer = layer; _title = title; _options = options; _onPick = onPick; _onCancel = onCancel;
        _skip = skipRows ?? new HashSet<int>();
        Position = pos; Size = size;
    }

    public override void _Draw()
    {
        FcWin.BoxWithTitle(this, new Rect2(Vector2.Zero, Size), _title, FontService.Resolve());
        var font = FontService.Resolve();
        int maxRows = Math.Max(1, (int)((Size.Y - 100) / 56));
        _scroll = _options.Count <= maxRows ? 0 : Math.Clamp(_index - (maxRows - 1), 0, _options.Count - maxRows);
        for (int i = _scroll; i < Math.Min(_scroll + maxRows, _options.Count); i++)
        {
            bool head = _skip.Contains(i);
            bool sel = i == _index && !head;
            var y = 74 + (i - _scroll) * 56;
            DrawString(font, new Vector2(28, y), sel ? "▶" : "　", HorizontalAlignment.Left, -1, 30, sel ? Pal.Accent : Pal.TextDim);
            DrawString(font, new Vector2(76, y), _options[i], HorizontalAlignment.Left, Size.X - 120, 30, sel ? Pal.TextMain : Pal.TextDim);
        }
    }

    public override void _Process(double delta)
    {
        if (_layer.Top != this) return;
        if (_options.Count == 0)
        {
            if (Input.JustPressed(Wanxiang.Core.GAct.Confirm) || Input.JustPressed(Wanxiang.Core.GAct.Cancel))
            { _layer.Pop(); _onCancel?.Invoke(); }
            return;
        }
        if (Input.JustPressed(Wanxiang.Core.GAct.Down)) { _index = NextSelectable(_index, 1); QueueRedraw(); }
        else if (Input.JustPressed(Wanxiang.Core.GAct.Up)) { _index = NextSelectable(_index, -1); QueueRedraw(); }
        else if (Input.JustPressed(Wanxiang.Core.GAct.Confirm))
        {
            if (_skip.Contains(_index)) return;                      // 组头行不可执行
            _layer.Pop(); _onPick(_index);
        }
        else if (Input.JustPressed(Wanxiang.Core.GAct.Cancel)) { _layer.Pop(); _onCancel?.Invoke(); }
    }

    /// <summary>从当前行向 dir 方向寻找下一条可选行（跳过组头；无可选则原地不动）。</summary>
    private int NextSelectable(int from, int dir)
    {
        for (int step = 1; step <= _options.Count; step++)
        {
            int i = ((from + dir * step) % _options.Count + _options.Count) % _options.Count;
            if (!_skip.Contains(i)) return i;
        }
        return from;
    }
}