using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Tstd.Core;

namespace Tstd.Ui;

/// <summary>
/// 记录码输入面板（一周目 · 复刻原版《吞食天地2》记录码交互形态）：
///   顶部 4 个码槽格（当前位高亮）→ 中部 4 行 × 10 列字符网格
///   → 第 1 行 0-9、第 2 行 A-F、第 2/3/4 行第 10 列分别是「退格 / 继续 / 确认」三个特殊格。
///
/// 字符集（RC-1）：记录码是 4 位大写十六进制 0-9A-F（RecordCode.cs HexDigits）——输入面
///   必须覆盖全部 16 个字符，否则含字母的合法码（约 85%）无法从本界面输入，续局链断裂。
///   两条输入通道：① 键盘直输 0-9 / A-F（含小键盘数字）；② 光标选格 + 确认键填入（网格全字符）。
///   注意：默认键位下 A=左移、D=右移（WASD）——这两个字母键的直输依「改键优先」原则让位
///   给方向通道；输入 A/D 可用网格选格按确认填入，或把左右方向改绑到其他键。
///
/// 输入：
///   · 十六进制键 0-9 / A-F 直接输入对应字符（含小键盘数字）；也可用光标在网格中选中后按确认键填入。
///   · 方向键移动光标，**长按 16 帧重复**（复刻原版 $5E 方向重复计时手感）。
///   · X 退格（删最后一位）；确认格 / 确认键 提交；Esc 取消回标题（命中待确认态则先中止确认）。
///   · 满 4 位自动提交；确认格也可强制提交（未满 4 位 → record.invalid）。
///
/// 提交结果：命中槽 → 状态摘要 + 二次确认后 Main.I.LoadFromData(sd)（4 位码空间
///   碰撞缓解：同码不同态不得静默读错档，D-07 §9 风险2 / D-09 §4）；新局码 → 新开局
///   （D-07 §5.1）；其余原版码 → record.legacy（目标态未载明，不得虚构加载效果）；
///   未命中 → record.notFound / record.invalid，均留在本界面不退出。
/// </summary>
public partial class RecordCodeUi : Control
{
    private const int GridRows = 4;
    private const int GridCols = 10;

    /// <summary>光标所在列（0-9）；行 0/1 为数字行，行 2/3/4 的第 10 列为特殊格。</summary>
    private const int SpecialCol = 9;

    /// <summary>长按方向键的重复间隔（帧）——原版 $5E 计时器 16 帧/步。</summary>
    private const int RepeatFrames = 16;

    private readonly UiLayer _layer;
    private readonly System.Action? _onClosed;

    private readonly List<Label> _cells = new();       // 网格 40 格（行主序）
    private readonly Label[] _slots = new Label[RecordCode.Length];
    private readonly Label _msg;
    private readonly Label _title;
    private readonly Label _subtitle;
    private readonly Label _hint;
    private readonly Label _newGame;

    private readonly List<char> _entered = new();      // 已输入的码字符
    private bool _awaitConfirm;                        // 命中存档待二次确认（码空间碰撞缓解）
    private SaveData? _pendingLoad;                    // 待确认的命中存档
    private int _row;                                  // 光标行 0..3
    private int _col;                                  // 光标列 0..9

    // 方向键 16 帧重复：记录上次按下的方向与已等待帧数
    private int _repeatDir = -1;
    private int _repeatFrames = 0;
    private bool _upHeld, _downHeld, _leftHeld, _rightHeld;

    private bool _closed;

