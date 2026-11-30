using Godot;
using Wanxiang.Core;
using Wanxiang.Ui;
using Input = Wanxiang.Core.Input;

namespace Wanxiang.Scenes;

/// <summary>
/// 登记记录 → 记录码录入 → 从哪个记录开始（FC 原作实证：story4 帧 01040-02480）。
/// 原作无存档菜单：记录码即进度载体；录完码选速度后直接进入序章。
/// 布局基准 1440×900。
/// </summary>
public partial class RecordCodeScene : Node2D
{
    private enum Phase { Header, Code, Select }
    private Phase _phase = Phase.Header;
    private float _t;
    private float _headerT;

    // ===== 记录码录入态 =====
    private readonly List<int> _code = new();                 // 已录入位（0..9）
    private int _curRow, _curCol;                             // 网格光标（0-9 行/列）
    private int _cmdIndex = -1;                               // -1=网格内；0/1/2=返回/继续/终止
    private float _repeat;

    // ===== 记录选择态 =====
    private int _slotIndex;                                   // 槽位（仅 1 槽）
    private int _speedIndex = 1;                              // 快/中/慢，原作默认「中」
    private int _focus;                                       // 0=槽位栏 1=速度栏

    private static readonly string[] CodeCmds = { "record.back", "record.cont", "record.end" };

    public override void _Draw()
    {
        var font = FontService.Resolve();
        DrawRect(new Rect2(0, 0, 1440, 900), Pal.Black, true);

        switch (_phase)
        {
            case Phase.Header: DrawHeader(font); break;
            case Phase.Code: DrawCodeEntry(font); break;
            case Phase.Select: DrawSelect(font); break;
        }
    }

    // ===== 画面：登记记录 标题条 =====
    private void DrawHeader(Font font)
    {
        string header = T2.T("record.header");
        var sz = font.GetStringSize(header, HorizontalAlignment.Left, -1, 34);
        var box = new Rect2(new Vector2((1440 - sz.X) / 2f - 28, 300), new Vector2(sz.X + 56, 64));
        FcWin.Box(this, box);
        DrawString(font, box.Position + new Vector2(28, 20), header, HorizontalAlignment.Left, -1, 34, Pal.TextMain);
    }

    // ===== 画面：请输入你的记录码（四位码 + 0-9 网格 + 命令列）=====
    private void DrawCodeEntry(Font font)
    {
        string prompt = T2.T("record.prompt");
        var pz = font.GetStringSize(prompt, HorizontalAlignment.Left, -1, 40);
        DrawString(font, new Vector2((1440 - pz.X) / 2f, 120), prompt, HorizontalAlignment.Left, -1, 40, Pal.TextMain);

        // 四位记录码：已录入位 + 当前位闪烁下划线（提示正下方居中）
        float cw = 54;
        var codeOrigin = new Vector2((1440 - cw * 4) / 2f, 165);
        for (int i = 0; i < 4; i++)
        {
            var cell = new Rect2(codeOrigin + new Vector2(i * cw, 0), new Vector2(cw, 70));
            FcWin.Box(this, cell, 2f);
            bool filled = i < _code.Count;
            bool cursor = i == _code.Count && Mathf.FloorToInt(_t * 3) % 2 == 0;
            if (filled)
                DrawString(font, cell.Position + new Vector2(cw * 0.28f, 50), _code[i].ToString(),
                    HorizontalAlignment.Left, -1, 44, Pal.TextMain);
            else if (cursor)
                DrawRect(new Rect2(cell.Position + new Vector2(10, 62), new Vector2(cw - 20, 4)), Pal.Accent, true);
        }

        // 0-9 网格（十行，每行 0-9）
        const int cols = 10, rows = 10, cellW = 62, cellH = 42;
        var grid = new Vector2(330, 330);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                var p = grid + new Vector2(c * cellW, r * cellH);
                bool on = _cmdIndex < 0 && _curRow == r && _curCol == c;
                if (on) DrawRect(new Rect2(p - new Vector2(8, 6), new Vector2(cellW - 8, cellH - 6)), Pal.Nes(0x11), true);
                DrawString(font, p, c.ToString(), HorizontalAlignment.Left, -1, 30, on ? Pal.White : Pal.TextDim);
            }

