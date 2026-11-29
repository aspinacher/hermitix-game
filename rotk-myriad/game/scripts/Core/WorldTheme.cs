using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Tstd.Core;

/// 多周目世界观主题：每一周目一个完全不同的世界（docs/10 八周目八世界）。
/// 数据源 res://data/worldthemes.json（12 条，cycle=1..12），加载写法照抄 Data.cs（FileAccess + JsonSerializer）。
/// 查表按 **cycle 精确取**（cycle1 = 一周目 = 凡尘三国），不做取模；查不到时回退 cycle=1 并写 user:// 报告，
/// 绝不抛异常打断游戏。
public static class WorldTheme
{
    /// 单个周目的主题。字段名保持既有形状（GameState / MapScene 等调用点依赖），并补齐周目层新字段。
    public class Theme
    {
        public int Cycle = 1;           // 周目序号（JSON 的 cycle；1=一周目）
        public string Name = "";        // 世界观名（HUD/标题显示）——取 JSON 的 theme
        public string Tag = "";         // 单字标签（魂/道/械/侠/妖/星/镜/∞）——取 JSON 的 tag
        public string EnvStyle = "";    // 场景风格 Id——取 JSON 的 envStyle.id
        public string ArtStyle = "";    // 角色画风 Id——取 JSON 的 artStyle.id
        public string MobName = "";     // 杂兵皮肤名——取 JSON 的 enemySkin.huangJinBing
        public string MobName2 = "";    // 精锐皮肤名——取 JSON 的 enemySkin.elite
        public string Intro = "";       // 开场提示（进入新周目时弹出）

        public string Form = "";                        // 形态：2d / 3d
        public string Realm = "";                       // 境界/位面 id
        public string PactPack = "";                    // 契包 id
        public string HeavenVariant = "";               // heaven 变体（mirror/loop/dao 等，可空）
        public int[] Heavens = Array.Empty<int>();      // 该周目开放的 heaven 序号
        public string[] FlagHooks = Array.Empty<string>();  // 该周目的旗标钩子 id
        public List<RuleModifier> RuleModifiers = new();     // 规则修正器（RuleEngine 消费）
        public AnnotationProfileDef AnnotationProfile = new();  // 批注档案
        public ThemeDef Def = new();                     // 原始 JSON 定义（完整参数层，供后续风格系统取用）
    }

    private const string DataPath = "res://data/worldthemes.json";
    private const string ReportPath = "user://worldtheme_report.txt";

    private static readonly JsonSerializerOptions JsonOpt = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly List<Theme> Themes = new();
    private static readonly Dictionary<int, Theme> ByCycle = new();
    private static readonly HashSet<string> _reported = new();
    private static bool _loaded;

    /// 已加载的全部主题（按 JSON 顺序）。首次访问即触发加载。
    public static IReadOnlyList<Theme> All
    {
        get { EnsureLoaded(); return Themes; }
    }

    /// 是否已完成加载（首次访问即触发加载；加载失败也为 true，便于自检区分"没加载"与"加载失败"）。
    public static bool Loaded
    {
        get { EnsureLoaded(); return _loaded; }
    }

    /// 当前主题：**按 cycle 精确取**（cycle1 = 一周目 = 凡尘三国），不做取模。
    /// 查不到时回退 cycle=1 并写 user:// 报告（不抛异常，不打断游戏）。
    public static Theme Current(int cycle)
    {
        EnsureLoaded();
        if (ByCycle.TryGetValue(cycle, out var t)) return t;

        Report("未找到 cycle=" + cycle + " 的主题，回退 cycle=1");
        if (ByCycle.TryGetValue(1, out var fb)) return fb;
        return FallbackTheme;
    }

    /// 当前周目主题：入参为 GameState.PlayThrough（0=初周目/一周目），对应 cycle = playThrough + 1。
    /// 一周目 → cycle1（凡尘三国），二周目 → cycle2（裂天初临）……
    public static Theme CurrentForPlayThrough(int playThrough) => Current(playThrough + 1);

