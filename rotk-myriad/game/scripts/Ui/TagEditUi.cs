using System;
using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Systems;
using Tstd.Ui;

namespace Tstd.Ui;

/// <summary>
/// 角色分类（标签）编辑面板（万相图鉴 T 键打开·PoiEditUi 同款模态范式）。
/// 标签实体不在 GeneralDef 上（GeneralDef 只有 Name/Str/Int/Speed/Hp/Grow*/Leader/Enemy/Weapon/Armor/Bio）——
/// 分类由 CharCatalogOps 侧写表承载（user://gen_edit/chartags.json·Id→标签数组），故本面板以 GeneralDef 定位角色、
/// 以 CharCatalogOps 读写其标签集（零 schema 变更）。
/// ↑↓选行 · ←→切换归属★ · N新建标签（IME 文本）· Z确认（写回 CharCatalogOps）· X/Esc取消（丢弃本次改动）。
/// </summary>
public partial class TagEditUi : Control
{
    private readonly UiLayer _layer;
    private readonly GeneralDef _target;
    private readonly Action _onDone;
    private readonly List<string> _cands = new();     // 候选标签（全局标签 ∪ 本角色标签·字母序）
    private readonly HashSet<string> _work = new();  // 本次编辑结果（该角色最终标签集）
    private readonly List<Label> _rows = new();
    private readonly Label _msg;
    private int _row;
    private bool _textMode;
    private string _textBuf = "";
    private bool _closed;
    private bool _uPrev, _dPrev, _lPrev, _rPrev, _nPrev, _confirmPrev, _cancelPrev, _escPrev;

    private enum TextAct { None, Commit, Abort }
    private TextAct _pendingText = TextAct.None;   // 文本态的 Enter/Esc·延到 _Process 执行（避免与 _GuiInput 同帧抢键）

    private const int MaxRows = 10;
    private const float RowTop = 84f, RowStep = 34f;

