using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Tstd.Core;

/// 数据目录：加载 res://data 下全部 JSON 并执行启动校验（docs/05 §7）。
public class Data
{
    public Dictionary<string, GeneralDef> Generals { get; } = new();
    public Dictionary<string, ItemDef> Items { get; } = new();
    public Dictionary<string, TacticDef> Tactics { get; } = new();
    public Dictionary<string, AchievementDef> Achievements { get; } = new();
    public Dictionary<string, CosmeticDef> Cosmetics { get; } = new();
    public Dictionary<string, MapDef> Maps { get; } = new();
    public List<ChapterDef> Chapters { get; } = new();
    public List<string> Errors { get; } = new();

    public GeneralDef? GetGeneral(string id) => Generals.TryGetValue(id, out var v) ? v : null;
    public ItemDef? GetItem(string id) => Items.TryGetValue(id, out var v) ? v : null;
    public CosmeticDef? GetCosmetic(string id) => Cosmetics.TryGetValue(id, out var v) ? v : null;
        public TacticDef? GetTactic(string id) => Tactics.TryGetValue(id, out var v) ? v : null;
    public MapDef? GetMap(string id) => Maps.TryGetValue(id, out var v) ? v : null;

    private static readonly JsonSerializerOptions JsonOpt = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static Data Load()
    {
        var d = new Data();
        d.LoadDict<GeneralDef>("res://data/generals.json", d.Generals, "武将");
        d.LoadDict<ItemDef>("res://data/items.json", d.Items, "道具");
        d.LoadDict<TacticDef>("res://data/tactics.json", d.Tactics, "计策");

        var dir = DirAccess.Open("res://data/maps");
        if (dir == null)
        {
            d.Errors.Add("无法打开目录 res://data/maps");
        }
        else
        {
            dir.ListDirBegin();
            string fn = dir.GetNext();
            while (fn != "")
            {
                if (!dir.CurrentIsDir() && fn.EndsWith(".json"))
                {
                    var map = d.ParseOne<MapDef>("res://data/maps/" + fn);
                    if (map != null)
                    {
                        if (string.IsNullOrEmpty(map.Id)) d.Errors.Add(fn + ": 缺少 id");
                        else if (!d.Maps.TryAdd(map.Id, map)) d.Errors.Add("地图 id 重复: " + map.Id);
                    }
                }
                fn = dir.GetNext();
            }
            dir.ListDirEnd();
        }

        var chapters = d.ParseList<ChapterDef>("res://data/story/chapters.json");
        if (chapters != null) d.Chapters.AddRange(chapters);
        else d.Errors.Add("加载 res://data/story/chapters.json 失败");

        var achFile = d.ParseOne<AchievementFile>("res://data/achievements.json");
        if (achFile != null)
        {
            foreach (var c in achFile.Cosmetics)
            {
                if (string.IsNullOrEmpty(c.Id)) { d.Errors.Add("外观存在空 id"); continue; }
                if (!d.Cosmetics.TryAdd(c.Id, c)) d.Errors.Add("外观 id 重复: " + c.Id);
            }
            foreach (var a in achFile.Achievements)
            {
                if (string.IsNullOrEmpty(a.Id)) { d.Errors.Add("成就存在空 id"); continue; }
                if (!d.Achievements.TryAdd(a.Id, a)) { d.Errors.Add("成就 id 重复: " + a.Id); continue; }
                if (a.RewardId.Length > 0 && !d.Cosmetics.ContainsKey(a.RewardId))
                    d.Errors.Add("成就[" + a.Id + "] 奖励外观不存在: " + a.RewardId);
            }
        }
        else d.Errors.Add("加载 res://data/achievements.json 失败");

        d.Validate();
        return d;
    }

    private void LoadDict<T>(string path, Dictionary<string, T> target, string label) where T : HasId
    {
        var list = ParseList<T>(path);
        if (list == null) { Errors.Add("加载 " + path + " 失败"); return; }
        foreach (var item in list)
        {
            if (string.IsNullOrEmpty(item.Id)) { Errors.Add(label + " 存在空 id"); continue; }
            if (!target.TryAdd(item.Id, item)) Errors.Add(label + " id 重复: " + item.Id);
        }
    }

    private List<T>? ParseList<T>(string path)
    {
        string text = ReadFile(path);
        if (text.Length == 0) { Errors.Add("文件为空或不可读: " + path); return null; }
        try { return JsonSerializer.Deserialize<List<T>>(text, JsonOpt); }
        catch (JsonException e) { Errors.Add(path + " JSON 解析失败: " + e.Message); return null; }
    }

    private T? ParseOne<T>(string path) where T : class
    {
        string text = ReadFile(path);
        if (text.Length == 0) { Errors.Add("文件为空或不可读: " + path); return null; }
        try { return JsonSerializer.Deserialize<T>(text, JsonOpt); }
        catch (JsonException e) { Errors.Add(path + " JSON 解析失败: " + e.Message); return null; }
    }