    /// 敌人皮肤名（按原始 id 映射：huangJinBing=杂兵，其余精锐）。
    public static string EnemySkin(int playThrough, string generalId)
    {
        var t = CurrentForPlayThrough(playThrough);
        return generalId == "huangJinBing" ? t.MobName : t.MobName2;
    }

    // ===== 加载 =====

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;

        string text = "";
        if (FileAccess.FileExists(DataPath))
        {
            using var f = FileAccess.Open(DataPath, FileAccess.ModeFlags.Read);
            if (f != null) text = f.GetAsText();
        }
        if (text.Length == 0)
        {
            Report("加载失败或文件为空: " + DataPath);
            return;
        }

        List<ThemeDef>? defs;
        try { defs = JsonSerializer.Deserialize<List<ThemeDef>>(text, JsonOpt); }
        catch (JsonException e) { Report(DataPath + " JSON 解析失败: " + e.Message); return; }
        if (defs == null) { Report(DataPath + " JSON 解析结果为 null"); return; }

        foreach (var def in defs)
        {
            if (def == null) continue;
            var theme = BuildTheme(def);
            if (!ByCycle.TryAdd(theme.Cycle, theme))
            {
                Report("cycle 重复，已忽略: " + theme.Cycle);
                continue;
            }
            Themes.Add(theme);
        }
        if (!ByCycle.ContainsKey(1)) Report("缺少 cycle=1，回退主题不可用");
    }

    private static Theme BuildTheme(ThemeDef def)
    {
        var t = new Theme
        {
            Cycle = def.Cycle,
            Name = def.Theme ?? "",
            Tag = def.Tag ?? "",
            EnvStyle = def.EnvStyle?.Id ?? "",
            ArtStyle = def.ArtStyle?.Id ?? "",
            MobName = def.EnemySkin?.HuangJinBing ?? "",
            MobName2 = def.EnemySkin?.Elite ?? "",
            Intro = def.Intro ?? "",
            Form = def.Form ?? "",
            Realm = def.Realm ?? "",
            PactPack = def.PactPack ?? "",
            HeavenVariant = def.HeavenVariant ?? "",
            Heavens = def.Heavens?.ToArray() ?? Array.Empty<int>(),
            FlagHooks = def.FlagHooks?.ToArray() ?? Array.Empty<string>(),
            AnnotationProfile = def.AnnotationProfile ?? new AnnotationProfileDef(),
            Def = def,
        };

        foreach (var rd in def.RuleModifiers ?? new List<RuleModifierDef>())
        {
            if (rd == null) continue;
            try { t.RuleModifiers.Add(RuleModifier.FromDef(rd)); }
            catch (ArgumentException e) { Report("cycle" + def.Cycle + " 修正器[" + rd.Id + "] 非法: " + e.Message); }
        }
        return t;
    }

    /// JSON 缺失/损坏时的兜底主题（保证游戏不因数据缺失而崩）。
    private static readonly Theme FallbackTheme = new()
    {
        Cycle = 1,
        Name = "凡尘三国",
        Tag = "表",
        EnvStyle = "classic",
        ArtStyle = "chibi",
        MobName = "黄巾兵",
        MobName2 = "黄巾兵",
        Intro = "一切如史书所载——你回到了熟悉的三国。",
        Form = "2d",
    };

    /// 写 user:// 报告（加载异常 / cycle 查不到），失败不影响游戏。
    /// 同一条消息本次会话只写一次，避免同一异常反复刷屏。
    private static void Report(string msg)
    {
        if (!_reported.Add(msg)) return;
        try
        {
            var path = ProjectSettings.GlobalizePath(ReportPath);
            System.IO.File.AppendAllText(path,
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [WorldTheme] " + msg + "\n");
        }
        catch { /* 报告失败不影响游戏 */ }
    }
}
