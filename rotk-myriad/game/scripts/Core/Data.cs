using System;
using System.Collections.Generic;
using System.Linq;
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
        if (chapters != null)
        {
            foreach (var ch in chapters)   // 第 25 轮：[null,...] 静默产出 null 元素不得进运行时 Chapters（SyncChapter/章链遍历的 NRE 源），消费处过滤+报错
            {
                if (ch == null) { d.Errors.Add("res://data/story/chapters.json 存在 null 元素（System.Text.Json 对 [null,...] 不抛错）"); continue; }
                d.Chapters.Add(ch);
            }
        }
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
            if (item == null) { Errors.Add(path + " 存在 null 元素（System.Text.Json 对 [null,...] 不抛错，静默产出 null 条目）"); continue; }   // 第 25 轮：null 条目取 item.Id 即 NRE 逃出 Data.Load → Main._Ready 黑屏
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
                if (e == null) { Errors.Add(head + "Exits 含 null 元素（System.Text.Json 对 [null,...] 不抛错）"); continue; }   // 第 25 轮：null 出口取 e.X 即 NRE
                if (!InBounds(map, e.X, e.Y)) { Errors.Add(head + "出口越界 " + e.X + "," + e.Y); continue; }
                if (!Maps.ContainsKey(e.ToMap)) { Errors.Add(head + "出口指向不存在的地图: " + e.ToMap); continue; }
                var to = Maps[e.ToMap];
                if (!InBounds(to, e.ToX, e.ToY) || !Walkable(to, to.Tiles[e.ToY][e.ToX]))
                    Errors.Add(head + "出口落点不可走: " + e.ToMap + " " + e.ToX + "," + e.ToY);
            }

            ValidateMapNpcs(map, Errors,
                id => Maps.TryGetValue(id, out var mv) ? mv : null,
                id => Generals.TryGetValue(id, out var gv) ? gv : null,
                id => Items.ContainsKey(id));
            ValidateMapTriggers(map, Errors,
                id => Maps.TryGetValue(id, out var mv) ? mv : null,
                id => Generals.TryGetValue(id, out var gv) ? gv : null,
                id => Items.ContainsKey(id));
            ValidateMapEncounters(map, Errors, id => Generals.TryGetValue(id, out var gv) ? gv : null);
        }

        ValidateChapters(Chapters, Errors);
        ValidateItems(Items.Values, Errors);   // 第 27 轮：道具卡数据契约（旧 Validate 只管地图/章节，道具自身零校验）
        ValidateGenerals(Generals.Values, Errors, id => Items.TryGetValue(id, out var gv) ? gv : null);   // 第 28 轮：武将卡数据契约（95 将此前零校验）
        ValidateTactics(Tactics.Values, Errors);   // 第 28 轮：计策卡数据契约（26 计此前零校验）
    }

    /// <summary>道具卡数据契约校验（第 27 轮，承接 UseItem/ChooseItem 道具使用域）：
    /// Type 未知→两处使用链的 Type 分支全不命中（装备 UI 无入口、consume 分支不进）；consume 缺 Effect
    /// →静默走兜底 desc 展示；Effect 未接线（新增效果只改了数据没改引擎）→战斗内白名单拒用但玩家拿到
    /// 「无反应」道具；heal/revive Value≤0→扣道具零回复；weapon/armor 攻防非正→装备后属性反降。返回原样错误列表（便于单测）。</summary>
    public static void ValidateItems(IEnumerable<ItemDef>? items, List<string> errors)
    {
        if (items == null) return;
        foreach (var it in items)
        {
            if (it == null) { errors.Add("道具清单存在 null 元素（System.Text.Json 对 [null,...] 不抛错）"); continue; }
            if (string.IsNullOrEmpty(it.Id)) { errors.Add("道具存在空 id"); continue; }
            string head = "道具[" + it.Id + "] ";
            if (it.Type != "weapon" && it.Type != "armor" && it.Type != "mount" && it.Type != "accessory" && it.Type != "consume" && it.Type != "key")
                errors.Add(head + "未知类型: " + it.Type + "（weapon/armor/mount/accessory/consume/key）");
            if (it.Type == "consume")
            {
                if (string.IsNullOrEmpty(it.Effect)) errors.Add(head + "消耗品缺 Effect（使用链无分支可命中）");
                else if (it.Effect != "heal" && it.Effect != "revive" && it.Effect != "crit" && it.Effect != "teleport" && it.Effect != "provision")
                    errors.Add(head + "未接线效果: " + it.Effect + "（已接线=heal/revive/crit/teleport/provision，新增效果须同步引擎白名单）");
                if ((it.Effect == "heal" || it.Effect == "revive") && it.Value <= 0)
                    errors.Add(head + "治疗/救醒量非正: " + it.Value + "（扣道具零回复/半血下限失效）");
            }
            if (it.Price < 0) errors.Add(head + "价格为负: " + it.Price);
            if (it.Type == "weapon" && it.Atk <= 0) errors.Add(head + "武器攻击非正: " + it.Atk);
            if (it.Type == "armor" && it.Def <= 0) errors.Add(head + "防具防御非正: " + it.Def);
        }
    }

    /// <summary>武将卡数据契约校验（第 28 轮，承接 EffSpeed/先攻/会心/撤退/装备消费链）：
    /// Id 空/重复→GetGeneral 查找失败或歧义；Name 空→战报/菜单渲染空串；Str/Int/Speed/Grow* 负值→公式输入越界；
    /// Hp 非正→MaxHp=Hp×1.12^(Lv-1) 全程非正（不可战胜/不可战败的战斗壳）；Weapon/Armor 死链或类型不符
    /// （防具槽别塞武器）→WeaponAtk/ArmorDef silently 0，挂羊头零加成。
    /// N-04 挂起值（Speed 缺省 0 十八条 / Hp>255 五十五条 / Grow* 缺失七十二条）为复刻假设留痕项，不拦截——按正本导入后回验。
    /// 口径同 ValidateItems：显式 errors + 注入查表（itemExists）。返回原样错误列表（便于单测）。</summary>
    public static void ValidateGenerals(IEnumerable<GeneralDef>? gens, List<string> errors, Func<string, ItemDef?> itemLookup)
    {
        if (gens == null) return;
        var seen = new HashSet<string>();
        foreach (var g in gens)
        {
            if (g == null) { errors.Add("武将清单存在 null 元素（System.Text.Json 对 [null,...] 不抛错，静默产出 null 条目）"); continue; }
            if (string.IsNullOrEmpty(g.Id)) { errors.Add("武将存在空 id"); continue; }
            string head = "武将[" + g.Id + "] ";
            if (!seen.Add(g.Id)) errors.Add(head + "id 重复（GetGeneral 查找歧义/静默取首条）");
            if (string.IsNullOrEmpty(g.Name)) errors.Add(head + "缺 Name（战报/目标菜单渲染空串）");
            if (g.Str < 0) errors.Add(head + "武力为负: " + g.Str);
            if (g.Int < 0) errors.Add(head + "智力为负: " + g.Int);
            if (g.Hp < 1) errors.Add(head + "初始兵力非正: " + g.Hp + "（MaxHp=Hp×1.12^(Lv-1) 全程非正：不可战败/不可战胜的战斗壳）");
            if (g.Speed < 0) errors.Add(head + "速度为负: " + g.Speed + "（先攻/会心/撤退三维全偏）");
            if (g.GrowHp < 0) errors.Add(head + "GrowHp 为负: " + g.GrowHp);
            if (g.GrowStr < 0) errors.Add(head + "GrowStr 为负: " + g.GrowStr);
            if (g.GrowInt < 0) errors.Add(head + "GrowInt 为负: " + g.GrowInt);
            if (!string.IsNullOrEmpty(g.Weapon))
            {
                var w = itemLookup(g.Weapon);
                if (w == null) errors.Add(head + "Weapon 死链: " + g.Weapon + "（装备加成静默为 0）");
                else if (w.Type != "weapon") errors.Add(head + "Weapon 类型不符: " + g.Weapon + "(" + w.Type + ")，防具/饰品不得塞进武器槽");
            }
            if (!string.IsNullOrEmpty(g.Armor))
            {
                var a = itemLookup(g.Armor);
                if (a == null) errors.Add(head + "Armor 死链: " + g.Armor + "（装备加成静默为 0）");
                else if (a.Type != "armor") errors.Add(head + "Armor 类型不符: " + g.Armor + "(" + a.Type + ")，武器/饰品不得塞进防具槽");
            }
        }
    }

    /// <summary>计策卡数据契约校验（第 28 轮，承接 ChooseTactic/TacticDamage/BattleScene 菜单消费链）：
    /// Id 空/重复→LearnedTactics 按 Id 习得/查找失败；School/Target 出 Models 注释枚举→ChooseTactic 分流
    /// （needAllyTarget/needEnemyTarget）与目标索引校验落空，敌我索引错配；Mp<1→零耗施法；
    /// heal/fire/water/stone 系 Power 非正→治疗量/伤害公式（Power×军师属性/256×随机）归零，空放一次；
    /// LearnLevel<1 无习得路径/>MaxLevel(50)→等级封顶后永不可习得的死内容。
    /// assist/support/special 系 Power 不参与任何公式（疑心/离间/暗杀/完生按 Id 分流，缩地/烟遁战斗外使用），0 为设计值不拦；
    /// N-01 挂起（兵法表正本未定位，26→60 条导入中）不动数值。</summary>
    public static void ValidateTactics(IEnumerable<TacticDef>? tacs, List<string> errors)
    {
        if (tacs == null) return;
        var seen = new HashSet<string>();
        foreach (var t in tacs)
        {
            if (t == null) { errors.Add("计策清单存在 null 元素（System.Text.Json 对 [null,...] 不抛错，静默产出 null 条目）"); continue; }
            if (string.IsNullOrEmpty(t.Id)) { errors.Add("计策存在空 id"); continue; }
            string head = "计策[" + t.Id + "] ";
            if (!seen.Add(t.Id)) errors.Add(head + "id 重复（LearnedTactics/查找失败）");
            if (string.IsNullOrEmpty(t.Name)) errors.Add(head + "缺 Name（计策菜单/习得提示渲染空串）");
            if (t.School != "fire" && t.School != "water" && t.School != "stone"
                && t.School != "heal" && t.School != "assist" && t.School != "support" && t.School != "special")
                errors.Add(head + "未知学派: " + t.School + "（fire/water/stone/heal/assist/support/special，注释枚举外→ChooseTactic 分流落空）");
            if (t.Target != "one" && t.Target != "allEnemies" && t.Target != "oneAlly" && t.Target != "allAllies"
                && t.Target != "allAlly" && t.Target != "field" && t.Target != "self")
                errors.Add(head + "未知目标域: " + t.Target + "（one/allEnemies/oneAlly/allAllies/allAlly/field/self）");
            if (t.Mp < 1) errors.Add(head + "SP 消耗非正: " + t.Mp + "（零耗施法）");
            if ((t.School == "heal" || t.School == "fire" || t.School == "water" || t.School == "stone") && t.Power <= 0)
                errors.Add(head + "治疗/攻击系 Power 非正: " + t.Power + "（公式量归零，空放一次）");
            if (t.LearnLevel < 1 || t.LearnLevel > 50)
                errors.Add(head + "习得等级越界: " + t.LearnLevel + "（<1 开局即得或缺路径；>50 超过 MaxLevel 永不可习得=死内容）");
        }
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
            if (ch == null) { errors.Add("章节[" + i + "] 为 null（System.Text.Json 对 [null,...] 不抛错，静默产出 null 条目）"); continue; }   // 第 25 轮：null 条目取 ch.Id 即 NRE（纯函数防护，与 Load 消费处过滤双保险）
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

    // ===== 第 22 轮：地图数据契约纯函数校验族（同 ValidateChapters 模式——显式 errors + 注入查表，可单测）=====

    /// <summary>NPC 契约：越界/站阻挡格/同格重叠/Warp 目标/Dialog 对白集合/JoinIds 引用与敌将禁入（既有），
    /// 补 LeaveIds 引用存在（拼错静默不离队）、Choices 契约（null 元素/Text/Note）、GiveItems 引用、
    /// RequiresFlag 空串（门控永假→notNow 永不消退，NPC 永久不可用）。</summary>
    public static void ValidateMapNpcs(MapDef map, List<string> errors, Func<string, MapDef?> mapLookup,
        Func<string, GeneralDef?> generalLookup, Func<string, bool> itemExists)
    {
        var npcCells = new HashSet<string>();
        foreach (var n in map.Npcs)
        {
            string head = "地图[" + map.Id + "] ";
            if (n == null) { errors.Add(head + "Npcs 含 null 元素（System.Text.Json 对 [null,...] 不抛错，静默产出 null 条目）"); continue; }   // 第 25 轮：null 条目取 n.X 即 NRE 逃出 Data.Load
            if (!InBounds(map, n.X, n.Y)) { errors.Add(head + "NPC 越界: " + n.Name); continue; }
            if (BlockedTile(map, map.Tiles[n.Y][n.X])) errors.Add(head + "NPC 站在阻挡格: " + n.Name);
            if (!npcCells.Add(n.X + "," + n.Y)) errors.Add(head + "NPC 重叠于 " + n.X + "," + n.Y);
            // NPC Warp 目标校验（#71 数据域审计补：与触发器 Warp 同口径——NpcDef.Warp 曾未建模，
            // cave1/jingzhou 两处副本入口的 Warp 被 JSON 静默丢弃，幽冥洞/英灵殿永久锁死）
            if (n.Warp != null) CheckWarp(head + "NPC[" + n.Name + "] ", n.Warp, "Warp", errors, mapLookup);
            if (n.RequiresFlag != null && n.RequiresFlag.Length == 0)
                errors.Add(head + "NPC[" + n.Name + "] RequiresFlag 为空串（门控永假，NPC 永久不可用）");
            // 对白集合边界（P2-8）：默认非空的 List（C# = new()）被 JSON 显式 null 覆盖 → 裸 foreach/拷贝构造 NRE。
            // 可空字段（DialogAfter/Note，List<string>?）的 null=设计上的缺表态，不校验。
            CheckLines(head + "NPC[" + n.Name + "] ", n.Dialog, "Dialog", errors);
            CheckJoinIds(head + "NPC[" + n.Name + "] ", n.JoinIds, errors, generalLookup);
            CheckLeaveIds(head + "NPC[" + n.Name + "] ", n.LeaveIds, errors, generalLookup);
            ValidateChoices(n.Choices, head + "NPC[" + n.Name + "] ", errors, itemExists);
            CheckItems(head + "NPC[" + n.Name + "] ", n.GiveItems, "GiveItems", errors, itemExists);
        }
    }

    /// <summary>触发器契约（第 22 轮核心）：OnArrive 按「出口→触发器」顺序执行、Flag 未置位才触发，
    /// 于是旧校验（越界/Flag/固定战自标记/Warp/对白/JoinIds）之外的以下数据形态全是静默失败——
    /// 无崩溃无提示，内容永久失效：
    /// ① 站阻挡格/与 NPC 同格/与出口同格 → 玩家永不可达或被出口抢先（NPC 早有阻挡格/重叠校验，触发器没有同口径）；
    /// ② Flag 同图重复 → 第二个永不执行；
    /// ③ NeedFlag 空串 → 门控永假；
    /// ④ 有奖励但无旗标写入口 → 每踩一次重复结算（Battle 分支 P1-2 已查，普通触发器漏查；
    ///    无奖励无写入口的 world1 t_gate_* 四例是可重复传送门设计，不拦）；
    /// ⑤ LeaveIds/PartyMode single:/GiveItems/Choices 引用与契约零校验（AddItem 不校验 id→幽灵入包；
    ///    EnterSoloLine 未知 id 静默空转→主线「走单骑」不发生的隐形锁）。</summary>
    public static void ValidateMapTriggers(MapDef map, List<string> errors, Func<string, MapDef?> mapLookup,
        Func<string, GeneralDef?> generalLookup, Func<string, bool> itemExists)
    {
        var npcCells = new HashSet<string>();
        foreach (var n in map.Npcs)
            if (n != null) npcCells.Add(n.X + "," + n.Y);   // 第 25 轮：Npcs null 元素跳过（与 ValidateMapNpcs 同源防护）
        var exitCells = new HashSet<string>();
        foreach (var e in map.Exits)
            if (e != null) exitCells.Add(e.X + "," + e.Y);
        var seenFlags = new HashSet<string>();
        foreach (var t in map.Triggers)
        {
            string head = "地图[" + map.Id + "] ";
            if (t == null) { errors.Add(head + "Triggers 含 null 元素（System.Text.Json 对 [null,...] 不抛错，静默产出 null 条目）"); continue; }   // 第 25 轮：null 条目取 t.X 即 NRE 逃出 Data.Load
            if (!InBounds(map, t.X, t.Y)) { errors.Add(head + "触发器越界"); continue; }
            if (string.IsNullOrEmpty(t.Flag)) errors.Add(head + "触发器缺 Flag");
            else if (!seenFlags.Add(t.Flag)) errors.Add(head + "触发器 Flag 同图重复: " + t.Flag + "（后一个永不执行）");
            // 可达性（P2-22）：阻挡格/NPC 同格玩家不可踏入；与出口同格被 OnArrive 出口分支抢先——均静默死内容
            if (BlockedTile(map, map.Tiles[t.Y][t.X]))
                errors.Add(head + "触发器[" + t.Flag + "] 站在阻挡格，玩家永不可达（静默死内容）");
            if (npcCells.Contains(t.X + "," + t.Y))
                errors.Add(head + "触发器[" + t.Flag + "] 与 NPC 同格（NPC 占位=阻挡，永不可达）");
            if (exitCells.Contains(t.X + "," + t.Y))
                errors.Add(head + "触发器[" + t.Flag + "] 与出口同格（OnArrive 先判出口→EnterMap，触发器永不执行）");
            if (t.NeedFlag != null && t.NeedFlag.Length == 0)
                errors.Add(head + "触发器[" + t.Flag + "] NeedFlag 为空串（门控永假，永不触发）");
            if (t.Battle != null)
            {
                if (t.Battle.Enemies == null) errors.Add(head + "触发器[" + t.Flag + "] Battle.Enemies 为 null（校验器自身 NRE 防护+报错）");
                else
                {
                    foreach (var en in t.Battle.Enemies)
                        if (generalLookup(en) == null) errors.Add(head + "固定战引用不存在武将: " + en);
                    // 同屏显示上限 4（FcBattle._displayCap 与 BattleScene 名/HP/▶ 标签同口径）：超限敌人可战斗但
                    // 无名/无血/无选中指示/无跳字（wuzhangyuan 终章战曾 5 敌，sunLi 完全不可见——P1-5）。加载期拦截数据越界。
                    if (t.Battle.Enemies.Count > 4)
                        errors.Add(head + "固定战[" + t.Flag + "] 敌数 " + t.Battle.Enemies.Count + " 超过同屏显示上限 4（第 5 个起不可见，请精简敌数）");
                    if (t.Battle.Enemies.Count == 0)
                        errors.Add(head + "固定战[" + t.Flag + "] 敌数为 0（无敌人战斗）");
                }
                // 固定战自标记约定：Flag 必须由自身 SetFlag/SetFlags/选项写（P1-2：
                // t_yiling/t_wuzhangyuan 曾缺自身旗标 → 战后 Flag 不落位，可重复触发终章战/重复结算 +9999 金）
                var writers = new List<string>();
                if (!string.IsNullOrEmpty(t.SetFlag)) writers.Add(t.SetFlag);
                if (t.SetFlags != null) writers.AddRange(t.SetFlags);
                if (t.Choices != null)
                    foreach (var ch in t.Choices)
                        if (ch != null && !string.IsNullOrEmpty(ch.SetFlag)) writers.Add(ch.SetFlag);
                if (!writers.Contains(t.Flag))
                    errors.Add(head + "固定战[" + t.Flag + "] 无自身旗标置位来源（战后可重复触发，请在 SetFlag/SetFlags/选项补自身 Flag）");
            }
            // 普通触发器「有奖励无写入口」同款重复结算（只拦带奖励的：无奖励的路标/Warp 传送门是可重复传送设计）
            if (t.Battle == null && (t.GiveGold != 0 || t.GiveProvisions != 0 || (t.JoinIds != null && t.JoinIds.Count > 0)
                || (t.GiveItems != null && t.GiveItems.Count > 0)
                || (t.Choices != null && t.Choices.Any(ch => ch != null && (ch.GiveGold != 0 || (ch.GiveItems != null && ch.GiveItems.Count > 0))))))
            {
                var w2 = new List<string>();
                if (!string.IsNullOrEmpty(t.SetFlag)) w2.Add(t.SetFlag);
                if (t.SetFlags != null) w2.AddRange(t.SetFlags);
                if (t.Choices != null)
                    foreach (var ch in t.Choices)
                        if (ch != null && !string.IsNullOrEmpty(ch.SetFlag)) w2.Add(ch.SetFlag);
                if (!w2.Contains(t.Flag))
                    errors.Add(head + "触发器[" + t.Flag + "] 有奖励但无自身旗标置位来源（Flag 永不写→每踩一次重复结算，请在 SetFlag/SetFlags/选项补自身 Flag）");
            }
            // 触发器 Warp 目标校验（P3-14：与 Exits 同口径——战后 Warp 指向不存在图=静默丢失）
            if (t.Warp != null) CheckWarp(head + "触发器[" + t.Flag + "] ", t.Warp, "Warp", errors, mapLookup);
            // 对白集合边界（P2-8：JSON 显式 null 覆盖 C# 默认值 → ShowMessages foreach NRE；空元素打爆单行渲染）
            CheckLines(head + "触发器[" + t.Flag + "] ", t.Before, "Before", errors);
            CheckLines(head + "触发器[" + t.Flag + "] ", t.After, "After", errors);
            CheckJoinIds(head + "触发器[" + t.Flag + "] ", t.JoinIds, errors, generalLookup);
            CheckLeaveIds(head + "触发器[" + t.Flag + "] ", t.LeaveIds, errors, generalLookup);
            if (!string.IsNullOrEmpty(t.PartyMode))
            {
                if (t.PartyMode.StartsWith("single:"))
                {
                    string sid = t.PartyMode.Substring(7);
                    if (sid.Length == 0 || generalLookup(sid) == null)
                        errors.Add(head + "触发器[" + t.Flag + "] PartyMode single:" + sid + " 引用不存在武将（EnterSoloLine 静默空转，单人线剧情不发生）");
                }
                else if (t.PartyMode != "restore")
                    errors.Add(head + "触发器[" + t.Flag + "] PartyMode 非法值: " + t.PartyMode + "（既非 single:<id> 也非 restore，静默无动作）");
            }
            CheckItems(head + "触发器[" + t.Flag + "] ", t.GiveItems, "GiveItems", errors, itemExists);
            ValidateChoices(t.Choices, head + "触发器[" + t.Flag + "] ", errors, itemExists);
        }
    }

    /// <summary>剧情选项契约（触发器/NPC 共用，第 22 轮补）：null 元素（ShowChoices 取 ch.Text NRE）、
    /// Text 缺失/空串（Label.Text=null 未定义）、Note null 元素（MsgPanel 单行渲染未定义）、
    /// GiveItems 引用存在（幽灵入包）。</summary>
    public static void ValidateChoices(List<ChoiceDef>? choices, string head, List<string> errors, Func<string, bool> itemExists)
    {
        if (choices == null) return;
        for (int i = 0; i < choices.Count; i++)
        {
            var ch = choices[i];
            if (ch == null) { errors.Add(head + "Choices[" + i + "] 为 null（ShowChoices 取 ch.Text NRE）"); continue; }
            if (string.IsNullOrEmpty(ch.Text)) errors.Add(head + "Choices[" + i + "] 缺 Text（选项行渲染未定义）");
            if (ch.Note != null)
                foreach (var l in ch.Note)
                    if (l == null) { errors.Add(head + "Choices[" + i + "].Note 含 null 元素（MsgPanel 单行渲染未定义）"); break; }
            CheckItems(head + "Choices[" + i + "]", ch.GiveItems, "GiveItems", errors, itemExists);
        }
    }

    /// <summary>遭遇契约（第 22 轮抽取+补）：Rate 越界/敌数上限/敌将引用（既有），
    /// 补 Chars 非单字符或 null 元素（`enc.Chars.Contains(c.ToString())` 永不匹配→死遭遇配置）、
    /// Chars/Enemies 显式 null（OnArrive/Validate 自身 NRE）。</summary>
    public static void ValidateMapEncounters(MapDef map, List<string> errors, Func<string, GeneralDef?> generalLookup)
    {
        foreach (var enc in map.Encounters)
        {
            string head = "地图[" + map.Id + "] ";
            if (enc == null) { errors.Add(head + "Encounters 含 null 元素（System.Text.Json 对 [null,...] 不抛错，静默产出 null 条目）"); continue; }   // 第 25 轮：null 条目取 enc.Rate 即 NRE 逃出 Data.Load
            if (enc.Rate < 1 || enc.Rate > 100) errors.Add(head + "遭遇率越界: " + enc.Name);
            if (enc.Enemies == null) { errors.Add(head + "遭遇[" + enc.Name + "] Enemies 为 null"); }
            else
            {
                foreach (var en in enc.Enemies)
                    if (generalLookup(en) == null) errors.Add(head + "遭遇引用不存在武将: " + en);
                if (enc.Enemies.Count > 4)
                    errors.Add(head + "遭遇[" + enc.Name + "] 敌数 " + enc.Enemies.Count + " 超过同屏显示上限 4（同固定战场口，P1-5）");
            }
            if (enc.Chars == null) { errors.Add(head + "遭遇[" + enc.Name + "] Chars 为 null"); }
            else
                foreach (var c in enc.Chars)
                    if (string.IsNullOrEmpty(c) || c.Length != 1)
                        errors.Add(head + "遭遇[" + enc.Name + "] Chars 元素非单字符: " + (c ?? "null") + "（Contains(c.ToString()) 永不匹配，死配置）");
        }
    }

    /// <summary>Warp 目标校验（NPC/触发器共用）：ToMap 存在 + 落点界内可走。</summary>
    private static void CheckWarp(string head, ExitDef warp, string field, List<string> errors, Func<string, MapDef?> mapLookup)
    {
        if (string.IsNullOrEmpty(warp.ToMap)) { errors.Add(head + field + " 缺 ToMap"); return; }
        var to = mapLookup(warp.ToMap);
        if (to == null) { errors.Add(head + field + " 指向不存在的地图: " + warp.ToMap); return; }
        if (!InBounds(to, warp.ToX, warp.ToY) || !Walkable(to, to.Tiles[warp.ToY][warp.ToX]))
            errors.Add(head + field + " 落点不可走: " + warp.ToMap + " " + warp.ToX + "," + warp.ToY);
    }

    /// <summary>加入武将引用校验：不存在直接报错；敌将不可直接加入（招降链之外）。</summary>
    private static void CheckJoinIds(string head, List<string>? joinIds, List<string> errors, Func<string, GeneralDef?> generalLookup)
    {
        if (joinIds == null) return;
        foreach (var id in joinIds)
        {
            var g = generalLookup(id);
            if (g == null) errors.Add(head + "加入不存在的武将: " + id);
            else if (g.Enemy) errors.Add(head + "敌将不可直接加入: " + id);
        }
    }

    /// <summary>离队武将引用存在性校验（第 22 轮补，与 CheckJoinIds 对称）：
    /// ApplyGains 对不在编的 leaveId 静默 continue——拼错/改名的 id 让「离队结算」从不发生且无提示。</summary>
    private static void CheckLeaveIds(string head, List<string>? leaveIds, List<string> errors, Func<string, GeneralDef?> generalLookup)
    {
        if (leaveIds == null) return;
        foreach (var id in leaveIds)
            if (generalLookup(id) == null) errors.Add(head + "离队不存在的武将: " + id);
    }

    /// <summary>奖励物品条目校验（第 22 轮补）："id:count" 的 id 必须存在——AddItem 不校验 id，
    /// 未知道具照样入包成幽灵条目（背包/装备界面显示裸 id）；空 id 条目（":1"）入包即蒸发。</summary>
    private static void CheckItems(string head, List<string>? items, string field, List<string> errors, Func<string, bool> itemExists)
    {
        if (items == null) return;
        foreach (var s in items)
        {
            var id = (s ?? "").Split(':')[0];
            if (string.IsNullOrEmpty(id)) errors.Add(head + field + " 条目缺道具 id: " + (s ?? "null"));
            else if (!itemExists(id)) errors.Add(head + field + " 引用不存在道具: " + s);
        }
    }

    /// <summary>对白集合边界校验（P2-8）：null 集合/ null 元素一律报错——
    /// JSON 显式 null 会覆盖 C# 默认值，裸 foreach 直接 NRE；Data 加载期拦截代替运行时崩溃。</summary>
    private static void CheckLines(string head, List<string>? lines, string field, List<string> errors)
    {
        if (lines == null) { errors.Add(head + field + " 为 null"); return; }
        foreach (var l in lines)
            if (l == null) { errors.Add(head + field + " 含 null 元素"); break; }
    }

    private static bool InBounds(MapDef m, int x, int y) =>
        x >= 0 && y >= 0 && x < m.W && y < m.H && y < m.Tiles.Count && x < m.Tiles[y].Length;
}

/// JSON 条目通用接口（要求有 id 字段）
public abstract class HasId
{
    public string Id { get; set; } = "";
}
