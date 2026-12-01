using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace Wanxiang.Core;

/// <summary>
/// 素材清单注册表条目（manifest.json assets[]）：key=引用名，type=类别（白名单校验），
/// path=res:// 相对路径（禁 '..' 穿越），optional=允许缺失（回落逻辑在加载器侧）。
/// </summary>
public sealed class AssetEntry
{
    public string Key { get; set; } = "";
    public string Type { get; set; } = "";
    public string Path { get; set; } = "";
    public bool Optional { get; set; }
    public string Note { get; set; } = "";
}

/// <summary>
/// 人物素材条目（characters.json）：kind 决定渲染器（qface=Q版头像/qmonster=Q版敌将/qperson=小人）。
/// accentCode=角色主色（巾/袍/面色）NES 码，bodyCode=躯干主色 NES 码，faceColor=QFace 网格色码 0-4，
/// hat=scarf|crown|band，beard/angry/horns 配方开关。path 预留位图接入（空=程序化自绘）。
/// </summary>
public sealed class CharacterDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "general";   // general | monster | npc
    public string Kind { get; set; } = "qface";         // qface | qmonster | qperson
    public string Path { get; set; } = "";              // 位图预留位（空=程序化自绘）
    public int BodyCode { get; set; }
    public int AccentCode { get; set; }
    public int FaceColor { get; set; } = 2;             // 0-4：QFace 48×48 网格字符 '0'-'4'
    public string Hat { get; set; } = "scarf";          // scarf | crown | band
    public bool Beard { get; set; }
    public bool Angry { get; set; }
    public bool Horns { get; set; }
}

/// <summary>
/// 地图 NPC 外观条目（npc_roles.json）：role→标签文本键（空=无标签）+躯干主色 NES 码。
/// </summary>
public sealed class NpcRoleDef
{
    public string Role { get; set; } = "";
    public string LabelKey { get; set; } = "";
    public int BodyCode { get; set; }
}

/// <summary>
/// 素材管理模块（CL-24）：全游戏素材引用的唯一事实源。
///
/// 职责：
/// 1. 统一注册表——data/assets/manifest.json 登记所有素材/清单文件（key→res:// 路径、type 白名单、
///    optional 缺失许可）；代码侧（Data/Text/FontService/QFace/QMonster/MapScene/Pal）一律经本模块
///    解析路径与外观，不再硬编码 res:// 路径或配方。
/// 2. 子清单加载——characters.json（人物配方）/ npc_roles.json（NPC 外观）/ palette.json（NES 64 色）。
/// 3. 加载期校验（Errors）——key 唯一/type 白名单/路径无穿越/非 optional 文件存在/清单结构合法/
///    外观码值 0x00-0x3F 域内/qface 配方合法域；启动即拦（selftest「素材清单零违例」门禁）。
///
/// 访问器（Path/Character/NpcRole/Nes/RoleBody/RoleLabel）均懒加载自足：未显式 Load 也可用，
/// 避免静态字段初始化顺序坑（Pal 静态字段、QFace 缓存等）。
/// </summary>
public static class Assets
{
    public static List<string> Errors { get; } = new();
    public static bool Loaded { get; private set; }

    private static Dictionary<string, AssetEntry> _entries = new();
    private static Dictionary<string, CharacterDef> _chars = new();
    private static Dictionary<string, NpcRoleDef> _roles = new();
    private static Color[]? _palette;

