using Godot;
using Wanxiang.Core;
using Wanxiang.Ui;
using Input = Wanxiang.Core.Input;

namespace Wanxiang.Scenes;

/// <summary>
/// 启动链路场景（FC 原作实证：界面取证_截图x二进制交叉验证_20261201.md §2/§3）：
/// 「▶登记记录」→「登记哪个记录」▶1/2 → 记录码录入（四位码 + 汉字阶梯网格 + 返回/继续/终止）
/// → START/继续 → 记录管理菜单（开始游戏/登记记录/删除记录/复制记录）→「从哪个记录开始」
/// （▶1 <码> L00）→ 速度（快/中/慢，默认中）→ 序章剧情。
/// 逻辑全部在 Core.RecordFlow（纯逻辑，selftest 走查全链），本类只负责渲染与场景切换。
/// 布局基准=Rules.ViewportW×H（CL-30）。
/// </summary>
public partial class RecordCodeScene : Node2D
{
    // 实证：▶ 16 帧半周期闪烁（CL-30：周期走 rules.cursor.blinkHalfPeriod）
    private readonly RecordFlow _flow = new();
    private float _t;
    private float _repeat;

    private bool Blink => Mathf.FloorToInt(_t / Rules.BlinkHalfPeriod) % 2 == 0;

/// <summary>
/// FC 式闪烁前缀槽：光标符（▶）与文本分两次绘制，前缀占固定全角槽宽。
/// 根因（2026-12-02 用户报障「登记记录的文字依旧漂移」）：雅黑 ▶ 推进宽 23.7px ≠ 全角空格 34px，
/// 「▶+文本」直接拼接使文本每闪周期（16 帧）横移约 10px；分槽绘制后文本坐标恒定，光标独立闪隐。
/// </summary>
private void DrawCursorItem(Font font, Vector2 pos, string text, int size, Color color, bool on, string mark = "▶")
{
    float slot = font.GetStringSize("　", HorizontalAlignment.Left, -1, size).X;
    if (on) DrawString(font, pos, mark, HorizontalAlignment.Left, -1, size, color);
    DrawString(font, pos + new Vector2(slot, 0), text, HorizontalAlignment.Left, -1, size, color);
}

/// <summary>
/// 框内文字基线 y：按字体度量把整行（ascent+descent）垂直居中于框（CL-42 垂直偏移根因修复）。
/// 根因（2026-12-02 用户报障「登记记录上下漂移」）：各框 y 偏移原为拍脑袋常量（+20/+52/+54），
/// 而 Godot DrawString 的 position.y 是 baseline 而非字形顶部——34px 字号 ascent≈27px，
/// 「▶登记记录」实测字形顶贴/越出框顶、框底空 36px（ASCII 亮度概览：文字 y288-336 vs 框 y288-384）。
/// 垂直居中公式：baseline = 框顶 + (框高 - 行高)/2 + ascent；任何字号/字体下自动对称。
/// </summary>
private static float BoxTextBaseline(Font font, Rect2 box, int size)
    => box.Position.Y + (box.Size.Y - font.GetHeight(size)) / 2f + font.GetAscent(size);

/// <summary>多行列表首行基线：按「列表总高=(rows-1)*lineGap+行高」整体垂直居中（CL-43）。
/// 单用 BoxTextBaseline 会把首行置于框中心、后续行溢出框底（实测 menu 新字底到 y592 > 框底 540）。</summary>
private static float BoxListBaseline(Font font, Rect2 box, int rows, float lineGap, int size)
    => box.Position.Y + (box.Size.Y - ((rows - 1) * lineGap + font.GetHeight(size))) / 2f + font.GetAscent(size);

    public override void _Draw()
    {
        var font = FontService.Resolve();
        DrawRect(new Rect2(0, 0, Rules.ViewportW, Rules.ViewportH), Pal.Black, true);

        switch (_flow.Cur)
        {
            case RecordFlow.Phase.RegisterBox: DrawRegisterBox(font); break;
            case RecordFlow.Phase.SlotSelect: DrawSlotSelect(font); break;
            case RecordFlow.Phase.CodeEntry: DrawCodeEntry(font); break;
            case RecordFlow.Phase.Menu: DrawMenu(font); break;
            case RecordFlow.Phase.WhichStart: DrawWhichStart(font); break;
            case RecordFlow.Phase.Speed: DrawSpeed(font); break;
        }
    }

