using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using Godot;

namespace Tstd.Core;

/// 全局设置（持久化 user://settings.json）：语言、字体、显示模式（B1 拆壳：文本风格/角色画风/场景风格随覆盖包体系移除）。
/// F1（设置菜单 M1）：统一键值存储 + 类型安全 Get<T>/Set<T> + 改动即写盘 + 重启保留。
public static class Settings
{
    private const string Path = "user://settings.json";
    private static readonly Dictionary<string, string> Store = new();

    public static string Language { get => Get("language", "zh-Hans"); set => Set("language", value); }
    public static string FontFamily { get => Get("fontFamily", "fc_bitmap"); set => Set("fontFamily", value); }  // F2 字体三套之一
    public static float FontScale
    {
        get
        {
            // 钳到四档集合（P2-10）：settings.json 损坏写 "0"/"99" 时 FontVariation 缩放到 0/巨号 →
            // MapScene/BattleScene 自绘 DrawString 全隐或爆框；Control 层 font_size Override 不受影响，故为静默半残——
            // 读侧统一收敛到 {0.8,1,1.25,1.5}，无法识别一律回落 1.0。
            float v = Get("fontScale", 1.0f);
            if (v is >= 0.79f and <= 0.81f) return 0.8f;
            if (v is >= 0.99f and <= 1.01f) return 1.0f;
            if (v is >= 1.24f and <= 1.26f) return 1.25f;
            if (v is >= 1.49f and <= 1.51f) return 1.5f;
            return 1.0f;
        }
        set => Set("fontScale", value);
    }                                                                                                 // F2 字号缩放（0.8/1.0/1.25/1.5）
    public static string WindowMode { get => Get("windowMode", "windowed"); set => Set("windowMode", value); }    // 显示模式：windowed/borderless/fullscreen

    public static void Load()
    {
        if (!FileAccess.FileExists(Path)) return;
        using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
        if (f == null) return;
        try
        {
            var d = JsonSerializer.Deserialize<Dictionary<string, string>>(f.GetAsText());
            if (d == null) return;
            Store.Clear();
            foreach (var kv in d) Store[kv.Key] = kv.Value;
        }
        catch (JsonException) { }
    }

    /// 类型安全读取：键不存在或解析失败返回默认值（F1）。
    public static T Get<T>(string key, T def)
    {
        if (!Store.TryGetValue(key, out var s) || s == null) return def;
        var t = typeof(T);
        var u = Nullable.GetUnderlyingType(t) ?? t;
        try
        {
            if (u == typeof(string)) return (T)(object)s;
            if (u == typeof(int)) return (T)(object)int.Parse(s, CultureInfo.InvariantCulture);
            if (u == typeof(float)) return (T)(object)float.Parse(s, CultureInfo.InvariantCulture);
            if (u == typeof(bool)) return (T)(object)bool.Parse(s);
            return def;
        }
        catch (FormatException) { return def; }
    }

    /// 写入并立即落盘（F1 改动即写盘）。
    public static void Set<T>(string key, T value)
    {
        string s = value switch
        {
            null => "",
            string str => str,
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? ""
        };
        Store[key] = s;
        Save();
    }

    public static void SetLanguage(string lang) => Language = lang;

    public static void Save()
    {
        // 第 9 轮打磨：改走 SaveLoad.WriteTextAtomic（.tmp+Flush+查错+原子替换）——旧实现直接截断 settings.json 且
        // StoreString 不查错：磁盘满/IO 失效时静默丢配置（下次启动全部回落默认），原文件已无从恢复。
        SaveLoad.WriteTextAtomic(Path, JsonSerializer.Serialize(Store, new JsonSerializerOptions { WriteIndented = true }));
    }
}