    public RecordCodeUi(UiLayer layer, System.Action? onClosed = null)
    {
        _layer = layer;
        _onClosed = onClosed;

        Position = new Vector2(250, 70);
        Size = new Vector2(460, 580);
        AddChild(UiKit.Panel(new Vector2(0, 0), Size, UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(0, 0), new Vector2(Size.X, 3), UiKit.PanelBorder));

        _title = UiKit.Label(L.T("record.title"), 20, new Vector2(20, 12), UiKit.Accent);
        AddChild(_title);
        _subtitle = UiKit.Label(L.T("record.subtitle"), 13, new Vector2(20, 42), UiKit.TextDim);
        AddChild(_subtitle);

        // 顶部 4 个码槽格
        int slotX = 130;
        for (int i = 0; i < RecordCode.Length; i++)
        {
            var s = UiKit.Label("", 26, new Vector2(slotX + i * 56, 70), UiKit.TextMain);
            _slots[i] = s;
            AddChild(s);
        }

        // 中部网格 4 行 × 10 列
        const int gridX = 130;
        const int gridY = 150;
        const int cellW = 30;
        const int cellH = 40;
        for (int r = 0; r < GridRows; r++)
        {
            for (int c = 0; c < GridCols; c++)
            {
                var l = UiKit.Label("", 20, new Vector2(gridX + c * cellW, gridY + r * cellH), UiKit.TextMain);
                _cells.Add(l);
                AddChild(l);
            }
        }

        _msg = UiKit.Label("", 15, new Vector2(20, 320), UiKit.Accent);
        AddChild(_msg);
        _hint = UiKit.Label(L.T("record.hint"), 13, new Vector2(20, 350), UiKit.TextDim);
        AddChild(_hint);

        // 「直接开始新游戏」入口（原版校验器在 $67FB==0 时拷默认数据开局，此处保留同义出口）
        _newGame = UiKit.Label(L.T("record.newGame"), 16, new Vector2(20, 380), UiKit.Accent);
        AddChild(_newGame);

        Refresh();
    }

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.All;
        GrabFocus();   // 让 _GuiInput 也能收到原始键
    }

    /// <summary>网格文本刷新：数字格显示循环排布的 0-9，三个特殊格显示各自文案。</summary>
    private void Refresh()
    {
        for (int r = 0; r < GridRows; r++)
        {
            for (int c = 0; c < GridCols; c++)
            {
                int idx = r * GridCols + c;
                var l = _cells[idx];
                char? ch = CellChar(r, c);
                bool special = c == SpecialCol && r >= 1;
                if (special)
                {
                    // 第 2/3/4 行第 10 列：退格 / 继续 / 确认
                    l.Text = r switch
                    {
                        1 => L.T("record.backspace"),
                        2 => L.T("record.continue"),
                        _ => L.T("record.submit"),
                    };
                    l.AddThemeFontSizeOverride("font_size", 13);
                }
                else if (ch != null)
                {
                    // 第 1 行 0-9、第 2 行 A-F（RC-1：输入面 = 完整十六进制字符集）
                    l.Text = ch.Value.ToString();
                    l.AddThemeFontSizeOverride("font_size", 20);
                }
                else
                {
                    // 装饰空位：该格无字符，选中后按确认无操作（dim 显示，提示不可输入）
                    l.Text = "·";
                    l.AddThemeFontSizeOverride("font_size", 20);
                }
                bool cur = (r == _row && c == _col);
                l.AddThemeColorOverride("font_color",
                    cur ? UiKit.Accent : (special || ch != null ? UiKit.TextMain : UiKit.TextDim));
            }
        }

        for (int i = 0; i < _slots.Length; i++)
        {
            if (i < _entered.Count)
                _slots[i].Text = _entered[i].ToString();
            else
                // 第 24 轮打磨（P1）：占位符必须 1 字符宽——旧实现放 L.T("record.enter")
                // （"请输入记录码" 6 个全角字 @26pt ≈156px），单个码槽（槽距 56px）里直接压住
                // 后两格，槽位视觉整体糊掉；且违背 D-07 §6.1「空槽 $0A 默认位显示为空格不计位」。
                // 现改为 1 字符光标记号（与装饰格硬码 "·" 同属字形而非文案，不走 L.T）。
                _slots[i].Text = i == _entered.Count ? "_" : "";
            _slots[i].AddThemeColorOverride("font_color",
                i == _entered.Count ? UiKit.Accent : (i < _entered.Count ? UiKit.TextMain : UiKit.TextDim));
        }
    }

    private void SetMessage(string text) => _msg.Text = text;

    /// <summary>填入一位字符；满 4 位自动提交。</summary>
    private void PushChar(char ch)
    {
        if (_entered.Count >= RecordCode.Length) return;
        _entered.Add(ch);
        Refresh();
        if (_entered.Count == RecordCode.Length) Submit();
    }

    private void Backspace()
    {
        if (_entered.Count == 0) return;
        _entered.RemoveAt(_entered.Count - 1);
        Refresh();
    }

    /// <summary>提交：扫描 4 个存档槽比对记录码。</summary>
    private void Submit()
    {
        if (_awaitConfirm) return;   // 命中待确认态：只接受确认键提交/取消键中止，防重复提交穿透
        if (_entered.Count < RecordCode.Length)
        {
            SetMessage(L.T("record.invalid"));
            return;
        }
        string code = new string(_entered.ToArray());
        if (RecordCode.IsLegacyCode(code))
        {
            // D-07 §5.1：新局码（第 1 组，正本标注「新局」）→ 新开局；其余 5 组目标态未载明 → 暂不可读取
            if (RecordCode.IsNewGameCode(code)) { Close(); Main.I.NewGame(); }
            else { SetMessage(L.T("record.legacy")); ResetEntry(); }
            return;
        }
        string? path = RecordCode.FindSlotByCode(code);
        if (path == null)
        {
            SetMessage(L.T("record.notFound"));
            ResetEntry();
            return;
        }
        var sd = SaveLoad.Load(path);
        if (sd == null)
        {
            SetMessage(L.T("record.notFound"));
            ResetEntry();
            return;
        }
        // 码空间碰撞缓解（D-07 §9 风险2 / D-09 §4）：展示状态摘要，玩家确认后再读档
        _pendingLoad = sd;
        _awaitConfirm = true;
        string mapName = Main.I.Db.GetMap(sd.Map)?.Name ?? sd.Map;
        SetMessage(L.T("record.summary", sd.Chapter, mapName, sd.Gold));
    }

    /// <summary>确认读取待确认的命中存档（二次确认，防同码不同态读错档）。</summary>
    private void CommitLoad()
    {
        var sd = _pendingLoad;
        _pendingLoad = null;
        _awaitConfirm = false;
        SetMessage(L.T("record.ok"));
        Close();
        if (sd != null) Main.I.LoadFromData(sd);
    }

    /// <summary>中止待确认态：清空已输入，回到码输入。</summary>
    private void AbortConfirm()
    {
        _pendingLoad = null;
        _awaitConfirm = false;
        _entered.Clear();
        SetMessage("");
        Refresh();
    }

    /// <summary>
    /// 终端失败分支统一入口：清空已输入码并刷新（第 24 轮打磨，P2）——不动消息区
    /// （各分支先 SetMessage 再调本方法，消息须保留）。
    /// 旧实现终态失败（未命中/原版码）后 _entered 保留 4 位，而 PushChar 满 4 位即静默 return——
    /// 玩家改完码再输入下一位毫无反应（无消息无变化），必须连按 4 次退格才能重新输入；
    /// D-07 §5.3「查无此码 → 提示，光标保留可改」要求输入域即刻可改。
    /// 注意：短码确认（record.invalid）不走此路——未满 4 位的部分输入须保留续填。
    /// </summary>
    private void ResetEntry()
    {
        _entered.Clear();
        Refresh();
    }

    private void Close()
    {
        if (_closed) return;
        _closed = true;
        _layer.Pop();
        _onClosed?.Invoke();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_closed) return;
        if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            if (k.Keycode == Key.Escape)
            {
                // Esc 语义 = 面板级取消：命中待确认态时中止确认（与 X 同义），否则退出面板回标题。
                // 不做「让位动作通道」处理：Esc 默认即 Cancel 绑定键之一，若按绑定优先让位，
                // Esc 将永久丧失退出能力（_Process 的 Cancel 只有退格/中止，无退出语义）。
                if (_awaitConfirm) AbortConfirm(); else Close();
                GetViewport().SetInputAsHandled(); return;
            }
            // 确认/取消不走物理常量而走可改键绑定（P2-11）：在 _Process 内经 GameInput.JustPressed 判定——
            // 旧实现认 Keys.Confirm/Cancel（Z/X 常量）+ 原始方向键，「菜单内可改按键」后仍只认物理键，与承诺不一致。
            // 十六进制键直输（0-9 / A-F）；也接受小键盘数字
            // 注意：Godot 的 Key 枚举是 long 底层，差值必须显式转 int，否则 CS0266。
            char? hex = null;
            if (k.Keycode >= Key.Key0 && k.Keycode <= Key.Key9) hex = (char)('0' + (int)(k.Keycode - Key.Key0));
            else if (k.Keycode >= Key.Kp0 && k.Keycode <= Key.Kp9) hex = (char)('0' + (int)(k.Keycode - Key.Kp0));
            else if (k.Keycode >= Key.A && k.Keycode <= Key.F) hex = (char)('A' + (int)(k.Keycode - Key.A));   // RC-1：记录码含 A-F，键盘字母键必须可输
            if (hex != null)
            {
                if (IsActionBoundKey((int)k.Keycode)) return;   // 该键被 Confirm/Cancel/方向 绑定：让位动作通道（防一次按键填两位/填字符同时移光标）
                if (!_awaitConfirm) PushChar(hex.Value);        // 待确认态只接受确认/取消：数字/字母键不得改动码槽（与 _pendingLoad 脱节防护）
                GetViewport().SetInputAsHandled(); return;
            }
        }
        else if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            // 局部坐标 = 事件坐标 - 面板全局位置（UiLayer 无画布变换，与 GetLocalMousePosition() 等价，
            // 且换 locally computable 后 mock 输入可测——RC-3 待确认态守卫的回归依赖此路径）
            var local = mb.Position - GlobalPosition;

            // 「直接开始新游戏」命中区（Label 无 Button，用矩形命中测试；仓库既有 UI 同此范式）
            // 待确认态忽略（RC-3）：命中摘要态只接受确认/取消，不得旁路到新开局
            if (!_awaitConfirm && _newGame.GetRect().HasPoint(local))
            {
                Close();
                Main.I.NewGame();
                GetViewport()?.SetInputAsHandled();   // Close 后本帧即出栈：viewport 已可为 null（红bar 态曾在此 NRE）
                return;
            }

            // 点击网格：把光标移到该格（确认由 Z/确认格触发）
            const int gridX = 130, gridY = 150, cellW = 30, cellH = 40;
            int c = (int)((local.X - gridX) / cellW);
            int r = (int)((local.Y - gridY) / cellH);
            if (r >= 0 && r < GridRows && c >= 0 && c < GridCols)
            {
                _row = r;
                _col = c;
                Refresh();
                GetViewport().SetInputAsHandled();
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_closed) return;
        if (_layer.Top != this) return;

        // 确认/取消经可改键绑定（P2-11）：与全游戏同一输入通道（GameInput.JustPressed 边缘检测）
        if (GameInput.JustPressed(GAct.Confirm))
        {
            if (_awaitConfirm) { CommitLoad(); GetViewport().SetInputAsHandled(); return; }
            var cell = SpecialCellAction(_row, _col);
            if (cell == "backspace") Backspace();                       // 退格格
            else if (cell == "submit") Submit();                        // 继续/确认格：提交
            else                                                       // 字符格：填入该格字符（文档交互「光标选格按确认填入」）；装饰空位无操作
            {
                char? ch = CellChar(_row, _col);
                if (ch != null) PushChar(ch.Value);
            }
            GetViewport().SetInputAsHandled(); return;
        }
        if (GameInput.JustPressed(GAct.Cancel)) { if (_awaitConfirm) AbortConfirm(); else Backspace(); GetViewport().SetInputAsHandled(); return; }

        // 方向键长按 16 帧重复（复刻原版 $5E 方向重复计时）——经 GameInput.Down 读绑定，改键后同步
        bool up = GameInput.Down(GAct.Up);
        bool down = GameInput.Down(GAct.Down);
        bool left = GameInput.Down(GAct.Left);
        bool right = GameInput.Down(GAct.Right);
        int dir = up ? 0 : down ? 1 : left ? 2 : right ? 3 : -1;

        if (dir < 0)
        {
            _repeatDir = -1;
            _repeatFrames = 0;
            _upHeld = _downHeld = _leftHeld = _rightHeld = false;
            return;
        }

        bool fresh = dir switch
        {
            0 => !_upHeld,
            1 => !_downHeld,
            2 => !_leftHeld,
            _ => !_rightHeld,
        };
        _upHeld = up; _downHeld = down; _leftHeld = left; _rightHeld = right;

        if (fresh)
        {
            _repeatDir = dir;
            _repeatFrames = RepeatFrames;
            MoveCursor(dir);
            return;
        }
        if (_repeatDir != dir) { _repeatDir = dir; _repeatFrames = RepeatFrames; MoveCursor(dir); return; }

        _repeatFrames--;
        if (_repeatFrames <= 0)
        {
            _repeatFrames = RepeatFrames;
            MoveCursor(dir);
        }
    }

    /// <summary>网格特殊格功能（对齐格上标签）：行 1/2/3 的第 10 列 = 退格 / 继续(提交) / 确认(提交)；其余（字符格/装饰空位）返回 null。</summary>
    public static string? SpecialCellAction(int row, int col)
        => (row >= 1 && col == SpecialCol) ? (row == 1 ? "backspace" : "submit") : null;

    /// <summary>
    /// 网格字符表（RC-1）：第 1 行 0-9、第 2 行 A-F；装饰空位与其他格返回 null。
    /// 记录码为 4 位大写十六进制（RecordCode.HexDigits），输入面必须覆盖全部 16 个字符。
    /// </summary>
    public static char? CellChar(int row, int col)
        => row == 0 ? (char)('0' + col)
         : (row == 1 && col < 6) ? (char)('A' + col)
         : (char?)null;

    /// <summary>
    /// 该键盘键是否已被 Confirm/Cancel/方向 动作绑定（第 10 轮打磨，第 19 轮扩四方向）：
    /// 本界面十六进制直输走 _GuiInput、确认/取消/方向走 _Process 的 GameInput——改键把动作绑到
    /// 0-9/A-F 键后同一次按键会被两条通道双重消费（一次按键填两位码/退两格/填字符同时移光标），
    /// 直输须对这类键让位（Esc 被绑 Cancel 时同理）。
    /// </summary>
    public static bool IsActionBoundKey(int keycode) =>
        GameInput.Bindings(GAct.Confirm).Any(b => b.Kind == "key" && b.Code == keycode)
     || GameInput.Bindings(GAct.Cancel).Any(b => b.Kind == "key" && b.Code == keycode)
     || GameInput.Bindings(GAct.Up).Any(b => b.Kind == "key" && b.Code == keycode)
     || GameInput.Bindings(GAct.Down).Any(b => b.Kind == "key" && b.Code == keycode)
     || GameInput.Bindings(GAct.Left).Any(b => b.Kind == "key" && b.Code == keycode)
     || GameInput.Bindings(GAct.Right).Any(b => b.Kind == "key" && b.Code == keycode);

    /// <summary>光标移动：左右在 0-9 列内循环；上下在 4 行内循环（数字格与特殊格同列）。</summary>
    private void MoveCursor(int dir)
    {
        switch (dir)
        {
            case 0: _row = (_row + GridRows - 1) % GridRows; break;
            case 1: _row = (_row + 1) % GridRows; break;
            case 2: _col = (_col + GridCols - 1) % GridCols; break;
            case 3: _col = (_col + 1) % GridCols; break;
        }
        Refresh();
    }
}
