using System.Collections.Generic;
using Godot;

namespace Tstd.Core;

/// 单语言维度文本层（B1 拆壳·一周目复刻：风格覆盖包/切换链已移除，D-06 拆除断言）：
///   语言   data/texts/{lang}.json            （zh-Hans / zh-Hant / en，全量键）
/// 回退链：语言基础 → zh-Hans → key。
public static class L
{
    private static readonly Dictionary<string, string> Table = new();

    /// <summary>文本表版本号：每次 Load 后自增——渲染层按需重绘侦测语言切换（P0-1）。</summary>
    public static int Version { get; private set; }

    public static void Load()
    {
        Table.Clear();
        LoadFile("res://data/texts/" + Settings.Language + ".json", false);
        if (Settings.Language != "zh-Hans") LoadFile("res://data/texts/zh-Hans.json", false);
        Version++;   // P0-1：渲染层按需重绘侦测源
    }

    private static void LoadFile(string path, bool overrideExisting)
    {
        if (!FileAccess.FileExists(path)) { GD.PushWarning("文本文件缺失: " + path); return; }
        using var f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (f == null) return;
        try
        {
            var d = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(f.GetAsText());
            if (d == null) return;
            foreach (var kv in d)
            {
                if (overrideExisting || !Table.ContainsKey(kv.Key)) Table[kv.Key] = kv.Value;
            }
        }
        catch (System.Text.Json.JsonException e) { GD.PushWarning("文本文件解析失败 " + path + ": " + e.Message); }
    }

    public static string T(string key, params object[] args)
    {
        var s = Table.TryGetValue(key, out var v) ? v : key;
        if (args != null && args.Length > 0)
        {
            try { s = string.Format(s, args); }
            catch (System.FormatException) { }
        }
        return s;
    }

    public static string LangName(string lang) => lang switch
    {
        "zh-Hans" => "简体中文",
        "zh-Hant" => "繁體中文",
        "en" => "English",
        _ => lang
    };
}