    private static string ReadFile(string resPath)
    {
        if (!FileAccess.FileExists(resPath)) return "";
        using var f = FileAccess.Open(resPath, FileAccess.ModeFlags.Read);
        return f == null ? "" : f.GetAsText();
    }

    // ===== 校验 =====

    public static bool Walkable(MapDef m, char c) =>
        m.IsWorld ? ",.fbTC".Contains(c) : ".D".Contains(c);

    private static bool BlockedTile(MapDef m, char c) =>
        m.IsWorld ? (c == 'm' || c == 'w') : (c == '#' || c == 'W' || "TCKBXZGYLSsPpVvHhRr".Contains(c));

    private static string LegalChars(MapDef m) =>
        m.IsWorld ? ",.fmwTbC" : "#.DWTCKBXZGYLSsPpVvHhRr";

    private void Validate()
    {
        foreach (var map in Maps.Values)
        {
            string head = "地图[" + map.Id + "] ";
            if (map.Tiles.Count != map.H) Errors.Add(head + "行数 " + map.Tiles.Count + " != H " + map.H);
            for (int y = 0; y < map.Tiles.Count; y++)
            {
                string row = map.Tiles[y];
                if (row.Length != map.W)
                    Errors.Add(head + "第 " + y + " 行长度 " + row.Length + " != W " + map.W);
                foreach (char c in row)
                    if (!LegalChars(map).Contains(c))
                    { Errors.Add(head + "第 " + y + " 行存在非法字符: " + c); break; }
            }

            foreach (var e in map.Exits)
            {
                if (!InBounds(map, e.X, e.Y)) { Errors.Add(head + "出口越界 " + e.X + "," + e.Y); continue; }
                if (!Maps.ContainsKey(e.ToMap)) { Errors.Add(head + "出口指向不存在的地图: " + e.ToMap); continue; }
                var to = Maps[e.ToMap];
                if (!InBounds(to, e.ToX, e.ToY) || !Walkable(to, to.Tiles[e.ToY][e.ToX]))
                    Errors.Add(head + "出口落点不可走: " + e.ToMap + " " + e.ToX + "," + e.ToY);
            }

            var npcCells = new HashSet<string>();
            foreach (var n in map.Npcs)
            {
                if (!InBounds(map, n.X, n.Y)) { Errors.Add(head + "NPC 越界: " + n.Name); continue; }
                if (BlockedTile(map, map.Tiles[n.Y][n.X])) Errors.Add(head + "NPC 站在阻挡格: " + n.Name);
                if (!npcCells.Add(n.X + "," + n.Y)) Errors.Add(head + "NPC 重叠于 " + n.X + "," + n.Y);
                CheckJoinIds(head + "NPC[" + n.Name + "] ", n.JoinIds);
            }

            foreach (var t in map.Triggers)
            {
                if (!InBounds(map, t.X, t.Y)) { Errors.Add(head + "触发器越界"); continue; }
                if (string.IsNullOrEmpty(t.Flag)) Errors.Add(head + "触发器缺 Flag");
                if (t.Battle != null)
                    foreach (var en in t.Battle.Enemies)
                        if (GetGeneral(en) == null) Errors.Add(head + "固定战引用不存在武将: " + en);
                CheckJoinIds(head + "触发器[" + t.Flag + "] ", t.JoinIds);
            }

            foreach (var enc in map.Encounters)
            {
                if (enc.Rate < 1 || enc.Rate > 100) Errors.Add(head + "遭遇率越界: " + enc.Name);
                foreach (var en in enc.Enemies)
                    if (GetGeneral(en) == null) Errors.Add(head + "遭遇引用不存在武将: " + en);
            }
        }

        if (Chapters.Count == 0) Errors.Add("chapters.json 未定义任何章节");
        if (Cosmetics.Count == 0 && Achievements.Count > 0) Errors.Add("成就定义了但外观奖励表为空");
    }

    private void CheckJoinIds(string head, List<string>? joinIds)
    {
        if (joinIds == null) return;
        foreach (var id in joinIds)
        {
            var g = GetGeneral(id);
            if (g == null) Errors.Add(head + "加入不存在的武将: " + id);
            else if (g.Enemy) Errors.Add(head + "敌将不可直接加入: " + id);
        }
    }

    private static bool InBounds(MapDef m, int x, int y) =>
        x >= 0 && y >= 0 && x < m.W && y < m.H && y < m.Tiles.Count && x < m.Tiles[y].Length;
}

/// JSON 条目通用接口（要求有 id 字段）
public abstract class HasId
{
    public string Id { get; set; } = "";
}

/// achievements.json 的根结构
public class AchievementFile
{
    public List<CosmeticDef> Cosmetics { get; set; } = new();
    public List<AchievementDef> Achievements { get; set; } = new();
}
