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
    public string Name { get; set; } = "";
    public int Mp { get; set; }
    public string Target { get; set; } = "enemy";   // enemy | ally | allEnemy | allAlly
    public int Power { get; set; }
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
}

public sealed class Data
{
    public List<GeneralDef> Generals { get; } = new();
    public List<ItemDef> Items { get; } = new();
    public List<TacticDef> Tactics { get; } = new();
    public List<MonsterDef> Monsters { get; } = new();
    public List<MapDef> Maps { get; } = new();
    public List<ChapterDef> Chapters { get; } = new();
    public List<string> Errors { get; } = new();

    private readonly Dictionary<string, MapDef> _maps = new();
    private readonly Dictionary<string, GeneralDef> _generals = new();
    private readonly Dictionary<string, ItemDef> _items = new();
    private readonly Dictionary<string, TacticDef> _tactics = new();
    private readonly Dictionary<string, MonsterDef> _monsters = new();

    public MapDef? GetMap(string id) => _maps.GetValueOrDefault(id);
    public GeneralDef? GetGeneral(string id) => _generals.GetValueOrDefault(id);
    public ItemDef? GetItem(string id) => _items.GetValueOrDefault(id);
    public TacticDef? GetTactic(string id) => _tactics.GetValueOrDefault(id);
    public MonsterDef? GetMonster(string id) => _monsters.GetValueOrDefault(id);

    private static readonly JsonSerializerOptions Opt = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };

    public static Data Load()
    {
        var d = new Data();
        string root = ProjectSettings.GlobalizePath("res://data");
        d.Generals.AddRange(LoadList<GeneralDef>(Path.Combine(root, "generals.json"), d, "武将"));
        d.Items.AddRange(LoadList<ItemDef>(Path.Combine(root, "items.json"), d, "道具"));
        d.Tactics.AddRange(LoadList<TacticDef>(Path.Combine(root, "tactics.json"), d, "兵法"));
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
    }
}