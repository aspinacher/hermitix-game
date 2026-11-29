using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using Tstd.Core;
using Godot;

namespace Tstd.Systems;

/// <summary>
/// 生成管理系统（G1~G4 产物注册表）：Add* 入清单 + Id 流水 + 校验 + 持久化 + 合并 + 指纹。
/// Id 口径：gen_ch_/gen_wp_/gen_ar_/gen_ac_/gen_cs_/gen_mt_/gen_mp_/gen_bd_/gen_pr_/gen_tw_ + 4 位流水
/// （D4，从 0001 起，按各自前缀独立计数；LoadAll 后推进到已装载最大序号，防继续 Add 撞 Id）。
/// 重名口径：takenNames=原版（db 武将∪道具名）∪本管理器已生成名（角色∪物品清单并集，跨类防撞）。
/// 校验口径：ValidateMap 镜像 Data.Validate（行列/字符合法/阻挡常量逐字符复制，防漂移），
/// 引用存在性扩展到本清单（生成武将/生成物品/生成地图）；非世界图加 POI 连通性——
/// 站在阻挡格上的 POI 不参与判定（BFS 无法覆盖阻挡格；原版 cave1 墙面浮雕 hs_guanYu(3,2) 即此口径）。
/// 确定性：AddXxx 全部随机走传入 GenRng（同 seed 同产物、指纹一致）；失败重试的换种子亦取自传入 rng。
/// 持久化：SaveAll/LoadAll 五文件 JSON（characters/items/mounts/maps/buildings_props）；
/// 路径以 res:// 或 user:// 开头走 Godot.FileAccess（仅此兜底），其余走 System.IO。
/// </summary>
public class GenManager
{
    public List<GeneralDef> Characters { get; } = new();
    public List<ItemDef> Items { get; } = new();   // 全部物品（含坐骑，同一份 ItemDef 对象）
    public List<MapDef> Maps { get; } = new();
    public List<BuildingGen.BuildingDef> Buildings { get; } = new();
    public List<BuildingGen.PropDef> Props { get; } = new();

    // Id 前缀（各自独立流水）
    private const string PfxCharacter = "gen_ch_";
    private const string PfxWeapon = "gen_wp_";
    private const string PfxArmor = "gen_ar_";
    private const string PfxAccessory = "gen_ac_";
    private const string PfxConsume = "gen_cs_";
    private const string PfxMount = "gen_mt_";
    private const string PfxMap = "gen_mp_";
    private const string PfxBuilding = "gen_bd_";
    private const string PfxProp = "gen_pr_";
    private const string PfxTown = "gen_tw_";   // G4 城镇

    /// 流水号：prefix → 已用最大序号；NextId 取 +1。
    private readonly Dictionary<string, int> _serial = new();

    /// 落盘序列化口径（SaveAll 用；Fingerprints 另用默认 options，见其注释）。
    private static readonly JsonSerializerOptions GenJsonOpt = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // ===== Id 流水 =====

    /// 取下一流水 Id：prefix + D4（从 0001 起）。
    private string NextId(string prefix)
    {
        int n = _serial.TryGetValue(prefix, out var used) ? used + 1 : 1;
        _serial[prefix] = n;
        return prefix + n.ToString("D4");
    }

    /// 从 rng 抽新种子。上界取 int.MaxValue-1：Range 内部是 Next(min, max+1)，
    /// max=int.MaxValue 时 max+1 回绕成 int.MinValue，会退化为常数种子（重试全同布局）。
    private static int Reseed(GenRng rng) => rng.Range(int.MinValue, int.MaxValue - 1);

    // ===== 添加 =====

