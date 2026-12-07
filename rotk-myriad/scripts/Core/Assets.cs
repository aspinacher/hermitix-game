using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace Wanxiang.Core;

/// <summary>
/// 素材清单注册表条目（manifest.json assets[]）：key=引用名，type=类别（白名单校验），
/// path=res:// 相对路径（禁 '..' 穿越），optional=允许缺失（字体回落链专用）。
/// CL-29：type 白名单增 "tiles"；image 类条目为美术贴图（缺失进 Assets.Missing 报告，不静默自绘）。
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
/// 人物素材条目（characters.json）：贴图驱动（CL-29 起不再有程序化配方）。
/// path=贴图相对路径（约定 assets/bodies/<id>.png，CL-56 起角色资产统一 140×140 全身立绘原生）。
/// category=general|monster|npc（语义分类，不影响渲染）。
/// </summary>
public sealed class CharacterDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "general";   // general | monster | npc
    public string Path { get; set; } = "";              // 贴图路径（assets/ 下，空=未登记=加载期违例）
    public string Weapon { get; set; } = "";            // CL-65：挂点兵器 id（空=不持械）；weapons/<weapon>.png 分层独立
    /// <summary>CL-65 rig：挂点兵器 id（空=不持械）。</summary>
    public bool HasWeapon => !string.IsNullOrEmpty(Weapon);
}

/// <summary>
/// 地图 NPC 外观条目（npc_roles.json）：role→标签文本键（空=无标签）+ 贴图路径（60×60 原生）。
/// </summary>
public sealed class NpcRoleDef
{
    public string Role { get; set; } = "";
    public string LabelKey { get; set; } = "";
    public string Path { get; set; } = "";
}

/// <summary>
/// 瓦片条目（tiles.json）：瓦片字符 → 贴图路径（60×60 原生=MapScene.Cell）
/// + blocked 通行属性（CL-30：true=阻断，地图通行判定唯一事实源；缺省 false=可走）
/// + group 款式族（CL-39 期二：宫殿镜像判据按族判对称，族内东西异字/异色=FC 同图异色组实证）。
/// </summary>
public sealed class TileDef
{
    public string Tile { get; set; } = "";
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public bool Blocked { get; set; }

    /// <summary>CL-39 期二镜像判据款式族：W 宫墙 / K 红毯 / P 汉白玉（26 汉字按 FC 色组拆字后族归类，数据化于 tiles.json）；空=ASCII 原字符自成一族。</summary>
    public string Group { get; set; } = "";

    /// <summary>CL-145 ROM 键（"1A/g2" = tile 值 + 色组）：由 Path 的 fcTile_XX_gN.png 文件名推导，用于与 ROM 快照逐格比对。</summary>
    public string RomKey
    {
        get
        {
            var f = System.IO.Path.GetFileNameWithoutExtension(Path);   // fcTile_1A_g2
            if (f == null || !f.StartsWith("fcTile_")) return "";
            var parts = f.Substring(7).Split('_');   // ["1A","g2"]
            if (parts.Length != 2 || parts[1].Length != 2) return "";
            return parts[0] + "/" + parts[1];
        }
    }

    /// <summary>CL-158 色组（NES 调色板组号 0-3）：tiles.json 显式登记，与 Path 中的 _gN 交叉校验。
    /// 这是「同一瓦片值 × 异色组」的显式配置维度——地图据此表达颜色，不再靠字符隐式绑定。</summary>
    public int Palette { get; set; } = -1;

    /// <summary>CL-158 瓦片值（FC CHR 索引的十六进制，如 "80"）：与 Palette 共同构成贴图定位键。</summary>
    public string TileValue { get; set; } = "";

    /// <summary>CL-158 地形语义（water/forest/mountain/wall/""）：取代代码里的 '~'/'T'/'^' 字符字面量判定。</summary>
    public string Terrain { get; set; } = "";
}

