using System.Collections.Generic;
using Godot;
using Tstd.Core;

namespace Tstd.Ui;

/// 设置菜单：按键绑定 / 语言 / 显示模式 / 字体（B1 拆壳：文本风格/角色画风/场景风格/配音入口随覆盖包体系移除）。
public static class SettingsUi
{
    /// 显示设置聚合菜单（从主菜单或场外菜单进入）。
    public static void OpenSettingsMenu(Main main, System.Action? onBack = null)
    {
        main.Ui.ShowMenu(L.T("settings.title"),
            new List<string> { L.T("menu.keybind"), L.T("title.language"), L.T("settings.windowMode"), L.T("settings.font"), L.T("settings.resetAll"), L.T("menu.close") },
            i =>
            {
                switch (i)
                {
                    case 0: OpenKeybinds(main); break;
                    case 1: OpenLanguage(main); break;
                    case 2: OpenWindowMode(main); break;
                    case 3: OpenFont(main); break;
                    case 4: ResetAllSettings(main); break;
                    default: (onBack ?? (() => Overlays.OpenFieldMenu(main)))(); break;
                }
            },
            onBack ?? (() => Overlays.OpenFieldMenu(main)),
            pos: new Vector2(290, 90), size: new Vector2(360, 52 + 36 * 6));
    }

    // ===== 字体（M1-F9）：三套字体 + 字号四档，改动即生效（FontLibrary.ApplyGlobal + FontResolver 缩放缓存自愈）=====
    public static void OpenFont(Main main)
    {
        var fonts = new List<(string Id, string Name)>
        {
            ("fc_bitmap", L.T("font.fc_bitmap")),
            ("pixel_enhanced", L.T("font.pixel_enhanced")),
            ("hd_sans", L.T("font.hd_sans")),
        };
        var scales = new List<(float V, string Name)>
        {
            (0.8f, "0.8x" + L.T("settings.scaleLabel.small")),
            (1.0f, "1.0x" + L.T("settings.scaleLabel.standard")),
            (1.25f, "1.25x" + L.T("settings.scaleLabel.large")),
            (1.5f, "1.5x" + L.T("settings.scaleLabel.xl")),
        };
        var opts = new List<string>();
        foreach (var f in fonts) opts.Add((f.Id == Settings.FontFamily ? "▶ " : "　") + f.Name);
        opts.Add(L.T("settings.scaleCurrent", scales.Find(s => System.Math.Abs(s.V - Settings.FontScale) < 1e-4).Name ?? ""));
        foreach (var s in scales) opts.Add((System.Math.Abs(s.V - Settings.FontScale) < 1e-4 ? "　　▶ " : "　　　") + s.Name);
        main.Ui.ShowMenu(L.T("settings.font"), opts,
            i =>
            {
                if (i < fonts.Count)
                {
                    Settings.FontFamily = fonts[i].Id;
                    FontLibrary.ApplyGlobal();
                    main.Ui.ShowMessages(new List<string> { L.T("settings.fontChanged", fonts[i].Name) }, () => OpenFont(main));
                }
                else
                {
                    int si = ScaleIndexFor(i, fonts.Count);
                    if (si < 0 || si >= scales.Count) { OpenFont(main); return; }   // 标题行（索引=字体数，非可选）/越界索引：不再 scales[-1] 或越界崩溃
                    var pick = scales[si];
                    Settings.FontScale = pick.V;
                    FontLibrary.ApplyGlobal();
                    main.Ui.ShowMessages(new List<string> { L.T("settings.scaleChanged", pick.Name) }, () => OpenFont(main));
                }
            },
            () => OpenSettingsMenu(main),
            pos: new Vector2(280, 90), size: new Vector2(400, 52 + 36 * opts.Count));
    }

    /// <summary>字号档在 scales 中的下标；菜单索引=字体数的那行是「字号缩放」标题行（非可选），返回 -1；
/// 此前标题行可选中执行 scales[-1] → IndexOutOfRangeException 崩溃（P1）。</summary>
    public static int ScaleIndexFor(int menuIndex, int fontCount) => menuIndex - fontCount - 1;