    public override void _Process(double delta)
    {
        // CL-45：shot 验收模式下冻结 _t → ▶ 闪烁相位恒定（亮相），消除 blink 半周期相位翻转导致的截图不确定
        _t += Main.I.ShotMode ? 0f : (float)delta;
        QueueRedraw();
        if (Main.I.Ui.IsBlocked) return;

        // 码录入网格：长按重复移动（沿用旧实现口径）
        if (_flow.Cur == RecordFlow.Phase.CodeEntry)
        {
            var (dx, dy) = Input.DirHeld();
            if (dx != 0 || dy != 0)
            {
                _repeat -= (float)delta;
                if (_repeat <= 0f)
                {
                    _repeat = 0.22f;
                    _flow.Press(dx > 0 ? GAct.Right : dx < 0 ? GAct.Left : dy > 0 ? GAct.Down : GAct.Up);
                }
            }
            else _repeat = 0f;
        }
        else _repeat = 0f;

        foreach (var act in new[] { GAct.Up, GAct.Down, GAct.Left, GAct.Right, GAct.Confirm, GAct.Cancel, GAct.Menu })
            if (Input.JustPressed(act)) Pump(act);
    }

    private void Pump(GAct act)
    {
        _flow.Press(act);
        if (_flow.WantsNewGame)
        {
            // 文字速度：快 0.5× / 中 1× / 慢 1.8×（原作默认「中」）
            // CL-30：快/中/慢倍率档走 rules.text.speedScale
            Main.I.TextSpeedScale = Rules.SpeedScale[Math.Clamp(_flow.SpeedIndex, 0, Rules.SpeedScale.Count - 1)];
            Main.I.NewGame();
        }
        else if (_flow.WantsTitle) Main.I.ShowTitle();
        else if (_flow.WantsQuit) Main.I.GetTree().Quit();
    }

    // ===== 画面：「▶登记记录」单选框（§3.2）=====
    private void DrawRegisterBox(Font font)
    {
        string header = T2.T("record.header");
        // 修正（文字溢出文本框）：框宽按「含全角前缀的完整绘制串」测量——
        // 裸文本测量漏计一个全角色宽，闪烁态 ▶ 使绘制串压穿右框；
        // CL-42 补正：前缀位取全角空格（最宽态）测量，▶ 实际推进窄 10px 不再低估框宽。
        var sz = font.GetStringSize("　" + header, HorizontalAlignment.Left, -1, 34);
        var box = new Rect2(new Vector2((Rules.ViewportW - sz.X) / 2f - 60, 300), new Vector2(sz.X + 120, 64));
        FcWin.Box(this, box);
        // CL-42 垂直居中：y 取字体度量驱动（根因见 BoxTextBaseline 注释）——
        // 原 +20 为拍脑袋常量，文字贴框顶、框底空 36px（ASCII 概览实测 y288-336 vs 框 y288-384）。
        DrawCursorItem(font, box.Position + new Vector2((box.Size.X - sz.X) / 2f, BoxTextBaseline(font, box, 34) - box.Position.Y), header, 34, Pal.TextMain, Blink);
    }

    // ===== 画面：「登记哪个记录」+ ▶1/2 槽位框（§3.3）=====
    private void DrawSlotSelect(Font font)
    {
        // CL-158：槽位框几何走 rules.json recordCode.slotSelect
        var SS = Rules.RecordCode.SlotSelect;
        var slotBox = new Rect2(new Vector2(SS.BoxX, SS.BoxY), new Vector2(SS.BoxW, SS.BoxH));
        FcWin.Box(this, slotBox);
        for (int i = 0; i < 2; i++)
        {
            bool sel = _flow.Slot == i + 1;
            DrawCursorItem(font, slotBox.Position + new Vector2(SS.ItemDx, BoxListBaseline(font, slotBox, 2, SS.RowH, (int)SS.ItemSize) - slotBox.Position.Y + i * SS.RowH), (i + 1).ToString(),
                (int)SS.ItemSize, sel ? Pal.TextMain : Pal.TextDim, sel && Blink);
        }

        // 大框：「登记哪个记录」6 汉字
        // 修正（文字溢出文本框）：同 RegisterBox——测量串须含全角前缀，否则右缘压框。
        string ask = T2.T("record.slotAsk");
        var az = font.GetStringSize("▶" + ask, HorizontalAlignment.Left, -1, (int)SS.AskSize);
        var big = new Rect2(new Vector2((Rules.ViewportW - az.X) / 2f - SS.AskPadX, SS.AskBoxY), new Vector2(az.X + SS.AskPadX * 2, SS.AskBoxH));
        FcWin.Box(this, big);
        DrawString(font, big.Position + new Vector2(SS.AskPadX, BoxTextBaseline(font, big, (int)SS.AskSize) - big.Position.Y), ask,
            HorizontalAlignment.Left, -1, (int)SS.AskSize, Pal.TextMain);
    }