/// <summary>
/// 素材管理模块（CL-24 建 / CL-29 贴图化）：全游戏素材引用的唯一事实源。
///
/// 职责：
/// 1. 统一注册表——data/assets/manifest.json 登记所有素材/清单文件（key→res:// 路径、type 白名单、
///    optional 缺失许可）；代码侧一律经本模块解析路径与加载贴图，**不再硬编码 res:// 路径，
///    也不在运行时绘制/拼凑/生成素材**（程序化自绘已于 CL-29 移除）。
/// 2. 子清单加载——characters.json（人物贴图）/ npc_roles.json（NPC 外观）/ tiles.json（瓦片）/ palette.json（NES 64 色）。
/// 3. 加载期校验（Errors）——key 唯一/type 白名单/路径无穿越/非 optional 数据文件存在/清单结构合法；
///    **美术贴图缺失不算违例**：统一记入 <see cref="Missing"/> 清单（启动打印 + selftest 核对 +
///    docs/素材需求清单.md 权威列表），由美术侧按清单落盘后自动消隐。
///
/// 访问器（Path/Character/NpcRole/Tile/Nes/RoleLabel）均懒加载自足；贴图统一经
/// <see cref="Texture"/> 加载并缓存，缺失返回 null（同时记入 Missing，幂等）。
/// </summary>
public static class Assets
{
    public static List<string> Errors { get; } = new();

    /// <summary>已登记引用的美术贴图中磁盘缺失的 res:// 路径（启动即打印，落盘后自动消隐）。</summary>
    public static List<string> Missing { get; } = new();

    public static bool Loaded { get; private set; }

    private static Dictionary<string, AssetEntry> _entries = new();
    private static Dictionary<string, CharacterDef> _chars = new();
    private static Dictionary<string, NpcRoleDef> _roles = new();
    private static Dictionary<char, TileDef> _tiles = new();
    private static Color[]? _palette;

    /// <summary>全部已登记美术贴图引用（characters/npc_roles/tiles + manifest image 类）的 res:// 路径。</summary>
    public static List<string> ReferencedArtPaths { get; } = new();

    private static readonly Dictionary<string, Texture2D?> _texCache = new();

