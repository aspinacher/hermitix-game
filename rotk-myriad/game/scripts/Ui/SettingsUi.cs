using System.Collections.Generic;
using Godot;
using Tstd.Core;

namespace Tstd.Ui;

/// 设置菜单：按键绑定 / 语言 / 文本风格（含玩家自定义模板）/ 角色画风 / 场景风格。
public static class SettingsUi
{
    /// 显示设置聚合菜单（从主菜单或场外菜单进入）。
    public static void OpenSettingsMenu(Main main, System.Action? onBack = null)
    {
        main.Ui.ShowMenu(L.T("settings.title"),
            new List<string> { L.T("menu.keybind"), L.T("title.language"), L.T("title.textStyle"), L.T("settings.artStyle"), L.T("settings.envStyle"), L.T("settings.windowMode"), L.T("settings.font"), L.T("settings.voice"), L.T("settings.resetAll"), L.T("menu.close") },
            i =>
            {
                switch (i)
                {
                    case 0: OpenKeybinds(main); break;
                    case 1: OpenLanguage(main); break;
                    case 2: OpenTextStyle(main); break;
                    case 3: OpenArtStyle(main); break;
                    case 4: OpenEnvStyle(main); break;
                    case 5: OpenWindowMode(main); break;
                    case 6: OpenFont(main); break;
                    case 7: OpenVoice(main); break;
                    case 8: ResetAllSettings(main); break;
                    default: (onBack ?? (() => Overlays.OpenFieldMenu(main)))(); break;
                }
            },
            onBack ?? (() => Overlays.OpenFieldMenu(main)),
            pos: new Vector2(290, 90), size: new Vector2(360, 52 + 34 * 9));
    }

