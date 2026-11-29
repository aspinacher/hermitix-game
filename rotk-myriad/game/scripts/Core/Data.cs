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
    public Dictionary<string, MapDef> Maps { get; } = new();
    public List<ChapterDef> Chapters { get; } = new();
    public List<string> Errors { get; } = new();

    public GeneralDef? GetGeneral(string id) => Generals.TryGetValue(id, out var v) ? v : null;
    public ItemDef? GetItem(string id) => Items.TryGetValue(id, out var v) ? v : null;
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
                // NPC Warp 目标校验（#71 数据域审计补：与触发器 Warp 同口径——NpcDef.Warp 曾未建模，
                // cave1/jingzhou 两处副本入口的 Warp 被 JSON 静默丢弃，幽冥洞/英灵殿永久锁死）
                if (n.Warp != null)
                {
                    if (!Maps.ContainsKey(n.Warp.ToMap)) Errors.Add(head + "NPC[" + n.Name + "] Warp 指向不存在的地图: " + n.Warp.ToMap);
                    else
                    {
                        var to = Maps[n.Warp.ToMap];
                        if (!InBounds(to, n.Warp.ToX, n.Warp.ToY) || !Walkable(to, to.Tiles[n.Warp.ToY][n.Warp.ToX]))
                            Errors.Add(head + "NPC[" + n.Name + "] Warp 落点不可走: " + n.Warp.ToMap + " " + n.Warp.ToX + "," + n.Warp.ToY);
                    }
                }
                // 对白集合边界（P2-8）：默认非空的 List（C# = new()）被 JSON 显式 null 覆盖 → 裸 foreach/拷贝构造 NRE。
                // 可空字段（DialogAfter/Note，List<string>?）的 null=设计上的缺表态，不校验。
                CheckLines(head + "NPC[" + n.Name + "] ", n.Dialog, "Dialog");
                CheckJoinIds(head + "NPC[" + n.Name + "] ", n.JoinIds);
            }

            foreach (var t in map.Triggers)
            {
                if (!InBounds(map, t.X, t.Y)) { Errors.Add(head + "触发器越界"); continue; }
                if (string.IsNullOrEmpty(t.Flag)) Errors.Add(head + "触发器缺 Flag");
                if (t.Battle != null)
                {
                    foreach (var en in t.Battle.Enemies)
                        if (GetGeneral(en) == null) Errors.Add(head + "固定战引用不存在武将: " + en);
                    // 同屏显示上限 4（FcBattle._displayCap 与 BattleScene 名/HP/▶ 标签同口径）：超限敌人可战斗但
                    // 无名/无血/无选中指示/无跳字（wuzhangyuan 终章战曾 5 敌，sunLi 完全不可见——P1-5）。加载期拦截数据越界。
                    if (t.Battle.Enemies.Count > 4)
                        Errors.Add(head + "固定战[" + t.Flag + "] 敌数 " + t.Battle.Enemies.Count + " 超过同屏显示上限 4（第 5 个起不可见，请精简敌数）");
                    // 固定战自标记约定：Flag 必须由自身 SetFlag/SetFlags/选项写（P1-2：
                    // t_yiling/t_wuzhangyuan 曾缺自身旗标 → 战后 Flag 不落位，可重复触发终章战/重复结算 +9999 金）
                    var writers = new List<string>();
                    if (!string.IsNullOrEmpty(t.SetFlag)) writers.Add(t.SetFlag);
                    if (t.SetFlags != null) writers.AddRange(t.SetFlags);
                    if (t.Choices != null)
                        foreach (var ch in t.Choices)
                            if (!string.IsNullOrEmpty(ch.SetFlag)) writers.Add(ch.SetFlag);
                    if (!writers.Contains(t.Flag))
                        Errors.Add(head + "固定战[" + t.Flag + "] 无自身旗标置位来源（战后可重复触发，请在 SetFlag/SetFlags/选项补自身 Flag）");
                }
                // 触发器 Warp 目标校验（P3-14：与 Exits 同口径——旧校验只管 Exits，战后 Warp 指向不存在图=静默丢失）
                if (t.Warp != null)
                {
                    if (!Maps.ContainsKey(t.Warp.ToMap)) Errors.Add(head + "触发器[" + t.Flag + "] Warp 指向不存在的地图: " + t.Warp.ToMap);
                    else
                    {
                        var to = Maps[t.Warp.ToMap];
                        if (!InBounds(to, t.Warp.ToX, t.Warp.ToY) || !Walkable(to, to.Tiles[t.Warp.ToY][t.Warp.ToX]))
                            Errors.Add(head + "触发器[" + t.Flag + "] Warp 落点不可走: " + t.Warp.ToMap + " " + t.Warp.ToX + "," + t.Warp.ToY);
                    }
                }
                // 对白集合边界（P2-8：JSON 显式 null 覆盖 C# 默认值 → ShowMessages foreach NRE；空元素打爆单行渲染）
                CheckLines(head + "触发器[" + t.Flag + "] ", t.Before, "Before");
                CheckLines(head + "触发器[" + t.Flag + "] ", t.After, "After");
                CheckJoinIds(head + "触发器[" + t.Flag + "] ", t.JoinIds);
            }

            foreach (var enc in map.Encounters)
            {
                if (enc.Rate < 1 || enc.Rate > 100) Errors.Add(head + "遭遇率越界: " + enc.Name);
                foreach (var en in enc.Enemies)
                    if (GetGeneral(en) == null) Errors.Add(head + "遭遇引用不存在武将: " + en);
                if (enc.Enemies.Count > 4)
                    Errors.Add(head + "遭遇[" + enc.Name + "] 敌数 " + enc.Enemies.Count + " 超过同屏显示上限 4（同固定战场口，P1-5）");
            }
        }

        ValidateChapters(Chapters, Errors);
    }

    /// <summary>章节数据边界校验（第 16 轮，承接 ShowChapterIntro/NewGame/SyncChapter 的数据面）：
    /// Title 缺失→章节头渲染「——  ——」；StartFlag 缺失/重复→ResetToInitialState 与 SyncChapter
    /// 章号推进静默失效（封顶或按最大序号跳章）；EndFlag 缺失/重复→章末无法置位、后续章节内容锁死；
    /// Intro 元素 null→MsgPanel 单行 Label.Text=null 未定义行为（与 Before/After 的 P2-8 同款）。
    /// 口径同 CheckLines：加载期拦截代替运行时崩溃。返回原样错误列表（便于单测）。</summary>
    public static void ValidateChapters(List<ChapterDef> chapters, List<string> errors)
    {
        if (chapters == null || chapters.Count == 0) { errors.Add("chapters.json 未定义任何章节"); return; }
        var seenStart = new HashSet<string>();
        var seenEnd = new HashSet<string>();
        for (int i = 0; i < chapters.Count; i++)
        {
            var ch = chapters[i];
            string head = "章节[" + (string.IsNullOrEmpty(ch.Id) ? i.ToString() : ch.Id) + "] ";
            if (string.IsNullOrEmpty(ch.Id)) errors.Add(head + "缺 Id");
            if (string.IsNullOrEmpty(ch.Title)) errors.Add(head + "缺 Title（章节头渲染为空）");
            if (string.IsNullOrEmpty(ch.StartFlag)) errors.Add(head + "缺 StartFlag（新游戏落旗/章号推进失效）");
            else if (!seenStart.Add(ch.StartFlag)) errors.Add(head + "StartFlag 重复: " + ch.StartFlag + "（章号按最大序号重算会跳章）");
            if (string.IsNullOrEmpty(ch.EndFlag)) errors.Add(head + "缺 EndFlag（章末旗标无法置位，后续章节内容锁死）");
            else if (!seenEnd.Add(ch.EndFlag)) errors.Add(head + "EndFlag 重复: " + ch.EndFlag);
            if (ch.Intro != null)
                foreach (var l in ch.Intro)
                    if (l == null) { errors.Add(head + "Intro 含 null 元素（MsgPanel 单行渲染未定义行为）"); break; }
        }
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

    /// <summary>对白集合边界校验（P2-8）：null 集合/ null 元素一律报错——
    /// JSON 显式 null 会覆盖 C# 默认值，裸 foreach 直接 NRE；Data 加载期拦截代替运行时崩溃。</summary>
    private void CheckLines(string head, List<string>? lines, string field)
    {
        if (lines == null) { Errors.Add(head + field + " 为 null"); return; }
        foreach (var l in lines)
            if (l == null) { Errors.Add(head + field + " 含 null 元素"); break; }
    }

    private static bool InBounds(MapDef m, int x, int y) =>
        x >= 0 && y >= 0 && x < m.W && y < m.H && y < m.Tiles.Count && x < m.Tiles[y].Length;
}

/// JSON 条目通用接口（要求有 id 字段）
public abstract class HasId
{
    public string Id { get; set; } = "";
}