    // ===== 显示模式（M1-F10）：窗口 / 无边框窗口 / 全屏，即选即生效，F11 亦可循环 =====
    public static void OpenWindowMode(Main main)
    {
        var modes = WindowModeService.Modes;
        var names = new List<string> { L.T("settings.window.windowed"), L.T("settings.window.borderless"), L.T("settings.window.fullscreen") };
        var opts = new List<string>();
        for (int i = 0; i < names.Count; i++)
            opts.Add((modes[i] == Settings.WindowMode ? "▶ " : "　") + names[i]);
        main.Ui.ShowMenu(L.T("settings.windowMode"), opts,
            i =>
            {
                Settings.WindowMode = modes[i];
                WindowModeService.Apply(modes[i]);
                main.Ui.ShowMessages(new List<string> { L.T("settings.windowChanged", names[i]) }, () => OpenWindowMode(main));
            },
            () => OpenSettingsMenu(main),
            pos: new Vector2(280, 90), size: new Vector2(400, 52 + 36 * opts.Count));
    }

    // ===== 恢复默认（M1-F9）：字体/字号回默认（语言保留），即改即生效 =====
    public static void ResetAllSettings(Main main)
    {
        Settings.FontFamily = "fc_bitmap";
        Settings.FontScale = 1.0f;
        FontLibrary.ApplyGlobal();
        main.Ui.ShowMessages(new List<string> { L.T("settings.resetDone") }, () => OpenSettingsMenu(main));
    }

    // ===== 按键 =====
    public static void OpenKeybinds(Main main)
    {
        var acts = new List<GAct> { GAct.Up, GAct.Down, GAct.Left, GAct.Right, GAct.Confirm, GAct.Cancel, GAct.Menu, GAct.QuickSave, GAct.QuickLoad };
        var opts = new List<string>();
        foreach (var a in acts) opts.Add(L.T("keybind.line", GameInput.ActName(a), GameInput.Describe(a)));
        opts.Add(L.T("keybind.reset"));
        main.Ui.ShowMenu(L.T("keybind.title"), opts,
            i =>
            {
                if (i >= acts.Count)
                {
                    GameInput.ResetDefaults();
                    main.Ui.ShowMessages(new List<string> { L.T("keybind.resetDone") }, () => OpenSettingsMenu(main));
                    return;
                }
                main.Ui.Push(new CapturePanel(main, acts[i]));
            },
            () => OpenSettingsMenu(main),
            pos: new Vector2(300, 80), size: new Vector2(400, 52 + 36 * opts.Count));
    }

    // ===== 语言 =====
    public static void OpenLanguage(Main main)
    {
        var langs = new List<string> { "zh-Hans", "zh-Hant", "en" };
        var opts = new List<string>();
        foreach (var l in langs) opts.Add((l == Settings.Language ? "▶ " : "　") + L.LangName(l));
        main.Ui.ShowMenu(L.T("lang.title"), opts,
            i =>
            {
                Settings.SetLanguage(langs[i]);
                L.Load();
                main.Ui.ShowMessages(new List<string> { L.T("lang.changed", L.LangName(Settings.Language)) }, () => Main.I.ShowTitle());
            },
            () => OpenSettingsMenu(main),
            pos: new Vector2(320, 160), size: new Vector2(320, 52 + 36 * 3));
    }
}

/// 按键捕获面板：等待玩家按下新按键（键盘或手柄按钮）。
public partial class CapturePanel : Control
{
    private readonly Main _main;
    private readonly GAct _act;

    public CapturePanel(Main main, GAct act)
    {
        _main = main; _act = act;
        Position = new Vector2(240, 300);
        Size = new Vector2(520, 120);
        AddChild(UiKit.Panel(new Vector2(0, 0), Size, UiKit.PanelBg));
        AddChild(UiKit.Panel(new Vector2(0, 0), new Vector2(Size.X, 3), UiKit.PanelBorder));
        AddChild(UiKit.Label(L.T("keybind.capturing", GameInput.ActName(act)), 20, new Vector2(24, 20), UiKit.Accent));
        AddChild(UiKit.Label(L.T("keybind.hint"), 16, new Vector2(24, 62), UiKit.TextDim));
    }

    public override void _Input(InputEvent e)
    {
        if (_main.Ui.Top != this) return;
        if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            if (k.Keycode == Key.Escape) { Done(); return; }
            GameInput.Rebind(_act, new GBinding { Kind = "key", Code = (int)k.Keycode });
            Report();
        }
        else if (e is InputEventJoypadButton jb && jb.Pressed)
        {
            GameInput.Rebind(_act, new GBinding { Kind = "joy", Code = (int)jb.ButtonIndex });
            Report();
        }
    }

    private void Report()
    {
        _main.Ui.ShowMessages(new List<string> { L.T("keybind.done", GameInput.ActName(_act), GameInput.Describe(_act)) }, Done);
    }

    private void Done()
    {
        _main.Ui.Pop();
        SettingsUi.OpenKeybinds(_main);
    }
}