    /// 生成角色入库。失败（名字空间耗尽）用 rng 换种子重试 1 次，仍失败返回 null。
    public GeneralDef? AddCharacter(Data db, GenRng rng, CharacterGen.Options opt)
    {
        var taken = TakenNames(db);
        string id = NextId(PfxCharacter);
        var def = CharacterGen.Create(rng, id, opt, taken);
        if (def == null)
            def = CharacterGen.Create(new GenRng(Reseed(rng)), id, opt, taken);
        if (def == null) return null;
        Characters.Add(def);
        return def;
    }

    /// 生成装备/道具入库（Id 前缀按 kind：Weapon=wp / Armor=ar / Accessory=ac / Consume=cs）。
    /// 失败重试口径同 AddCharacter。
    public ItemDef? AddItem(Data db, GenRng rng, ItemGen.Kind kind, int tier, string exclusiveFor = "")
    {
        string prefix = kind switch
        {
            ItemGen.Kind.Weapon => PfxWeapon,
            ItemGen.Kind.Armor => PfxArmor,
            ItemGen.Kind.Accessory => PfxAccessory,
            _ => PfxConsume,
        };
        var taken = TakenNames(db);
        string id = NextId(prefix);
        var opt = new ItemGen.Options { Kind = kind, Tier = tier, ExclusiveFor = exclusiveFor };
        var def = ItemGen.Create(rng, id, opt, taken);
        if (def == null)
            def = ItemGen.Create(new GenRng(Reseed(rng)), id, opt, taken);
        if (def == null) return null;
        Items.Add(def);
        return def;
    }

    /// 生成坐骑入库（ItemDef Type=mount，与装备同一份对象进 Items 清单）。失败重试口径同 AddCharacter。
    public ItemDef? AddMount(Data db, GenRng rng, int tier)
    {
        var taken = TakenNames(db);
        string id = NextId(PfxMount);
        var opt = new MountGen.Options { Tier = tier };
        var def = MountGen.Create(rng, id, opt, taken);
        if (def == null)
            def = MountGen.Create(new GenRng(Reseed(rng)), id, opt, taken);
        if (def == null) return null;
        Items.Add(def);
        return def;
    }

    /// 生成秘境地图入库。MapGen 失败（不连通/房间不足等）换子种子重试，最多 8 次，全失败抛 GenException。
    public MapDef AddMap(Data db, GenRng rng, string name, MapGen.Options opt)
    {
        string id = NextId(PfxMap);
        for (int attempt = 0; attempt < 8; attempt++)
        {
            try
            {
                var map = MapGen.Create(new GenRng(Reseed(rng)), id, name, opt, db);
                Maps.Add(map);
                return map;
            }
            catch (MapGen.GenException)
            {
                continue;
            }
        }
        throw new MapGen.GenException("AddMap 重试耗尽");
    }

    /// 取下一个空闲角色 Id（gen_ch_ 流水·导入用；推进 serial 防与 AddCharacter 相撞）。
    public string NextFreeCharacterId() => NextId(PfxCharacter);

    /// 取下一个空闲地图 Id（gen_mp_ 流水·手绘地图编辑器用；推进 serial 防与 AddMap 相撞）。
    public string NextFreeMapId() => NextId(PfxMap);

    /// G4：生成城镇入库（Id=gen_tw_NNNN；进 Maps 清单统一校验/合并/持久化；城镇识别=Id 前缀 gen_tw_）。
    /// TownGen 失败（不连通/落位冲突）换子种子重试，最多 8 次，全失败抛 TownGen.GenException。
    public MapDef AddTown(Data db, GenRng rng, string name)
    {
        string id = NextId(PfxTown);
        for (int attempt = 0; attempt < 8; attempt++)
        {
            try
            {
                var map = TownGen.Create(new GenRng(Reseed(rng)), id, name, db);
                Maps.Add(map);
                return map;
            }
            catch (TownGen.GenException)
            {
                continue;
            }
        }
        throw new TownGen.GenException("AddTown 重试耗尽");
    }
    /// 生成建筑入库。kindKey ∈ BuildingGen.KindSpec（palace/shop/inn/blacksmith/depot/office/house/watchtower）。
    public BuildingGen.BuildingDef AddBuilding(GenRng rng, string kindKey, string? name = null)
    {
        var b = BuildingGen.Create(rng, NextId(PfxBuilding), kindKey, name);
        Buildings.Add(b);
        return b;
    }