    private static readonly JsonSerializerOptions Opt = new()
    { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };
    private static readonly JsonDocumentOptions DocOpt = new()
    { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    // type 白名单（image/audio/animation 为位图/音频/动画接入预留）
    private static readonly HashSet<string> Types = new()
    {
        "font", "text", "icon", "image", "audio", "animation",
        "data", "characters", "npc_roles", "palette",
    };

    /// <summary>显式加载（Main._Ready 启动即调，错误立即 surfaced）；幂等。</summary>
    public static void Load()
    {
        if (Loaded) return;
        Errors.Clear();
        _entries = new Dictionary<string, AssetEntry>();
        _chars = new Dictionary<string, CharacterDef>();
        _roles = new Dictionary<string, NpcRoleDef>();
        _palette = null;

        string manifestFile = ProjectSettings.GlobalizePath("res://data/assets/manifest.json");
        if (!File.Exists(manifestFile))
        {
            Errors.Add("素材注册表缺失: res://data/assets/manifest.json");
            Loaded = true;
            return;
        }
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(manifestFile), DocOpt);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("assets", out var arr)
                || arr.ValueKind != JsonValueKind.Array)
            {
                Errors.Add("素材注册表缺 assets 数组");
                Loaded = true;
                return;
            }
            foreach (var el in arr.EnumerateArray())
            {
                if (el.ValueKind != JsonValueKind.Object) { Errors.Add("manifest 条目非对象"); continue; }
                // "//" 为条目内注释键（同 Data 表惯例）：反序列化默认忽略，不整条跳过
                var e = el.Deserialize<AssetEntry>(Opt);
                if (e == null) continue;
                ValidateEntry(e);
                if (e.Key.Length > 0) _entries[e.Key] = e;
            }
            // 登记项逐个加载/存在性校验
            foreach (var e in _entries.Values) LoadByType(e);
        }
        catch (Exception ex) { Errors.Add("素材注册表解析失败: " + ex.Message); }
        Loaded = true;
    }

    private static void EnsureLoaded() { if (!Loaded) Load(); }

    private static void ValidateEntry(AssetEntry e)
    {
        if (string.IsNullOrEmpty(e.Key)) { Errors.Add("manifest 条目缺 key"); return; }
        if (_entries.ContainsKey(e.Key)) { Errors.Add($"manifest key 重复: {e.Key}"); return; }
        if (!Types.Contains(e.Type)) { Errors.Add($"manifest type 非法: {e.Key}({e.Type})"); return; }
        if (string.IsNullOrEmpty(e.Path)) { Errors.Add($"manifest 条目缺 path: {e.Key}"); return; }
        if (e.Path.StartsWith("/") || e.Path.Contains("..")) { Errors.Add($"manifest 路径非法（禁绝对/穿越）: {e.Key}({e.Path})"); return; }
        // 非 optional 登记项：文件/目录必须存在（可选缺失须显式标注 optional）
        if (!e.Optional)
        {
            string abs = ProjectSettings.GlobalizePath("res://" + e.Path);
            if (!File.Exists(abs) && !Directory.Exists(abs))
                Errors.Add($"素材缺失（非 optional）: {e.Key} → res://{e.Path}");
        }
    }

    private static void LoadByType(AssetEntry e)
    {
        switch (e.Type)
        {
            case "characters": LoadCharacters(e); break;
            case "npc_roles": LoadRoles(e); break;
            case "palette": LoadPalette(e); break;
        }
    }

    // ===== manifest 登记项解析 =====

    private static void LoadCharacters(AssetEntry e)
    {
        string file = ProjectSettings.GlobalizePath("res://" + e.Path);
        if (!File.Exists(file)) { Errors.Add($"人物清单缺失: {e.Path}"); return; }
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file), DocOpt);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) { Errors.Add("characters.json 顶层须为数组"); return; }
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (el.ValueKind != JsonValueKind.Object) { Errors.Add("characters 条目非对象"); continue; }
                // "//" 为条目内注释键（同 Data 表惯例）：反序列化默认忽略，不整条跳过
                var c = el.Deserialize<CharacterDef>(Opt);
                if (c == null) continue;
                if (string.IsNullOrEmpty(c.Id) || string.IsNullOrEmpty(c.Name))
                { Errors.Add($"人物条目空 id/name: {c.Id}"); continue; }
                if (_chars.ContainsKey(c.Id)) { Errors.Add($"人物 id 重复: {c.Id}"); continue; }
                if (c.Category is not ("general" or "monster" or "npc"))
                    Errors.Add($"人物 category 非法: {c.Id}({c.Category})");
                if (c.Kind is not ("qface" or "qmonster" or "qperson"))
                    Errors.Add($"人物 kind 非法: {c.Id}({c.Kind})");
                if (c.BodyCode is < 0 or > 0x3F) Errors.Add($"人物 bodyCode 越界: {c.Id}({c.BodyCode})");
                if (c.AccentCode is < 0 or > 0x3F) Errors.Add($"人物 accentCode 越界: {c.Id}({c.AccentCode})");
                if (c.Kind == "qface")
                {
                    if (c.FaceColor is < 0 or > 4) Errors.Add($"人物 faceColor 越界: {c.Id}({c.FaceColor})");
                    if (c.Hat is not ("scarf" or "crown" or "band")) Errors.Add($"人物 hat 非法: {c.Id}({c.Hat})");
                }
                // 位图预留位接入门：path 非空则该文件必须存在
                if (c.Path.Length > 0 && !File.Exists(ProjectSettings.GlobalizePath("res://" + c.Path)))
                    Errors.Add($"人物位图缺失: {c.Id} → {c.Path}");
                _chars[c.Id] = c;
            }
        }
        catch (Exception ex) { Errors.Add($"人物清单解析失败: {ex.Message}"); }
    }

    private static void LoadRoles(AssetEntry e)
    {
        string file = ProjectSettings.GlobalizePath("res://" + e.Path);
        if (!File.Exists(file)) { Errors.Add($"NPC 外观清单缺失: {e.Path}"); return; }
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file), DocOpt);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) { Errors.Add("npc_roles.json 顶层须为数组"); return; }
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (el.ValueKind != JsonValueKind.Object) { Errors.Add("npc_roles 条目非对象"); continue; }
                // "//" 为条目内注释键（同 Data 表惯例）：反序列化默认忽略，不整条跳过
                var r = el.Deserialize<NpcRoleDef>(Opt);
                if (r == null) continue;
                if (string.IsNullOrEmpty(r.Role)) { Errors.Add("NPC 外观条目空 role"); continue; }
                if (_roles.ContainsKey(r.Role)) { Errors.Add($"NPC 外观 role 重复: {r.Role}"); continue; }
                if (r.BodyCode is < 0 or > 0x3F) Errors.Add($"NPC 外观 bodyCode 越界: {r.Role}({r.BodyCode})");
                _roles[r.Role] = r;
            }
        }
        catch (Exception ex) { Errors.Add($"NPC 外观清单解析失败: {ex.Message}"); }
    }

    private static void LoadPalette(AssetEntry e)
    {
        string file = ProjectSettings.GlobalizePath("res://" + e.Path);
        if (!File.Exists(file)) { Errors.Add($"NES 色表缺失: {e.Path}"); return; }
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file), DocOpt);
            if (!doc.RootElement.TryGetProperty("raw", out var raw) || raw.ValueKind != JsonValueKind.Array)
            { Errors.Add("palette.json 缺 raw 数组"); return; }
            var table = new List<Color>();
            foreach (var c in raw.EnumerateArray())
            {
                if (c.ValueKind != JsonValueKind.Array || c.GetArrayLength() != 3)
                { Errors.Add("palette 色值须为 [r,g,b] 三元组"); return; }
                int r = c[0].GetInt32(), g = c[1].GetInt32(), b = c[2].GetInt32();
                if (r is < 0 or > 255 || g is < 0 or > 255 || b is < 0 or > 255)
                { Errors.Add("palette 通道越界 0-255"); return; }
                table.Add(new Color(r / 255f, g / 255f, b / 255f));
            }
            if (table.Count != 64) { Errors.Add($"palette 须 64 色，实得 {table.Count}"); return; }
            _palette = table.ToArray();
        }
        catch (Exception ex) { Errors.Add($"NES 色表解析失败: {ex.Message}"); }
    }

    // ===== 访问器 =====

    /// <summary>manifest key → res:// 路径（ResourceLoader 可直接用）。未登记 key 抛 KeyNotFoundException。</summary>
    public static string Path(string key)
    {
        EnsureLoaded();
        if (!_entries.TryGetValue(key, out var e))
            throw new KeyNotFoundException($"素材清单未登记 key: {key}");
        return "res://" + e.Path;
    }

    public static AssetEntry? Entry(string key) { EnsureLoaded(); return _entries.GetValueOrDefault(key); }

    public static CharacterDef? Character(string id) { EnsureLoaded(); return _chars.GetValueOrDefault(id); }

    public static NpcRoleDef? NpcRole(string role) { EnsureLoaded(); return _roles.GetValueOrDefault(role); }

    /// <summary>NES 色码（0x00-0x3F）→ 颜色。越界抛 ArgumentOutOfRangeException（同原 Pal.Nes 契约）。</summary>
    public static Color Nes(int code)
    {
        EnsureLoaded();
        if (_palette == null)
            throw new InvalidOperationException("NES 色表未加载（palette.json 缺失/损坏，见 Assets.Errors）");
        if (code < 0 || code > 0x3F) throw new ArgumentOutOfRangeException(nameof(code), $"NES 色码越界: {code}");
        return _palette[code];
    }

    /// <summary>地图 NPC 躯干主色：清单查表；未知 role 回落中灰 0x2D（同原 MapScene _ => 0x2D）。</summary>
    public static Color RoleBody(string role)
    {
        EnsureLoaded();
        var r = _roles.GetValueOrDefault(role);
        return Nes(r?.BodyCode ?? 0x2D);
    }

    /// <summary>地图 NPC 标签文本：清单 labelKey 空=无标签；未知 role=无标签（同原 RoleTag _ => ""）。</summary>
    public static string RoleLabel(string role)
    {
        EnsureLoaded();
        var r = _roles.GetValueOrDefault(role);
        if (r == null || r.LabelKey.Length == 0) return "";
        return T2.T(r.LabelKey);
    }
}