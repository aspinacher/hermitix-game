using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using Wanxiang.Core;

namespace Wanxiang;

/// <summary>行军武将实例（定义 + 运行时状态）。</summary>
public sealed class GeneralInst
{
    public GeneralDef Def = null!;
    public int Level = 1;
    public int Hp;
    public int Mp;
    public int Exp;

    public string Id => Def.Id;
    public string Name => Def.Name;
    public int MaxHp => HpMaxFor();
    public int MaxMp => MpMaxFor();
    public bool Alive => Hp > 0;

    // 成长公式（CL-30：系数外置 rules.growth；数值原创，正本导入后回验）：HP = 16 + Lv*10 + Str*3；MP = 4 + Lv*2 + Int*2
    private int HpMaxFor() => Rules.GrowthHpBase + Level * Rules.GrowthHpPerLv + Def.Str * Rules.GrowthHpPerStr;
    private int MpMaxFor() => Rules.GrowthMpBase + Level * Rules.GrowthMpPerLv + Def.Int * Rules.GrowthMpPerInt;

    public void FullRestore() { Hp = MaxHp; Mp = MaxMp; }
    public void LevelUp() { Level++; Exp = 0; Hp = Math.Min(MaxHp, Hp + Rules.GrowthLvUpHp); }
}

public enum BattleOutcome { Fight, Fled, Lost }

/// <summary>CL-15 装备三槽（M10：武器/防具/坐骑分立；空串=未装）。※未装备语义同说明书注意栏。</summary>
public sealed class EquipSet
{
    public string Weapon { get; set; } = "";
    public string Armor { get; set; } = "";
    public string Mount { get; set; } = "";

    public string SlotOf(string type) => type switch
    {
        "weapon" => Weapon,
        "armor" => Armor,
        "mount" => Mount,
        _ => "",
    };
}

/// <summary>全局玩家状态：编队/行囊/金钱/旗标/章节/地图坐标。</summary>
public sealed class GameState
{
    // ===== 队伍规模口径（CL-06，说明书 M4）：移动上限 7 / 战斗先头 5 =====
    // 注：旧工程 4 显示上限/40 招募上限为工程假设，与 M4 冲突时以说明书为准；Q-08（ROM party 域 dump）复核后回填。
    // CL-30：上限值外置 rules.party.moveMax/battleMax（行为值不变，只搬家）。
    public static int PartyMoveMax => Rules.PartyMoveMax;
    public static int PartyBattleMax => Rules.PartyBattleMax;