    /// 生成场景道具入库。kindKey ∈ BuildingGen.PropKinds()（未知 kind 回落 rock，不抛）。
    public BuildingGen.PropDef AddProp(GenRng rng, string kindKey)
    {
        var p = BuildingGen.CreateProp(rng, NextId(PfxProp), kindKey);
        Props.Add(p);
        return p;
    }

    // ===== 删除（万相图鉴管理用：从清单∪查表∪世界图入口三处清理） =====

    /// 删除生成武将（清单∪Db 查表）。返回是否删除了至少一条。
    public bool RemoveCharacter(Data db, string id)
    {
        int n = Characters.RemoveAll(c => c.Id == id);
        db.Generals.Remove(id);
        return n > 0;
    }

    /// 删除生成物品/坐骑（清单∪Db 查表）。
    public bool RemoveItem(Data db, string id)
    {
        int n = Items.RemoveAll(i => i.Id == id);
        db.Items.Remove(id);
        return n > 0;
    }

    /// 删除生成地图（清单∪Db 查表∪世界图指向它的出口——秘境石碑/路牌留存不入库，仅指路文案失效）。
    public bool RemoveMap(Data db, string id)
    {
        int n = Maps.RemoveAll(m => m.Id == id);
        db.Maps.Remove(id);
        foreach (var w in db.Maps.Values)
            w.Exits.RemoveAll(e => e.ToMap == id);
        return n > 0;
    }

    /// 删除生成建筑（目录级，仅清单）。
    public bool RemoveBuilding(string id) => Buildings.RemoveAll(b => b.Id == id) > 0;

    /// 删除生成陈设（目录级，仅清单）。
    public bool RemoveProp(string id) => Props.RemoveAll(p => p.Id == id) > 0;

    // ===== 占用名/占用图 Id =====

    /// 原版占用名：db 武将名∪道具名（忽略空串）。
    public static ISet<string> BuildTakenNames(Data db)
    {
        var set = new HashSet<string>();
        foreach (var g in db.Generals.Values)
            if (g.Name.Length > 0) set.Add(g.Name);
        foreach (var it in db.Items.Values)
            if (it.Name.Length > 0) set.Add(it.Name);
        return set;
    }

    /// 原版占用地图 Id 集。
    public static ISet<string> BuildTakenMapIds(Data db) => new HashSet<string>(db.Maps.Keys);

    /// Add* 用的占用名：BuildTakenNames(db) ∪ 本管理器已生成名（角色∪物品并集，跨类防撞）。
    private ISet<string> TakenNames(Data db)
    {
        var taken = BuildTakenNames(db);
        foreach (var g in Characters) taken.Add(g.Name);
        foreach (var it in Items) taken.Add(it.Name);
        return taken;
    }

    // ===== 校验（镜像 Data.Validate；字符合法/阻挡常量逐字符复制，防漂移） =====

    /// 逐字符复制自 Data.InBounds（x 以实际行长为界）。
    private static bool InBounds(MapDef m, int x, int y) =>
        x >= 0 && y >= 0 && x < m.W && y < m.H && y < m.Tiles.Count && x < m.Tiles[y].Length;

    /// 逐字符复制自 Data.BlockedTile（勿改动字符内容）。
    private static bool Blocked(MapDef m, char c) =>
        m.IsWorld ? (c == 'm' || c == 'w') : (c == '#' || c == 'W' || "TCKBXZGYLSsPpVvHhRr".Contains(c));

