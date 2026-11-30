using Godot;
using Wanxiang.Core;
using Wanxiang.Ui;
using Input = Wanxiang.Core.Input;

namespace Wanxiang.Scenes;

/// <summary>
/// 启动链路场景（FC 原作实证：界面取证_截图x二进制交叉验证_20261201.md §2/§3）：
/// 「▶登记记录」→「登记哪个记录」▶1/2 → 记录码录入（四位码 + 0-9 网格 + 返回/继续/终止）
/// → START/继续 → 记录管理菜单（开始游戏/登记记录/删除记录/复制记录）→「从哪个记录开始」
/// （▶1 <码> L00）→ 速度（快/中/慢，默认中）→ 序章剧情。
/// 逻辑全部在 Core.RecordFlow（纯逻辑，selftest 走查全链），本类只负责渲染与场景切换。
/// 布局基准 1440×900。
/// </summary>
public partial class RecordCodeScene : Node2D
{
    private const float BlinkHalf = 16f / 60f;                  // 实证：▶ 16 帧半周期闪烁
    private readonly RecordFlow _flow = new();
    private float _t;
    private float _repeat;

    private bool Blink => Mathf.FloorToInt(_t / BlinkHalf) % 2 == 0;

    public override void _Draw()
    {
        var font = FontService.Resolve();
        DrawRect(new Rect2(0, 0, 1440, 900), Pal.Black, true);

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
        _t += (float)delta;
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
            Main.I.TextSpeedScale = _flow.SpeedIndex switch { 0 => 0.5f, 1 => 1f, _ => 1.8f };
            Main.I.NewGame();
        }
        else if (_flow.WantsTitle) Main.I.ShowTitle();
        else if (_flow.WantsQuit) Main.I.GetTree().Quit();
    }

    // ===== 画面：「▶登记记录」单选框（§3.2）=====
    private void DrawRegisterBox(Font font)
    {
        string header = T2.T("record.header");
        var sz = font.GetStringSize(header, HorizontalAlignment.Left, -1, 34);
        var box = new Rect2(new Vector2((1440 - sz.X) / 2f - 60, 300), new Vector2(sz.X + 120, 64));
        FcWin.Box(this, box);
        string cur = Blink ? "▶" : "　";
        DrawString(font, box.Position + new Vector2(24, 20), cur + header,
            HorizontalAlignment.Left, -1, 34, Pal.TextMain);
    }

    // ===== 画面：「登记哪个记录」+ ▶1/2 槽位框（§3.3）=====
    private void DrawSlotSelect(Font font)
    {
        // 上框：两行槽位「▶1」「2」
        var slotBox = new Rect2(new Vector2(600, 170), new Vector2(240, 150));
        FcWin.Box(this, slotBox);
        for (int i = 0; i < 2; i++)
        {
            bool sel = _flow.Slot == i + 1;
            string cur = sel && Blink ? "▶" : "　";
            DrawString(font, slotBox.Position + new Vector2(28, 52 + i * 56), cur + (i + 1).ToString(),
                HorizontalAlignment.Left, -1, 34, sel ? Pal.TextMain : Pal.TextDim);
        }

        // 大框：「登记哪个记录」6 汉字
        string ask = T2.T("record.slotAsk");
        var az = font.GetStringSize(ask, HorizontalAlignment.Left, -1, 40);
        var big = new Rect2(new Vector2((1440 - az.X) / 2f - 40, 520), new Vector2(az.X + 80, 96));
        FcWin.Box(this, big);
        DrawString(font, big.Position + new Vector2(40, 60), ask,
            HorizontalAlignment.Left, -1, 40, Pal.TextMain);
    }

    // ===== 画面：记录码录入「请输入你的记录码」（§3.4）=====
    private void DrawCodeEntry(Font font)
    {
        string prompt = T2.T("record.prompt");
        var pz = font.GetStringSize(prompt, HorizontalAlignment.Left, -1, 40);
        DrawString(font, new Vector2((1440 - pz.X) / 2f, 120), prompt,
            HorizontalAlignment.Left, -1, 40, Pal.TextMain);

        // 四位记录码：已录入位 + 当前位闪烁下划线（码位正下方）
        float cw = 54;
        var codeOrigin = new Vector2((1440 - cw * 4) / 2f, 165);
        for (int i = 0; i < 4; i++)
        {
            var cell = new Rect2(codeOrigin + new Vector2(i * cw, 0), new Vector2(cw, 70));
            FcWin.Box(this, cell, 2f);
            bool filled = i < _flow.Code.Count;
            bool cursor = i == _flow.Code.Count && Blink;
            if (filled)
                DrawString(font, cell.Position + new Vector2(cw * 0.28f, 50), _flow.Code[i].ToString(),
                    HorizontalAlignment.Left, -1, 44, Pal.TextMain);
            else if (cursor)
                DrawRect(new Rect2(cell.Position + new Vector2(10, 62), new Vector2(cw - 20, 4)), Pal.Accent, true);
        }

        // 0-9 网格（十行，每行 0-9；阶梯行宽归 CL-26）
        const int cols = 10, rows = 10, cellW = 62, cellH = 42;
        var grid = new Vector2(330, 330);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                var p = grid + new Vector2(c * cellW, r * cellH);
                bool on = _flow.CmdIndex < 0 && _flow.CurRow == r && _flow.CurCol == c;
                DrawString(font, p, c.ToString(), HorizontalAlignment.Left, -1, 30, on ? Pal.White : Pal.TextDim);
            }

        // ▶ 光标：网格内时置当前格位左侧（§3.4「第 1 行格位 0 左侧」）；命令列时置其左侧
        if (Blink)
        {
            if (_flow.CmdIndex < 0)
                DrawString(font, grid + new Vector2(_flow.CurCol * cellW - 44, _flow.CurRow * cellH + 30),
                    "▶", HorizontalAlignment.Left, -1, 30, Pal.MenuCursor);
            else
                DrawString(font, grid + new Vector2(cols * cellW + 6, (_flow.CmdIndex + 2) * cellH + 30),
                    "▶", HorizontalAlignment.Left, -1, 30, Pal.MenuCursor);
        }

        // 命令列（原作：返回/继续/终止 贴网格右侧）
        string[] cmds = { T2.T("record.back"), T2.T("record.cont"), T2.T("record.end") };
        for (int i = 0; i < cmds.Length; i++)
        {
            var p = grid + new Vector2(cols * cellW + 50, (i + 2) * cellH);
            bool on = _flow.CmdIndex == i;
            DrawString(font, p, cmds[i], HorizontalAlignment.Left, -1, 30, on ? Pal.White : Pal.TextMain);
        }
    }

    // ===== 画面：记录管理菜单 4 项（§3.5，START 后）=====
    private void DrawMenu(Font font)
    {
        string[] keys = { "menu.start", "menu.register", "menu.delete", "menu.copy" };
        var box = new Rect2(new Vector2(560, 210), new Vector2(320, 330));
        FcWin.Box(this, box);
        for (int i = 0; i < keys.Length; i++)
        {
            bool sel = _flow.MenuIndex == i;
            string cur = sel && Blink ? "▶" : "　";
            DrawString(font, box.Position + new Vector2(30, 54 + i * 70), cur + T2.T(keys[i]),
                HorizontalAlignment.Left, -1, 36, sel ? Pal.White : Pal.TextMain);
        }
        if (_flow.TodoU07)
            DrawString(font, box.Position + new Vector2(-20, box.Size.Y + 44), T2.T("record.todoU07"),
                HorizontalAlignment.Left, -1, 26, Pal.TextDim);
    }

    // ===== 画面：「从哪个记录开始」+ 槽位框（§3.6）=====
    private void DrawWhichStart(Font font)
    {
        string ask = T2.T("record.askStart");
        var az = font.GetStringSize(ask, HorizontalAlignment.Left, -1, 40);
        DrawString(font, new Vector2((1440 - az.X) / 2f, 260), ask,
            HorizontalAlignment.Left, -1, 40, Pal.TextMain);

        // 槽位框：▶1 <四位码> L00（L00 语义 U-01，按常量后缀落）
        string slot = T2.T("record.slot", _flow.Slot, _flow.CodeText(), 0);
        var slotBox = new Rect2(new Vector2(360, 360), new Vector2(500, 76));
        FcWin.Box(this, slotBox);
        string cur = Blink ? "▶" : "　";
        DrawString(font, slotBox.Position + new Vector2(20, 52), cur + slot,
            HorizontalAlignment.Left, 460, 32, Pal.TextMain);
    }

    // ===== 画面：速度选择 快/中/慢（§3.7，▶ 默认中）=====
    private void DrawSpeed(Font font)
    {
        var speedBox = new Rect2(new Vector2(960, 330), new Vector2(140, 190));
        FcWin.Box(this, speedBox);
        string[] speeds = T2.T("record.speed").Split('|');
        for (int i = 0; i < speeds.Length; i++)
        {
            bool sel = _flow.SpeedIndex == i;
            string cur = sel && Blink ? "▶" : "　";
            DrawString(font, speedBox.Position + new Vector2(20, 52 + i * 52), cur + speeds[i],
                HorizontalAlignment.Left, -1, 32, sel ? Pal.White : Pal.TextMain);
        }
    }
}