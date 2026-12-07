using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace Wanxiang.Core;

// ===== 数据契约（一周目复刻：核心内容忠实，数值按复刻四原则原创）=====

public sealed class GeneralDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Lv { get; set; } = 1;
    public int Hp { get; set; }
    public int Mp { get; set; }
    public int Str { get; set; }
    public int Def { get; set; }
    public int Spd { get; set; }
    public int Int { get; set; }
    public List<string> Tactics { get; set; } = new();
    public string Bio { get; set; } = "";
    /// <summary>CL-15 可装武器类别（M10 类别限定）：sword|blade|bow|spear|axe；
    /// 非其类武器装备即拒（※未装备语义，同说明书注意栏）。刘备 spear=Q-07 M 提示
    /// 「最初重要武器=木の槍」推定的复核点之一（初装具体值待 Q-07 dump）。</summary>
    public string WeaponKind { get; set; } = "sword";
}

public sealed class ItemDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string NameJp { get; set; } = "";           // 说明书/ROM 日文原词（M10 取证值）
    /// <summary>consume | weapon | armor | mount（CL-15 M10：装备三槽+坐骑槽）。</summary>
    public string Type { get; set; } = "consume";
    /// <summary>消耗品效果：heal | revive（CL-15 落地）；smoke|gill|map 未实现（数据已落、使用即拒，P2）。</summary>
    public string Effect { get; set; } = "";
    /// <summary>武器类别（M10 类别限定）：sword|blade|bow|spear|axe；非武器为空。</summary>
    public string Kind { get; set; } = "";
    /// <summary>数值：武器=武力加成、防具=防御加成、回复品=回复量。单位=E-原创（正本导入后回验）。</summary>
    public int Value { get; set; }
    /// <summary>坐骑速度加成（M10 白馬「素早さ↑」；单位=E 原创）。</summary>
    public int Spd { get; set; }
    /// <summary>坐骑移动倍率（M10 赤兎馬「移动 2 倍」；非坐骑=1.0）。</summary>
    public double Move { get; set; } = 1.0;
    /// <summary>武器 2 回连续攻击（M10 鉄の弓；仅 bow 允许置 true）。</summary>
    public bool Double { get; set; }
    public int Price { get; set; }
    public string Desc { get; set; } = "";
}

public sealed class TacticDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";              // 描述性译名（中文正式名待 ROM 文本域，Q）
    public string NameJp { get; set; } = "";            // 说明书/ROM 日文原词（M6 取证值）
    public string School { get; set; } = "special";     // fire | water | stone | heal | special（M6 五族）
    public int Sp { get; set; }                         // M6 SP 消耗（CL-20 军师 SP 池即此口径；当前 interim 由个人 Mp 垫付）
    public string Target { get; set; } = "one";         // one | all（CL-07 M6 口径；ally/heal 族目标语义待 CL-21）
    public int Power { get; set; }                      // E:N-01 威力占位，正本导入后回验
    public int LearnLevel { get; set; } = 1;            // E:N-01 习得
    /// <summary>CL-08 地形需求：空=无制约；"water"=需邻近水源(~)；"stone"=需邻近岩山丘(^)；"plain"=需平原/非森非水（火计）。</summary>
    public string TerrainNeed { get; set; } = "";
    public string Desc { get; set; } = "";
    /// <summary>CL-21 效果门（M6 各族）：空=伤害；heal=回復（HealValue 治疗友军）；特殊效果按 E 假设逐条落地。</summary>
    public string Effect { get; set; } = "";
    /// <summary>CL-21 heal 效果值（回復量=E 假设，正本导入后回验）。</summary>
    public int HealValue { get; set; }
    /// <summary>CL-21 状态类效果持续合数（0=瞬发即时效果，如 kill/reviveAlly）。</summary>
    public int Duration { get; set; }
}

public sealed class FormationDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";              // 描述性译名（正式名待 ROM 文本域，Q）
    public string NameJp { get; set; } = "";            // 说明书/ROM 日文原词（M8 取证值）
    public int Sp { get; set; }                         // M8 摆阵 SP 消耗（CL-20 SP 池即此口径；interim 由个人 Mp 垫付）
    public double Atk { get; set; } = 1.0;              // 攻修正倍率（M8 明文实证或 E:Q-09 占位）
    public double Def { get; set; } = 1.0;              // 防修正倍率
    public double Spd { get; set; } = 1.0;              // 速修正倍率（先序排序用）
    public double Crit { get; set; }                    // 会心率加成（0~1 百分点；背水实证「会心易出」、增量 E:Q-09）
    public double Wings { get; set; }                   // 两翼攻修正（魚鱗/鋒矢 M8 实证「两侧翼攻击力变化」；倍率方向 E:Q-09）
    public bool Silence { get; set; }                   // 静寂特性（E:Q-09：封锁策略；互失由对阵逻辑实现）
    public bool NeedsWater { get; set; }                // 背水实证：需邻近水源
    public bool CannotFlee { get; set; }                // 背水实证：不可退却
    public string StrongVs { get; set; } = "";          // 对阵大有利对象阵型 id（白馬→衝方，M8 实证）
    public double StrongMul { get; set; } = 1.0;        // 大有利倍率（E:Q-09 暫 2.0「大」档）
    public string Desc { get; set; } = "";
}