    /// 校验单张地图（生成图∪原版图通用）。返回错误描述列表（前缀含地图 Id），空=通过。
    /// 规则镜像 Data.Validate：行列/字符合法、NPC 越界/阻挡格/重叠、触发器越界/缺 Flag、
    /// JoinIds 引用（存在∪非敌将，NPC 与触发器同查）、出口越界/目标图/落点、遭遇率 1..100 与敌将引用；另加：触发器 Flag 本图去重、
    /// GiveItems 引用存在性、非世界图 POI 连通性（自 Exits[0] BFS，阻挡格上的 POI 不参与判定）；
    /// 引用存在性扩展：武将=原版∪本清单 Characters，物品=原版∪本清单 Items，地图=原版∪本清单 Maps。
    public List<string> ValidateMap(MapDef map, Data db)
    {
        var errors = new List<string>();
        string head = "地图[" + map.Id + "] ";

        if (map.Tiles.Count != map.H)
            errors.Add(head + "行数 " + map.Tiles.Count + " != H " + map.H);
        for (int y = 0; y < map.Tiles.Count; y++)
        {
            string row = map.Tiles[y];
            if (row.Length != map.W)
                errors.Add(head + "第 " + y + " 行长度 " + row.Length + " != W " + map.W);
            string legal = map.IsWorld ? ",.fmwTbC" : "#.DWTCKBXZGYLSsPpVvHhRr";   // 逐字符复制自 Data.LegalChars
            foreach (char c in row)
                if (!legal.Contains(c))
                {
                    errors.Add(head + "第 " + y + " 行存在非法字符: " + c);
                    break;
                }
        }

        foreach (var e in map.Exits)
        {
            if (!InBounds(map, e.X, e.Y)) { errors.Add(head + "出口越界 " + e.X + "," + e.Y); continue; }
            var to = db.GetMap(e.ToMap) ?? Maps.FirstOrDefault(mm => mm.Id == e.ToMap);
            if (to == null) { errors.Add(head + "出口指向不存在的地图: " + e.ToMap); continue; }
            if (!InBounds(to, e.ToX, e.ToY) || !Data.Walkable(to, to.Tiles[e.ToY][e.ToX]))
                errors.Add(head + "出口落点不可走: " + e.ToMap + " " + e.ToX + "," + e.ToY);
        }

        var npcCells = new HashSet<string>();
        foreach (var n in map.Npcs)
        {
            if (!InBounds(map, n.X, n.Y)) { errors.Add(head + "NPC 越界: " + n.Name); continue; }
            if (Blocked(map, map.Tiles[n.Y][n.X]))
                errors.Add(head + "NPC 站在阻挡格: " + n.Name);
            if (!npcCells.Add(n.X + "," + n.Y))
                errors.Add(head + "NPC 重叠于 " + n.X + "," + n.Y);
            CheckJoinIds(head + "NPC[" + n.Name + "] ", n.JoinIds, db, errors);   // 镜像 Data.Validate：JoinIds 校验
        }

        var flags = new HashSet<string>();
        foreach (var t in map.Triggers)
        {
            if (!InBounds(map, t.X, t.Y)) { errors.Add(head + "触发器越界"); continue; }
            if (string.IsNullOrEmpty(t.Flag))
                errors.Add(head + "触发器缺 Flag");
            else if (!flags.Add(t.Flag))
                errors.Add(head + "触发器 Flag 本图重复: " + t.Flag);
            if (t.Battle != null)
                foreach (var en in t.Battle.Enemies)
                    if (!GeneralExists(db, en))
                        errors.Add(head + "固定战引用不存在武将: " + en);
            CheckJoinIds(head + "触发器[" + t.Flag + "] ", t.JoinIds, db, errors);   // 镜像 Data.Validate：JoinIds 校验
            if (t.GiveItems != null)
                foreach (var gi in t.GiveItems)
                    CheckGiveItem(head, gi, db, errors);
        }

        foreach (var enc in map.Encounters)
        {
            if (enc.Rate < 1 || enc.Rate > 100)
                errors.Add(head + "遭遇率越界: " + enc.Name);
            foreach (var en in enc.Enemies)
                if (!GeneralExists(db, en))
                    errors.Add(head + "遭遇引用不存在武将: " + en);
        }

        // 非世界图连通性：从 Exits[0] 沿可走格（'.'/'D'，MapGen.Connected 口径）BFS，
        // 须覆盖全部 NPC/触发器/出口格；站在阻挡格上的 POI 不参与判定（原版 cave1 墙面浮雕口径）。
        if (!map.IsWorld && map.Exits.Count > 0 && map.W > 0 && map.Tiles.Count > 0)
        {
            var start = map.Exits[0];
            if (InBounds(map, start.X, start.Y))
            {
                int h = map.Tiles.Count;
                var grid = new char[map.W, h];
                for (int y = 0; y < h; y++)
                {
                    string row = map.Tiles[y];
                    for (int x = 0; x < map.W; x++)
                        grid[x, y] = x < row.Length ? row[x] : '#';   // 短行补墙（行长错误已另行上报）
                }
                var poi = new List<(int x, int y)>();
                void AddPoi(int x, int y)
                {
                    if (!InBounds(map, x, y)) return;
                    if (Blocked(map, map.Tiles[y][x])) return;
                    poi.Add((x, y));
                }
                foreach (var n in map.Npcs) AddPoi(n.X, n.Y);
                foreach (var t in map.Triggers) AddPoi(t.X, t.Y);
                foreach (var e in map.Exits) AddPoi(e.X, e.Y);
                if (!MapGen.Connected(grid, map.W, h, start.X, start.Y, poi))
                    errors.Add(head + "POI 不连通（自出口 BFS 无法覆盖全部 NPC/触发器/出口）");
            }
        }

        return errors;
    }

