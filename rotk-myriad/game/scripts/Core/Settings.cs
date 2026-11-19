using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Tstd.Core;

/// 全局设置（持久化 user://settings.json）：语言、文本风格、角色画风、场景风格等。
public static class Settings
{
    private const string Path = "user://settings.json";

    public static string Language { get; private set; } = "zh-Hans";
    public static string TextStyle { get; private set; } = "default";
    public static string ArtStyle { get; private set; } = "manga";   // 角色画风
    public static string EnvStyle { get; private set; } = "classic"; // 场景/建筑风格

    public static void Load()
    {
        if (!FileAccess.FileExists(Path)) return;
        using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
        if (f == null) return;
        try
        {
            var d = JsonSerializer.Deserialize<Dictionary<string, string>>(f.GetAsText());
            if (d == null) return;
            if (d.TryGetValue("language", out var lang)) Language = lang;
            if (d.TryGetValue("textStyle", out var style)) TextStyle = style;
            if (d.TryGetValue("artStyle", out var art)) ArtStyle = art;
            if (d.TryGetValue("envStyle", out var env)) EnvStyle = env;
        }
        catch (JsonException) { }
    }

    public static void SetLanguage(string lang) { Language = lang; Save(); }
    public static void SetTextStyle(string style) { TextStyle = style; Save(); }
    public static void SetArtStyle(string style) { ArtStyle = style; Save(); }
    public static void SetEnvStyle(string style) { EnvStyle = style; Save(); }

    public static void Save()
    {
        DirAccess.MakeDirRecursiveAbsolute("user://");
        using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
        if (f == null) return;
        var d = new Dictionary<string, string>
        {
            { "language", Language },
            { "textStyle", TextStyle },
            { "artStyle", ArtStyle },
            { "envStyle", EnvStyle }
        };
        f.StoreString(JsonSerializer.Serialize(d, new JsonSerializerOptions { WriteIndented = true }));
    }
}