public sealed class MonsterDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Hp { get; set; }
    public int Str { get; set; }
    public int Def { get; set; }
    public int Spd { get; set; }
    public int Exp { get; set; }
    public int Gold { get; set; }
}

public sealed class NpcDef
{
    public int X { get; set; }
    public int Y { get; set; }
    public string Name { get; set; } = "";
    public string Role { get; set; } = "plain";     // plain | inn | weapon | item | training | depot
    public string Face { get; set; } = "";          // 非空时用 QFace 头像（如 xianDi/caoCao），否则通用小人
    public List<string> Dialog { get; set; } = new();
    /// <summary>CL-199：NPC 对话入队（用户实测原版：御座曹操对话后朱灵/露昭入队）。空=纯对话。</summary>
    public List<string> JoinIds { get; set; } = new();
}

public sealed class ExitDef
{
    public int X { get; set; }
    public int Y { get; set; }
    public string ToMap { get; set; } = "";
    /// <summary>落点坐标；-1=未指定 → 落目标图 <see cref="MapDef.Spawn"/> 出生点（CL-30）。</summary>
    public int ToX { get; set; }
    public int ToY { get; set; }
}

/// <summary>地图出生点（CL-30）：本地图默认落点（入图未指定落点时落此；界内且可走，Validate 强校验）。
/// CL-42-R1：fx/fy=出生朝向（单位向量，缺省 (0,1) 面南=CL-11 既有默认行为不变）——原作序章终即御前、
/// 玩家面北正对献帝（复刻实证档 §4.3：玩家 sprite M11.5-13.5 面北），宫殿 spawn 据此配朝北。</summary>
public sealed class SpawnDef
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Fx { get; set; }
    public int Fy { get; set; } = 1;
    /// <summary>合法朝向四向（单位向量）；非法值由 Data.Validate 拦截。</summary>
    public static bool ValidFacing(int fx, int fy) =>
        (fx == 0 && fy == -1) || (fx == 0 && fy == 1) || (fx == -1 && fy == 0) || (fx == 1 && fy == 0);
}

/// <summary>
/// CL-34 地图视野配置（data/maps/*.json 的 "view" 字段）：相机缩放倍率。
/// Zoom>1=拉近（视口只容纳图幅一部分，相机跟随聚焦）；1.0=标准视野。
/// 合法区间 [0.5, 4] 且必须有限（NaN/∞ 与越界由 Data.Validate 加载期拦截）。
/// </summary>
public sealed class MapViewDef
{
    public float Zoom { get; set; } = 1f;
}

public sealed class TriggerDef
{
    public int X { get; set; }
    public int Y { get; set; }
    /// <summary>触发区域宽/高（CL-30，格；缺省 1=踩单格触发，行为不变）。区域=(X..X+W, Y..Y+H)。</summary>
    public int W { get; set; } = 1;
    public int H { get; set; } = 1;
    public string Flag { get; set; } = "";
    public List<string> Before { get; set; } = new();
    public List<string> After { get; set; } = new();
    public List<string> JoinIds { get; set; } = new();
    public List<string> LeaveIds { get; set; } = new();   // CL-04 与 JoinIds 对偶：回城朱灵路昭离队（Q-05 取证后落数据）
    public int GiveGold { get; set; }
    public List<string> GiveItems { get; set; } = new();
    public BattleInfo? Battle { get; set; }
    public ExitDef? Warp { get; set; }
    /// <summary>CL-137 前置条件：非空时只有该 flag 已被触发过，本触发器才生效（空=无前置）。
    /// 用途：章节推进/后续剧情必须等前置事件完成，避免玩家乱走直接跳章。</summary>
    public string RequireFlag { get; set; } = "";
    /// <summary>章节推进：非空时本触发器执行后把 GameState.Chapter 切到该章 id（缺省空=不推进）。
    /// 章首进入文本取 chapters.json 该章 intro（story.chX.enter），由 Main 播放。</summary>
    public string Chapter { get; set; } = "";
    /// <summary>CL-207 跑入演出：NPC 从 fromX/fromY 跑到 toX/toY，到达后对话/是否框/入队。</summary>
    public RunInDef? RunIn { get; set; }
}

