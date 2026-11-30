using Godot;
using Tstd.Core;

namespace Tstd.Ui;

/// UI 构建辅助：统一字体与配色。
public static class UiKit
{
    public static readonly Color PanelBg = new(0.05f, 0.07f, 0.11f, 0.95f);
    public static readonly Color PanelBorder = NesPal.C20;   // 原版白框（2026-11-21 视觉基准校准，原值木金/0.72,0.62,0.35 已弃）
    public static readonly Color TextMain = new(0.92f, 0.90f, 0.82f);
    public static readonly Color TextDim = new(0.62f, 0.62f, 0.60f);
    public static readonly Color Accent = new(1f, 0.84f, 0.36f);

    public static Label Label(string text, int size, Vector2 pos, Color? color = null, bool wrap = false)
    {
        var l = new Label { Text = text, Position = pos };
        l.AddThemeFontOverride("font", Main.I.CnFont);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? TextMain);
        if (wrap) l.AutowrapMode = TextServer.AutowrapMode.Word;   // 超长对白折行（P2-7：47 字行超出 920px 面板）
        return l;
    }

    /// FC 窗口面板（双线边框+蓝黑底；color 参数保留兼容但不再绘制纯色底）
    public static FcPanel Panel(Vector2 pos, Vector2 size, Color? color = null)
    {
        var p = new FcPanel { Position = pos, Size = size, Color = new Color(0, 0, 0, 0) };
        return p;
    }
}

/// 键盘沿检测（直接轮询 Key，避免手写 project.godot 输入映射）。
public static class Keys
{
    private static readonly System.Collections.Generic.Dictionary<Key, bool> Prev = new();

    public static bool JustPressed(Key k)
    {
        bool now = Input.IsKeyPressed(k);
        Prev.TryGetValue(k, out bool was);
        Prev[k] = now;
        return now && !was;
    }

    public const Key Confirm = Key.Z;
    public const Key Cancel = Key.X;
}
