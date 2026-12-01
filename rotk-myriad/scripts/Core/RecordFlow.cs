using System.Collections.Generic;

namespace Wanxiang.Core;

/// <summary>
/// 启动链路状态机——FC 原作帧级实证（research/tunshi-fc/调查档案/界面取证_截图x二进制交叉验证_20261201.md §2/§3）：
///   title→register_box→slot_select→code_entry→(START|继续)→menu→which_start→speed→intro
/// 纯逻辑、零 Godot 依赖：RecordCodeScene 只负责渲染与场景切换，selftest 可直接走查全链（无断点/无重入）。
/// 未取证项按显式假设落地（均在变更日志登记）：
///   - P-07【B】START=进登记/菜单确认推进 → RegisterBox/SlotSelect/Menu/WhichStart/Speed 各确认点 START 与 A 同效；
///   - U-04 槽位与速度的上下切换、B 键退格、命令列「返回」回上一屏均为工程假设【E】；
///   - U-07 删除/复制记录流程未取证 → 菜单命中即置 TodoU07 且不得前进；
///   - U-01 L00 语义未决 → 槽位框按常量后缀落（CL-24 复核）。
/// </summary>
public sealed class RecordFlow
{
    /// <summary>链路阶段，逐一对应取证 §3 各屏。</summary>
    public enum Phase { RegisterBox, SlotSelect, CodeEntry, Menu, WhichStart, Speed, Done }

    /// <summary>记录码命令列（§3.4：返回/继续/终止）。</summary>
    public enum CodeCmd { Back, Cont, End }

    public const int GridRows = 10;                  // 阶梯行宽 10,10,9,9,9,8,8,8,8,7（§3.4 实证 B+s，修复原等宽 10×10 偏差）
    /// <summary>阶梯网格各行数字格位数（§3.4：かな名表遗产的阶梯排布，共 87 格；原等宽 10×10=100 格已废止）。</summary>
    public static readonly int[] RowWidths = { 10, 10, 9, 9, 9, 8, 8, 8, 8, 7 };
    /// <summary>命令列所贴行（0 基 rows 2-4 = 实证截图 9 位行缺列位）：返回/继续/终止 依次贴右。</summary>
    public const int CmdRowFirst = 2;
    public const int CmdRowCount = 3;
    public const int CodeLen = 4;
    public const int MenuCount = 4;                  // 开始游戏/登记记录/删除记录/复制记录（§3.5）

    public Phase Cur { get; private set; } = Phase.RegisterBox;
    /// <summary>槽位号 1/2（§3.3「登记哪个记录」▶1/2；双槽持久化归 CL-24）。</summary>
    public int Slot { get; private set; } = 1;
    /// <summary>速度档 0 快/1 中/2 慢（§3.7 ▶ 默认「中」；$EBB0 映射归 CL-25）。</summary>
    public int SpeedIndex { get; private set; } = 1;
    /// <summary>管理菜单索引（§3.5 ▶ 默认「开始游戏」=0）。</summary>
    public int MenuIndex { get; private set; }

    public List<int> Code { get; } = new();
    public int CurRow { get; private set; }
    public int CurCol { get; private set; }
    public int CmdIndex { get; private set; } = -1;  // -1=网格内；0/1/2=Back/Cont/End
    private int _cmdReturnRow;                       // 进入命令列前的网格行（左移回网格用）
    public bool TodoU07 { get; private set; }

    // 场景层一次性副作用（场景每帧轮询后执行）
    public bool WantsTitle { get; private set; }
    public bool WantsQuit { get; private set; }
    public bool WantsNewGame { get; private set; }

    public bool CodeFull => Code.Count >= CodeLen;

    /// <summary>四位记录码文本（不足补 0）。</summary>
    public string CodeText()
    {
        var s = string.Concat(Code);
        while (s.Length < CodeLen) s += '0';
        return s;
    }

    /// <summary>统一按键入口；返回 true = 本帧发生了阶段迁移。</summary>
    public bool Press(GAct act)
    {
        var prev = Cur;
        Tick(act);
        return Cur != prev;
    }

