using Godot;

namespace Tstd.Core;

/// 显示模式服务：窗口 / 无边框窗口 / 全屏。
/// 模式经 Settings.WindowMode 持久化（user://settings.json）；启动时 Main 应用一次，
/// 设置菜单或 F11 切换时即时生效。headless（selftest/CI）下为安全 no-op。
public static class WindowModeService
{
    public static readonly string[] Modes = { "windowed", "borderless", "fullscreen" };

    /// 应用显示模式。返回是否实际应用（headless/窗口不可用返回 false）。
    public static bool Apply(string mode)
    {
        if (DisplayServer.GetName() == "headless") return false;
        var win = Main.I?.GetWindow();
        if (win == null) return false;
        switch (mode)
        {
            case "fullscreen":
                // Godot 非独占全屏：无边框铺满屏幕，Alt-Tab 友好
                win.Borderless = false;
                win.Mode = Godot.Window.ModeEnum.Fullscreen;
                break;

            case "borderless":
                // 无边框窗口：去装饰 + 铺满当前屏幕（canvas_items 拉伸自动适配）
                win.Mode = Godot.Window.ModeEnum.Windowed;
                win.Borderless = true;
                int scr = win.CurrentScreen;
                win.Position = DisplayServer.ScreenGetPosition(scr);
                win.Size = DisplayServer.ScreenGetSize(scr);
                break;

            default: // windowed
                win.Mode = Godot.Window.ModeEnum.Windowed;
                win.Borderless = false;
                win.Size = new Vector2I(960, 720);
                int sc = win.CurrentScreen;
                var sPos = DisplayServer.ScreenGetPosition(sc);
                var sSize = DisplayServer.ScreenGetSize(sc);
                win.Position = sPos + (sSize - win.Size) / 2;   // 居中
                break;
        }
        return true;
    }

    /// 循环切换到下一模式（F11），返回新模式名。
    public static string CycleNext()
    {
        var cur = Settings.WindowMode;
        int i = System.Array.IndexOf(Modes, cur);
        var next = Modes[(i + 1) % Modes.Length];
        Settings.WindowMode = next;
        Apply(next);
        return next;
    }
}