        // 命令列（原作：返回/继续/终止 贴网格右侧）
        for (int i = 0; i < CodeCmds.Length; i++)
        {
            var p = grid + new Vector2(cols * cellW + 30, (i + 2) * cellH);
            bool on = _cmdIndex == i;
            if (on) DrawRect(new Rect2(p - new Vector2(8, 6), new Vector2(150, cellH - 6)), Pal.Nes(0x11), true);
            DrawString(font, p, T2.T(CodeCmds[i]), HorizontalAlignment.Left, -1, 30, on ? Pal.White : Pal.TextMain);
        }
    }

    // ===== 画面：从哪个记录开始（槽位行 + 快/中/慢 速度框）=====
    private void DrawSelect(Font font)
    {
        string ask = T2.T("record.askStart");
        var az = font.GetStringSize(ask, HorizontalAlignment.Left, -1, 40);
        DrawString(font, new Vector2((1440 - az.X) / 2f, 260), ask, HorizontalAlignment.Left, -1, 40, Pal.TextMain);

        // 槽位行：▶1 0146 L00（码取自录入结果）
        string slot = string.Format(T2.T("record.slot"), 1, CodeText(), 0);
        var slotBox = new Rect2(new Vector2(360, 360), new Vector2(500, 76));
        FcWin.Box(this, slotBox);
        bool slotFocus = _focus == 0 && _slotIndex == 0;
        DrawString(font, slotBox.Position + new Vector2(20, 52), (slotFocus ? "▶" : "　") + slot,
            HorizontalAlignment.Left, 460, 32, slotFocus ? Pal.TextMain : Pal.TextDim);

        // 速度框：快/中/慢 竖排
        var speedBox = new Rect2(new Vector2(960, 330), new Vector2(140, 190));
        FcWin.Box(this, speedBox);
        string[] speeds = T2.T("record.speed").Split('|');
        for (int i = 0; i < speeds.Length; i++)
        {
            bool sel = _speedIndex == i;
            bool focus = _focus == 1;
            DrawString(font, speedBox.Position + new Vector2(20, 52 + i * 52), (sel ? "▶" : "　") + speeds[i],
                HorizontalAlignment.Left, -1, 32, sel && focus ? Pal.White : (sel ? Pal.TextMain : Pal.TextDim));
        }
    }

    private string CodeText()
    {
        var s = "";
        foreach (var d in _code) s += d.ToString();
        while (s.Length < 4) s += "0";
        return s;
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        QueueRedraw();
        if (Main.I.Ui.IsBlocked) return;

        switch (_phase)
        {
            case Phase.Header:
                _headerT += (float)delta;
                if (_headerT > 1.2f || Input.JustPressed(GAct.Confirm)) _phase = Phase.Code;
                break;
            case Phase.Code: TickCode(); break;
            case Phase.Select: TickSelect(); break;
        }
    }

    // ===== 记录码录入交互 =====
    private void TickCode()
    {
        // 网格/命令光标移动（含长按重复）
        var (dx, dy) = Input.DirHeld();
        if (dx != 0 || dy != 0)
        {
            _repeat -= (float)GetProcessDeltaTime();
            if (_repeat <= 0f)
            {
                _repeat = 0.22f;
                MoveCursor(dx, dy);
            }
        }
        else _repeat = 0f;

        if (Input.JustPressed(GAct.Confirm)) PickCell();
        else if (Input.JustPressed(GAct.Cancel)) Backspace();
        else if (Input.JustPressed(GAct.Menu)) Main.I.ShowTitle();
    }

    private void MoveCursor(int dx, int dy)
    {
        if (_cmdIndex < 0)
        {
            int nc = _curCol + dx, nr = _curRow + dy;
            if (nc >= 10)
            {
                _cmdIndex = Math.Clamp(_curRow - 2, 0, 2);   // 右移出网格 → 命令列
                return;
            }
            _curCol = Math.Clamp(nc, 0, 9);
            _curRow = Math.Clamp(nr, 0, 9);
        }
        else
        {
            if (dx < 0) { _cmdIndex = -1; _curRow += 2; return; }   // 左移回网格
            _cmdIndex = Math.Clamp(_cmdIndex + dy, 0, 2);
        }
    }

    private void PickCell()
    {
        if (_cmdIndex < 0)
        {
            if (_code.Count < 4) _code.Add(_curCol);   // 网格列号即数字 0-9
            return;
        }
        switch (_cmdIndex)
        {
            case 0: Backspace(); break;                                  // 返回
            case 1: if (_code.Count == 4) _phase = Phase.Select; break;  // 继续
            case 2: Main.I.GetTree().Quit(); break;                      // 终止
        }
    }

    private void Backspace()
    {
        if (_code.Count > 0) _code.RemoveAt(_code.Count - 1);
        else Main.I.ShowTitle();
    }

    // ===== 记录选择交互 =====
    private void TickSelect()
    {
        if (Input.JustPressed(GAct.Left) || Input.JustPressed(GAct.Right))
        {
            _focus ^= 1;
            QueueRedraw();
        }
        bool up = Input.JustPressed(GAct.Up), down = Input.JustPressed(GAct.Down);
        if (up || down)
        {
            int dir = up ? -1 : 1;
            if (_focus == 0) _slotIndex = 0;               // 单槽位
            else _speedIndex = Math.Clamp(_speedIndex + dir, 0, 2);
            QueueRedraw();
        }
        if (Input.JustPressed(GAct.Confirm))
        {
            // 文字速度：快 0.5× / 中 1× / 慢 1.8×
            Main.I.TextSpeedScale = _speedIndex switch { 0 => 0.5f, 1 => 1f, _ => 1.8f };
            Main.I.NewGame();
        }
        else if (Input.JustPressed(GAct.Cancel)) _phase = Phase.Code;
        else if (Input.JustPressed(GAct.Menu)) Main.I.ShowTitle();
    }
}