    /// 聚合校验全部生成地图。
    public List<string> ValidateAll(Data db)
    {
        var errors = new List<string>();
        foreach (var m in Maps)
            errors.AddRange(ValidateMap(m, db));
        return errors;
    }

    /// 武将引用存在：原版 db ∪ 本清单 Characters。
    private bool GeneralExists(Data db, string id) =>
        db.GetGeneral(id) != null || Characters.Any(c => c.Id == id);

    /// 物品引用存在：原版 db ∪ 本清单 Items。
    private bool ItemExists(Data db, string id) =>
        db.GetItem(id) != null || Items.Any(i => i.Id == id);

    /// GiveItems 条目形如 "itemId:count"（也可无冒号）——拆 Id 后校验存在性。
    private void CheckGiveItem(string head, string entry, Data db, List<string> errors)
    {
        if (string.IsNullOrEmpty(entry))
        {
            errors.Add(head + "GiveItems 存在空条目");
            return;
        }
        int colon = entry.IndexOf(':');
        string id = colon >= 0 ? entry.Substring(0, colon) : entry;
        if (!ItemExists(db, id))
            errors.Add(head + "GiveItems 引用不存在物品: " + id + "（条目 " + entry + "）");
    }

    /// JoinIds 镜像 Data.CheckJoinIds：武将须存在（原版∪本清单，GeneralExists 口径），敌将不可直接加入。
    private void CheckJoinIds(string head, List<string>? joinIds, Data db, List<string> errors)
    {
        if (joinIds == null) return;
        foreach (var id in joinIds)
        {
            if (!GeneralExists(db, id)) { errors.Add(head + "加入不存在的武将: " + id); continue; }
            var def = db.GetGeneral(id) ?? Characters.First(c => c.Id == id);
            if (def.Enemy) errors.Add(head + "敌将不可直接加入: " + id);
        }
    }
    // ===== 持久化 =====