/// <summary>CL-207 跑入演出定义：NPC 从起点跑到终点，跑完执行 follow（对话/入队/是否框）。</summary>
public sealed class RunInDef
{
    public string Npc { get; set; } = "";
    public string Name { get; set; } = "";
    public int FromX { get; set; }
    public int FromY { get; set; }
    public int ToX { get; set; }
    public int ToY { get; set; }
    public float Speed { get; set; } = 6f;
    public bool AskJoin { get; set; } = true;
    public List<string> JoinIds { get; set; } = new();
    public List<string> Before { get; set; } = new();
    public List<string> AfterYes { get; set; } = new();
    public List<string> AfterNo { get; set; } = new();
}

public sealed class ChestDef
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Gold { get; set; }
    public List<string> Items { get; set; } = new();
    public string Note { get; set; } = "";
    /// <summary>CL-92 隐藏箱线索：NPC 对白含该线索文本时，开箱追加「正如传言」惊喜文案（空=普通箱）。</summary>
    public string Clue { get; set; } = "";
}

/// <summary>CL-145 ROM 权威快照：某地图每格的 (tile,group) 真值，由 ROM 帧 nt0.csv + attr.txt 生成。
/// 用途：替代代码里写死的汉字网格，让「与 ROM 一致」成为一条可计算的判定。</summary>
public sealed class RomRefDef
{
    public string Source { get; set; } = "";
    public List<List<string>> Rows { get; set; } = new();   // "1A/g2" 形式

    /// <summary>地图某格是否与该 ROM 快照一致（字符 → tiles.json 登记的 fcTile → tile/group）。</summary>
    public bool Matches(MapDef map, int x, int y)
    {
        if (y < 0 || y >= Rows.Count || x < 0 || x >= Rows[y].Count) return false;
        if (y >= map.Tiles.Count || x >= map.Tiles[y].Length) return false;
        var tile = Assets.Tile(map.Tiles[y][x]);
        if (tile == null) return false;
        return tile.RomKey == Rows[y][x];
    }
}
public sealed class MapDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsWorld { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public List<string> Tiles { get; set; } = new();   // 行字符串网格
    /// <summary>CL-34 视野配置（data/maps/*.json "view"）：null=未配置。</summary>
    public MapViewDef? View { get; set; }

    /// <summary>本地图默认出生点（CL-30）：出/入图未显式指定落点时落此；缺省 null=无（Validate 界内可走强校验）。</summary>
    public SpawnDef? Spawn { get; set; }
    public List<NpcDef> Npcs { get; set; } = new();
    public List<ExitDef> Exits { get; set; } = new();
    public List<TriggerDef> Triggers { get; set; } = new();
    public List<EncounterDef> Encounters { get; set; } = new();
    /// <summary>CL-16 宝箱清单：调查（面向格/踩格）一次性开启；items 为空=给金币。</summary>
    public List<ChestDef> Chests { get; set; } = new();

/// <summary>
/// CL-34/40 相机视野缩放倍率：有效格边长 = MapScene.Cell × ViewZoom；zoom>1 时图幅超视口，
/// 相机跟随玩家并钳于图幅内——只见地图局部。倍率实证口径（界面取证_20261201 §3：原作 32×30 NT
/// 网格 = 256×240 合成屏、瓦片 16×16 → 每屏横向 16 格；1440 视口 → 90px 有效格 = 1.5 即原作比例；
/// CL-40 用户指令「视角稍拉高」宫殿调为 1.4=84px 有效格、每屏约 17.1×10.7 格）：
/// 宫殿 30×58@1.4 → 视口容纳 17.1×10.7 = 10.6% 面积，不见整个/大部分宫殿（符合原作室内呈现）。
/// 未配置（View==null）按 1.0=标准视野：图幅≤视口时整图适配，否则大地图滚动。
/// </summary>
    public float ViewZoom => View?.Zoom ?? 1f;

    /// <summary>
    /// CL-30/31 落点解析（EnterMap 与边界校验共用的唯一实现）：显式坐标优先；
    /// x/y 任一为 -1（未指定）→ 本图 spawn（无 spawn 兜底 0,0）；越界钳入力图内。
    /// </summary>
    public (int X, int Y) ResolveLanding(int x, int y)
    {
        if (x < 0 || y < 0) { x = Spawn?.X ?? 0; y = Spawn?.Y ?? 0; }
        return (Math.Clamp(x, 0, W - 1), Math.Clamp(y, 0, H - 1));
    }
}

