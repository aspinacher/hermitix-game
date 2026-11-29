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
    public AchieveState Ach { get; } = new();   // 成就与外观状态

    // ===== 军师与计略 SP 池 [吞2 机制：军师设定后方可使用谋略；SP 为全队共享池] =====
    public string StrategistId { get; set; } = "";
    public List<GeneralState> PartyBackup { get; set; } = new();   // 双线切换备份编队
    public int PlayThrough { get; set; }   // 多周目计数（0=初周目）
    public int SpPool { get; set; }
    public int SpMax { get; set; }

    // ===== 修仙层周目状态（存档 v2 落地；境界/重天系统本体待 T-X3 接入）=====
    /// 当前所在周目的 cycle 号（1=一周目）。与 PlayThrough 的关系：Cycle = PlayThrough + 1。
    /// 独立成字段而非由 PlayThrough 派生：旗标网命名 pt{cycle}_flag_* 以 1 起计，
    /// 与既有裸旗标 "pt"+PlayThrough（0 起）不同源，二者须各自独立演进。
    public int Cycle { get; set; } = 1;
    /// 当前境界（""=凡人/一周目；qi/foundation/... 见修仙体系 §4.5）
    public string Realm { get; set; } = "";
    /// 境界内序号 1-6（对应重天段）
    public int RealmTier { get; set; }
    /// 已通过重天 k 列表（跨周目共享坐标系；周目切换清零）
    public List<int> HeavensCleared { get; } = new();
    /// 本周目累计道痕（周目内数值；周目切换清零）
    public int DaoMarks { get; set; }

    /// 任命军师（智力>武力者方可）；空串=解除。
    public void SetStrategist(string id)
    {
        StrategistId = id.Length == 0 || HasGeneral(id) ? id : StrategistId;
        RecomputeSp();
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
        var s = Strategist();
        if (s == null || s.Id != StrategistId) { SpMax = 0; SpPool = 0; return; }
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

    public bool Dismiss(string id)
    {
        var g = Party.FirstOrDefault(x => x.Id == id) ?? Reserve.FirstOrDefault(x => x.Id == id);
        if (g == null) return false;
        if (g.Weapon.Length > 0) AddItem(g.Weapon, 1);
        if (g.Armor.Length > 0) AddItem(g.Armor, 1);
        if (g.Mount.Length > 0) AddItem(g.Mount, 1);   // 坐骑同回包（防稀有坐骑蒸发，#63）
        if (g.Accessory.Length > 0) AddItem(g.Accessory, 1);   // 饰品槽（E5 接线）离队同回包
        Party.RemoveAll(x => x.Id == id);
        Reserve.RemoveAll(x => x.Id == id);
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
        Party.Clear(); Reserve.Clear();
        foreach (var g in PartyBackup) { Party.Add(g); }
        PartyBackup.Clear();
        AutoAppointStrategist();
        RecomputeSp();
    }
    /// 多周目开始（NG+ 硬重置）：清空等级/兵力/装备/道具/金钱 + 境界/修为/重天进度/道痕，
    /// 重建刘备初始编队（复用 NewGame 初始态构造），保留成就/外观（软继承）[GDD §4 硬重置层]
    public void StartNewPlayThrough()
    {
        PlayThrough++;
        var db = Main.I.Db;
        // 硬重置：初始态构造（清等级/兵力/装备/道具/金钱/境界/重天进度/道痕 + 刘备初始编队）
        ResetToInitialState(db, preserveAchStats: true);
        Flags.Add("pt" + PlayThrough);   // 周目标记（既有裸 pt{id} id 空间：地图 NeedFlag 依赖，勿改）
        // 世界观主题自动切换（每周目一个完全不同的世界；cycle = playThrough + 1）
        var th = WorldTheme.Current(Cycle);
        Settings.SetEnvStyle(th.EnvStyle);
        Settings.SetArtStyle(th.ArtStyle);
        AutoAppointStrategist();
    }

    /// 新档与周目切换共用的初始态构造：清进度类状态 + 刘备初始编队 + 初始计策 + 徐州落点。
    /// 保留项：成就/外观（软继承层，不在此清）；周目计数 PlayThrough 由调用方维护。
    /// preserveAchStats：周目切换时保留成就计数（AddGeneral 会自增 generalsJoined，硬重置不应污染成就统计）。
    private void ResetToInitialState(Data? db, bool preserveAchStats = false)
    {
        Party.Clear(); Reserve.Clear(); Bag.Clear(); Flags.Clear(); VisitedTowns.Clear(); LearnedTactics.Clear();
        PartyBackup.Clear();                 // 双线备份编队随周目清空（此前漏清）
        Chapter = 1; Gold = 0; Provisions = 0;
        TownReturnMap = ""; TownReturnX = 0; TownReturnY = 0;
        StrategistId = "";                   // 军师随编队重建后自动重任命（确定性）
        // 修仙层硬重置：境界/修为/重天进度/道痕全清零（周目内数值，跨周目不继承）
        Realm = ""; RealmTier = 0; HeavensCleared.Clear(); DaoMarks = 0;
        Cycle = PlayThrough + 1;            // 周目 cycle 号（1=一周目）——旗标网 pt{cycle}_flag_* 同口径
        Flags.Add(db != null && db.Chapters.Count > 0 ? db.Chapters[0].StartFlag : "ch1_begin");
        // 成就统计快照：重建编队会自增 generalsJoined，硬重置须还原（成就本体本就保留）
        var achStatsBackup = preserveAchStats ? Ach.Stats.ToDictionary(kv => kv.Key, kv => kv.Value) : null;
        if (db != null)
        {
            InitTactics(db);
            AddGeneral(db, "liuBei");   // 刘备初始编队（AddGeneral 内已重任命军师）
        }
        if (achStatsBackup != null)
        {
            Ach.Stats.Clear();
            foreach (var kv in achStatsBackup) Ach.Stats[kv.Key] = kv.Value;
        }
        AutoAppointStrategist();
        Map = "xuzhou"; X = 9; Y = 12;   // 徐州城门格（人物落点口径：起点=城门口，与世界图进城落点一致）
    }

    /// 剧情旗标落位（2026-11-21 全量数据链审计修复）：章末旗标自动解锁下一章入口。
    /// 此前仅 ch1 链完整，ch3_begin（三顾茅庐入口）等无任何置位来源，后续章节内容永久锁死。
    public void ApplyStoryFlag(string flag, Data db)
    {
        if (string.IsNullOrEmpty(flag) || Flags.Contains(flag)) return;
        Flags.Add(flag);
        if (db == null || db.Chapters.Count == 0) return;
        for (int i = 0; i < db.Chapters.Count - 1; i++)
            if (db.Chapters[i].EndFlag == flag && !Flags.Contains(db.Chapters[i + 1].StartFlag))
                Flags.Add(db.Chapters[i + 1].StartFlag);
    }

    // ===== 周目层旗标（2026-11-28）=====

    /// <summary>展开旗标里的 <c>{cycle}</c> 占位 → 当前周目号。
    /// 剧情数据用 "pt{cycle}_flag_clear" 这类写法，同一份地图数据即可在 12 个周目复用各自旗标。</summary>
    public string ExpandFlag(string flag) => (flag ?? "").Replace("{cycle}", Cycle.ToString());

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

    /// <summary>本周目已记的仁善次数（旗标 pt{cycle}_mercy_{n} 计数）。
    /// 刻意不新增存档字段——仁善计数用旗标集合承载，天然随周目硬重置清零。</summary>
    public int MercyCount => Flags.Count(f => f.StartsWith("pt" + Cycle + "_mercy_"));

    /// <summary>记一次仁善 → 写 pt{cycle}_mercy_{n}（n 从 1 递增）。</summary>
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
        PlayThrough = 0;   // 新档 = 一周目起点
        Cycle = 1;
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
        var g = new GeneralState { Id = def.Id, Def = def, Level = 1, Exp = 0, Weapon = def.Weapon, Armor = def.Armor };
        g.Hp = g.MaxHp; g.Msp = g.MaxMsp;
        if (Party.Count < PartyMax) Party.Add(g); else Reserve.Add(g);
        Ach.Bump("generalsJoined");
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

    public void AddItem(string id, int count) => Bag[id] = CountItem(id) + count;

    public bool RemoveItem(string id, int count)
    {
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
                g.Level++;
                g.Level++;
                g.Hp = g.MaxHp;   // E-HP：升级回复至复利上限（原作行为）
                if (g.Msp > g.MaxMsp) g.Msp = g.MaxMsp;
                msgs.Add(L.T("levelup.msg", g.Def.Name, g.Level, g.Def.GrowHp));
                VoiceService.SpeakBat("bat_levelup");   // M4：升级喊话（去重由节流保证——一次 Gain 多级只播一次/将）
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
            PlayThrough = PlayThrough,
            Cycle = Cycle,
            Realm = Realm,
            RealmTier = RealmTier,
            HeavensCleared = HeavensCleared.ToList(),
            DaoMarks = DaoMarks,
            AchUnlocked = Ach.Unlocked.ToList(),
            AchClaimed = Ach.Claimed.ToList(),
            AchAccepted = Ach.Accepted.ToList(),
            AchCosmetics = Ach.Cosmetics.ToList(),
            AchEquipped = Ach.Equipped.ToDictionary(kv => kv.Key, kv => kv.Value),
            AchStats = Ach.Stats.ToDictionary(kv => kv.Key, kv => kv.Value)
        };
    }

    private static SaveGeneral ToGeneral(GeneralState g) => new()
    { Id = g.Id, Level = g.Level, Exp = g.Exp, Hp = g.Hp, Msp = g.Msp, Weapon = g.Weapon, Armor = g.Armor, Mount = g.Mount, Accessory = g.Accessory };

    public void FromSaveData(Data db, SaveData sd)
    {
        Party.Clear(); Reserve.Clear(); Bag.Clear(); Flags.Clear(); VisitedTowns.Clear(); LearnedTactics.Clear();
        // 成就/外观为全量替换（读档=状态整体替换），否则重复读档会叠加重复项
        Ach.Unlocked.Clear(); Ach.Claimed.Clear(); Ach.Accepted.Clear(); Ach.Cosmetics.Clear();
        Ach.Equipped.Clear(); Ach.Stats.Clear();
        Chapter = sd.Chapter; Gold = sd.Gold; Provisions = sd.Provisions;
        Map = sd.Map; X = sd.X; Y = sd.Y;
        PlayThrough = sd.PlayThrough;
        Cycle = sd.Cycle;
        Realm = sd.Realm ?? "";
        RealmTier = sd.RealmTier;
        DaoMarks = sd.DaoMarks;
        HeavensCleared.Clear();
        if (sd.HeavensCleared != null) HeavensCleared.AddRange(sd.HeavensCleared);
        TownReturnMap = sd.TownReturnMap; TownReturnX = sd.TownReturnX; TownReturnY = sd.TownReturnY;
        PartyBackup.Clear();
        if (sd.PartyBackup != null)
            foreach (var pg in sd.PartyBackup)
            {
                var def = db.GetGeneral(pg.Id);
                if (def == null) continue;
                var g2 = new GeneralState { Id = pg.Id, Def = def, Level = pg.Level };
                g2.Exp = pg.Exp; g2.Hp = System.Math.Clamp(pg.Hp, 1, g2.MaxHp); g2.Msp = System.Math.Clamp(pg.Msp, 0, g2.MaxMsp);
                g2.Weapon = pg.Weapon; g2.Armor = pg.Armor; g2.Mount = pg.Mount; g2.Accessory = pg.Accessory;
                PartyBackup.Add(g2);
            }
        foreach (var f in sd.Flags) Flags.Add(f);
        foreach (var t in sd.LearnedTactics) LearnedTactics.Add(t);
        foreach (var t in sd.VisitedTowns) VisitedTowns.Add(t);
        foreach (var b in sd.Bag) Bag[b.Id] = b.Count;
        foreach (var s in sd.Party) Party.Add(RestoreGeneral(db, s));
        foreach (var s in sd.Reserve) Reserve.Add(RestoreGeneral(db, s));
        foreach (var kv in sd.AchEquipped) Ach.Equipped[kv.Key] = kv.Value;
        foreach (var kv in sd.AchStats) Ach.Stats[kv.Key] = kv.Value;
        foreach (var u in sd.AchUnlocked) Ach.Unlocked.Add(u);
        foreach (var u in sd.AchClaimed) Ach.Claimed.Add(u);
        StrategistId = sd.StrategistId;
        AutoAppointStrategist();
        RecomputeSp();
        SpPool = SpMax;   // 读档回满（简化）
                foreach (var u in sd.AchAccepted) Ach.Accepted.Add(u);
        foreach (var c in sd.AchCosmetics) Ach.Cosmetics.Add(c);
        if (LearnedTactics.Count == 0) InitTactics(db);
    }

    private static GeneralState RestoreGeneral(Data db, SaveGeneral s)
    {
        var def = db.GetGeneral(s.Id) ?? new GeneralDef { Id = s.Id, Name = s.Id };
        var g = new GeneralState { Id = s.Id, Def = def, Level = s.Level, Exp = s.Exp, Weapon = s.Weapon, Armor = s.Armor };
        g.Hp = System.Math.Clamp(s.Hp, 1, g.MaxHp);
        g.Msp = System.Math.Clamp(s.Msp, 0, g.MaxMsp);
        g.Mount = s.Mount;
        g.Accessory = s.Accessory;
        return g;
    }
}
