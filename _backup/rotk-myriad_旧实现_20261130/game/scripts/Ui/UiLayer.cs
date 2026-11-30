using System.Collections.Generic;
using Godot;
using Tstd.Core;

namespace Tstd.Ui;

/// 模态 UI 层：消息框（打字机）与菜单栈。栈非空时场景侧暂停输入。
public partial class UiLayer : CanvasLayer
{
    private readonly List<Control> _stack = new();

    public bool IsBlocked => _stack.Count > 0;
    public Control? Top => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;

    public void Push(Control c)
    {
        AddChild(c);
        _stack.Add(c);
    }

    public void Pop()
    {
        if (_stack.Count == 0) return;
        var c = _stack[_stack.Count - 1];
        _stack.RemoveAt(_stack.Count - 1);
        RemoveChild(c);
        c.QueueFree();
    }

    public void ShowMessages(List<string> lines, System.Action? onDone = null)
    {
        if (lines == null) { onDone?.Invoke(); return; }   // 集合级 null 防护（JSON 显式 null 覆盖 C# 默认值的损坏态——P2-8；Data.Validate 另有加载期拦截）
        if (lines.Count == 0) { onDone?.Invoke(); return; }
        Push(new MsgPanel(this, lines, onDone));
    }

    public void ShowMenu(string title, List<string> options, System.Action<int> onPick,
        System.Action? onCancel = null, Vector2? pos = null, Vector2? size = null)
    {
        var p = pos ?? new Vector2(600, 96);
        var s = size ?? new Vector2(360, 52 + 38 * options.Count);   // 默认行距 38（2026-11-23 和协化）
        Push(new MenuPanel(this, title, options, onPick, onCancel, p, s));
    }
}

/// 底部消息框：逐条打字机显示，确认键推进，取消键整段跳过。
public partial class MsgPanel : Control
{
    private readonly UiLayer _layer;
    private readonly List<string> _lines;
    private readonly System.Action? _done;
    private int _idx;
    private float _chars;
    private Label _text = null!;
    private Label _more = null!;

    public MsgPanel(UiLayer layer, List<string> lines, System.Action? done)
    {
        _layer = layer; _lines = lines; _done = done;
        Position = new Vector2(20, 536);
        Size = new Vector2(920, 164);
        AddChild(UiKit.Panel(new Vector2(0, 0), Size, UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(0, 0), new Vector2(Size.X, 3), UiKit.PanelBorder));
        _text = UiKit.Label("", 20, new Vector2(24, 24), wrap: true);
        // 显式宽度=872（24+872=896 < 920 面板宽）：Godot autowrap 以 Label size.x 为折行宽，
        // 不设时恒 0——0 宽下的折行语义（逐字换行 vs 不换行溢出）无文档保证，长对白有越界风险（疑点 A）。
        _text.Size = new Vector2(872, 116);
        AddChild(_text);
        _more = UiKit.Label("▼", 15, new Vector2(880, 132), UiKit.Accent);
        AddChild(_more);
        StartLine();
    }

    private void StartLine()
    {
        _text.Text = _lines[_idx];
        _chars = 0f;
        _text.VisibleCharacters = 0;
        _more.Visible = false;
    }

    public override void _Process(double delta)
    {
        if (_layer.Top != this) return;
        int total = _text.Text.Length;
        if (_text.VisibleCharacters < total)
        {
            _chars += (float)delta * 32f;
            _text.VisibleCharacters = System.Math.Min(total, (int)_chars);
        }
        _more.Visible = _text.VisibleCharacters >= total;   // 空串行（total=0）同样即时显示 ▼ more（P3-16：旧条件分支内赋值，空行永不可见）

        if (GameInput.JustPressed(GAct.Confirm))
        {
            if (_text.VisibleCharacters < total)
            {
                _text.VisibleCharacters = total;
                _more.Visible = true;
            }
            else if (_idx + 1 < _lines.Count)
            {
                _idx++;
                StartLine();
            }
            else
            {
                _layer.Pop();
                _done?.Invoke();
            }
        }
        else if (GameInput.JustPressed(GAct.Cancel))
        {
            _layer.Pop();
            _done?.Invoke();
        }
    }
}