    public List<GeneralInst> Party { get; } = new();
    public List<GeneralInst> Reserve { get; } = new();
    public Dictionary<string, int> Bag { get; } = new();
    /// <summary>CL-13 役所預かり所：寄存物品袋（存取记录入存档序列化；只存非装备类消耗品）。</summary>
    public Dictionary<string, int> Storage { get; } = new();
    public HashSet<string> Flags { get; } = new();
    public HashSet<string> LearnedTactics { get; } = new();
    public int Gold { get; set; } = Rules.NewGameGold;
    public string Chapter { get; set; } = Rules.NewGameChapterId;
    /// <summary>Map/X/Y 默认空（未开局哨兵）：NewGame/读档必填；裸态进入地图永不应发生（EnterMap 会因空 id 拦死链提示）。</summary>
    public string Map { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public HashSet<string> VisitedTowns { get; } = new();
    public HashSet<string> ShownTownNames { get; } = new();
    public string TownReturnMap { get; set; } = "";
    public int TownReturnX { get; set; }
    public int TownReturnY { get; set; }
    /// <summary>CL-15 装备栏：武将 id → 三槽（武器/防具/坐骑）。武器购得即装备（数值原创）。</summary>
    public Dictionary<string, EquipSet> Equip { get; } = new();

    public bool HasFlag(string f) => Flags.Contains(f);
    public void AddFlag(string f) => Flags.Add(f);
    public bool HasGeneral(string id) => Party.Any(g => g.Id == id) || Reserve.Any(g => g.Id == id);
    public GeneralInst? FindGeneral(string id) => Party.FirstOrDefault(g => g.Id == id) ?? Reserve.FirstOrDefault(g => g.Id == id);

    public void AddGeneral(Data db, string id)
    {
        var def = db.GetGeneral(id);
        if (def == null || HasGeneral(id)) return;
        var inst = new GeneralInst { Def = def, Level = def.Lv, Hp = 0, Mp = 0 };
        inst.FullRestore();
        if (Party.Count < PartyMoveMax) Party.Add(inst); else Reserve.Add(inst);
    }

    // ===== 军师任命（CL-06，说明书 M4/M7/M11：StrategistId 为任命权威，沿用旧工程第 23 轮口径）=====
    // M11：不任命军师无法用策略；M4：★军师 ≥6 人队不参战、≤5 人队参战。
    public string StrategistId { get; set; } = "";

    public bool IsStrategist(string id) => id.Length > 0 && StrategistId == id;

    /// <summary>任命军师：仅可在队者（Party/Reserve）任命；返回 false 为拒绝。</summary>
    public bool AppointStrategist(string id)
    {
        if (!HasGeneral(id)) return false;
        StrategistId = id;
        return true;
    }

    public void DismissStrategist() => StrategistId = "";

    /// <summary>军师规则三态之「是否参战」（M4）：已任命 且 移动队 ≤5 → 参战；≥6 → 不参战；未任命=普通战斗员。</summary>
    public bool StrategistJoinsBattle => StrategistId.Length > 0 && Party.Count <= PartyBattleMax;

    /// <summary>M11：未任命军师不得使用策略。</summary>
    public bool CanUseTactics => StrategistId.Length > 0;

    /// <summary>
    /// 战斗名册（CL-06）：移动队先头 5；≥6 人队时任命军师按 M4 剔除。
    /// E 假设：军师剔除后不补位（后备不顶入其位），待 Q-08 运行时 dump 复核。
    /// </summary>
    public List<GeneralInst> BattleRoster()
    {
        var roster = Party.Where(g => g.Alive).Take(PartyBattleMax).ToList();
        if (StrategistId.Length > 0 && !StrategistJoinsBattle)
            roster.RemoveAll(g => g.Id == StrategistId);
        return roster;
    }

    // ===== 编成所队列操作（CL-06，M4 くわえる/はずす/ならび）=====

    /// <summary>くわえる：后备提升入移动队（上限 7）；满员/不在后备返回 false。</summary>
    public bool PromoteFromReserve(string id)
    {
        if (Party.Count >= PartyMoveMax) return false;
        var g = Reserve.FirstOrDefault(x => x.Id == id);
        if (g == null) return false;
        Reserve.Remove(g); Party.Add(g);
        return true;
    }

    /// <summary>はずす：移动队移出入后备；大将（队首）不可离队，返回 false。</summary>
    public bool DemoteToReserve(string id)
    {
        if (Party.Count == 0 || id == Party[0].Id) return false;   // 大将=队首（FC 大将口径），不可はずす
        var g = Party.FirstOrDefault(x => x.Id == id);
        if (g == null) return false;
        Party.Remove(g); Reserve.Add(g);
        return true;
    }

    /// <summary>ならび：移动队列内换位（E 假设：限定列内，跨列/后备不换，待 Q-17 走查复核）。</summary>
    public bool SwapOrder(string a, string b)
    {
        int ia = Party.FindIndex(g => g.Id == a);
        int ib = Party.FindIndex(g => g.Id == b);
        if (ia < 0 || ib < 0 || ia == ib) return false;
        (Party[ia], Party[ib]) = (Party[ib], Party[ia]);
        return true;
    }

    /// <summary>
    /// 离队（CL-04，与 AddGeneral 对偶）：Party 优先移除，Reserve 兜底；不在队为幂等 no-op 返回 false。
    /// Q-05（离队点与行李处置）未取证前只清队不动装备——CL-13 役所預かり所落地时补齐寄存。
    /// CL-06 不变量：任命者完全离队 → 任命即刻失效（M11：策略门控不得悬挂指向已离队者）；
    /// 注：はずす（DemoteToReserve，人仍在名册）不动任命——军师编入后备的参战语义属 Q-08 未取证领域。
    /// </summary>
    public bool RemoveGeneral(string id)
    {
        var g = Party.FirstOrDefault(x => x.Id == id);
        if (g != null)
        {
            Party.Remove(g);
            if (IsStrategist(id)) StrategistId = "";
            return true;
        }
        g = Reserve.FirstOrDefault(x => x.Id == id);
        if (g != null)
        {
            Reserve.Remove(g);
            if (IsStrategist(id)) StrategistId = "";
            return true;
        }
        return false;
    }

    // ===== 装备操作（CL-15，M10 三槽）=====

    /// <summary>取该将装备槽（不存在即空三槽）。</summary>
    public EquipSet EquipOf(string gid) => Equip.GetValueOrDefault(gid) ?? new EquipSet();

    /// <summary>取该将某类已装道具定义（装的不是该类=null）。</summary>
    public ItemDef? EquipItem(Data db, string gid, string type)
    {
        var it = Equip.GetValueOrDefault(gid)?.SlotOf(type) ?? "";
        return it.Length == 0 ? null : db.GetItem(it);
    }

    /// <summary>
    /// 装备一件道具（武器/防具/坐骑）。false=拒绝：
    /// ① 非装备类（consume 不得入槽）；② 武将不在名册；③ 武器类别不匹配（M10 类别限定，
    /// ※未装备语义——不入槽、场景层另行播报）。坐骑/防具替换同型允许（新替旧）。
    /// </summary>
    public bool EquipTo(Data db, string gid, ItemDef it)
    {
        if (it.Type is not ("weapon" or "armor" or "mount")) return false;
        var g = FindGeneral(gid);
        if (g == null) return false;
        if (it.Type == "weapon" && g.Def.WeaponKind != it.Kind)
            return false;   // M10 类别限定拒绝（※未装备）
        var set = Equip.GetValueOrDefault(gid);
        if (set == null) { set = new EquipSet(); Equip[gid] = set; }
        switch (it.Type)
        {
            case "weapon": set.Weapon = it.Id; break;
            case "armor": set.Armor = it.Id; break;
            default: set.Mount = it.Id; break;
        }
        return true;
    }

    /// <summary>移动队骑乘移动倍率（CL-15：赤兎馬 2 倍；多人多骑取最大，向后兼容 1.0）。</summary>
    public double MoveSpeedMul(Data db) =>
        Party.Count == 0 ? 1.0 : Party.Max(g =>
        {
            var m = EquipItem(db, g.Id, "mount");
            return m == null ? 1.0 : m.Move;
        });

    public void AddItem(string id, int n)
    {
        if (n <= 0) n = 1;
        Bag[id] = Bag.GetValueOrDefault(id) + n;
    }

    public bool RemoveItem(string id, int n = 1)
    {
        if (!Bag.TryGetValue(id, out var has) || has < n) return false;
        if (has == n) Bag.Remove(id); else Bag[id] = has - n;
        return true;
    }

    public void LearnTactic(string id) => LearnedTactics.Add(id);

    public void HealAll()
    {
        foreach (var g in Party.Concat(Reserve)) g.FullRestore();
    }

    public int PartyMaxLevel => Party.Count == 0 ? 1 : Party.Max(g => g.Level);

    // ===== 阵型（CL-09，M8）：FormationId 为当前摆阵（空=散開）；E 模型=账面向默认阵，
    // 入战沿用、每战可重选；不入存档（陣形为战斗期选择，跨会话默认散開始）=====
    public string FormationId { get; set; } = "";

    /// <summary>当前阵型定义（空=散開）。</summary>
    public FormationDef? CurrentFormation(Data db) => FormationId.Length == 0 ? null : db.GetFormation(FormationId);

    /// <summary>
    /// 摆阵可行性（不含 SP 扣费——扣费在战斗场景层按 interim 口径由个人 Mp 垫付）：
    /// 背水阵需邻近水源（M8 实证；判定半径=全战斗地形含水源，CL-08/Q-10 落细化判定）。
    /// </summary>
    public bool CanUseFormation(FormationDef f, bool waterNearby) => !(f.NeedsWater && !waterNearby);

    /// <summary>
    /// CL-11 さくりゃく（M3 野外策略）：可用法术=军师已任命 + 已习得 + school=="heal"（回復計野外限 1 人）。
    /// 火/水/落石=战斗限定（E：M3 仅载回復計野外可用）；特殊族效果=CL-21 未落地。
    /// 陣形口令另走 FormationId（M3 さくりゃく 含陣形；场景层落菜单）。
    /// </summary>
    public List<TacticDef> FieldTactics(Data db)
    {
        var strg = StrategistId.Length == 0 ? null : FindGeneral(StrategistId);
        if (strg == null) return new List<TacticDef>();
        return LearnedTactics
            .Select(db.GetTactic)
            .Where(t => t != null && t.School == "heal")
            .Select(t => t!)
            .ToList();
    }

    /// <summary>
    /// CL-11 野外回復計（M3 限 1 人）：SP 由军师个人 Mp 垫付（interim，CL-20 切 SP 池后仅切换扣费源）；
    /// 回复量=tac.Power（N-01 占位 E，正本导入后回验）。
    /// false=军师未任命/未习得/非回復族/目标无效或满血/军师 SP 不足（场景层分别播文案）。
    /// </summary>
    public bool UseFieldHeal(Data db, string tacticId, string targetId)
    {
        var strg = StrategistId.Length == 0 ? null : FindGeneral(StrategistId);
        var tac = db.GetTactic(tacticId);
        var target = FindGeneral(targetId);
        if (strg == null || tac == null || target == null) return false;
        if (tac.School != "heal" || !LearnedTactics.Contains(tacticId)) return false;
        if (!target.Alive || target.Hp >= target.MaxHp) return false;
        if (strg.Mp < tac.Sp) return false;
        strg.Mp -= tac.Sp;
        target.Hp = Math.Min(target.MaxHp, target.Hp + tac.Power);
        return true;
    }

    public void NewGame(Data db)
    {
        Party.Clear(); Reserve.Clear(); Bag.Clear(); Flags.Clear(); LearnedTactics.Clear();
        VisitedTowns.Clear(); ShownTownNames.Clear();
        FormationId = "";   // CL-09：新开局默认散開
        Gold = Rules.NewGameGold;
        Chapter = Rules.NewGameChapterId;
        var ch = db.Chapters.Find(c => c.Id == Rules.NewGameChapterId);
        Map = ch?.StartMap ?? Rules.NewGameFallbackMap;
        if (ch != null) { X = ch.StartX; Y = ch.StartY; }
        else
        {
            // CL-30：章缺失兜底 = 目标图出生点（spawn 配置驱动，不再写死坐标）
            var sp = db.GetMap(Map)?.Spawn;
            X = sp?.X ?? 0; Y = sp?.Y ?? 0;
        }
        TownReturnMap = ""; TownReturnX = 0; TownReturnY = 0;
        Equip.Clear();
        // 复刻版实证开局（E-01 定案 2026-12-04）：宫殿内仅刘备（rules.newGame.partyIds）；关羽（宫门口）、张飞（桥头）依次由触发器加入；
        // 御前无朱灵+路昭入队（复刻版实测：御前仅献帝袁术令 1 页，侧侍仅路人对话，WRAM 零变化；朱灵/路昭为路人武将）
        foreach (var id in Rules.NewGamePartyIds) AddGeneral(db, id);
        foreach (var kv in Rules.NewGameBag) Bag[kv.Key] = kv.Value;   // CL-15：初始行囊（旧 huiYao 退役为 chiXinDan，规则值见 rules.json）
        foreach (var tid in Rules.NewGameTactics) LearnTactic(tid);    // 刘备初始兵法：练火计（M6 练火，SP2；威力 N-01 占位）
    }

    // ===== 存档（民居设施）：user://save.json，原子写 =====

    private sealed class GenSave { public string Id { get; set; } = ""; public int Lv { get; set; } public int Hp { get; set; } public int Mp { get; set; } public int Exp { get; set; } }

    private sealed class SaveDto
    {
        public int Version { get; set; } = 1;
        public string Chapter { get; set; } = "";
        public string StrategistId { get; set; } = "";   // CL-06 军师任命（跨会话保持）
        public string Map { get; set; } = "";
        public int X { get; set; } public int Y { get; set; }
        public int Gold { get; set; }
        public List<string> Party { get; set; } = new();
        public List<string> Reserve { get; set; } = new();
        public List<GenSave> Generals { get; set; } = new();
        public Dictionary<string, int> Bag { get; set; } = new();
        /// <summary>CL-13 役所預かり所寄存袋（旧存档无此字段=空）。</summary>
        public Dictionary<string, int> Storage { get; set; } = new();
        public List<string> Flags { get; set; } = new();
        public List<string> LearnedTactics { get; set; } = new();
        public List<string> VisitedTowns { get; set; } = new();
        public List<string> ShownTownNames { get; set; } = new();
        /// <summary>CL-15 装备三槽：新格式={"weapon"/"armor"/"mount"}（反序列化落 JsonElement）；
        /// 旧 v1=单槽 string（读入时按 type 迁移）。</summary>
        public object? Equip { get; set; }
    }

    public string Serialize()
    {
        var dto = new SaveDto
        {
            Chapter = Chapter, Map = Map, X = X, Y = Y, Gold = Gold,
            StrategistId = StrategistId,
            Party = Party.ConvertAll(g => g.Id), Reserve = Reserve.ConvertAll(g => g.Id),
            Generals = Party.Concat(Reserve).ToList().ConvertAll(g => new GenSave { Id = g.Id, Lv = g.Level, Hp = g.Hp, Mp = g.Mp, Exp = g.Exp }),
            Bag = new Dictionary<string, int>(Bag),
            Storage = new Dictionary<string, int>(Storage),
            Flags = new List<string>(Flags),
            LearnedTactics = new List<string>(LearnedTactics),
            VisitedTowns = new List<string>(VisitedTowns),
            ShownTownNames = new List<string>(ShownTownNames),
            Equip = new Dictionary<string, EquipSet>(
                Equip.ToDictionary(kv => kv.Key, kv => new EquipSet { Weapon = kv.Value.Weapon, Armor = kv.Value.Armor, Mount = kv.Value.Mount })),
        };
        return JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true });
    }

    public static GameState? Deserialize(Data db, string json)
    {
        var dto = JsonSerializer.Deserialize<SaveDto>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (dto == null || string.IsNullOrEmpty(dto.Map)) return null;
        var st = new GameState
        {
            Chapter = dto.Chapter.Length > 0 ? dto.Chapter : "ch1",
            Map = dto.Map, X = dto.X, Y = dto.Y, Gold = dto.Gold,
            StrategistId = "",   // 成员重建后再校验恢复（防悬挂引用不在队者）
        };
        foreach (var gs in dto.Generals)
        {
            var def = db.GetGeneral(gs.Id);
            if (def == null) continue;
            var inst = new GeneralInst { Def = def, Level = Math.Max(1, gs.Lv), Exp = gs.Exp };
            inst.Hp = Math.Clamp(gs.Hp, 1, inst.MaxHp);
            inst.Mp = Math.Clamp(gs.Mp, 0, inst.MaxMp);
            if (dto.Party.Contains(gs.Id) && st.Party.Count < PartyMoveMax) st.Party.Add(inst);
            else st.Reserve.Add(inst);
        }
        // 缺员兜底：编队为空则按 rules.party.fallbackIds 补入（CL-146）
        if (st.Party.Count == 0)
        {
            foreach (var id in Rules.PartyFallbackIds)   // CL-146：兜底名单走 rules.party.fallbackIds
            {
                var def = db.GetGeneral(id);
                if (def != null && !st.HasGeneral(id))
                {
                    var inst = new GeneralInst { Def = def, Level = def.Lv, Exp = 0 };
                    inst.FullRestore();
                    st.Party.Add(inst);
                }
            }
        }
        // 军师恢复（置于缺员兜底后）：存档任命者须仍在队，防悬挂
        if (dto.StrategistId.Length > 0 && st.HasGeneral(dto.StrategistId)) st.StrategistId = dto.StrategistId;
        foreach (var kv in dto.Bag) if (db.GetItem(kv.Key) != null) st.Bag[kv.Key] = kv.Value;
        foreach (var kv in dto.Storage ?? new Dictionary<string, int>()) if (db.GetItem(kv.Key) != null) st.Storage[kv.Key] = kv.Value;
        foreach (var f in dto.Flags) st.Flags.Add(f);
        foreach (var t in dto.LearnedTactics) st.LearnedTactics.Add(t);
        foreach (var t in dto.VisitedTowns) st.VisitedTowns.Add(t);
        foreach (var t in dto.ShownTownNames) st.ShownTownNames.Add(t);
        ParseEquip(st, dto.Equip, db);   // CL-15：三槽新格式 / 旧 v1 单槽迁移
        return st;
    }

    /// <summary>
    /// 装备区解析（CL-15）：新存档=对象 {weapon|armor|mount}；旧 v1=单槽 string，
    /// 按道具 type 迁入对应槽（死链道具跳过，坐骑/装备失效不抛异常）。槽内道具全部过存在性校验。
    /// </summary>
    private static void ParseEquip(GameState st, object? box, Data db)
    {
        if (box is not JsonElement el || el.ValueKind != JsonValueKind.Object) return;
        foreach (var kv in el.EnumerateObject())
        {
            var set = new EquipSet();
            if (kv.Value.ValueKind == JsonValueKind.String)
            {
                // 旧 v1 单槽：按 type 落槽（CL-15 前的 items.json 单槽只可能是 weapon/armor）
                var it = db.GetItem(kv.Value.GetString() ?? "");
                if (it == null) continue;
                if (it.Type == "weapon") set.Weapon = it.Id;
                else if (it.Type == "armor") set.Armor = it.Id;
                else if (it.Type == "mount") set.Mount = it.Id;
                else continue;
            }
            else if (kv.Value.ValueKind == JsonValueKind.Object)
            {
                // 键大小写不敏感（序列化输出 PascalCase，外部 JSON 可为 camelCase）
                foreach (var pr in kv.Value.EnumerateObject())
                {
                    string v = pr.Value.ValueKind == JsonValueKind.String ? pr.Value.GetString() ?? "" : "";
                    switch (pr.Name.ToLowerInvariant())
                    {
                        case "weapon": set.Weapon = v; break;
                        case "armor": set.Armor = v; break;
                        case "mount": set.Mount = v; break;
                    }
                }
            }
            else continue;
            if (db.GetItem(set.Weapon) == null) set.Weapon = "";
            if (db.GetItem(set.Armor) == null) set.Armor = "";
            if (db.GetItem(set.Mount) == null) set.Mount = "";
            st.Equip[kv.Name] = set;
        }
    }
}