    // ===== 画面：记录码录入「请输入你的记录码」（§3.4）=====
    // 阶梯网格行宽 10,10,9,9,9,8,8,8,8,7（实证 B+S，共 86 格）；命令列贴右侧 rows2-4 缺列位；
    // ▶ 光标紧贴当前格位左侧；码位=格位汉字（CL-42：千字文前 86 字表，数字屏显为渲染错误已留痕）。
    private void DrawCodeEntry(Font font)
    {
        // CL-158：提示语走 rules.json recordCode.codeEntry
        var CE = Rules.RecordCode.CodeEntry;
        string prompt = T2.T("record.prompt");
        var pz = font.GetStringSize(prompt, HorizontalAlignment.Left, -1, (int)CE.PromptSize);
        DrawString(font, new Vector2((Rules.ViewportW - pz.X) / 2f, CE.PromptY), prompt,
            HorizontalAlignment.Left, -1, (int)CE.PromptSize, Pal.TextMain);

        // 四位记录码：下划线槽 + 已录入位汉字（实证：码位 row5 cols14-17、下划线 row6 同位）
        float cw = CE.CellW;
        var codeOrigin = new Vector2((Rules.ViewportW - cw * 4) / 2f, CE.OriginY);
        for (int i = 0; i < 4; i++)
        {
            var cell = new Rect2(codeOrigin + new Vector2(i * cw, 0), new Vector2(cw, CE.CellH));
            bool filled = i < _flow.Code.Count;
            // CL-45：字底贴下划线槽。槽承载字位——ink 底距 baseline 实测≈descent/2（雅黑44px：descent12/ink距5.5，
            // PIL 五天取样 5/5/5/6/6），故基线=槽线-GetDescent/2；量级随字体缩放，无字级硬编码。
            float codeSize = CE.CodeSize;
            float underY = cell.Position.Y + CE.UnderlineDy;
            if (filled)
                DrawString(font, new Vector2(cell.Position.X, underY - font.GetDescent((int)codeSize) / 2f), RecordCodeGrid.CharAtFlat(_flow.Code[i]),
                    HorizontalAlignment.Center, cw, (int)codeSize, Pal.TextMain);
            DrawRect(new Rect2(cell.Position + new Vector2(CE.UnderlineInset, CE.UnderlineDy), new Vector2(cw - CE.UnderlineInset * 2, CE.UnderlineThickness)), Pal.TextDim, true);
        }

        // 阶梯汉字网格（每行格位数=RowWidths[r]，格位汉字=字表 CharAt(r,c)，格内居中）
        float cellW = CE.GridCellW, cellH = CE.GridCellH;
        var grid = new Vector2(CE.GridX, CE.GridY);
        float gridTextSize = CE.GridTextSize;
        for (int r = 0; r < RecordFlow.GridRows; r++)
        {
            int w = RecordFlow.RowWidth(r);
            float rowY = grid.Y + r * cellH;
            for (int c = 0; c < w; c++)
            {
                var p = new Vector2(grid.X + c * cellW, rowY);   // rowY 已含 grid.Y（勿再 grid+ 双加下移）
                bool on = _flow.CmdIndex < 0 && _flow.CurRow == r && _flow.CurCol == c;
                DrawString(font, p, RecordCodeGrid.CharAt(r, c), HorizontalAlignment.Center, cellW, (int)gridTextSize,
                    on ? Pal.White : Pal.TextDim);
            }
        }

        // 命令列（返回/继续/终止）：贴 rows2-4 的缺列位（grid 右邻第 10 格槽）
        string[] cmds = { T2.T("record.back"), T2.T("record.cont"), T2.T("record.end") };
        float cmdX = grid.X + 9 * cellW;
        for (int i = 0; i < cmds.Length; i++)
        {
            int row = RecordFlow.CmdRowFirst + i;
            var p = new Vector2(cmdX, grid.Y + row * cellH + 24);
            bool on = _flow.CmdIndex == i;
            DrawString(font, p, cmds[i], HorizontalAlignment.Left, -1, (int)gridTextSize, on ? Pal.White : Pal.TextMain);
        }

        // ▶ 光标：网格内置当前格位紧左侧；命令列置其左侧（实证 0x7B 左向三角）
        if (Blink)
        {
            if (_flow.CmdIndex < 0)
                DrawString(font, grid + new Vector2(_flow.CurCol * cellW - 36, _flow.CurRow * cellH + 24),
                    "▶", HorizontalAlignment.Left, -1, 28, Pal.MenuCursor);
            else
                DrawString(font, new Vector2(cmdX - 36, grid.Y + (RecordFlow.CmdRowFirst + _flow.CmdIndex) * cellH + 24),
                    "▶", HorizontalAlignment.Left, -1, 28, Pal.MenuCursor);
        }

        // 键位提示（E：PC 移植必需；原作无键鼠，显示当前键位映射便于操作）
        // CL-51：四位满后切换为「确认进入」提示——满码态 Confirm 已与 START 同效推进管理菜单，
        // 明示可用键，避免用户不知按何键而卡在本屏（2026-12-03 报障的次生修复）。
        string hint = _flow.CodeFull
            ? T2.T("input.confirm") + " 确认进入　" + T2.T("input.menu") + " 菜单"
            : T2.T("input.confirm") + " 确认　" + T2.T("input.cancel") + " 取消　"
                    + T2.T("input.menu") + " 菜单";
        var hz = font.GetStringSize(hint, HorizontalAlignment.Left, -1, 24);
        DrawString(font, new Vector2((Rules.ViewportW - hz.X) / 2f, 850), hint,
            HorizontalAlignment.Left, -1, 24, Pal.TextDim);
    }