    private static readonly JsonSerializerOptions Opt = new()
    { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };
    private static readonly JsonDocumentOptions DocOpt = new()
    { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    // type 白名单（image/audio/animation 为位图/音频/动画接入预留；tiles=瓦片贴图清单；rules=游戏规则配置）
    private static readonly HashSet<string> Types = new()
    {
        "font", "text", "icon", "image", "audio", "animation",
        "data", "characters", "npc_roles", "tiles", "palette", "rules",
    };

    /// <summary>显式加载（Main._Ready 启动即调，错误立即 surfaced）；幂等。</summary>
    public static void Load()
    {
        if (Loaded) return;
        Errors.Clear();
        Missing.Clear();
        ReferencedArtPaths.Clear();
        _texCache.Clear();
        _entries = new Dictionary<string, AssetEntry>();
        _chars = new Dictionary<string, CharacterDef>();
        _roles = new Dictionary<string, NpcRoleDef>();
        _tiles = new Dictionary<char, TileDef>();
        _palette = null;

        string manifestFile = "res://data/assets/manifest.json";   // CL-53：res:// 直读（Io 层），勿回退裸盘 System.IO
        if (!Io.FileExists(manifestFile))
        {
            Errors.Add("素材注册表缺失: res://data/assets/manifest.json");
            Loaded = true;
            return;
        }
        try
        {
            using var doc = JsonDocument.Parse(Io.ReadAllText(manifestFile), DocOpt);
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
        // 数据/代码资源（font/text/icon/data/palette/rules/characters/npc_roles/tiles）：非 optional 必须存在（可选缺失须显式标注）
        if (e.Type is "font" or "text" or "icon" or "data" or "palette" or "rules" or "characters" or "npc_roles" or "tiles")
        {
            if (!e.Optional)
            {
                if (!Io.AnyExists("res://" + e.Path))
                    Errors.Add($"素材缺失（非 optional）: {e.Key} → res://{e.Path}");
            }
        }
        else
        {
            // 美术类（image/audio/animation）：缺失记入 Missing 报告（docs/素材需求清单.md），不算违例
            // CL-54：art=导入型资源，存在性检查须用导入感知通道 ResourceLoader.Exists——
            // 裸盘 IO.FileExists 在编辑器有效但导出 pck 内失效（FileAccess 不见导入型资源，
            // 会全量误报缺失：编辑器 artReport=0 vs 导出 artReport=126 实证）。
            string res = "res://" + e.Path;
            if (!ResourceLoader.Exists(res))
                AddMissing(res);
            else ReferencedArtPaths.Add(res);
        }
    }

    private static void LoadByType(AssetEntry e)
    {
        switch (e.Type)
        {
            case "characters": LoadCharacters(e); break;
            case "npc_roles": LoadRoles(e); break;
            case "tiles": LoadTiles(e); break;
            case "palette": LoadPalette(e); break;
        }
    }

    // ===== manifest 登记项解析 =====

    private static void LoadCharacters(AssetEntry e)
    {
        string file = "res://" + e.Path;
        if (!Io.FileExists(file)) { Errors.Add($"人物清单缺失: {e.Path}"); return; }
        try
        {
            using var doc = JsonDocument.Parse(Io.ReadAllText(file), DocOpt);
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
                RegisterArtPath(c.Path, $"人物 {c.Id}", mustAssetsDir: true);
                _chars[c.Id] = c;
            }
        }
        catch (Exception ex) { Errors.Add($"人物清单解析失败: {ex.Message}"); }
    }

    private static void LoadRoles(AssetEntry e)
    {
        string file = "res://" + e.Path;
        if (!Io.FileExists(file)) { Errors.Add($"NPC 外观清单缺失: {e.Path}"); return; }
        try
        {
            using var doc = JsonDocument.Parse(Io.ReadAllText(file), DocOpt);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) { Errors.Add("npc_roles.json 顶层须为数组"); return; }
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (el.ValueKind != JsonValueKind.Object) { Errors.Add("NPC 外观条目非对象"); continue; }
                // "//" 为条目内注释键（同 Data 表惯例）：反序列化默认忽略，不整条跳过
                var r = el.Deserialize<NpcRoleDef>(Opt);
                if (r == null) continue;
                if (string.IsNullOrEmpty(r.Role)) { Errors.Add("NPC 外观条目空 role"); continue; }
                if (_roles.ContainsKey(r.Role)) { Errors.Add($"NPC 外观 role 重复: {r.Role}"); continue; }
                RegisterArtPath(r.Path, $"NPC 外观 {r.Role}", mustAssetsDir: true);
                _roles[r.Role] = r;
            }
        }
        catch (Exception ex) { Errors.Add($"NPC 外观清单解析失败: {ex.Message}"); }
    }

    private static void LoadTiles(AssetEntry e)
    {
        string file = "res://" + e.Path;
        if (!Io.FileExists(file)) { Errors.Add($"瓦片清单缺失: {e.Path}"); return; }
        try
        {
            using var doc = JsonDocument.Parse(Io.ReadAllText(file), DocOpt);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) { Errors.Add("tiles.json 顶层须为数组"); return; }
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (el.ValueKind != JsonValueKind.Object) { Errors.Add("瓦片条目非对象"); continue; }
                // "//" 为条目内注释键（同 Data 表惯例）：反序列化默认忽略，不整条跳过
                var t = el.Deserialize<TileDef>(Opt);
                if (t == null) continue;
                if (string.IsNullOrEmpty(t.Tile) || t.Tile.Length != 1) { Errors.Add($"瓦片条目须单字符: {t.Tile}"); continue; }
                if (_tiles.ContainsKey(t.Tile[0])) { Errors.Add($"瓦片字符重复: {t.Tile}"); continue; }
                RegisterArtPath(t.Path, $"瓦片 '{t.Tile}'", mustAssetsDir: true);
                // CL-158：palette 必须与 Path 的 _gN 一致（配置与素材不得脱节）；非 fcTile 构件（场景层）登记 -1。
                if (t.Palette < 0)
                {
                    if (t.Path.Contains("fcTile_")) Errors.Add($"瓦片 '{t.Tile}' 缺 palette 登记（须与 fcTile_XX_gN 的 N 一致）");
                }
                else if (t.Palette > 3)
                {
                    Errors.Add($"瓦片 '{t.Tile}' 色组越界: {t.Palette}（须 0-3）");
                }
                else
                {
                    var key = t.TileValue + "/g" + t.Palette;
                    var romKey = t.RomKey;
                    if (romKey.Length > 0 && romKey != key)
                        Errors.Add($"瓦片 '{t.Tile}' 登记与素材不一致: 登记 {key} vs 素材 {romKey}");
                }
                _tiles[t.Tile[0]] = t;
            }
        }
        catch (Exception ex) { Errors.Add($"瓦片清单解析失败: {ex.Message}"); }
    }

    private static void LoadPalette(AssetEntry e)
    {
        string file = "res://" + e.Path;
        if (!Io.FileExists(file)) { Errors.Add("NES 色表缺失: " + e.Path); return; }
        try
        {
            using var doc = JsonDocument.Parse(Io.ReadAllText(file), DocOpt);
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

    /// <summary>美术贴图引用登记：路径约定 assets/ 下；在盘→引用集，缺失→Missing 报告（幂等去重）。</summary>
    private static void RegisterArtPath(string path, string what, bool mustAssetsDir)
    {
        // CL-148：空 path 是合法终态——表示该条目暂用 ROM 瓦片+文字标签，无独立贴图。
        // AI 生图残留已全部删除，不保留兼容层；此处只是「无贴图」而非「清单缺项」。
        if (string.IsNullOrEmpty(path)) return;
        if (path.StartsWith("/") || path.Contains(".."))
        { Errors.Add($"{what} 贴图路径非法（禁绝对/穿越）: {path}"); return; }
        if (mustAssetsDir && !path.StartsWith("assets/"))
        { Errors.Add($"{what} 贴图路径须位于 assets/ 目录（替换便利约定）: {path}"); return; }
        // CL-54：art=导入型资源，存在性检查须用导入感知通道 ResourceLoader.Exists
        // （与 Texture() 同一通道；Io.FileExists 对导出 pck 内导入型资源失效，见上注）。
        // 纯数据文件（.json/.ttf）不经导入系统，仍走 Io.FileExists。
        string res = Res(path);
        if (ResourceLoader.Exists(res))
        {
            if (!ReferencedArtPaths.Contains(res)) ReferencedArtPaths.Add(res);
        }
        else AddMissing(res);
    }

    private static void AddMissing(string resPath)
    {
        if (!Missing.Contains(resPath)) Missing.Add(resPath);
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

    public static TileDef? Tile(char tile) { EnsureLoaded(); return _tiles.GetValueOrDefault(tile); }

    /// <summary>CL-158 全部瓦片登记（只读快照）：自检遍历配置用。</summary>
    public static IReadOnlyList<TileDef> AllTiles()
    {
        EnsureLoaded();
        var list = new List<TileDef>(_tiles.Values);
        return list;
    }

    /// <summary>CL-158 按（瓦片值 + 色组）取瓦片登记——地图双维网格的查表入口。
    /// 同一瓦片值在不同色组下是不同贴图，故必须带色组一起定位。未登记返回 null。</summary>
    public static TileDef? TileByValuePal(string tileValue, int palette)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(tileValue)) return null;
        foreach (var t in _tiles.Values)
            if (t.TileValue == tileValue && t.Palette == palette) return t;
        return null;
    }

    /// <summary>CL-158 瓦片地形语义（water/forest/mountain/plain/""）：取代代码里的 '~'/'T'/'^' 字面量。</summary>
    public static string TileTerrain(string tileValue, int palette)
    {
        var t = TileByValuePal(tileValue, palette);
        return t?.Terrain ?? "";
    }

    /// <summary>CL-158 地图字符 → 地形语义（water/forest/mountain/plain/""）。</summary>
    public static string TerrainOf(char tile)
    {
        var t = Tile(tile);
        return t?.Terrain ?? "";
    }

    /// <summary>CL-158 地图某格的地形语义（界外=空）。</summary>
    public static string TerrainAt(MapDef map, int x, int y)
    {
        if (y < 0 || y >= map.Tiles.Count || x < 0 || x >= map.Tiles[y].Length) return "";
        return TerrainOf(map.Tiles[y][x]);
    }

    /// <summary>
    /// 瓦片通行判定（CL-30：tiles.json blocked 字段驱动）：未登记字符=阻断
    /// （地图瓦片字符死链由 Data.Validate 拦，此处为运行期兜底，二者同一语义）。
    /// </summary>
    public static bool TileBlocked(char tile)
    {
        EnsureLoaded();
        var t = _tiles.GetValueOrDefault(tile);
        return t == null || t.Blocked;
    }

    /// <summary>NES 色码（0x00-0x3F）→ 颜色。越界抛 ArgumentOutOfRangeException（同原 Pal.Nes 契约）。</summary>
    public static Color Nes(int code)
    {
        EnsureLoaded();
        if (_palette == null)
            throw new InvalidOperationException("NES 色表未加载（palette.json 缺失/损坏，见 Assets.Errors）");
        if (code < 0 || code > 0x3F) throw new ArgumentOutOfRangeException(nameof(code), $"NES 色码越界: {code}");
        return _palette[code];
    }

    /// <summary>地图 NPC 标签文本：清单 labelKey 空=无标签；未知 role=无标签（同旧 RoleTag _ => ""）。</summary>
    public static string RoleLabel(string role)
    {
        EnsureLoaded();
        var r = _roles.GetValueOrDefault(role);
        if (r == null || r.LabelKey.Length == 0) return "";
        return T2.T(r.LabelKey);
    }

    // ===== 贴图加载（唯一入口：只加载、显示由场景负责；缺失返回 null 且记入 Missing）=====

    /// <summary>相对路径 → res:// 路径。</summary>
    public static string Res(string relPath) => "res://" + relPath;

    /// <summary>
    /// 贴图加载（缓存）。文件缺失/加载失败返回 null 并记入 <see cref="Missing"/>（幂等）——
    /// 调用方据此跳过绘制；**禁止以代码自绘替代**（缺失资产见 docs/素材需求清单.md）。
    /// </summary>
    public static Texture2D? Texture(string resPath)
    {
        EnsureLoaded();
        if (_texCache.TryGetValue(resPath, out var cached)) return cached;
        Texture2D? tex = null;
        try
        {
            if (ResourceLoader.Exists(resPath)) tex = ResourceLoader.Load<Texture2D>(resPath);
        }
        catch (Exception) { tex = null; }
        if (tex == null) AddMissing(resPath);
        _texCache[resPath] = tex;
        return tex;
    }

    /// <summary>
    /// CL-125：宫殿 ROM 实景原图（palace ref 截图直用=原作图，tile 网格仅承担碰撞/逻辑）。
    /// </summary>
    /// <summary>启动期缺失报告（Main._Ready 调）：逐条 GD.PrintErr，便于日志与 CI 捕获。</summary>
    public static void ReportMissing()
    {
        EnsureLoaded();
        foreach (var p in Missing)
            GD.PrintErr($"[ASSET] 素材缺失（按 docs/素材需求清单.md 落盘后消隐）: {p}");
        if (Missing.Count > 0)
            GD.PrintErr($"[ASSET] 缺失合计 {Missing.Count} 个贴图；清单与规格见 docs/素材需求清单.md");
    }
}