    /// 落盘 5 文件到 dir（绝对路径；res:// user:// 走 FileAccess）。任一文件写失败返回 false。
    public bool SaveAll(string dir)
    {
        try
        {
            if (IsGodotPath(dir)) Godot.DirAccess.MakeDirRecursiveAbsolute(dir);   // user:// 需显式建目录（FileAccess 不建父目录）
            else System.IO.Directory.CreateDirectory(dir);
            if (!WriteTextAny(JoinPath(dir, "characters_gen.json"), JsonSerializer.Serialize(Characters, GenJsonOpt))) return false;
            if (!WriteTextAny(JoinPath(dir, "items_gen.json"), JsonSerializer.Serialize(Items, GenJsonOpt))) return false;
            if (!WriteTextAny(JoinPath(dir, "mounts_gen.json"), JsonSerializer.Serialize(Items.Where(i => i.Type == "mount").ToList(), GenJsonOpt))) return false;
            if (!WriteTextAny(JoinPath(dir, "maps_gen.json"), JsonSerializer.Serialize(Maps, GenJsonOpt))) return false;
            var bundle = new { Buildings, Props };
            if (!WriteTextAny(JoinPath(dir, "buildings_props_gen.json"), JsonSerializer.Serialize(bundle, GenJsonOpt))) return false;
            return true;
        }
        catch (System.Exception)
        {
            return false;
        }
    }

    /// 读回 5 文件重建清单（clear=true 先清空——常规装载；clear=false 追加装载——工坊 user://gen 分层找回）。
    /// 文件缺失/解析失败容忍跳过；全部不可装载返回 false。
    /// mounts_gen.json 是 Items 的坐骑子集视图（Items 已含坐骑），仅计入存在性，不重复装载。
    public bool LoadAll(string dir, bool clear = true)
    {
        if (clear)
        {
            Characters.Clear();
            Items.Clear();
            Maps.Clear();
            Buildings.Clear();
            Props.Clear();
        }

        int loaded = 0;

        string text = ReadTextAny(JoinPath(dir, "characters_gen.json"));
        if (text.Length > 0)
        {
            var list = TryJson<List<GeneralDef>>(text);
            if (list != null) { Characters.AddRange(list); loaded++; }
        }

        text = ReadTextAny(JoinPath(dir, "items_gen.json"));
        if (text.Length > 0)
        {
            var list = TryJson<List<ItemDef>>(text);
            if (list != null) { Items.AddRange(list); loaded++; }
        }

        text = ReadTextAny(JoinPath(dir, "mounts_gen.json"));
        if (text.Length > 0 && TryJson<List<ItemDef>>(text) != null) loaded++;

        text = ReadTextAny(JoinPath(dir, "maps_gen.json"));
        if (text.Length > 0)
        {
            var list = TryJson<List<MapDef>>(text);
            if (list != null) { Maps.AddRange(list); loaded++; }
        }

        text = ReadTextAny(JoinPath(dir, "buildings_props_gen.json"));
        if (text.Length > 0)
        {
            var file = TryJson<BuildingPropsFile>(text);
            if (file != null) { Buildings.AddRange(file.Buildings); Props.AddRange(file.Props); loaded++; }
        }

        if (loaded == 0) return false;

        // 流水号推进到已装载最大序号，避免 LoadAll 后继续 AddXxx 撞已有 Id
        BumpSerial(PfxCharacter, Characters.Select(c => c.Id));
        BumpSerial(PfxWeapon, Items.Select(i => i.Id));
        BumpSerial(PfxArmor, Items.Select(i => i.Id));
        BumpSerial(PfxAccessory, Items.Select(i => i.Id));
        BumpSerial(PfxConsume, Items.Select(i => i.Id));
        BumpSerial(PfxMount, Items.Select(i => i.Id));
        BumpSerial(PfxMap, Maps.Select(m => m.Id));
        BumpSerial(PfxBuilding, Buildings.Select(b => b.Id));
        BumpSerial(PfxTown, Maps.Select(m => m.Id));   // G4：城镇与秘境同存 maps_gen.json，独立流水推进
        BumpSerial(PfxProp, Props.Select(p => p.Id));
        return true;
    }

