using System.Collections.Generic;
using System.Linq;

namespace Tstd.Core;

/// 全局游戏状态：队伍/背包/旗标/位置/经济/计策习得。场景无关，纯逻辑。
public class GameState
{
    public const int PartyMax = 7;
    public const int MaxLevel = 50;

    public int Chapter { get; set; } = 1;
    public HashSet<string> Flags { get; } = new();
    public HashSet<string> LearnedTactics { get; } = new();   // 计策全队共享习得 [docs/03 §6]
    public int Gold { get; set; }
    public int Provisions { get; set; }
    public string Map { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public string TownReturnMap { get; set; } = "";           // 全灭撤回点（最近到访城镇）
    public int TownReturnX { get; set; }
    public int TownReturnY { get; set; }
    public List<string> VisitedTowns { get; } = new();
    public List<GeneralState> Party { get; } = new();
    public List<GeneralState> Reserve { get; } = new();
    public Dictionary<string, int> Bag { get; } = new();

    // ===== 军师与计略 SP 池 [吞2 机制：军师设定后方可使用谋略；SP 为全队共享池] =====
    public string StrategistId { get; set; } = "";
    public List<GeneralState> PartyBackup { get; set; } = new();   // 双线切换备份编队
    public int SpPool { get; set; }
    public int SpMax { get; set; }

    /// 任命军师（行军队伍中智力>武力者方可）；空串=解除。返回 false=对象不存在/不在行军或不堪资格（智≤武），未任命。
    public bool SetStrategist(string id)
    {
        if (id.Length == 0) { StrategistId = ""; RecomputeSp(); return true; }
        var g = Party.FirstOrDefault(x => x.Id == id);   // 第 7 轮打磨：仅行军成员可任命——RecomputeSp/AutoAppointStrategist/Strategist 三处均只扫行军，预备任命即 SpMax 恒 0 的静默死局（UI 无此入口，API 侧纵深对齐）
        if (g == null || !g.IsStrategist) return false;   // 资格校验：否则 RecomputeSp 见 Strategist()!=StrategistId → SpMax=0 计策全禁
        StrategistId = id;
        RecomputeSp();
        return true;
    }

    /// 空缺时自动任命智力最高的合格者（QoL；编成所可手动改，P4）。
    public void AutoAppointStrategist()
    {
        if (StrategistId.Length > 0 && HasGeneral(StrategistId)) { RecomputeSp(); return; }
        GeneralState? best = null;
        foreach (var g in Party)
        {
            if (!g.IsStrategist) continue;
            if (best == null || g.Def.Int > best.Def.Int) best = g;
        }
        StrategistId = best?.Id ?? "";
        RecomputeSp();
    }

    /// SP 上限由军师智力与等级决定 [复刻采用]。
    public void RecomputeSp()
    {
        // SP 由「已任命的行军军师」决定（按 Id 查找）：此前误用 Strategist()（在队最高智候选）与 StrategistId 比对，
        // 编入更高智武将后候选≠任命 → SpMax 直接归零、计策全禁（ST-MS1 暴露的既有缺陷）
        var s = Party.FirstOrDefault(g => g.Id == StrategistId);
        if (s == null || !s.IsStrategist) { SpMax = 0; SpPool = 0; return; }
        SpMax = 20 + s.Def.Int / 5 + s.Level * 2;
        SpPool = SpMax;   // 重算即回满（任命/升级/读档时机触发；战斗内不重算）
        if (SpPool < SpMax && SpPool == 0) SpPool = SpMax;   // 保底：任命后立即可用
    }

    // ===== 编成所 API [吞2：出战=编队前5位；军师独立任命] =====

    public bool SwapParty(int a, int b)
    {
        if (a < 0 || b < 0 || a >= Party.Count || b >= Party.Count || a == b) return false;
        (Party[a], Party[b]) = (Party[b], Party[a]);
        return true;
    }

    public bool MoveToReserve(int partyIdx)
    {
        if (partyIdx < 0 || partyIdx >= Party.Count || Party.Count <= 1) return false;
        if (Party[partyIdx].Id == StrategistId) StrategistId = "";
        Reserve.Add(Party[partyIdx]);
        Party.RemoveAt(partyIdx);
        AutoAppointStrategist();
        return true;
    }

    public bool MoveToParty(int reserveIdx)
    {
        if (reserveIdx < 0 || reserveIdx >= Reserve.Count || Party.Count >= PartyMax) return false;
        Party.Add(Reserve[reserveIdx]);
        Reserve.RemoveAt(reserveIdx);
        AutoAppointStrategist();
        return true;
    }

    public bool Dismiss(string id) => Dismiss(id, out _);

    /// 解雇武将（装备/坐骑/饰品回包）。最后一名行军成员不可解雇（保底留 1 人，否则战斗层 Current() 越界，P1b）。
    public bool Dismiss(string id, out string? msg)
    {
        msg = null;
        var g = Party.FirstOrDefault(x => x.Id == id) ?? Reserve.FirstOrDefault(x => x.Id == id);
        if (g == null) return false;
        if (Party.Count + Reserve.Count <= 1) { msg = L.T("menu.emptyParty"); return false; }   // 保底：至少留 1 名成员
        if (g.Weapon.Length > 0) AddItem(g.Weapon, 1);
        if (g.Armor.Length > 0) AddItem(g.Armor, 1);
        if (g.Mount.Length > 0) AddItem(g.Mount, 1);   // 坐骑同回包（防稀有坐骑蒸发，#63）
        if (g.Accessory.Length > 0) AddItem(g.Accessory, 1);   // 饰品槽（E5 接线）离队同回包
        Party.RemoveAll(x => x.Id == id);
        Reserve.RemoveAll(x => x.Id == id);
        PartyBackup.RemoveAll(x => x.Id == id);   // 第 7 轮打磨：单人线备份同步摘除——否则 ExitSoloLine 把已解雇武将连同装备一起还原（装备还额外复制一份进包）
        if (StrategistId == id) AutoAppointStrategist();

        return true;
    }

    /// 双线切换：进入单人线（备份编队，只留指定武将）[吞2 关羽千里走单骑]
    public void EnterSoloLine(string soloId)
    {
        if (PartyBackup.Count > 0) return;   // 已在线中
        PartyBackup = Party.Concat(Reserve).ToList();
        var solo = Party.FirstOrDefault(x => x.Id == soloId) ?? PartyBackup.FirstOrDefault(x => x.Id == soloId);
        if (solo == null) { PartyBackup.Clear(); return; }
        Party.Clear(); Reserve.Clear();
        Party.Add(solo);
        if (StrategistId.Length > 0 && StrategistId != soloId) { StrategistId = ""; SpPool = 0; SpMax = 0; }
    }

    /// 双线切换：恢复备份编队（回到主线）
    public void ExitSoloLine()
    {
        if (PartyBackup.Count == 0) return;
        // 单人线期间入队的新成员先摘出（#71 接缝审计：t_gucheng 的 JoinIds=周仓/关平/赵云 在 ApplyGains
        // 先于 restore 落队，旧实现一句 Party.Clear() 把它们连同已写的一次性旗标一起蒸发——不走隐藏剧情线
        // 即永久失去这三名武将）。按 Id 去重：备份已有同名者保留备份实例（避免单人线重入生成 1 级副本）。
        var backupIds = new HashSet<string>(PartyBackup.Select(g => g.Id));
        var soloJoins = Party.Concat(Reserve).Where(g => !backupIds.Contains(g.Id)).ToList();
        Party.Clear(); Reserve.Clear();
        // 备份合流同样遵守 PartyMax=7（与 MoveToParty/AddGeneral 同一不变量）：旧实现无脑全塞 Party，
        // 备份含预备时（7+N）行军超编——战斗 7 行位/编成所均按 ≤7 假设（P3 行距批同源）。
        foreach (var g in PartyBackup)
        {
            if (Party.Count < PartyMax) Party.Add(g); else Reserve.Add(g);
        }
        foreach (var g in soloJoins)
        {
            if (HasGeneral(g.Id)) continue;
            if (Party.Count < PartyMax) Party.Add(g); else Reserve.Add(g);
        }
        PartyBackup.Clear();
        AutoAppointStrategist();
        RecomputeSp();
    }
    /// <summary>新档与初始态共用的构造：清进度类状态 + 刘备初始编队 + 初始计策 + 徐州落点。</summary>
    private void ResetToInitialState(Data? db)
    {
        Party.Clear(); Reserve.Clear(); Bag.Clear(); Flags.Clear(); VisitedTowns.Clear(); LearnedTactics.Clear();
        PartyBackup.Clear();                 // 双线备份编队随新档清空
        Chapter = 1; Gold = 0; Provisions = 0;
        TownReturnMap = ""; TownReturnX = 0; TownReturnY = 0;
        StrategistId = "";                   // 军师随编队重建后自动重任命（确定性）
        Flags.Add(db != null && db.Chapters.Count > 0 ? db.Chapters[0].StartFlag : "ch1_begin");
        if (db != null)
        {
            InitTactics(db);
            AddGeneral(db, "liuBei");   // 刘备初始编队（AddGeneral 内已重任命军师）
        }
        AutoAppointStrategist();
        Map = "xuzhou"; X = 9; Y = 12;   // 徐州城门格（人物落点口径：起点=城门口，与世界图进城落点一致）
    }

    /// 剧情旗标落位（2026-11-21 全量数据链审计修复）：章末旗标自动解锁下一章入口。
    /// 此前仅 ch1 链完整，ch3_begin（三顾茅庐入口）等无任何置位来源，后续章节内容永久锁死。
    /// {cycle} 占位与 AddFlag/HasFlag 同口径展开（MapScene 门控已统一走 HasFlag——P2-9）。
    public void ApplyStoryFlag(string flag, Data db)
    {
        flag = ExpandFlag(flag);
        if (string.IsNullOrEmpty(flag) || Flags.Contains(flag)) return;
        Flags.Add(flag);
        if (db == null || db.Chapters.Count == 0) return;
        for (int i = 0; i < db.Chapters.Count - 1; i++)
            if (db.Chapters[i].EndFlag == flag && !Flags.Contains(db.Chapters[i + 1].StartFlag))
                Flags.Add(db.Chapters[i + 1].StartFlag);
        SyncChapter(db);   // 章末旗标落位即推进章号（记录码/记录码摘要/调试导出此前永远第 1 章——P2-5）
    }

    /// <summary>按章起始旗标重算章号：取已解锁章节的最大序号。
    /// 读档/旗标解锁后口径一致——此前 Chapter 仅 NewGame（=1）与 FromSaveData 赋值，
    /// ApplyStoryFlag 解锁 ch{N+1}_begin 不推进 Chapter。</summary>
    public void SyncChapter(Data? db)
    {
        if (db == null || db.Chapters.Count == 0) return;
        int ch = 1;
        for (int i = 0; i < db.Chapters.Count; i++)
            if (Flags.Contains(db.Chapters[i].StartFlag)) ch = System.Math.Max(ch, i + 1);
        Chapter = ch;
    }

    // ===== 剧情旗标（一周目复刻：周目/修仙旗标体系已随 B1 拆壳移除，{cycle} 占位一期恒展开为 1）=====

/// <summary>展开旗标里的 <c>{cycle}</c> 占位 → 周期号。
/// 剧情数据沿用 "pt{cycle}_flag_clear" 这类写法；一期只有一周目，故恒展开为 "1"（D-09 拆除断言）。</summary>
    public string ExpandFlag(string flag) => (flag ?? "").Replace("{cycle}", "1");

    /// <summary>旗标是否存在（自动展开 {cycle}）。</summary>
    public bool HasFlag(string flag)
    {
        var f = ExpandFlag(flag);
        return !string.IsNullOrEmpty(f) && Flags.Contains(f);
    }

    /// <summary>置位旗标（自动展开 {cycle}；已存在则不动）。</summary>
    public void AddFlag(string flag)
    {
        var f = ExpandFlag(flag);
        if (!string.IsNullOrEmpty(f)) Flags.Add(f);
    }

    /// <summary>已记的仁善次数（旗标 pt1_mercy_{n} 计数）。
    /// 刻意不新增存档字段——仁善计数用旗标集合承载（一周目 pt1_ 前缀固定）。</summary>
    public int MercyCount => Flags.Count(f => f.StartsWith("pt1_mercy_"));

    /// <summary>记一次仁善 → 写 pt1_mercy_{n}（n 从 1 递增）。</summary>
    public void AddMercyFlag() => AddFlag("pt{cycle}_mercy_" + (MercyCount + 1));

    /// <summary>某个选项的前置条件是否满足（旗标齐备 + 仁善次数达标）。</summary>
    public bool ChoiceAvailable(ChoiceDef ch)
    {
        if (ch == null) return false;
        if (ch.MinMercy > 0 && MercyCount < ch.MinMercy) return false;
        if (ch.RequireFlags != null)
            foreach (var f in ch.RequireFlags)
                if (!HasFlag(f)) return false;
        return true;
    }

    /// 更换装备：槽位 weapon/armor/mount/accessory（E5 四槽）；旧装备回包，新装备出包。返回 null=成功，否则为错误文案键。
    public string? Equip(Data db, GeneralState g, string slot, string itemId)
    {
        var it = db.GetItem(itemId);
        if (it == null) return "status.none";
        string wantType = slot == "weapon" ? "weapon" : slot == "armor" ? "armor" : slot == "accessory" ? "accessory" : "mount";
        if (it.Type != wantType) return "equip.wrongType";
        if (it.ExclusiveFor.Length > 0 && it.ExclusiveFor != g.Id) return "equip.exclusive";   // E2 专武绑定：非绑定角色不可穿
        if (CountItem(itemId) < 1) return "sys.noItem";
        string old = slot == "weapon" ? g.Weapon : slot == "armor" ? g.Armor : slot == "accessory" ? g.Accessory : g.Mount;
        if (old.Length > 0) AddItem(old, 1);
        RemoveItem(itemId, 1);
        if (slot == "weapon") g.Weapon = itemId;
        else if (slot == "armor") g.Armor = itemId;
        else if (slot == "accessory") g.Accessory = itemId;
        else g.Mount = itemId;
        return null;
    }

    public void NewGame(Data db)
    {
        ResetToInitialState(db);
    }

    /// 初始计策：习得等级 <= 1 直接掌握。
    public void InitTactics(Data db)
    {
        LearnedTactics.Clear();
        foreach (var t in db.Tactics.Values)
            if (t.LearnLevel <= 1) LearnedTactics.Add(t.Id);
    }

    /// 直接入队一个完整 def（生成角色路径：def 不在 Data 内）[生成系统 G1]
    public GeneralState AddGeneral(GeneralDef def)
    {
        // 第 6 轮打磨：已在队不重复入队（招降/剧情入队多处调用——AcceptOffer 无外层守卫，
        // 同 id offer 连接受两次会塞进两个 1 级同名副本；ApplyGains 已有 HasGeneral 先行，此处为纵深同口径）
        var exist = Party.FirstOrDefault(g => g.Id == def.Id) ?? Reserve.FirstOrDefault(g => g.Id == def.Id);
        if (exist != null) return exist;
        var g = new GeneralState { Id = def.Id, Def = def, Level = 1, Exp = 0, Weapon = def.Weapon, Armor = def.Armor };
        g.Hp = g.MaxHp; g.Msp = g.MaxMsp;
        if (Party.Count < PartyMax) Party.Add(g); else Reserve.Add(g);
        AutoAppointStrategist();
        return g;
    }

    public GeneralState AddGeneral(Data db, string id)
    {
        var def = db.GetGeneral(id) ?? new GeneralDef { Id = id, Name = id };
        return AddGeneral(def);
    }

    public bool HasGeneral(string id) =>
        Party.Any(g => g.Id == id) || Reserve.Any(g => g.Id == id);

    /// 军师候选：行军队伍中智力>武力者，取智力最高 [docs/03 §1]
    public GeneralState? Strategist()
    {
        GeneralState? best = null;
        foreach (var g in Party)
        {
            if (!g.IsStrategist) continue;
            if (best == null || g.Def.Int > best.Def.Int) best = g;
        }
        return best;
    }

    public void AddItem(string id, int count)
    {
        // 第 5 轮打磨：非正计数不入包——旧实现 Bag[id]=cur+count 允许负/零计数写入：
        // 负库存使 CountItem 为负（RemoveItem 的 cur<count 判断失效），0 计数条目仍被背包 UI 列出。
        if (count <= 0 || string.IsNullOrEmpty(id)) return;
        Bag[id] = CountItem(id) + count;
    }

    public bool RemoveItem(string id, int count)
    {
        // 第 5 轮打磨：非正计数视为无效操作——旧实现负 count 走 cur - count 反向加库存。
        if (count <= 0 || string.IsNullOrEmpty(id)) return false;
        int cur = CountItem(id);
        if (cur < count) return false;
        if (cur - count <= 0) Bag.Remove(id); else Bag[id] = cur - count;
        return true;
    }

    public int CountItem(string id) => Bag.TryGetValue(id, out int n) ? n : 0;

    public void HealAll()
    {
        foreach (var g in Party.Concat(Reserve)) { g.Hp = g.MaxHp; g.Msp = g.MaxMsp; }
    }

    /// 全队（含预备）获得经验；升级走曲线并按军师智力门槛习得计策 [docs/03 §2/§6]
    public List<string> GainPartyExp(Data db, int exp)
    {
        var msgs = new List<string>();
        foreach (var g in Party.Concat(Reserve))
        {
            int oldLevel = g.Level;
            g.Exp += exp;
            while (g.Level < MaxLevel && g.Exp >= Formulas.ExpNeed(g.Level))
            {
                g.Exp -= Formulas.ExpNeed(g.Level);
                int oldMaxHp = g.MaxHp;
                g.Level++;
                g.Hp = g.MaxHp;   // E-HP：升级回复至复利上限（原作行为）
                if (g.Msp > g.MaxMsp) g.Msp = g.MaxMsp;
                msgs.Add(L.T("levelup.msg", g.Def.Name, g.Level, g.MaxHp - oldMaxHp));   // 兵力上限增量按指数曲线实算（GrowHp 线性表已弃用）
            }
            for (int lv = oldLevel + 1; lv <= g.Level; lv++)
            {
                foreach (var t in db.Tactics.Values)
                {
                    if (t.LearnLevel != lv || LearnedTactics.Contains(t.Id)) continue;
                    var s = Strategist();
                    bool ok = s != null
                        && (t.IntMin == null || s.Def.Int >= t.IntMin)
                        && (t.IntMax == null || s.Def.Int <= t.IntMax);
                    if (ok)
                    {
                        LearnedTactics.Add(t.Id);
                        msgs.Add(L.T("levelup.tactic", t.Name, s!.Def.Name));
                    }
                    else
                    {
                        msgs.Add(L.T("levelup.tacticMissed", t.Name, lv));
                    }
                }
            }
        }
        return msgs;
    }

    /// 兵粮为 0 的行军惩罚：每步全队兵力 -1%（最低 1）[docs/03 §3]
    public void StarveStep()
    {
        foreach (var g in Party) if (g.Hp > 1) g.Hp = 1 + g.Hp * 99 / 100;
    }

    public SaveData ToSaveData()
    {
        return new SaveData
        {
            SaveVersion = SaveData.CurrentSaveVersion,
            SavedAt = Godot.Time.GetDatetimeStringFromSystem(),
            Chapter = Chapter, Gold = Gold, Provisions = Provisions,
            Map = Map, X = X, Y = Y,
            Flags = Flags.ToList(),
            LearnedTactics = LearnedTactics.ToList(),
            TownReturnMap = TownReturnMap, TownReturnX = TownReturnX, TownReturnY = TownReturnY,
            VisitedTowns = VisitedTowns.ToList(),
            Party = Party.Select(ToGeneral).ToList(),
            Reserve = Reserve.Select(ToGeneral).ToList(),
            PartyBackup = PartyBackup.Select(ToGeneral).ToList(),
            Bag = Bag.Select(kv => new BagEntry { Id = kv.Key, Count = kv.Value }).ToList(),
            StrategistId = StrategistId,
        };
    }

    private static SaveGeneral ToGeneral(GeneralState g) => new()
    { Id = g.Id, Level = g.Level, Exp = g.Exp, Hp = g.Hp, Msp = g.Msp, Weapon = g.Weapon, Armor = g.Armor, Mount = g.Mount, Accessory = g.Accessory };

    public void FromSaveData(Data db, SaveData sd)
    {
        Party.Clear(); Reserve.Clear(); Bag.Clear(); Flags.Clear(); VisitedTowns.Clear(); LearnedTactics.Clear();
        Chapter = sd.Chapter; Gold = System.Math.Max(0, sd.Gold); Provisions = System.Math.Max(0, sd.Provisions);   // 第 4 轮打磨：损坏档负经济值归零（手改档/旧档残留），拒绝负金流
        Map = sd.Map; X = sd.X; Y = sd.Y;
        TownReturnMap = sd.TownReturnMap; TownReturnX = sd.TownReturnX; TownReturnY = sd.TownReturnY;
        PartyBackup.Clear();
        if (sd.PartyBackup != null)
            foreach (var pg in sd.PartyBackup)
            {
                if (pg == null || string.IsNullOrEmpty(pg.Id)) continue;   // #71 打磨：元素级 null/空 Id 跳过（集合边界同一口径）
                var def = db.GetGeneral(pg.Id);
                if (def == null) continue;
                var g2 = new GeneralState { Id = pg.Id, Def = def, Level = ClampSaveLevel(pg.Level) };
                g2.Exp = System.Math.Max(0, pg.Exp); g2.Hp = System.Math.Clamp(pg.Hp, 1, System.Math.Max(1, g2.MaxHp)); g2.Msp = System.Math.Clamp(pg.Msp, 0, System.Math.Max(0, g2.MaxMsp));
                g2.Weapon = pg.Weapon; g2.Armor = pg.Armor; g2.Mount = pg.Mount; g2.Accessory = pg.Accessory;
                PartyBackup.Add(g2);
            }
        // #71 打磨：损坏存档（JSON 显式 null，如 {"Flags": null}）反序列化会把 List 属性整体置 null，
        // System.Text.Json 不抛 JsonException，裸 foreach 直接 NRE 打崩读档界面（355 行 PartyBackup 已有防护，
        // 此处六处口径不一致——修齐）。集合一律空安全遍历；元素 null 或 Id 空者跳过（元素级损坏同理不进运行时状态）。
        if (sd.Flags != null)
            foreach (var f in sd.Flags) Flags.Add(f);
        if (sd.LearnedTactics != null)
            foreach (var t in sd.LearnedTactics) LearnedTactics.Add(t);
        if (sd.VisitedTowns != null)
            foreach (var t in sd.VisitedTowns) VisitedTowns.Add(t);
        if (sd.Bag != null)
            foreach (var b in sd.Bag)
            {
                if (b == null || string.IsNullOrEmpty(b.Id)) continue;
                if (b.Count > 0) Bag[b.Id] = b.Count;   // 第 25 轮：损坏档负/零库存不进运行时背包（AddItem/RemoveItem 的非正计数防线只管运行时写入，直写绕过它——与第 4 轮 Gold/Provisions/Level/Hp 夹紧同族，元素级跳过与 #71 存档域口径同款）
            }
        if (sd.Party != null)
            foreach (var s in sd.Party)
            {
                if (s == null || string.IsNullOrEmpty(s.Id)) continue;
                if (db.GetGeneral(s.Id) == null) continue;   // 第 4 轮打磨：未知武将 id 跳过——与 PartyBackup 既有口径同一化（旧兜底 new GeneralDef{Hp=0} → MaxHp=0 → Clamp(Hp,1,0) 必抛 ArgumentException 打崩读档；拼错 id/旧档已删武将的浅触发形态）
                // 第 4 轮打磨：超编截断——损坏/遗留档 Party 可 >PartyMax=7（双线合流修复前产生的 9 人档即活例），
                // 溢出按序入 Reserve 不丢人（与 ExitSoloLine/MoveToParty 同一 PartyMax 不变量口径）
                if (Party.Count < PartyMax) Party.Add(RestoreGeneral(db, s)); else Reserve.Add(RestoreGeneral(db, s));
            }
        if (sd.Reserve != null)
            foreach (var s in sd.Reserve)
            {
                if (s == null || string.IsNullOrEmpty(s.Id)) continue;
                if (db.GetGeneral(s.Id) == null) continue;   // 第 4 轮打磨：未知武将 id 跳过（与 Party/PartyBackup 遍历口径同一化）
                Reserve.Add(RestoreGeneral(db, s));
            }
        StrategistId = sd.StrategistId;
        AutoAppointStrategist();
        RecomputeSp();
        SpPool = SpMax;   // 读档回满（简化）
        if (LearnedTactics.Count == 0) InitTactics(db);
        SyncChapter(db);   // 旧档/损坏档可能 Chapter=1 但旗标已推进多章——按旗标重算（P2-5）
    }

    private static GeneralState RestoreGeneral(Data db, SaveGeneral s)
    {
        var def = db.GetGeneral(s.Id) ?? new GeneralDef { Id = s.Id, Name = s.Id };
        var g = new GeneralState { Id = s.Id, Def = def, Level = ClampSaveLevel(s.Level), Exp = System.Math.Max(0, s.Exp), Weapon = s.Weapon, Armor = s.Armor };
        g.Hp = System.Math.Clamp(s.Hp, 1, System.Math.Max(1, g.MaxHp));
        g.Msp = System.Math.Clamp(s.Msp, 0, System.Math.Max(0, g.MaxMsp));
        g.Mount = s.Mount;
        g.Accessory = s.Accessory;
        return g;
    }

    /// <summary>
    /// 第 4 轮打磨：存档 Level 夹紧 [1, MaxLevel]（值域损坏防御）。损坏档 Level ≤0 / >MaxLevel 时：
    /// ① MaxMsp=8+4*Level+Int/10 在 Level≤-3 即 <0；MaxHp 复利公式在 Level ≳150 时 (int)double 转换溢出（不定值）；
    /// ② 下游 Math.Clamp(Hp,1,MaxHp) 因 min>max 抛 ArgumentException；SaveLoad.Load 仅捕 JsonException
    ///    → 异常逃逸打崩读档界面（#71 集合 null 防护的同源更深层：元素值域损坏）。
    /// </summary>
    private static int ClampSaveLevel(int lv) => System.Math.Clamp(lv, 1, MaxLevel);
}