    private void Tick(GAct act)
    {
        switch (Cur)
        {
            case Phase.RegisterBox:                      // §3.2「▶登记记录」单选框：A/START 确认（P-07：START=进登记）
                if (act == GAct.Confirm || act == GAct.Menu) Cur = Phase.SlotSelect;
                else if (act == GAct.Cancel) WantsTitle = true;
                break;

            case Phase.SlotSelect:                      // §3.3「登记哪个记录」▶1/2
                if (act == GAct.Up) Slot = 1;
                else if (act == GAct.Down) Slot = 2;
                else if (act == GAct.Confirm || act == GAct.Menu) { ResetCodeEntry(); Cur = Phase.CodeEntry; }
                else if (act == GAct.Cancel) Cur = Phase.RegisterBox;
                break;

            case Phase.CodeEntry:                       // §3.4 记录码录入（码位=光标格位数字 k）
                switch (act)
                {
                    case GAct.Up: MoveCursor(0, -1); break;
                    case GAct.Down: MoveCursor(0, 1); break;
                    case GAct.Left: MoveCursor(-1, 0); break;
                    case GAct.Right: MoveCursor(1, 0); break;
                    case GAct.Confirm: PickCell(); break;
                    case GAct.Cancel:
                        if (Code.Count > 0) Code.RemoveAt(Code.Count - 1);   // B=退格（E 假设，U-04 登记）
                        break;
                    case GAct.Menu:                     // FC START：四位后推进管理菜单（§2/§3.5）
                        if (CodeFull) { MenuIndex = 0; Cur = Phase.Menu; }
                        break;
                }
                break;

            case Phase.Menu:                            // §3.5 管理菜单 4 项，▶ 默认开始游戏
                if (act == GAct.Up) MenuIndex = System.Math.Clamp(MenuIndex - 1, 0, MenuCount - 1);
                else if (act == GAct.Down) MenuIndex = System.Math.Clamp(MenuIndex + 1, 0, MenuCount - 1);
                else if (act == GAct.Confirm || act == GAct.Menu) MenuConfirm();
                else if (act == GAct.Cancel) WantsTitle = true;
                break;

            case Phase.WhichStart:                      // §3.6「从哪个记录开始」+ 槽位框「▶1 <码> L00」
                if (act == GAct.Confirm || act == GAct.Menu) Cur = Phase.Speed;
                else if (act == GAct.Cancel) Cur = Phase.Menu;
                break;

            case Phase.Speed:                           // §3.7 速度独立屏：快/中/慢，▶ 默认中
                if (act == GAct.Up) SpeedIndex = System.Math.Clamp(SpeedIndex - 1, 0, 2);
                else if (act == GAct.Down) SpeedIndex = System.Math.Clamp(SpeedIndex + 1, 0, 2);
                else if (act == GAct.Confirm || act == GAct.Menu) { Cur = Phase.Done; WantsNewGame = true; }
                else if (act == GAct.Cancel) Cur = Phase.WhichStart;
                break;

            default: break;                             // Done：终态，任何键不得改阶段（无重入）
        }
    }

    private void MenuConfirm()
    {
        switch (MenuIndex)
        {
            case 0: Cur = Phase.WhichStart; break;                       // 开始游戏
            case 1: ResetCodeEntry(); Cur = Phase.SlotSelect; break;     // 登记记录（重走登记）
            default: TodoU07 = true; break;                              // 删除/复制记录：U-07 未取证，不得前进
        }
    }

    private void PickCell()
    {
        if (CmdIndex >= 0)
        {
            switch ((CodeCmd)CmdIndex)
            {
                case CodeCmd.Back: ResetCodeEntry(); Cur = Phase.SlotSelect; break;   // 返回：回上一屏（E 假设）
                case CodeCmd.Cont: if (CodeFull) { MenuIndex = 0; Cur = Phase.Menu; } break;  // 继续：四位满才推进
                case CodeCmd.End: WantsQuit = true; break;               // 终止（旧口径：退出程序）
            }
            return;
        }
        if (!CodeFull) Code.Add(CurCol);   // 码位 = 光标格位数字 k（§3.4【B】）
    }

    /// <summary>当前行格位数（阶梯行宽）。</summary>
    public int RowWidth(int row) => RowWidths[System.Math.Clamp(row, 0, GridRows - 1)];

    private void MoveCursor(int dx, int dy)
    {
        if (CmdIndex < 0)
        {
            int nc = CurCol + dx, nr = CurRow + dy;
            // 右移出本行格位：仅命令列所贴行（rows CmdRowFirst..+2 的末格右邻）进入命令列；
            // 其余行末格右移=原地不动（原版阶梯无第 11 格）。
            if (dx > 0 && nc >= RowWidth(CurRow))
            {
                if (CurRow >= CmdRowFirst && CurRow < CmdRowFirst + CmdRowCount)
                {
                    _cmdReturnRow = CurRow;
                    CmdIndex = CurRow - CmdRowFirst;      // 返回/继续/终止 依次贴 rows 2/3/4
                }
                return;
            }
            // 左移出格位 0：不动（原版网格左边界即屏内，无回绕）。
            if (dx < 0 && nc < 0) return;
            // 上下移动：行切换后按目标行宽钳制列（阶梯收窄时列位回缩）。
            CurCol = System.Math.Clamp(nc, 0, RowWidth(CurRow) - 1);
            CurRow = System.Math.Clamp(nr, 0, GridRows - 1);
            CurCol = System.Math.Clamp(CurCol, 0, RowWidth(CurRow) - 1);
        }
        else
        {
            if (dx < 0)
            {
                // 左移回网格：回到进入命令列前那一行的末格位
                CmdIndex = -1;
                CurRow = System.Math.Clamp(_cmdReturnRow, 0, GridRows - 1);
                CurCol = RowWidth(CurRow) - 1;
                return;
            }
            CmdIndex = System.Math.Clamp(CmdIndex + dy, 0, CmdRowCount - 1);
        }
    }

    private void ResetCodeEntry()
    {
        Code.Clear();
        CurRow = 0;
        CurCol = 0;
        CmdIndex = -1;
        _cmdReturnRow = 0;
        TodoU07 = false;
    }
}