    /// 扫描 Id（prefix+4 位数字），推进对应流水号到最大已用值。
    private void BumpSerial(string prefix, IEnumerable<string> ids)
    {
        int max = _serial.TryGetValue(prefix, out var used) ? used : 0;
        foreach (var id in ids)
        {
            if (id.Length != prefix.Length + 4 || !id.StartsWith(prefix, System.StringComparison.Ordinal)) continue;
            if (int.TryParse(id.Substring(prefix.Length), out var n)) max = System.Math.Max(max, n);
        }
        _serial[prefix] = max;
    }

    /// 合并进 Data（TryAdd 语义，冲突跳过并记录）。坐骑已含于 Items，随物品一并合并。
    public List<string> MergeToData(Data db)
    {
        var log = new List<string>();
        foreach (var c in Characters)
            log.Add(db.Generals.TryAdd(c.Id, c) ? "merged " + c.Id : "skipped dup " + c.Id);
        foreach (var it in Items)
            log.Add(db.Items.TryAdd(it.Id, it) ? "merged " + it.Id : "skipped dup " + it.Id);
        foreach (var m in Maps)
            log.Add(db.Maps.TryAdd(m.Id, m) ? "merged " + m.Id : "skipped dup " + m.Id);
        return log;
    }

    /// 确定性指纹：chars/items/maps 三段 FNV-1a hex8（默认 options 序列化，仅作比对锚，与落盘缩进口径无关）。
    public string Fingerprints()
    {
        return "chars=" + GenRng.Fnv(JsonSerializer.Serialize(Characters)).ToString("x8")
             + " items=" + GenRng.Fnv(JsonSerializer.Serialize(Items)).ToString("x8")
             + " maps=" + GenRng.Fnv(JsonSerializer.Serialize(Maps)).ToString("x8");
    }

    // ===== 文件助手：res:// user:// 走 Godot.FileAccess（仅此兜底），其余走 System.IO =====

    private static bool IsGodotPath(string path) =>
        path.StartsWith("res://", System.StringComparison.Ordinal) || path.StartsWith("user://", System.StringComparison.Ordinal);

    /// 目录拼文件名：Godot 路径统一 '/' 分隔，其余走 System.IO.Path。
    private static string JoinPath(string dir, string file)
    {
        if (IsGodotPath(dir))
            return (dir.EndsWith('/') ? dir : dir + "/") + file;
        return System.IO.Path.Combine(dir, file);
    }

    private static string ReadTextAny(string path)
    {
        try
        {
            if (IsGodotPath(path))
            {
                if (!FileAccess.FileExists(path)) return "";
                using var f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
                return f == null ? "" : f.GetAsText();
            }
            return System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : "";
        }
        catch (System.Exception)
        {
            return "";
        }
    }

    private static bool WriteTextAny(string path, string text)
    {
        try
        {
            if (IsGodotPath(path))
            {
                using var f = FileAccess.Open(path, FileAccess.ModeFlags.Write);
                if (f == null) return false;
                f.StoreString(text);
                return true;
            }
            System.IO.File.WriteAllText(path, text);
            return true;
        }
        catch (System.Exception)
        {
            return false;
        }
    }

    /// JSON 反序列化兜底：解析失败返回 null（调用方按缺失处理）。
    private static T? TryJson<T>(string text) where T : class
    {
        try { return JsonSerializer.Deserialize<T>(text); }
        catch (System.Exception) { return null; }
    }

    /// buildings_props_gen.json 读回 DTO（属性名与 SaveAll 匿名对象一致；public 供 System.Text.Json 反射实例化）。
    public class BuildingPropsFile
    {
        public List<BuildingGen.BuildingDef> Buildings { get; set; } = new();
        public List<BuildingGen.PropDef> Props { get; set; } = new();
    }
}
