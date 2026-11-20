using Godot;

namespace Tstd.Scenes;

/// FC 原版复刻窗口组件（docs/13 §7.2）：白外框 2px → 深蓝内框 2px → 蓝黑底 + 标题栏
public static class FcWindow
{
    private static readonly Color Outer = new(0.97f, 0.97f, 0.98f);   // 白外框
    private static readonly Color Mid = new(0.16f, 0.28f, 0.63f);      // 深蓝内框
    private static readonly Color Bg = new(0.06f, 0.09f, 0.19f);       // 蓝黑底
    private static readonly Color TitleBg = new(0.22f, 0.36f, 0.75f);  // 标题栏

    /// 基础 FC 窗口（四层：白外/蓝内/蓝黑底/内亮线）
    public static void Box(CanvasItem d, Rect2 r, float lineW = 2f)
    {
        d.DrawRect(r, Bg, true);
        d.DrawRect(r, Mid, false, lineW);
        var outer = new Rect2(r.Position - new Vector2(lineW, lineW), r.Size + new Vector2(lineW * 2, lineW * 2));
        d.DrawRect(outer, Outer, false, lineW);
        // 左上内亮线（受光）
        d.DrawLine(r.Position + new Vector2(lineW, lineW + 4), new Vector2(r.End.X - lineW, r.Position.Y + lineW + 4), new Color(1f, 1f, 1f, 0.18f), 1.5f);
    }

    /// 带标题栏的 FC 窗口
    public static void BoxWithTitle(CanvasItem d, Rect2 r, string title, Font font, float lineW = 2f)
    {
        Box(d, r, lineW);
        d.DrawRect(new Rect2(r.Position + new Vector2(lineW, lineW), new Vector2(r.Size.X - lineW * 2, 26)), TitleBg, true);
        d.DrawRect(new Rect2(r.Position + new Vector2(lineW, lineW + 26), new Vector2(r.Size.X - lineW * 2, lineW)), Mid, true);
        d.DrawString(font, r.Position + new Vector2(10, lineW + 4), title, HorizontalAlignment.Left, -1, 15, new Color(0.95f, 0.97f, 1f));
    }
}
