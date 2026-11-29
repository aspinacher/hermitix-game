using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Tstd.Core;

namespace Tstd.Systems;

/// <summary>
/// 角色图鉴扩展域逻辑（用户 2026-11-24 追加需求）：自定义分类（标签）+ 预选名单 + 导入导出。
/// 存储：user://gen_edit/chartags.json（Id→标签数组）·shortlist.json（Id 数组）——零 schema 变更
/// （不动 GeneralDef/原版数据）；导入导出走 CharIoOps（纯文件·对话框只选路径）。
/// </summary>
public static class CharCatalogOps
{
    private const string Dir = "user://gen_edit";
    private const string TagFile = "user://gen_edit/chartags.json";
    private const string ShortFile = "user://gen_edit/shortlist.json";

    private static Dictionary<string, List<string>> _tags = new();
    private static List<string> _short = new();

    // ===== 持久化（user:// 走 Godot.FileAccess·其它路径走 IO·测试目录可注入）=====
    private static string ReadText(string path)
    {
        if (path.StartsWith("user://", StringComparison.Ordinal))
        {
            if (!Godot.FileAccess.FileExists(path)) return "";
            using var f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
            return f?.GetAsText() ?? "";
        }
        return System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : "";
    }

    private static bool WriteText(string path, string json)
    {
        try
        {
            if (path.StartsWith("user://", StringComparison.Ordinal))
            {
                var d = path.Substring(0, path.LastIndexOf('/'));
                Godot.DirAccess.MakeDirRecursiveAbsolute(d);
                using var f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write);
                if (f == null) return false;
                f.StoreString(json);
                return true;
            }
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            System.IO.File.WriteAllText(path, json);
            return true;
        }
        catch (System.Exception) { return false; }
    }

    public static void Load(string dir = Dir)
    {
        _tags = new();
        _short = new();
        string t = ReadText(dir + "/chartags.json");
        if (t.Length > 0)
            try { var d = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(t); if (d != null) _tags = d; } catch (JsonException) { }
        string s2 = ReadText(dir + "/shortlist.json");
        if (s2.Length > 0)
            try { var l = JsonSerializer.Deserialize<List<string>>(s2); if (l != null) _short = l; } catch (JsonException) { }
    }

    public static bool Save(string dir = Dir)
    {
        bool a = WriteText(dir + "/chartags.json", JsonSerializer.Serialize(_tags, new JsonSerializerOptions { WriteIndented = true }));
        bool b = WriteText(dir + "/shortlist.json", JsonSerializer.Serialize(_short, new JsonSerializerOptions { WriteIndented = true }));
        return a && b;
    }

    // ===== 分类（标签）=====
    public static IReadOnlyList<string> TagsOf(string id) => _tags.TryGetValue(id, out var l) ? l : Array.Empty<string>();

    /// 全部标签（跨角色汇总·按字母序·供筛选器）。
    public static List<string> AllTags()
    {
        var set = new SortedSet<string>();
        foreach (var l in _tags.Values) foreach (var t in l) if (t.Length > 0) set.Add(t);
        return set.ToList();
    }

    /// 切换某角色的标签（返回切换后是否挂着该标签）。
    public static bool ToggleTag(string id, string tag)
    {
        if (tag.Length == 0) return false;
        if (!_tags.TryGetValue(id, out var l)) { l = new List<string>(); _tags[id] = l; }
        if (l.Contains(tag)) { l.Remove(tag); if (l.Count == 0) _tags.Remove(id); return false; }
        l.Add(tag);
        return true;
    }

    public static IEnumerable<Tstd.Core.GeneralDef> Filter(IEnumerable<Tstd.Core.GeneralDef> chars, string tag)
    {
        if (tag.Length == 0 || tag == "全部") return chars;
        return chars.Where(c => TagsOf(c.Id).Contains(tag));
    }

    // ===== 预选名单 =====
    public static bool IsShortlisted(string id) => _short.Contains(id);
    public static bool ToggleShortlist(string id)
    {
        if (_short.Contains(id)) { _short.Remove(id); return false; }
        _short.Add(id);
        return true;
    }
    public static IReadOnlyList<string> Shortlist() => _short;
}
