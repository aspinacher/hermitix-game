using Godot;
using Wanxiang.Core;
using Input = Wanxiang.Core.Input;

namespace Wanxiang.Scenes;

/// <summary>
/// 标题画面（FC 原作实证，boot2/menu1）：黑底 +「吞食天地」大 logo（绿/黄交替呼吸）
/// + 毛笔笔触横线 +「三国外传」副题 +「PUSH START BUTTON」闪烁 +「豪华中文版」/「1994」。
/// 原作无主菜单：按 START 直接进入登记记录 → 记录码环节。
/// 布局基准 1440×900。
/// </summary>
public partial class TitleScene : Node2D
{
    // 原作实拍：logo 绿(帧0030)/黄(帧0060) 交替呼吸；PUSH START 约 1Hz 闪烁
    private const float LogoCycle = 1.2f;
    private const float PushCycle = 0.8f;
    private float _t;

    public override void _Draw()
    {
        var font = FontService.Resolve();
        DrawRect(new Rect2(0, 0, 1440, 900), Pal.Black, true);

        // ===== 主 logo「吞食天地」：大字号 + 亮底描边，绿/黄呼吸 =====
        string logo = T2.T("title.logo");
        int logoSize = 132;
        var sz = font.GetStringSize(logo, HorizontalAlignment.Left, -1, logoSize);
        var cx = (1440 - sz.X) / 2f;
        var logoPos = new Vector2(cx, 268);
        bool greenPhase = Mathf.FloorToInt(_t / LogoCycle) % 2 == 0;
        var ink = greenPhase ? Pal.Nes(0x2A) : Pal.Nes(0x28);          // 绿 / 黄 两色交替
        var edge = greenPhase ? Pal.Nes(0x1A) : Pal.Nes(0x16);
        foreach (var off in new[] { new Vector2(-6, 0), new Vector2(6, 0), new Vector2(0, -6), new Vector2(0, 6) })
            DrawString(font, logoPos + off, logo, HorizontalAlignment.Left, -1, logoSize, edge);
        DrawString(font, logoPos, logo, HorizontalAlignment.Left, -1, logoSize, ink);

        // ===== 毛笔笔触横线（logo 下方贯穿，两端尖细）=====
        float lineY = logoPos.Y + 118;
        DrawRect(new Rect2(300, lineY, 840, 6), Pal.Nes(0x28), true);
        DrawRect(new Rect2(300, lineY, 120, 6), Pal.Nes(0x16), true);
        DrawRect(new Rect2(1020, lineY, 120, 6), Pal.Nes(0x16), true);
        DrawLine(new Vector2(268, lineY + 3), new Vector2(1172, lineY + 3), Pal.Nes(0x28), 2f);
        DrawCircle(new Vector2(268, lineY + 3), 4f, Pal.Nes(0x28));
        DrawCircle(new Vector2(1172, lineY + 3), 4f, Pal.Nes(0x28));

        // ===== 副题「三国外传」=====
        string sub = T2.T("title.sub");
        var subSz = font.GetStringSize(sub, HorizontalAlignment.Left, -1, 52);
        DrawString(font, new Vector2((1440 - subSz.X) / 2f, lineY + 56), sub,
            HorizontalAlignment.Left, -1, 52, Pal.Nes(0x30));

        // ===== PUSH START BUTTON（闪烁）=====
        if (Mathf.FloorToInt(_t / PushCycle) % 2 == 0)
        {
            string push = T2.T("title.push");
            var pushSz = font.GetStringSize(push, HorizontalAlignment.Left, -1, 34);
            DrawString(font, new Vector2((1440 - pushSz.X) / 2f, 640), push,
                HorizontalAlignment.Left, -1, 34, Pal.White);
        }

        // ===== 版本行「豪华中文版」+「1994」=====
        string ver = T2.T("title.ver");
        var verSz = font.GetStringSize(ver, HorizontalAlignment.Left, -1, 26);
        DrawString(font, new Vector2((1440 - verSz.X) / 2f, 800), ver, HorizontalAlignment.Left, -1, 26, Pal.TextDim);
        string year = T2.T("title.year");
        var yearSz = font.GetStringSize(year, HorizontalAlignment.Left, -1, 26);
        DrawString(font, new Vector2((1440 - yearSz.X) / 2f, 842), year, HorizontalAlignment.Left, -1, 26, Pal.TextDim);
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        QueueRedraw();
        if (Main.I.Ui.IsBlocked) return;
        // 原作：标题画面按 START 即进入记录码环节（无主菜单）；本作 START 角色映射 GAct.Menu，A 键兼容
        if (Input.JustPressed(GAct.Confirm) || Input.JustPressed(GAct.Menu)) Main.I.ShowRecordCode();
    }
}