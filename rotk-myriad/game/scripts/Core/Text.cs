using System.Collections.Generic;
using Godot;

namespace Tstd.Core;

/// 双维度多语言文本层：
///   语言   data/texts/{lang}.json            （zh-Hans / zh-Hant / en，全量键）
///   风格   data/texts/{lang}.{style}.json    （部分覆盖包，缺 key 回退基础文案）
/// 回退链：风格覆盖 → 语言基础 → zh-Hans → key。语言与风格均可游戏内切换并持久化。
public static class L
{
    private static readonly Dictionary<string, string> Table = new();
    public const string StyleKey = "_styleName";

    /// <summary>文本表版本号：每次 Load 后自增——渲染层按需重绘侦测语言/风格切换（P0-1）。</summary>
    public static int Version { get; private set; }

    public static void Load()
    {
        Table.Clear();
        LoadFile("res://data/texts/" + Settings.Language + ".json", false);
        if (Settings.Language != "zh-Hans") LoadFile("res://data/texts/zh-Hans.json", false);
        if (Settings.TextStyle != "default")
        {
            if (Settings.TextStyle == "custom")
                LoadFile("user://texts/custom.json", true);   // 玩家自定义风格（部分覆盖）
            else
                LoadFile("res://data/texts/" + Settings.Language + "." + Settings.TextStyle + ".json", true);
        }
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

    /// 枚举某语言的可用风格：default + 各覆盖包（按 _styleName 显示）。
    public static List<(string Id, string Name)> ListStyles(string lang)
    {
        var list = new List<(string, string)> { ("default", "默认 / Default") };
        var dir = DirAccess.Open("res://data/texts");
        if (dir == null) return list;
        dir.ListDirBegin();
        string fn = dir.GetNext();
        while (fn != "")
        {
            if (!dir.CurrentIsDir() && fn.StartsWith(lang + ".") && fn.EndsWith(".json"))
            {
                string styleId = fn.Substring(lang.Length + 1, fn.Length - lang.Length - 6);
                using var f = FileAccess.Open("res://data/texts/" + fn, FileAccess.ModeFlags.Read);
                string name = styleId;
                if (f != null)
                {
                    try
                    {
                        var d = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(f.GetAsText());
                        if (d != null && d.TryGetValue(StyleKey, out var n)) name = n;
                    }
                    catch (System.Text.Json.JsonException) { }
                }
                list.Add((styleId, name));
            }
            fn = dir.GetNext();
        }
        dir.ListDirEnd();
        if (FileAccess.FileExists("user://texts/custom.json"))
            list.Add(("custom", "我的自定义风格"));
        return list;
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
