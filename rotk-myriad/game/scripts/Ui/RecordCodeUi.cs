using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Tstd.Core;

namespace Tstd.Ui;

/// <summary>
/// 记录码输入面板（一周目 · 复刻原版《吞食天地2》记录码交互形态）：
///   顶部 4 个码槽格（当前位高亮）→ 中部 4 行 × 10 列数字网格（0-9 循环排布）
///   → 第 2/3/4 行第 10 列分别是「退格 / 继续 / 确认」三个特殊格。
///
/// 输入：
///   · 数字键 0-9 直接输入对应数字；也可用光标在网格中选中后按 Z 填入。
///   · 方向键移动光标，**长按 16 帧重复**（复刻原版 $5E 方向重复计时手感）。
///   · X 退格（删最后一位）；确认格 / Z 提交；Esc 取消回标题。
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
                if (c == SpecialCol && r >= 1)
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
                else
                {
                    // 0-9 循环排布：逐行错位（每行起点递增），原版指针表观感
                    l.Text = ((r * 3 + c) % 10).ToString();
                    l.AddThemeFontSizeOverride("font_size", 20);
                }
                bool cur = (r == _row && c == _col);
                l.AddThemeColorOverride("font_color", cur ? UiKit.Accent : UiKit.TextMain);
            }
        }

        for (int i = 0; i < _slots.Length; i++)
        {
            if (i < _entered.Count)
                _slots[i].Text = _entered[i].ToString();
            else
                _slots[i].Text = i == _entered.Count ? L.T("record.enter") : "";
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
            else SetMessage(L.T("record.legacy"));
            return;
        }
        string? path = RecordCode.FindSlotByCode(code);
        if (path == null)
        {
            SetMessage(L.T("record.notFound"));
            return;
        }
        var sd = SaveLoad.Load(path);
        if (sd == null)
        {
            SetMessage(L.T("record.notFound"));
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
            if (k.Keycode == Key.Escape) { Close(); GetViewport().SetInputAsHandled(); return; }
            // 确认/取消不走物理常量而走可改键绑定（P2-11）：在 _Process 内经 GameInput.JustPressed 判定——
            // 旧实现认 Keys.Confirm/Cancel（Z/X 常量）+ 原始方向键，「菜单内可改按键」后仍只认物理键，与承诺不一致。
            // 数字键直输（0-9）；也接受小键盘
            // 注意：Godot 的 Key 枚举是 long 底层，差值必须显式转 int，否则 CS0266。
            int digit = -1;
            if (k.Keycode >= Key.Key0 && k.Keycode <= Key.Key9) digit = (int)(k.Keycode - Key.Key0);
            else if (k.Keycode >= Key.Kp0 && k.Keycode <= Key.Kp9) digit = (int)(k.Keycode - Key.Kp0);
            if (digit >= 0 && !IsActionBoundKey((int)k.Keycode)) { if (!_awaitConfirm) PushChar((char)('0' + digit)); GetViewport().SetInputAsHandled(); return; }   // 待确认态只接受确认/取消：数字键不得改动码槽（与 _pendingLoad 脱节防护）；改键绑到数字的 Confirm/Cancel 让位给动作通道（防一次按键填两位）
        }
        else if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            var local = GetLocalMousePosition();

            // 「直接开始新游戏」命中区（Label 无 Button，用矩形命中测试；仓库既有 UI 同此范式）
            if (_newGame.GetRect().HasPoint(local))
            {
                Close();
                Main.I.NewGame();
                GetViewport().SetInputAsHandled();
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
            else PushChar((char)('0' + ((_row * 3 + _col) % 10)));      // 数字格：填入该格数字（文档交互「光标选格按确认填入」）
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

    /// <summary>网格特殊格功能（对齐格上标签）：行 1/2/3 的第 10 列 = 退格 / 继续(提交) / 确认(提交)；其余（数字格）返回 null。</summary>
    public static string? SpecialCellAction(int row, int col)
        => (row >= 1 && col == SpecialCol) ? (row == 1 ? "backspace" : "submit") : null;

    /// <summary>
    /// 该键盘键是否已被 Confirm/Cancel 动作绑定（第 10 轮打磨）：本界面数字直输走 _GuiInput、
    /// Confirm/Cancel 走 _Process 的 GameInput.JustPressed——改键把动作绑到数字键后同一次按键会被
    /// 两条通道双重消费（一次按键填两位码/退两格），数字直输须对这类键让位。
    /// </summary>
    public static bool IsActionBoundKey(int keycode) =>
        GameInput.Bindings(GAct.Confirm).Any(b => b.Kind == "key" && b.Code == keycode)
     || GameInput.Bindings(GAct.Cancel).Any(b => b.Kind == "key" && b.Code == keycode);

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