    // ===== 声音（M3-F5）：配音开关/语速/音量；风格无独立项——配音与文本一起切换（2026-11-21 用户指令）=====
    public static void OpenVoice(Main main)
    {
        bool on = VoiceService.Enabled;
        var rates = new List<(float V, string Name)> { (0.9f, "慢"), (1.0f, "标准"), (1.1f, "快") };
        var vols = new List<int> { 0, 25, 50, 75, 100 };
        var opts = new List<string>
        {
            (on ? "▶ " : "　") + L.T("settings.voiceOn"),
            L.T("settings.voiceStyleNote") + (VoiceService.Styles().Count > 1 ? "（已装 " + VoiceService.Styles().Count + " 包）" : "（未安装语音包）"),
            L.T("settings.rate") + "：" + (rates.Find(r => System.Math.Abs(r.V - VoiceService.Rate) < 1e-4).Name ?? ""),
            L.T("settings.volume") + "：" + VoiceService.Volume + "%",
        };
        main.Ui.ShowMenu(L.T("settings.voice"), opts,
            i =>
            {
                if (i == 0)
                {
                    Settings.Set("voiceEnabled", !VoiceService.Enabled);
                }
                else if (i == 2)
                {
                    var idx = rates.FindIndex(r => System.Math.Abs(r.V - VoiceService.Rate) < 1e-4);
                    var next = rates[(idx + 1) % rates.Count];
                    Settings.Set("voiceRate", next.V);
                }
                else if (i == 3)
                {
                    var idx = vols.IndexOf(VoiceService.Volume);
                    Settings.Set("voiceVolume", vols[(idx + 1) % vols.Count]);
                }
                OpenVoice(main);   // 重渲染（i==1 风格说明为只读行）
            },
            () => OpenSettingsMenu(main),
            pos: new Vector2(280, 110), size: new Vector2(420, 60 + 32 * opts.Count));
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
            (0.8f, "0.8x（小）"), (1.0f, "1.0x（标准）"), (1.25f, "1.25x（大）"), (1.5f, "1.5x（特大）"),
        };
        var opts = new List<string>();
        foreach (var f in fonts) opts.Add((f.Id == Settings.FontFamily ? "▶ " : "　") + f.Name);
        opts.Add(L.T("settings.scale") + "：" + (scales.Find(s => System.Math.Abs(s.V - Settings.FontScale) < 1e-4).Name ?? ""));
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
                    var pick = scales[i - fonts.Count - 1];
                    Settings.FontScale = pick.V;
                    FontLibrary.ApplyGlobal();
                    main.Ui.ShowMessages(new List<string> { L.T("settings.scaleChanged", pick.Name) }, () => OpenFont(main));
                }
            },
            () => OpenSettingsMenu(main),
            pos: new Vector2(280, 90), size: new Vector2(400, 60 + 32 * opts.Count));
    }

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
            pos: new Vector2(280, 90), size: new Vector2(400, 60 + 32 * opts.Count));
    }

    // ===== 恢复默认（M1-F9）：字体/字号/画风/场景/文本风格回默认（语言保留），即改即生效 =====
    public static void ResetAllSettings(Main main)
    {
        Settings.FontFamily = "fc_bitmap";
        Settings.FontScale = 1.0f;
        Settings.ArtStyle = "manga";
        Settings.EnvStyle = "classic";
        Settings.TextStyle = "default";
        FontLibrary.ApplyGlobal();
        main.Ui.ShowMessages(new List<string> { L.T("settings.resetDone") }, () => OpenSettingsMenu(main));
    }

    // ===== 按键 =====
    public static void OpenKeybinds(Main main)
    {
        var acts = new List<GAct> { GAct.Up, GAct.Down, GAct.Left, GAct.Right, GAct.Confirm, GAct.Cancel, GAct.Menu, GAct.QuickSave, GAct.QuickLoad };
        var opts = new List<string>();
        foreach (var a in acts) opts.Add(GameInput.ActName(a) + "：" + GameInput.Describe(a));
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
            pos: new Vector2(300, 80), size: new Vector2(400, 60 + 32 * opts.Count));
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
            pos: new Vector2(320, 160), size: new Vector2(320, 52 + 34 * 3));
    }

    // ===== 文本风格（含自定义模板生成/编辑）=====
    public static void OpenTextStyle(Main main)
    {
        var styles = L.ListStyles(Settings.Language);
        var opts = new List<string>();
        foreach (var s in styles) opts.Add((s.Id == Settings.TextStyle ? "▶ " : "　") + s.Name);
        opts.Add(L.T("style.makeCustom"));
        main.Ui.ShowMenu(L.T("style.title", L.LangName(Settings.Language)), opts,
            i =>
            {
                if (i >= styles.Count)
                {
                    MakeCustomTemplate(main);
                    return;
                }
                Settings.SetTextStyle(styles[i].Id);
                L.Load();
                main.Ui.ShowMessages(new List<string> { L.T("style.changed", styles[i].Name) }, () => Main.I.ShowTitle());
            },
            () => OpenSettingsMenu(main),
            pos: new Vector2(280, 110), size: new Vector2(420, 60 + 32 * opts.Count));
    }

    /// 生成玩家自定义风格模板（复制当前语言基础文案到 user://texts/custom.json）并尝试打开目录。
    private static void MakeCustomTemplate(Main main)
    {
        DirAccess.MakeDirRecursiveAbsolute("user://texts");
        string src = "res://data/texts/" + Settings.Language + ".json";
        string dst = "user://texts/custom.json";
        using (var f = FileAccess.Open(src, FileAccess.ModeFlags.Read))
        using (var w = FileAccess.Open(dst, FileAccess.ModeFlags.Write))
        {
            if (f == null || w == null)
            {
                main.Ui.ShowMessages(new List<string> { L.T("style.customFail") }, () => OpenTextStyle(main));
                return;
            }
            w.StoreString(f.GetAsText());
        }
        string dir = OS.GetUserDataDir() + "/texts";
        string msg = L.T("style.customMade", dst) + "\n" + dir;
        main.Ui.ShowMessages(new List<string> { msg }, () =>
        {
            try { OS.ShellOpen(dir); } catch { }
            Main.I.ShowTitle();
        });
    }

    // ===== 角色画风 =====
    public static void OpenArtStyle(Main main)
    {
        var opts = new List<string>();
        foreach (var a in ArtStyles.All) opts.Add((a.Id == Settings.ArtStyle ? "▶ " : "　") + a.Name);
        main.Ui.ShowMenu(L.T("settings.artStyle"), opts,
            i =>
            {
                Settings.SetArtStyle(ArtStyles.All[i].Id);
                main.Ui.ShowMessages(new List<string> { L.T("settings.artChanged", ArtStyles.All[i].Name) }, () => OpenSettingsMenu(main));
            },
            () => OpenSettingsMenu(main),
            pos: new Vector2(280, 110), size: new Vector2(420, 60 + 32 * ArtStyles.All.Count));
    }

    // ===== 场景风格 =====
    public static void OpenEnvStyle(Main main)
    {
        var opts = new List<string>();
        foreach (var e in EnvStyles.All) opts.Add((e.Id == Settings.EnvStyle ? "▶ " : "　") + e.Name);
        main.Ui.ShowMenu(L.T("settings.envStyle"), opts,
            i =>
            {
                Settings.SetEnvStyle(EnvStyles.All[i].Id);
                main.Ui.ShowMessages(new List<string> { L.T("settings.envChanged", EnvStyles.All[i].Name) }, () => OpenSettingsMenu(main));
            },
            () => OpenSettingsMenu(main),
            pos: new Vector2(280, 110), size: new Vector2(420, 60 + 32 * EnvStyles.All.Count));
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