public sealed class EncounterDef
{
    public string Name { get; set; } = "";
    public int Rate { get; set; }
    public string Chars { get; set; } = "";          // 触发地形字符
    public List<string> Enemies { get; set; } = new();
}

public sealed class ChapterDef
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public List<string> Intro { get; set; } = new();
    public string StartMap { get; set; } = "";
    public int StartX { get; set; }
    public int StartY { get; set; }
}

public sealed class BattleInfo
{
    public string Name { get; set; } = "";
    public bool CanFlee { get; set; } = true;
    public List<string> Enemies { get; set; } = new();
    /// <summary>CL-158 战斗地形=地形语义（water/mountain/forest/plain），
    /// 由 MapScene 从 tiles.json 的 terrain 字段推导（CL-09 原为地图字符，水源='~'）。</summary>
    public string Terrain { get; set; } = "";
    public string EnemyFormation { get; set; } = "";    // CL-09：敌阵型 id（空=散開；敌军分配待取证）
    public bool StoryDefeat { get; set; }            // CL-69：剧情战=败北不 game over，走剧情撤退（曹操大军原型）
    public string StoryDefeatTextKey { get; set; } = "story.defeatRetreat";  // 撤退文案键
}

public sealed class Data
{
    public List<GeneralDef> Generals { get; } = new();
    public List<ItemDef> Items { get; } = new();
    public List<TacticDef> Tactics { get; } = new();
    public List<FormationDef> Formations { get; } = new();
    public List<MonsterDef> Monsters { get; } = new();
    public List<MapDef> Maps { get; } = new();
    public List<ChapterDef> Chapters { get; } = new();
    public List<string> Errors { get; } = new();

    private readonly Dictionary<string, MapDef> _maps = new();
    private readonly Dictionary<string, GeneralDef> _generals = new();
    private readonly Dictionary<string, ItemDef> _items = new();
    private readonly Dictionary<string, TacticDef> _tactics = new();
    private readonly Dictionary<string, FormationDef> _formations = new();
    private readonly Dictionary<string, MonsterDef> _monsters = new();

    public MapDef? GetMap(string id) => _maps.GetValueOrDefault(id);

    /// <summary>CL-145 ROM 权威快照（data/romref/&lt;id&gt;.json）：缺失返回 null。惰性加载并缓存。</summary>
    public RomRefDef? GetRomRef(string mapId)
    {
        if (_romRefs.TryGetValue(mapId, out var cached)) return cached;
        string path = $"res://data/romref/{mapId}.json";
        RomRefDef? def = null;
        if (Io.FileExists(path))
        {
            try { def = JsonSerializer.Deserialize<RomRefDef>(Io.ReadAllText(path), Opt); }
            catch (Exception ex) { Errors.Add($"ROM 快照解析失败 {mapId}: {ex.Message}"); }
        }
        _romRefs[mapId] = def;
        return def;
    }
    private readonly Dictionary<string, RomRefDef?> _romRefs = new();
    public GeneralDef? GetGeneral(string id) => _generals.GetValueOrDefault(id);
    public ItemDef? GetItem(string id) => _items.GetValueOrDefault(id);
    public TacticDef? GetTactic(string id) => _tactics.GetValueOrDefault(id);
    public FormationDef? GetFormation(string id) => _formations.GetValueOrDefault(id);
    public MonsterDef? GetMonster(string id) => _monsters.GetValueOrDefault(id);

