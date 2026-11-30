using Godot;
using FileAccess = Godot.FileAccess;

namespace Wanxiang.Core;

/// <summary>显示模式：窗口 / 无边框 / 全屏（F11 循环，即改即存）。</summary>
public static class Settings
{
    public enum WinMode { Windowed, Borderless, Fullscreen }
    public static WinMode WindowMode { get; set; } = WinMode.Windowed;
    private const string Path = "user://settings.json";

    public static void Load()
    {
        if (!FileAccess.FileExists(Path)) return;
        using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
        var txt = f?.GetAsText();
        if (string.IsNullOrEmpty(txt)) return;
        try
        {
            var d = System.Text.Json.JsonSerializer.Deserialize<SettingsDto>(txt);
            if (d != null && d.windowMode is >= 0 and <= 2) WindowMode = (WinMode)d.windowMode;
        }
        catch (System.Text.Json.JsonException) { /* 损坏用默认 */ }
        Apply();
    }

    public static void Save()
    {
        var dto = new SettingsDto { windowMode = (int)WindowMode };
        SaveLoad.WriteTextAtomic(Path, System.Text.Json.JsonSerializer.Serialize(dto));
    }

    public static void Apply() => WindowModeService.Apply(WindowMode);

    public static WinMode CycleNext()
    {
        WindowMode = WindowMode switch
        {
            WinMode.Windowed => WinMode.Borderless,
            WinMode.Borderless => WinMode.Fullscreen,
            _ => WinMode.Windowed,
        };
        Apply();
        Save();
        return WindowMode;
    }

    private sealed class SettingsDto { public int windowMode { get; set; }
    }
}

public static class WindowModeService
{
    public static void Apply(Settings.WinMode mode)
    {
        var w = (Godot.Window)((SceneTree)Engine.GetMainLoop()).Root;
        switch (mode)
        {
            case Settings.WinMode.Windowed:
                w.Borderless = false;
                w.Mode = Godot.Window.ModeEnum.Windowed;
                w.Unresizable = false;
                break;
            case Settings.WinMode.Borderless:
                w.Borderless = true;
                w.Mode = Godot.Window.ModeEnum.Windowed;
                break;
            case Settings.WinMode.Fullscreen:
                w.Mode = Godot.Window.ModeEnum.Fullscreen;
                break;
        }
    }
}