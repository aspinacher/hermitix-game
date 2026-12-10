using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace RotkMyriad;

/// <summary>
/// ROM 提取资源的运行时加载器。
/// 数据来源：tools/extract_final.py（从 ROM 静态提取，非运行时解压）。
/// </summary>
public static class RomData
{
    private static Dictionary<int, string>? _charMap;
    private static Dictionary<string, JsonElement>? _texts;

    public static Dictionary<int, string> CharMap
    {
        get
        {
            if (_charMap is null)
            {
                _charMap = new Dictionary<int, string>();
                LoadMap("res://assets/char_map.json");
                // 复刻版新增字形扩展（低半字节=F 的缺口区），见 char_map_ext.json _meta
                LoadMap("res://assets/char_map_ext.json");
            }
            return _charMap;
        }
    }

    public static string GetChar(int idx) => CharMap.TryGetValue(idx, out var c) ? c : "?";

    private static void LoadMap(string path)
    {
        using var f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (f is null) { GD.PushError("无法打开 " + path); return; }
        var json = JsonDocument.Parse(f.GetAsText());
        foreach (var p in json.RootElement.EnumerateObject())
        {
            if (p.Name == "_meta") continue; // 扩展映射的说明字段
            if (int.TryParse(p.Name, out int k))
                _charMap![k] = p.Value.GetString() ?? "";
        }
    }

    private static Dictionary<char, int>? _charToIdx;
    public static Dictionary<char, int> CharToIdx
    {
        get
        {
            if (_charToIdx is null)
            {
                _charToIdx = new Dictionary<char, int>();
                foreach (var kv in CharMap)
                    if (!_charToIdx.ContainsKey(kv.Value[0])) _charToIdx[kv.Value[0]] = kv.Key;
            }
            return _charToIdx;
        }
    }

    /// <summary>获取指定文本段的纯文本（用于对话/菜单展示）。</summary>
    public static string GetText(string seg, int maxLines = 999)
    {
        EnsureTexts();
        if (_texts is null || !_texts.TryGetValue(seg, out var arr)) return "";
        var sb = new System.Text.StringBuilder();
        int lines = 0;
        foreach (var tok in arr.EnumerateArray())
        {
            var t = tok.GetProperty("t").GetString();
            if (t == "char") sb.Append(tok.GetProperty("ch").GetString());
            else if (t == "nl")
            {
                if (++lines >= maxLines) break;
                sb.Append('\n');
            }
        }
        return sb.ToString();
    }

    private static void EnsureTexts()
    {
        if (_texts is not null) return;
        _texts = new Dictionary<string, JsonElement>();
        using var f = FileAccess.Open("res://assets/text_all.json", FileAccess.ModeFlags.Read);
        if (f is null) { GD.PushError("无法打开 text_all.json"); return; }
        var doc = JsonDocument.Parse(f.GetAsText());
        // JsonElement 持有对 doc 的引用，必须保持 doc 存活
        _textDoc = doc;
        foreach (var p in doc.RootElement.EnumerateObject())
            _texts[p.Name] = p.Value;
    }
    private static JsonDocument? _textDoc;

    /// <summary>第一章剧情脚本（scene 列表，缓存以保持 JsonElement 有效）。</summary>
    private static JsonDocument? _scriptDoc;
    public static JsonElement Chapter1Script
    {
        get
        {
            if (_scriptDoc is null)
            {
                using var f = FileAccess.Open("res://assets/chapter1_script.json", FileAccess.ModeFlags.Read);
                if (f is null) { GD.PushError("无法打开 chapter1_script.json"); return default; }
                _scriptDoc = JsonDocument.Parse(f.GetAsText());
            }
            return _scriptDoc.RootElement;
        }
    }
}
