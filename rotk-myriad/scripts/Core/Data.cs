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
}

public sealed class ItemDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = "consume";   // consume | weapon | armor
    public string Effect { get; set; } = "";        // heal | revive
    public int Value { get; set; }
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
    public int LearnLevel { get; set; } = 1;            // E:N-01 习得等级占位，正本导入后回验
    public string Desc { get; set; } = "";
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
}

public sealed class ExitDef { public int X { get; set; } public int Y { get; set; } public string ToMap { get; set; } = ""; public int ToX { get; set; } public int ToY { get; set; } }

public sealed class TriggerDef
{
    public int X { get; set; }
    public int Y { get; set; }
    public string Flag { get; set; } = "";
    public List<string> Before { get; set; } = new();
    public List<string> After { get; set; } = new();
    public List<string> JoinIds { get; set; } = new();
    public List<string> LeaveIds { get; set; } = new();   // CL-04 与 JoinIds 对偶：回城朱灵路昭离队（Q-05 取证后落数据）
    public int GiveGold { get; set; }
    public List<string> GiveItems { get; set; } = new();
    public BattleInfo? Battle { get; set; }
    public ExitDef? Warp { get; set; }
}

public sealed class MapDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsWorld { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public List<string> Tiles { get; set; } = new();   // 行字符串网格
    public List<NpcDef> Npcs { get; set; } = new();
    public List<ExitDef> Exits { get; set; } = new();
    public List<TriggerDef> Triggers { get; set; } = new();
    public List<EncounterDef> Encounters { get; set; } = new();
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
    public string Terrain { get; set; } = "";           // CL-09：战斗地形（遭遇/触发格字符；水源='~'）
    public string EnemyFormation { get; set; } = "";    // CL-09：敌阵型 id（空=散開；敌军分配待取证）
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
    public GeneralDef? GetGeneral(string id) => _generals.GetValueOrDefault(id);
    public ItemDef? GetItem(string id) => _items.GetValueOrDefault(id);
    public TacticDef? GetTactic(string id) => _tactics.GetValueOrDefault(id);
    public FormationDef? GetFormation(string id) => _formations.GetValueOrDefault(id);
    public MonsterDef? GetMonster(string id) => _monsters.GetValueOrDefault(id);

    private static readonly JsonSerializerOptions Opt = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };

    public static Data Load()
    {
        var d = new Data();
        string root = ProjectSettings.GlobalizePath("res://data");
        d.Generals.AddRange(LoadList<GeneralDef>(Path.Combine(root, "generals.json"), d, "武将"));
        d.Items.AddRange(LoadList<ItemDef>(Path.Combine(root, "items.json"), d, "道具"));
        d.Tactics.AddRange(LoadList<TacticDef>(Path.Combine(root, "tactics.json"), d, "兵法"));
        d.Formations.AddRange(LoadList<FormationDef>(Path.Combine(root, "formations.json"), d, "阵型"));
        d.Monsters.AddRange(LoadList<MonsterDef>(Path.Combine(root, "monsters.json"), d, "敌将"));
        d.Chapters.AddRange(LoadList<ChapterDef>(Path.Combine(root, "chapters.json"), d, "章节"));
        string mapDir = Path.Combine(root, "maps");
        if (Directory.Exists(mapDir))
            foreach (var f in Directory.GetFiles(mapDir, "*.json"))
            {
                try
                {
                    var m = JsonSerializer.Deserialize<MapDef>(File.ReadAllText(f), Opt);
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
            if (File.Exists(path))
                list.AddRange(JsonSerializer.Deserialize<List<T>>(File.ReadAllText(path), Opt) ?? new List<T>());
        }
        catch (Exception e) { d.Errors.Add(label + "表: " + e.Message); }
        return list;
    }

    /// <summary>加载期校验：核心契约（空 id/名字、负值、死链）一律落地即拦。</summary>
    public void Validate()
    {
        foreach (var g in Generals)
        {
            if (string.IsNullOrEmpty(g.Id) || string.IsNullOrEmpty(g.Name)) Errors.Add($"武将空 id/name: {g.Id}");
            if (g.Hp < 1) Errors.Add($"武将 Hp<1: {g.Id}");
            if (g.Str < 0 || g.Def < 0 || g.Spd < 0 || g.Int < 0 || g.Lv < 1) Errors.Add($"武将负值属性: {g.Id}");
        }
        foreach (var it in Items)
            if (string.IsNullOrEmpty(it.Id) || string.IsNullOrEmpty(it.Name)) Errors.Add($"道具空 id/name: {it.Id}");
        foreach (var m in Maps)
        {
            if (string.IsNullOrEmpty(m.Id) || string.IsNullOrEmpty(m.Name)) Errors.Add($"地图空 id/name");
            if (m.W <= 0 || m.H <= 0 || m.Tiles.Count != m.H) Errors.Add($"地图尺寸/网格不符: {m.Id}");
            else foreach (var row in m.Tiles)
                if (row.Length != m.W) { Errors.Add($"地图行宽不符: {m.Id}"); break; }
            foreach (var e in m.Exits)
                if (GetMap(e.ToMap) == null) Errors.Add($"地图 {m.Id} 出口死链: {e.ToMap}");
            foreach (var n in m.Npcs)
            {
                if (string.IsNullOrEmpty(n.Name)) Errors.Add($"地图 {m.Id} NPC 空名");
                if (m.W > 0 && m.H > 0 && (n.X < 0 || n.Y < 0 || n.X >= m.W || n.Y >= m.H))
                    Errors.Add($"地图 {m.Id} NPC 坐标越界: {n.Name}({n.X},{n.Y}) 越出 {m.W}x{m.H}");
            }
            if (m.W > 0 && m.H > 0)
                foreach (var t in m.Triggers)
                    if (t.X < 0 || t.Y < 0 || t.X >= m.W || t.Y >= m.H)
                        Errors.Add($"地图 {m.Id} 触发器坐标越界: {t.Flag}({t.X},{t.Y}) 越出 {m.W}x{m.H}");
        }
        foreach (var c in Chapters)
        {
            if (string.IsNullOrEmpty(c.Id) || string.IsNullOrEmpty(c.Title)) Errors.Add($"章节空 id/title: {c.Id}");
            if (GetMap(c.StartMap) == null) Errors.Add($"章节起始图死链: {c.Id}→{c.StartMap}");
        }
        ValidateTactics();
        ValidateFormations();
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
            if (t.Target is not ("one" or "all"))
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
                if (t.School is "heal" or "special")
                    Errors.Add($"兵法 {tid}({t.School}) 效果 CL-21 前不可被 {g.Id} 习得");
            }
    }
}