    private static readonly JsonSerializerOptions Opt = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };

    public static Data Load()
    {
        var d = new Data();
        string root = Assets.Path("data.root");   // CL-53：res:// 目录（Io 层列目录/直读）
        d.Generals.AddRange(LoadList<GeneralDef>(root + "/generals.json", d, "武将"));
        d.Items.AddRange(LoadList<ItemDef>(root + "/items.json", d, "道具"));
        d.Tactics.AddRange(LoadList<TacticDef>(root + "/tactics.json", d, "兵法"));
        d.Formations.AddRange(LoadList<FormationDef>(root + "/formations.json", d, "阵型"));
        d.Monsters.AddRange(LoadList<MonsterDef>(root + "/monsters.json", d, "敌将"));
        d.Chapters.AddRange(LoadList<ChapterDef>(root + "/chapters.json", d, "章节"));
        string mapDir = root + "/maps";   // CL-53：Io 层列目录（.pck 内可枚举）
        foreach (var f in Io.ListFiles(mapDir, ".json"))
        {
            try
            {
                var m = JsonSerializer.Deserialize<MapDef>(Io.ReadAllText(f), Opt);
                    if (m != null) d.Maps.Add(m);
                }
                catch (Exception e) { d.Errors.Add("地图 " + Path.GetFileName(f) + ": " + e.Message); }
            }
        foreach (var m in d.Maps) d._maps[m.Id] = m;
        foreach (var g in d.Generals) d._generals[g.Id] = g;
        foreach (var it in d.Items) d._items[it.Id] = it;
        foreach (var t in d.Tactics) d._tactics[t.Id] = t;
        foreach (var f in d.Formations) d._formations[f.Id] = f;
        foreach (var mn in d.Monsters) d._monsters[mn.Id] = mn;
        d.Validate();
        return d;
    }

    private static List<T> LoadList<T>(string path, Data d, string label)
    {
        var list = new List<T>();
        try
        {
            if (Io.FileExists(path))
                list.AddRange(JsonSerializer.Deserialize<List<T>>(Io.ReadAllText(path), Opt) ?? new List<T>());
        }
        catch (Exception e) { d.Errors.Add(label + "表: " + e.Message); }
        return list;
    }

    /// <summary>加载期校验：核心契约（空 id/名字、负值、死链）一律落地即拦。</summary>
    public void Validate()
    {
        var mapIds = new HashSet<string>();
        foreach (var g in Generals)
        {
            if (string.IsNullOrEmpty(g.Id) || string.IsNullOrEmpty(g.Name)) Errors.Add($"武将空 id/name: {g.Id}");
            if (g.Hp < 1) Errors.Add($"武将 Hp<1: {g.Id}");
            if (g.Str < 0 || g.Def < 0 || g.Spd < 0 || g.Int < 0 || g.Lv < 1) Errors.Add($"武将负值属性: {g.Id}");
        }
        foreach (var m in Maps)
        {
            if (string.IsNullOrEmpty(m.Id) || string.IsNullOrEmpty(m.Name)) Errors.Add($"地图空 id/name");
            if (!mapIds.Add(m.Id)) Errors.Add($"地图 id 重复: {m.Id}");
            if (m.W <= 0 || m.H <= 0 || m.Tiles.Count != m.H) Errors.Add($"地图尺寸/网格不符: {m.Id}");
            // CL-34/41 视野缩放：有限且 ∈ [Rules.CameraZoomMin, Max]（域外置 rules.json；NaN/∞ 显式拦，不落入兜底）
            if (m.View != null && (!float.IsFinite(m.View.Zoom) || m.View.Zoom < Rules.CameraZoomMin || m.View.Zoom > Rules.CameraZoomMax))
                Errors.Add($"地图 {m.Id} view.zoom 越界(须有限且 ∈[{Rules.CameraZoomMin},{Rules.CameraZoomMax}]): {m.View.Zoom}");
            else
            {
                foreach (var row in m.Tiles)
                    if (row.Length != m.W) { Errors.Add($"地图行宽不符: {m.Id}"); break; }
                // CL-30 瓦片字符全覆盖：地图每字符须登记 tiles.json（通行/贴图双死链一次拦）
                foreach (var row in m.Tiles)
                    foreach (var c in row)
                        if (Assets.Tile(c) == null) Errors.Add($"地图 {m.Id} 瓦片字符未登记 tiles.json: '{c}'");
            }
            bool dim = m.W > 0 && m.H > 0;
            // CL-30 出生点：界内 + 可走（阻断格不可出生）
            if (m.Spawn != null && dim)
            {
                if (m.Spawn.X < 0 || m.Spawn.Y < 0 || m.Spawn.X >= m.W || m.Spawn.Y >= m.H)
                    Errors.Add($"地图 {m.Id} 出生点越界: ({m.Spawn.X},{m.Spawn.Y}) 越出 {m.W}x{m.H}");
                else if (Assets.TileBlocked(m.Tiles[m.Spawn.Y][m.Spawn.X]))
                    Errors.Add($"地图 {m.Id} 出生点落阻断格: ({m.Spawn.X},{m.Spawn.Y})'{m.Tiles[m.Spawn.Y][m.Spawn.X]}'");
                if (!SpawnDef.ValidFacing(m.Spawn.Fx, m.Spawn.Fy))
                    Errors.Add($"地图 {m.Id} 出生点朝向非法: ({m.Spawn.Fx},{m.Spawn.Fy}) 非单位四向");
            }
            foreach (var e in m.Exits) ValidateLanding(m, $"出口({e.X},{e.Y})", e.ToMap, e.ToX, e.ToY);
            foreach (var n in m.Npcs)
            {
                if (string.IsNullOrEmpty(n.Name)) Errors.Add($"地图 {m.Id} NPC 空名");
                if (dim && (n.X < 0 || n.Y < 0 || n.X >= m.W || n.Y >= m.H))
                    Errors.Add($"地图 {m.Id} NPC 坐标越界: {n.Name}({n.X},{n.Y}) 越出 {m.W}x{m.H}");
                // CL-24/29：NPC 外观死链——头像须命中 characters.json（贴图条目），role 须命中 npc_roles.json
                if (n.Face.Length > 0)
                {
                    var face = Assets.Character(n.Face);
                    if (face == null) Errors.Add($"地图 {m.Id} NPC 头像清单死链: {n.Name}→{n.Face}");
                }
                if (Assets.NpcRole(n.Role) == null) Errors.Add($"地图 {m.Id} NPC 角色外观清单缺 role: {n.Name}→{n.Role}");
            }
            foreach (var t in m.Triggers)
            {
                // CL-30 触发区域：w/h≥1 且区域整体界内（缺省 1×1=踩单格触发，行为不变）
                if (t.W < 1 || t.H < 1) Errors.Add($"地图 {m.Id} 触发区域尺寸非正: {t.Flag}({t.W}x{t.H})");
                if (t.X < 0 || t.Y < 0 || (dim && (t.X + t.W > m.W || t.Y + t.H > m.H)))
                    Errors.Add($"地图 {m.Id} 触发区域越界: {t.Flag}({t.X},{t.Y} {t.W}x{t.H}) 越出 {m.W}x{m.H}");
                if (t.Battle != null)
                    foreach (var en in t.Battle.Enemies)
                        if (Monsters.FirstOrDefault(x => x.Id == en) == null) Errors.Add($"地图 {m.Id} 触发器敌将死链: {t.Flag}→{en}");
                foreach (var id in t.JoinIds)
                    if (Generals.FirstOrDefault(x => x.Id == id) == null) Errors.Add($"地图 {m.Id} 入队死链: {t.Flag}→{id}");
                foreach (var id in t.LeaveIds)
                    if (Generals.FirstOrDefault(x => x.Id == id) == null) Errors.Add($"地图 {m.Id} 离队死链: {t.Flag}→{id}");
                if (t.Warp != null) ValidateLanding(m, $"触发 warp({t.Flag})", t.Warp.ToMap, t.Warp.ToX, t.Warp.ToY);
            }
            foreach (var enc in m.Encounters)
            {
                if (enc.Rate < 0 || enc.Rate > 100)
                    Errors.Add($"地图 {m.Id} 遇敌率越界(0-100): {enc.Name}({enc.Rate})");
                foreach (var c in enc.Chars)
                    if (Assets.Tile(c) == null) Errors.Add($"地图 {m.Id} 遇敌地形字符未登记 tiles.json: '{c}'");
                foreach (var en in enc.Enemies)
                    if (Monsters.FirstOrDefault(x => x.Id == en) == null) Errors.Add($"地图 {m.Id} 遇敌敌将死链: {enc.Name}→{en}");
            }
            // CL-16：宝箱界内 + 道具死链（坐标可走性不强制——原作宝箱常靠墙/水中）
            foreach (var c in m.Chests)
            {
                if (c.X < 0 || c.Y < 0 || (dim && (c.X >= m.W || c.Y >= m.H)))
                    Errors.Add($"地图 {m.Id} 宝箱越界: ({c.X},{c.Y}) 越出 {m.W}x{m.H}");
                foreach (var it in c.Items)
                    if (Items.FirstOrDefault(x => x.Id == it) == null) Errors.Add($"地图 {m.Id} 宝箱道具死链: ({c.X},{c.Y})→{it}");
            }
        }
        foreach (var c in Chapters)
        {
            if (string.IsNullOrEmpty(c.Id) || string.IsNullOrEmpty(c.Title)) Errors.Add($"章节空 id/title: {c.Id}");
            if (Maps.FirstOrDefault(x => x.Id == c.StartMap) == null) Errors.Add($"章节起始图死链: {c.Id}→{c.StartMap}");
            else
            {
                var sm = Maps.First(x => x.Id == c.StartMap);
                if (sm.W > 0 && sm.H > 0)
                {
                    // CL-42-R1：StartX/Y=-1=未指定 → 落起始图 spawn（与 ExitDef ToX/ToY=-1 同语义；
                    // ch1 据此以宫殿 spawn=御前为唯一事实源，ROM 序章终即御前）
                    if (c.StartX < -1 || c.StartY < -1 || c.StartX >= sm.W || c.StartY >= sm.H)
                        Errors.Add($"章节 {c.Id} 起始坐标越界: ({c.StartX},{c.StartY}) 越出 {sm.W}x{sm.H}");
                    else if (c.StartX >= 0 && c.StartY >= 0 && Assets.TileBlocked(sm.Tiles[c.StartY][c.StartX]))
                        Errors.Add($"章节 {c.Id} 起始落阻断格: ({c.StartX},{c.StartY})'{sm.Tiles[c.StartY][c.StartX]}'");
                }
            }
        }
        ValidateTactics();
        ValidateFormations();
        ValidateItems();
    }

    /// <summary>
    /// 传送落点校验（CL-30：出/入图传送点统一口径）——目标图存在；
    /// ToX/ToY=-1=未指定 → 落目标图出生点（须有 spawn）；否则落点界内 + 可走（阻断格不可落）。
    /// </summary>
    private void ValidateLanding(MapDef from, string what, string toMap, int toX, int toY)
    {
        var to = Maps.FirstOrDefault(x => x.Id == toMap);
        if (to == null) { Errors.Add($"地图 {from.Id} {what} 死链: {toMap}"); return; }
        if (toX < 0 || toY < 0)
        {
            if (to.Spawn == null)
                Errors.Add($"地图 {from.Id} {what} 未指定落点且目标图 {toMap} 无出生点(spawn)");
            return;
        }
        if (to.W <= 0 || to.H <= 0) return;   // 目标图尺寸已由其它校验拦
        if (toX >= to.W || toY >= to.H)
        {
            Errors.Add($"地图 {from.Id} {what} 落点越界: {toMap}({toX},{toY}) 越出 {to.W}x{to.H}");
            return;
        }
        if (Assets.TileBlocked(to.Tiles[toY][toX]))
            Errors.Add($"地图 {from.Id} {what} 落阻断格: {toMap}({toX},{toY})'{to.Tiles[toY][toX]}'");
    }

    /// <summary>
    /// 装备道具表白名单校验（CL-15，M10）：type 四类 / kind 五类 / effect 白名单 /
    /// id 唯一 / nameJp 必填（M10 取证原词）/ 武器类别=类别限定依据 / Double 仅 bow /
    /// mount 至少速/移其一加成；value 非负。E-原创数值仅校验合法域，不回验取值（Q-07 待 dump）。
    /// </summary>
    private void ValidateItems()
    {
        var ids = new HashSet<string>();
        foreach (var it in Items)
        {
            if (string.IsNullOrEmpty(it.Id) || string.IsNullOrEmpty(it.Name)) Errors.Add($"道具空 id/name: {it.Id}");
            if (!ids.Add(it.Id)) Errors.Add($"道具 id 重复: {it.Id}");
            if (string.IsNullOrEmpty(it.NameJp)) Errors.Add($"道具缺日文原词 nameJp: {it.Id}");
            if (it.Type is not ("consume" or "weapon" or "armor" or "mount"))
                Errors.Add($"道具 type 非法: {it.Id}({it.Type})");
            if (it.Value < 0) Errors.Add($"道具数值负值: {it.Id}");
            if (it.Price < 0) Errors.Add($"道具价格负值: {it.Id}");
            if (it.Kind.Length > 0 && it.Kind is not ("sword" or "blade" or "bow" or "spear" or "axe"))
                Errors.Add($"道具 kind 非法: {it.Id}({it.Kind})");
            if (it.Type == "weapon")
            {
                if (it.Kind.Length == 0) Errors.Add($"武器缺类别 kind: {it.Id}");
                if (it.Value <= 0) Errors.Add($"武器加成 ≤0: {it.Id}");
                if (it.Double && it.Kind != "bow") Errors.Add($"双段攻击仅限鉄の弓(bow): {it.Id}");
            }
            else if (it.Double) Errors.Add($"双段标记仅武器可用: {it.Id}");
            if (it.Type == "armor" && it.Value <= 0) Errors.Add($"防具加成 ≤0: {it.Id}");
            if (it.Type == "mount")
            {
                if (it.Spd <= 0 && it.Move <= 1.0) Errors.Add($"坐骑无速/移加成: {it.Id}");
                if (it.Move < 1.0) Errors.Add($"坐骑移动倍率 <1: {it.Id}");
            }
            if (it.Type == "consume")
            {
                // smoke|gill|map 为 P2 未实现效果：数据放行（存在性），使用拒绝在 MapScene/Battle 侧
                if (it.Effect.Length > 0 && it.Effect is not ("heal" or "revive" or "smoke" or "gill" or "map"))
                    Errors.Add($"道具 effect 非法: {it.Id}({it.Effect})");
                if (it.Effect.Length == 0) Errors.Add($"消耗品缺 effect: {it.Id}");
            }
            else if (it.Effect.Length > 0) Errors.Add($"非消耗品不得带 effect: {it.Id}({it.Effect})");
        }
        foreach (var g in Generals)
            if (g.WeaponKind.Length > 0 && g.WeaponKind is not ("sword" or "blade" or "bow" or "spear" or "axe"))
                Errors.Add($"武将可装类别非法: {g.Id}({g.WeaponKind})");
        // 触发器发道具死链（CL-15 顺手）：giveItems 引用的道具必须存在于表
        foreach (var m in Maps)
            foreach (var t in m.Triggers)
                foreach (var gid in t.GiveItems)
                    if (Items.FirstOrDefault(x => x.Id == gid) == null) Errors.Add($"地图 {m.Id} 触发器道具死链: {t.Flag}→{gid}");
    }

    /// <summary>
    /// 阵型表白名单校验（CL-09，M8）：id/日文原词必填、sp≥0、倍率非负、strongVs 须为已存在阵型（死链拦）。
    /// E:Q-09 占位参数（无 M8 记载族的中性倍率、两翼/大有利/会心增量、静寂特性本体）仅校验合法域，不回验取值。
    /// </summary>
    private void ValidateFormations()
    {
        var ids = new HashSet<string>();
        foreach (var f in Formations)
        {
            if (string.IsNullOrEmpty(f.Id) || string.IsNullOrEmpty(f.Name)) Errors.Add($"阵型空 id/name: {f.Id}");
            if (!ids.Add(f.Id)) Errors.Add($"阵型 id 重复: {f.Id}");
            if (string.IsNullOrEmpty(f.NameJp)) Errors.Add($"阵型缺日文原词 nameJp: {f.Id}");
            if (f.Sp < 0) Errors.Add($"阵型 SP<0: {f.Id}");
            if (f.Atk <= 0 || f.Def <= 0 || f.Spd <= 0) Errors.Add($"阵型倍率非正: {f.Id}");
            if (f.Crit < 0 || f.Crit >= 1) Errors.Add($"阵型会心增量越界: {f.Id}");
            if (f.Wings < 0) Errors.Add($"阵型两翼倍率负值: {f.Id}");
            if (f.StrongMul <= 0) Errors.Add($"阵型大有利倍率非正: {f.Id}");
            if (f.StrongVs.Length > 0 && !Formations.Any(x => x.Id == f.StrongVs))
                Errors.Add($"阵型大有利对象死链: {f.Id}→{f.StrongVs}");
        }
    }

    /// <summary>
    /// 兵法表白名单校验（CL-07，M6）：school 五族 / target one|all / sp>0 / 占位非负。
    /// 附加两道数据门：① 武将习得死链；② 回復/特殊族效果未实现（CL-21）前不得被习得——
    /// 防未实现效果族经数据侧提前流入战斗引擎。CL-21 落地后拆除门②。
    /// </summary>
    private void ValidateTactics()
    {
        var ids = new HashSet<string>();
        foreach (var t in Tactics)
        {
            if (string.IsNullOrEmpty(t.Id) || string.IsNullOrEmpty(t.Name)) Errors.Add($"兵法空 id/name: {t.Id}");
            if (!ids.Add(t.Id)) Errors.Add($"兵法 id 重复: {t.Id}");
            if (string.IsNullOrEmpty(t.NameJp)) Errors.Add($"兵法缺日文原词 nameJp: {t.Id}");
            if (t.School is not ("fire" or "water" or "stone" or "heal" or "special"))
                Errors.Add($"兵法 school 非法: {t.Id}({t.School})");
            if (t.Target is not ("one" or "all" or "ally" or "allyAll"))   // CL-21：ally=友军单体/allyAll=友军全体（回復族）
                Errors.Add($"兵法 target 非法: {t.Id}({t.Target})");
            if (t.Sp <= 0) Errors.Add($"兵法 SP≤0: {t.Id}");
            if (t.Power < 0) Errors.Add($"兵法 power 负值: {t.Id}");
            if (t.LearnLevel < 1) Errors.Add($"兵法 learnLevel<1: {t.Id}");
        }
        foreach (var g in Generals)
            foreach (var tid in g.Tactics)
            {
                // 表内查找而非 _tactics 字典：Data.Load 外手工构造的实例同样可校验（selftest 红 bar 用）
                var t = Tactics.FirstOrDefault(x => x.Id == tid);
                if (t == null) { Errors.Add($"武将 {g.Id} 习得死链兵法: {tid}"); continue; }
                // CL-21：heal/special 效果门已于 CL-118/119 分批落地；
                // 未实装 effect 的 special 计走默认伤害路径（可玩），不再拦习得。
            }
    }
}