/// 通用菜单面板：上下选择，确认执行，取消返回。
public partial class MenuPanel : Control
{
    private readonly UiLayer _layer;
    private readonly List<string> _options;
    private readonly System.Action<int> _onPick;
    private readonly System.Action? _onCancel;
    private readonly List<Label> _rows = new();
    private int _index;
    private int _scroll;   // 长列表滚动窗口偏移（P2-8；≤MaxRows 项时为 0）
    private const int MaxRows = 14;   // 可见行上限：与调用方面板高封顶行数同口径（Facilities/Overlays 均按 14 封顶）

    public MenuPanel(UiLayer layer, string title, List<string> options, System.Action<int> onPick,
        System.Action? onCancel, Vector2 pos, Vector2 size)
    {
        _layer = layer; _options = options; _onPick = onPick; _onCancel = onCancel;
        Position = pos; Size = size;
        AddChild(UiKit.Panel(new Vector2(0, 0), Size, UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(0, 0), new Vector2(Size.X, 3), UiKit.PanelBorder));
        if (title.Length > 0)
        {
            AddChild(UiKit.Label(title, 19, new Vector2(20, 12), UiKit.Accent));
            AddChild(UiKit.Panel(new Vector2(14, 40), new Vector2(Size.X - 28, 1), UiKit.PanelBorder));   // 标题分隔线
        }
        for (int i = 0; i < options.Count; i++)
        {
            var l = UiKit.Label("", 19, new Vector2(24, 54 + i * 36));   // 行距 36·字号 19（和协化 2026-11-23）
            _rows.Add(l);
            AddChild(l);
        }
        Refresh();
    }

    private void Refresh()
    {
        // 长列表滚动窗口（P2-8）：调用方面板高按 14 行封顶，旧实现无条件画全部行 → >16 项时行沉到屏底
        // 且键盘可选中隐形行。≤14 项时 _scroll=0、全部可见——与旧行为逐字节一致。
        int n = _options.Count;
        _scroll = n <= MaxRows ? 0 : System.Math.Clamp(_index - (MaxRows - 1), 0, n - MaxRows);
        for (int i = 0; i < n; i++)
        {
            bool vis = i >= _scroll && i < _scroll + MaxRows;
            _rows[i].Visible = vis;
            if (vis) _rows[i].Position = new Vector2(24, 54 + (i - _scroll) * 36);
            bool sel = i == _index;
            _rows[i].Text = (sel ? "▶ " : "　") + _options[i];
            _rows[i].AddThemeColorOverride("font_color", sel ? UiKit.Accent : UiKit.TextDim);
        }
    }

    public override void _Process(double delta)
    {
        if (_layer.Top != this) return;
        if (_options.Count == 0)
        {
            // 0 选项菜单（如空队伍用治疗道具）：确认/取消均可关闭——此前 return 连取消键一并吞掉致软锁
            if (GameInput.JustPressed(GAct.Confirm) || GameInput.JustPressed(GAct.Cancel))
            {
                _layer.Pop();
                _onCancel?.Invoke();
            }
            return;
        }
        if (GameInput.JustPressed(GAct.Down))
        {
            _index = (_index + 1) % _options.Count;
            Refresh();
        }
        else if (GameInput.JustPressed(GAct.Up))
        {
            _index = (_index - 1 + _options.Count) % _options.Count;
            Refresh();
        }
        else if (GameInput.JustPressed(GAct.Confirm))
        {
            _layer.Pop();
            _onPick(_index);
        }
        else if (GameInput.JustPressed(GAct.Cancel))
        {
            _layer.Pop();
            _onCancel?.Invoke();
        }
    }
}