    // ===== 画面：记录管理菜单 4 项（§3.5，START 后）=====
    private void DrawMenu(Font font)
    {
        // CL-158：菜单框几何走 rules.json recordCode.menu
        var RM = Rules.RecordCode.Menu;
        string[] keys = { "menu.start", "menu.register", "menu.delete", "menu.copy" };
        var box = new Rect2(new Vector2(RM.BoxX, RM.BoxY), new Vector2(RM.BoxW, RM.BoxH));
        FcWin.Box(this, box);
        for (int i = 0; i < keys.Length; i++)
        {
            bool sel = _flow.MenuIndex == i;
            DrawCursorItem(font, box.Position + new Vector2(RM.ItemDx, BoxListBaseline(font, box, 4, RM.RowH, (int)RM.ItemSize) - box.Position.Y + i * RM.RowH), T2.T(keys[i]),
                (int)RM.ItemSize, sel ? Pal.White : Pal.TextMain, sel && Blink);
        }
        if (_flow.TodoU07)
        {
            // 修正（文字溢出）：注记贴菜单框左下起排，无框保护——给显式右界（视口右缘留 24px），
            // 超宽文案由 DrawString width 裁剪，不再冲出屏幕。
            float noteX = box.Position.X - 20;
            DrawString(font, new Vector2(noteX, box.Position.Y + box.Size.Y + RM.NoteDy), T2.T("record.todoU07"),
                HorizontalAlignment.Left, Rules.ViewportW - noteX - RM.NoteRightMargin, (int)RM.NoteSize, Pal.TextDim);
        }
    }

    // ===== 画面：「从哪个记录开始」+ 槽位框（§3.6）=====
    private void DrawWhichStart(Font font)
    {
        // CL-158：走 rules.json recordCode.whichStart
        var WS = Rules.RecordCode.WhichStart;
        string ask = T2.T("record.askStart");
        var az = font.GetStringSize(ask, HorizontalAlignment.Left, -1, (int)WS.AskSize);
        DrawString(font, new Vector2((Rules.ViewportW - az.X) / 2f, WS.AskY), ask,
            HorizontalAlignment.Left, -1, (int)WS.AskSize, Pal.TextMain);

        // 槽位框：▶1 <四位码> L00（L00 语义 U-01，按常量后缀落）
        string slot = T2.T("record.slot", _flow.Slot, _flow.CodeChars(), 0);
        var slotBox = new Rect2(new Vector2(WS.BoxX, WS.BoxY), new Vector2(WS.BoxW, WS.BoxH));
        FcWin.Box(this, slotBox);
        DrawCursorItem(font, slotBox.Position + new Vector2(WS.ItemDx, BoxTextBaseline(font, slotBox, (int)WS.ItemSize) - slotBox.Position.Y), slot, (int)WS.ItemSize, Pal.TextMain, Blink);
    }

    // ===== 画面：速度选择 快/中/慢（§3.7，▶ 默认中）=====
    private void DrawSpeed(Font font)
    {
        // CL-158：走 rules.json recordCode.speed
        var SP = Rules.RecordCode.Speed;
        var speedBox = new Rect2(new Vector2(SP.BoxX, SP.BoxY), new Vector2(SP.BoxW, SP.BoxH));
        FcWin.Box(this, speedBox);
        string[] speeds = T2.T("record.speed").Split('|');
        for (int i = 0; i < speeds.Length; i++)
        {
            bool sel = _flow.SpeedIndex == i;
            DrawCursorItem(font, speedBox.Position + new Vector2(SP.ItemDx, BoxListBaseline(font, speedBox, 3, SP.RowH, (int)SP.ItemSize) - speedBox.Position.Y + i * SP.RowH), speeds[i],
                (int)SP.ItemSize, sel ? Pal.White : Pal.TextMain, sel && Blink);
        }
    }
}