    public TagEditUi(UiLayer layer, GeneralDef target, Action onDone)
    {
        _layer = layer; _target = target; _onDone = onDone;

        foreach (var t in Tstd.Systems.CharCatalogOps.TagsOf(target.Id)) _work.Add(t);
        foreach (var t in Tstd.Systems.CharCatalogOps.AllTags()) _cands.Add(t);
        foreach (var t in _work) _cands.Add(t);
        _cands.Sort();

        Position = new Vector2(220, 150);
        Size = new Vector2(520, 440);
        AddChild(UiKit.Panel(new Vector2(0, 0), Size, UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(0, 0), new Vector2(Size.X, 3), UiKit.PanelBorder));
        AddChild(UiKit.Label("分类编辑 · " + target.Name + "（" + target.Id + "）", 18, new Vector2(20, 12), UiKit.Accent));
        AddChild(UiKit.Label("↑↓选行 ←→切换归属 · N新建标签 · Z确认 · X取消", 13, new Vector2(20, 42), UiKit.TextDim));
        for (int i = 0; i < MaxRows; i++)
        {
            var l = UiKit.Label("", 16, new Vector2(24, RowTop + i * RowStep));
            _rows.Add(l);
            AddChild(l);
        }
        _msg = UiKit.Label("", 13, new Vector2(24, Size.Y - 38), UiKit.TextDim);
        AddChild(_msg);
        Refresh();
    }

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.All;
        GrabFocus();   // 让 _GuiInput 也能收到原始键（_Process 轮询为主路径·此处为兜底）
    }

    private void Refresh()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (i < _cands.Count)
            {
                string tag = _cands[i];
                bool sel = i == _row;
                _rows[i].Text = (sel ? "▶ " : "　") + (_work.Contains(tag) ? "★ " : "　") + tag;
                _rows[i].AddThemeColorOverride("font_color", sel ? UiKit.Accent : UiKit.TextDim);
                _rows[i].Visible = true;
            }
            else _rows[i].Visible = false;
        }
        if (_textMode) _msg.Text = "新建标签（Enter 确认/Esc 取消）：" + _textBuf + "▌";
        else _msg.Text = _cands.Count == 0 ? "尚无标签·按 N 新建" : "★=该角色已挂·共 " + _work.Count + " 个";
    }

    /// <summary>切换某标签在该角色身上的归属（仅改本地 _work·确认时才写回 CharCatalogOps）。</summary>
    private void Toggle(int idx)
    {
        if (idx < 0 || idx >= _cands.Count) return;
        string tag = _cands[idx];
        if (!_work.Remove(tag)) _work.Add(tag);
        Refresh();
    }

    /// <summary>写回标签表：与 CharCatalogOps 现有集合做差分（ToggleTag 是开关语义·故按差分补/删）。</summary>
    private void Commit()
    {
        var cur = new HashSet<string>(Tstd.Systems.CharCatalogOps.TagsOf(_target.Id));
        foreach (var t in _work) if (!cur.Contains(t)) Tstd.Systems.CharCatalogOps.ToggleTag(_target.Id, t);
        foreach (var t in cur) if (!_work.Contains(t)) Tstd.Systems.CharCatalogOps.ToggleTag(_target.Id, t);
    }

    /// <summary>
    /// 同步父面板共享的 GameInput 沿状态：父面板与本面板共用同一套全局沿检测·父面板在弹窗打开期间不再轮询
    /// GameInput（沿缓存会滞留）·故本面板关闭前把"此刻仍按住"的动作刷新一次·否则关闭瞬间父面板会把本面板内
    /// 按下的 Z/X/Esc 误判为"新的刚按下"（Z→误开详情·X/Esc→误关图鉴·方向键→误翻页）。
    /// 未按住的动作无需同步：父面板下一帧 now=false·本就不会触发。
    /// </summary>
    private static void SyncGameInputEdges()
    {
        if (GameInput.Down(GAct.Confirm)) GameInput.JustPressed(GAct.Confirm);
        if (GameInput.Down(GAct.Cancel)) GameInput.JustPressed(GAct.Cancel);
        if (GameInput.Down(GAct.Menu)) GameInput.JustPressed(GAct.Menu);
        if (GameInput.Down(GAct.Up)) GameInput.JustPressed(GAct.Up);
        if (GameInput.Down(GAct.Down)) GameInput.JustPressed(GAct.Down);
        if (GameInput.Down(GAct.Left)) GameInput.JustPressed(GAct.Left);
        if (GameInput.Down(GAct.Right)) GameInput.JustPressed(GAct.Right);
    }

    private void Confirm()
    {
        if (_closed) return;
        _closed = true;
        Commit();
        SyncGameInputEdges();
        _layer.Pop();
        _onDone();
    }

    private void Cancel()
    {
        if (_closed) return;
        _closed = true;
        SyncGameInputEdges();
        _layer.Pop();
        _onDone();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            if (_textMode) return;
            float y = GetLocalMousePosition().Y - RowTop;   // 用控件本地坐标·不依赖 _gui_input 事件坐标的传播语义
            if (y < 0) return;
            int idx = (int)(y / RowStep);
            if (idx >= _cands.Count) return;
            _row = idx;
            Toggle(idx);
        }
        else if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            if (_textMode) return;   // 文本态的键一律走 _Input（IME）·此处不抢
            if (k.Keycode == Keys.Confirm) Confirm();
            else if (k.Keycode == Keys.Cancel || k.Keycode == Key.Escape) Cancel();
        }
    }

    /// <summary>新建标签的 IME 文本录入（同 PoiEditUi/CharacterStudioUi 范式）。</summary>
    public override void _Input(InputEvent e)
    {
        if (!_textMode || _layer.Top != this) return;
        if (e is InputEventKey k && k.Pressed)
        {
            if (k.Keycode == Key.Enter || k.Keycode == Key.KpEnter)
            {
                _pendingText = TextAct.Commit;   // 延到 _Process 执行·避免与 _GuiInput 同帧抢键
                GetViewport().SetInputAsHandled();
            }
            else if (k.Keycode == Key.Backspace)
            {
                if (_textBuf.Length > 0) _textBuf = _textBuf.Substring(0, _textBuf.Length - 1);
                Refresh();
                GetViewport().SetInputAsHandled();
            }
            else if (k.Keycode == Key.Escape)
            {
                _pendingText = TextAct.Abort;
                GetViewport().SetInputAsHandled();
            }
            else if (k.Unicode != 0) { _textBuf += (char)k.Unicode; Refresh(); GetViewport().SetInputAsHandled(); }
        }
    }

    /// <summary>原始键沿检测（局部状态·不污染全局 Keys/GameInput 的沿缓存）。</summary>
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

        // 各键独立采样沿状态（Keys.JustPressed 走全局缓存·此处用局部状态·避免与父面板/其它面板串扰）
        bool up = KeyEdge(Key.Up, ref _uPrev);
        bool down = KeyEdge(Key.Down, ref _dPrev);
        bool left = KeyEdge(Key.Left, ref _lPrev);
        bool right = KeyEdge(Key.Right, ref _rPrev);
        bool nKey = KeyEdge(Key.N, ref _nPrev);
        bool confirm = KeyEdge(Keys.Confirm, ref _confirmPrev);
        bool cancel = KeyEdge(Keys.Cancel, ref _cancelPrev);
        bool esc = KeyEdge(Key.Escape, ref _escPrev);

        if (_textMode)
        {
            if (_pendingText == TextAct.Commit)
            {
                _pendingText = TextAct.None;
                if (_textBuf.Length > 0 && !_cands.Contains(_textBuf)) { _cands.Add(_textBuf); _cands.Sort(); _work.Add(_textBuf); }
                _textMode = false;
                _textBuf = "";
                Refresh();
                SyncGameInputEdges();   // Enter 属 Confirm 绑定·提交后须同步·否则父面板误判为新按下
            }
            else if (_pendingText == TextAct.Abort)
            {
                _pendingText = TextAct.None;
                _textMode = false;
                _textBuf = "";
                Refresh();
                SyncGameInputEdges();
            }
            return;   // 文本态不响应动作键
        }

        int n = _cands.Count;
        if (up) { if (n > 0) { _row = (_row - 1 + n) % n; Refresh(); } }
        else if (down) { if (n > 0) { _row = (_row + 1) % n; Refresh(); } }
        else if (left || right) { Toggle(_row); }
        else if (nKey) { _textMode = true; _textBuf = ""; Refresh(); }
        else if (confirm) { Confirm(); }
        else if (cancel || esc) { Cancel(); }
    }
}
