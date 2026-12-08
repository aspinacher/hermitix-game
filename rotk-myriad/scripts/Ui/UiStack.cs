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

    /// <summary>
    /// 显示消息段。<b>CL-221 修正</b>：触发器 before/after、runIn 对白、NPC 对白的数据源
    /// 两种写法并存 —— 文本表键（如 world.zhangFei.before）与直写中文句子。
    /// 旧实现把整行原样交给 MsgBox 绘制，导致「键」形式的台词在游戏里显示成
    /// `world.zhangFei.before` 这种裸键字符串（world1~world5 全部触发器对白 + 多个 NPC 对白）。
    /// 这里统一在入口解析：命中文本表则取其值，未命中则按原文显示（中文直写台词不受影响）。
    /// </summary>
    public void ShowMessages(List<string> lines, Action? onDone = null,
                             Vector2? pos = null, Vector2? size = null)
    {
        if (lines == null || lines.Count == 0) { onDone?.Invoke(); return; }
        var resolved = new List<string>(lines.Count);
        foreach (var line in lines)
        {
            if (line == null) continue;
            resolved.Add(T2.Has(line) ? T2.T(line) : line);
        }
        if (resolved.Count == 0) { onDone?.Invoke(); return; }
        Push(new MsgBox(this, resolved, onDone, pos, size));
    }

    /// <param name="skipRows">组头行索引（不可选，导航跳过）——CL-07 兵法菜单按 school 分组用。</param>
    public void ShowMenu(string title, List<string> options, Action<int> onPick, Action? onCancel = null,
                         Vector2? pos = null, Vector2? size = null, HashSet<int>? skipRows = null)
    {
        // CL-158：默认窗几何走 rules.json ui（原硬编码 440/220/560/120/64）
        var U = Rules.Ui;
        var p = pos ?? new Vector2(U.MenuDefaultX, U.MenuDefaultY);
        var s = size ?? new Vector2(U.MenuDefaultW, U.MenuHeaderH + U.MenuItemH * options.Count);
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
        // CL-158：标题栏排版走 rules.json ui
        d.DrawString(font, r.Position + new Vector2(Rules.Ui.MenuTitleDx, lineW + Rules.Ui.MenuTitleDy), title, HorizontalAlignment.Left, -1, (int)Rules.Ui.MenuTitleSize, new Color(0.95f, 0.97f, 1f));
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
        // CL-158：默认文本框几何走 rules.json ui（原硬编码 288/551/864/277）
        Position = pos ?? new Vector2(Rules.Ui.MsgDefaultX, Rules.Ui.MsgDefaultY);
        Size = size ?? new Vector2(Rules.Ui.MsgDefaultW, Rules.Ui.MsgDefaultH);
    }

    public override void _Draw()
    {
        // CL-168：ROM 真值对话框（Mesen 捕获实测）= 黑底 + 白细边 + 白字，文字左上锚定。
        // （Mesen 采集宫殿 spawn 帧：框 x19-254/y147-220，边框白、内底黑、文字白、行距 20px；
        //  复用成熟模拟器替代此前属性表推测——用户参考图同口径。）
        var r = new Rect2(Vector2.Zero, Size);
        DrawRect(r, Pal.Black, true);
        DrawRect(r, Pal.White, false, 2f);
        var font = FontService.Resolve();
        string text = _lines[_idx];
        int shown = Math.Min(text.Length, (int)_chars);
        // CL-164 左对齐固定起点 + CL-168 顶部锚定（ROM 文字贴框顶左上，非垂直居中）
        int size = (int)Rules.Ui.MsgFontSize;
        float top = Rules.Ui.MsgTopPad + font.GetAscent(size);
        DrawString(font, new Vector2(Rules.Ui.MsgPadX, top), text.Substring(0, shown), HorizontalAlignment.Left, -1, size, Pal.TextMain);
        if (shown >= text.Length)
            DrawString(font, new Vector2(Size.X + Rules.Ui.MsgMoreDx, Size.Y + Rules.Ui.MsgMoreDy), T2.T("msg.more"), HorizontalAlignment.Left, -1, 26, Pal.Accent);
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
        int maxRows = Math.Max(1, (int)((Size.Y - Rules.Ui.MenuHeaderH) / Rules.Ui.ListRowH));
        _scroll = _options.Count <= maxRows ? 0 : Math.Clamp(_index - (maxRows - 1), 0, _options.Count - maxRows);
        for (int i = _scroll; i < Math.Min(_scroll + maxRows, _options.Count); i++)
        {
            bool head = _skip.Contains(i);
            bool sel = i == _index && !head;
            var y = Rules.Ui.ListTopY + (i - _scroll) * Rules.Ui.ListRowH;
            DrawString(font, new Vector2(Rules.Ui.ListMarkX, y), sel ? "▶" : "　", HorizontalAlignment.Left, -1, (int)Rules.Ui.ListTextSize, sel ? Pal.Accent : Pal.TextDim);
            DrawString(font, new Vector2(Rules.Ui.ListTextX, y), _options[i], HorizontalAlignment.Left, Size.X - Rules.Ui.ListRightPad, (int)Rules.Ui.ListTextSize, sel ? Pal.TextMain : Pal.TextDim);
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