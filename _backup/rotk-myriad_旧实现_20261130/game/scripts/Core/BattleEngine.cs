using System.Collections.Generic;

using System.Linq;
using System;

namespace Tstd.Core;

/// 战斗配置数据（地图触发器/遭遇的敌方声明，docs/05）。
public class BattleInfo
{
    public string Name { get; set; } = "";
    public List<string> Enemies { get; set; } = new();
    public bool CanFlee { get; set; } = true;
    public bool StoryBattle { get; set; }   // 剧情劣势战：撤退/败北均推进剧情
}

/// 传入引擎的战斗规格（敌方武将以临时 GeneralState 构建）。
public class BattleSpec
{
    public string Name { get; set; } = "";
    public List<GeneralState> Enemies { get; set; } = new();
    public bool CanFlee { get; set; } = true;
    public bool StoryBattle { get; set; }   // 剧情劣势战

    public static BattleSpec FromInfo(Data db, BattleInfo info)
    {
        var spec = new BattleSpec { Name = info.Name, CanFlee = info.CanFlee, StoryBattle = info.StoryBattle };
        foreach (var id in info.Enemies)
        {
            var def = db.GetGeneral(id);
            if (def == null) continue;
            var g = new GeneralState { Id = id, Def = def, Level = 1, Weapon = def.Weapon, Armor = def.Armor };
            g.Hp = g.MaxHp; g.Msp = g.MaxMsp;
            spec.Enemies.Add(g);
        }
        return spec;
    }
}

/// 战后招降要约。
public class SurrenderOffer
{
    public string EnemyId { get; set; } = "";
    public string EnemyName { get; set; } = "";
    public string Mode { get; set; } = "free"; // free | gold | mount
    public int GoldCost { get; set; }
}

public class BattleResult
{
    public bool Win { get; set; }
    public bool Fled { get; set; }
    public int Exp { get; set; }
    public int Gold { get; set; }
    public List<string> SettleMsgs { get; set; } = new();
    public List<SurrenderOffer> Offers { get; set; } = new();
    public List<string> JoinedNames { get; set; } = new();
}

/// 参战者包装（玩家与敌方通用）。
public class Battler
{
    public bool IsPlayer { get; set; }
    public GeneralState Gen { get; set; } = null!;
    public string Name => Gen.Def.Name;
    public bool Defending { get; set; }
    public bool CritNext { get; set; }
    public bool Confused { get; set; }   // 疑心计：本回合无法行动（一周目辅助计策实装 #63）
    public bool Betrayed { get; set; }   // 离间计：本回合攻击己方（一周目辅助计策实装 #63）
    public bool Alive => Gen.Hp > 0;
}

/// 回合制战斗引擎（纯逻辑，可无头测试）。Phase:
/// Command（等待玩家指令）→ EnemyLog（敌方行动播报）→ Won / Lost / Fled。
public class BattleEngine
{
    private readonly Data _db;
    private readonly GameState _st;
    private readonly BattleSpec _spec;
    private readonly System.Random _rnd = new();
    private readonly List<string> _log = new();
    private bool _enemyActedThisRound;   // 本回合敌方是否已行动（敌方先手轮=真，防重复行动）
    private bool _awaitPlayerPhase;      // 敌方先手轮：敌方阶段播报后待玩家阶段

    public List<Battler> Players { get; } = new();
    public List<Battler> Enemies { get; } = new();
    public int Round { get; private set; } = 1;

    public string Formation { get; private set; } = "";   // "" | baima | chongfang | heyi | fangyuan

    /// 军师设阵 [吞2：军师设定后方可使用阵形]。
    public void ChooseFormation(string id)
    {
        if (Phase != "Command") return;
        // 第 23 轮打磨：阵型设定者=已任命军师（按 StrategistId 解析，同 ChooseTactic/RecomputeSp 权威口径）——
        // 旧实现取 Strategist()（最高智候选）兼做门控：① 隆中诸葛亮入队后取消/设定阵型的消息误署候选者之名；
        // ② 取消阵型（id=""）行成 L.T("f.") 死键（三语全缺，原样显示 "f." 而非 f.none 文案）。
        var s = _st.Party.FirstOrDefault(g => g.Id == _st.StrategistId);
        if (s == null || !s.IsStrategist) { Say(L.T("battle.noStrategist")); return; }
        Formation = id;
        Say(L.T("battle.formationSet", s.Def.Name, id.Length == 0 ? L.T("f.none") : L.T("f." + id)));
        AdvanceCommand();
    }
    public string Phase { get; private set; } = "Command";
    public int CommandIndex { get; private set; }
    public BattleResult Result { get; } = new();

    public BattleEngine(Data db, GameState st, BattleSpec spec)
    {
        _db = db; _st = st; _spec = spec;
        int n = System.Math.Min(5, st.Party.Count);   // 出战 = 编队前 5 位 [docs/03 §7]
        for (int i = 0; i < n; i++) Players.Add(new Battler { IsPlayer = true, Gen = st.Party[i] });
        foreach (var e in spec.Enemies)   // 过滤 null/Id 空条目（防敌位空后续 ChooseAttack 越界，P1c）
            if (e != null && e.Def != null && !string.IsNullOrWhiteSpace(e.Id))
                Enemies.Add(new Battler { IsPlayer = false, Gen = e });
        if (Players.Count == 0) Phase = "Lost";   // 空编队不开战：直接判负（纵深防御，防 Current() 越界，P1b）
        if (Enemies.Count == 0) Phase = "Lost";   // 第 23 轮打磨：零敌将（敌 id 全部不可解析）不开战——否则攻击/计策全被边界拒绝、无胜利路径，回合无限推进成软锁（D-10 §7 A6「非法注入不死锁」；与 P1b 空编队同口径）
        Say(spec.Name.Length > 0 ? L.T("battle.start", spec.Name) : L.T("battle.startPlain"));
        if (Phase != "Lost" && EnemiesActFirst()) { _enemyActedThisRound = true; _awaitPlayerPhase = true; StartEnemyPhase(); }   // 先攻：敌方均速更高→敌方先手开局 [2026-11-21 速度维]；Phase!=Lost 守卫防零敌将时 StartEnemyPhase 把判负覆写回 EnemyLog
    }

    public List<string> TakeLog() { var l = new List<string>(_log); _log.Clear(); return l; }
    private void Say(string s) => _log.Add(s);

    public bool HasLog => _log.Count > 0;
    public bool Ended => Phase == "Won" || Phase == "Lost" || Phase == "Fled";

    public Battler Current() => Players[CommandIndex];

    private int WeaponAtk(Battler b) { var it = b.Gen.Weapon.Length > 0 ? _db.GetItem(b.Gen.Weapon) : null; return it != null ? Formulas.TierAtk(it.Atk, it.Tier) : 0; }
    private int ArmorDef(Battler b) { var it = b.Gen.Armor.Length > 0 ? _db.GetItem(b.Gen.Armor) : null; return it != null ? Formulas.TierDef(it.Def, it.Tier) : 0; }
    /// 饰品加成（E5 接线 #63）：Type=accessory 时按品级折算攻/防，并入有效攻防。
    private int AccessoryAtk(Battler b) { var it = b.Gen.Accessory.Length > 0 ? _db.GetItem(b.Gen.Accessory) : null; return it != null && it.Type == "accessory" ? Formulas.TierAtk(it.Atk, it.Tier) : 0; }
    private int AccessoryDef(Battler b) { var it = b.Gen.Accessory.Length > 0 ? _db.GetItem(b.Gen.Accessory) : null; return it != null && it.Type == "accessory" ? Formulas.TierDef(it.Def, it.Tier) : 0; }
    /// 有效攻防 = 武器/防具 + 饰品加成（伤害公式统一入口）。
    private int EffAtk(Battler b) => WeaponAtk(b) + AccessoryAtk(b);
    private int EffDef(Battler b) => ArmorDef(b) + AccessoryDef(b);
    /// 坐骑速度加成：Mount 槽物品 Type==mount 时取其 Value（≥0），否则 0 [生成系统 G4]
    private int MountSpeed(Battler b) { var it = b.Gen.Mount.Length > 0 ? _db.GetItem(b.Gen.Mount) : null; return it != null && it.Type == "mount" ? System.Math.Max(0, it.Value) : 0; }
    /// 有效速度=基础速度（缺省按 60）+坐骑加成 [2026-11-22 速度维扩展]
    public int EffSpeed(Battler b) => (b.Gen.Def.Speed > 0 ? b.Gen.Def.Speed : 60) + MountSpeed(b);

    /// <summary>
    /// 军师是否「参战」（出战名单内且存活）——计策成功率第三参（Models.TacticSuccess 军师参战加成 +10）。
    /// 军师在行军但位列 6~7 位（不出战）或已倒地 → 无加成；第 23 轮打磨从 ChooseTactic 内联提出（可单测）。
    /// </summary>
    public static bool IsStrategistInBattle(List<Battler> players, string strategistId) =>
        players.Exists(p => p.Gen.Id == strategistId && p.Alive);

    private Battler? FirstAlive(List<Battler> list)
    {
        foreach (var b in list) if (b.Alive) return b;
        return null;
    }

    // ===== 玩家指令 =====

    public void ChooseAttack(int enemyIdx)
    {
        if (Phase != "Command") return;
        var a = Current();
        if (enemyIdx < 0 || enemyIdx >= Enemies.Count) return;   // 索引越界防御（P1c）
        var d = Enemies[enemyIdx];
        if (!d.Alive) return;
        bool crit = a.CritNext || _rnd.NextDouble() < CritChance(a, d);
        a.CritNext = false;
        int dmg = Formulas.PhysDamage(a.Gen, EffAtk(a), d.Gen, EffDef(d));
        if (Formation == "chongfang") dmg = dmg * 5 / 4;   // 冲方阵：我方伤害+25% [复刻采用]
        if (d.Defending) dmg = System.Math.Max(1, dmg / 2);
        if (crit) dmg *= 3;   // 会心段阶×3.0 [docs/02-设计/游戏系统.md 权威；2026-11-21 由×2校正]
        d.Gen.Hp = System.Math.Max(0, d.Gen.Hp - dmg);
        Say((crit ? L.T("battle.crit") : "") + L.T("battle.attack", a.Name, d.Name, dmg));
        if (!d.Alive) Say(L.T("battle.defeated", d.Name));
        CheckEnd();
        if (!Ended) AdvanceCommand();
    }

    public void ChooseDefend()
    {
        if (Phase != "Command") return;
        Current().Defending = true;
        Say(L.T("battle.defend", Current().Name));
        AdvanceCommand();
    }

    /// 共享 SP 池是否足够施放该计策 [P3d：与 ChooseTactic 消耗口径一致，UI 标签同源]
    public bool CanAfford(TacticDef t) => t != null && _st.SpPool >= t.Mp;

    public bool ChooseTactic(string tacticId, int targetIdx)
    {
        if (Phase != "Command") return false;
        var t = _db.GetTactic(tacticId);
        var c = Current();
        // 第 23 轮打磨（P1）：军师口径改为「已任命者」——按 StrategistId 从行军解析（同 RecomputeSp/SetStrategist 的权威口径）。
        // 旧实现拿 Strategist()（行军内最高智候选）与 StrategistId 比对：隆中诸葛亮（智 255）入队后候选≠任命
        // （刘备智 200 仍被任命），门控误判「无军师」→ 隆中起全部计策被静默禁用（ST-BR5a 坐实，AutoAppoint 的
        // 「有任命则保持」约定不动——修正的是消费侧解析，不是任命策略）。
        var strategist = _st.Party.FirstOrDefault(g => g.Id == _st.StrategistId);
        if (strategist == null || !strategist.IsStrategist || strategist.Def == null) { Say(L.T("battle.noStrategist")); return false; }
        var strategistD = strategist.Def;   // 军师已确认存在（null 检查后取 Def，防无军师进入计策菜单的 NRE）
        if (t == null) return false;   // 计策不存在（数据缺陷）：静默
        if (!CanAfford(t)) { Say(L.T("battle.noSp")); return false; }   // SP 不足：提示（P3d，与 CanAfford 同口径）
        // 第 4 轮打磨：目标索引越界防御（P1c 同口径，先于 SP 扣费，避免「扣了费又是无效指令」的双重不一致）。
        // heal 单体查我军、assist/直接伤害系查敌军；heal allAlly / support / special 无目标索引（-1 亦合法）。
        bool needAllyTarget = t.School == "heal" && t.Target != "allAlly";
        bool needEnemyTarget = !(t.School == "heal" || t.School == "support" || t.School == "special");
        if (needAllyTarget && (targetIdx < 0 || targetIdx >= Players.Count)) return false;
        if (needEnemyTarget && (targetIdx < 0 || targetIdx >= Enemies.Count)) return false;
        _st.SpPool -= t.Mp;   // 未命中也消耗 [docs/03 §6]

        if (t.School == "heal")
        {
            if (t.Target == "allAlly")   // 金船计：全体恢复，SP 只扣一次（P2b，Target=allAlly）
            {
                int healAll = (int)(System.Math.Max(strategistD.Str, strategistD.Int) / 255.0 * t.Power * 400 * (0.9 + _rnd.NextDouble() * 0.2));   // 施法者=军师（P3-C：旧取下令者 c.Gen 属性，与 Log 归因（strategist.Def.Name 施展）及 Models 同门公式口径相悖）
                bool anyAlive = false;
                foreach (var p in Players)
                {
                    if (!p.Alive) continue;
                    anyAlive = true;
                    int beforeAll = p.Gen.Hp;
                    p.Gen.Hp = System.Math.Min(p.Gen.MaxHp, p.Gen.Hp + healAll);
                    Say(L.T("battle.tacticHeal", strategist.Def.Name, p.Name, t.Name, p.Gen.Hp - beforeAll));
                }
                if (!anyAlive) Say(L.T("battle.targetDown2"));   // 全体倒地：指令已提交，消耗照扣
                AdvanceCommand();
                return true;
            }
            var target = Players[targetIdx];
            if (!target.Alive) { Say(L.T("battle.targetDown2")); AdvanceCommand(); return true; }
            int heal = (int)(System.Math.Max(strategistD.Str, strategistD.Int) / 255.0 * t.Power * 400 * (0.9 + _rnd.NextDouble() * 0.2));   // 同 healAll：按军师属性（P3-C）
            int before = target.Gen.Hp;
            target.Gen.Hp = System.Math.Min(target.Gen.MaxHp, target.Gen.Hp + heal);
            Say(L.T("battle.tacticHeal", strategist.Def.Name, target.Name, t.Name, target.Gen.Hp - before));
            AdvanceCommand();
            return true;
        }
        if (t.School == "assist")   // 辅助计策（一周目实装：疑心/离间/暗杀/完生；缩地/烟遁 Target=field 战斗外，BattleScene 已过滤不入菜单）
        {
            var tgt = Enemies[targetIdx];
            if (!tgt.Alive) { Say(L.T("battle.targetDown2")); AdvanceCommand(); return true; }
            switch (t.Id)
            {
                case "yiXin":   // 疑心计：目标本回合混乱无法行动
                    tgt.Confused = true;
                    Say(L.T("battle.tacticConfuse", strategistD.Name, tgt.Name, t.Name));
                    break;
                case "liJian":  // 离间计：目标本回合内讧攻击己方
                    tgt.Betrayed = true;
                    Say(L.T("battle.tacticBetray", strategistD.Name, tgt.Name, t.Name));
                    break;
                case "anSha":   // 暗杀计：直接斩杀；智力 ≥150 的顶级谋主识破无效
                    if (tgt.Gen.Def.Int >= 150)
                        Say(L.T("battle.tacticAssassinateFail", strategistD.Name, tgt.Name, t.Name));
                    else
                    {
                        tgt.Gen.Hp = 0;
                        Say(L.T("battle.tacticAssassinate", strategistD.Name, tgt.Name, t.Name));
                    }
                    break;
                case "wanSheng":   // 完生计：目标兵力减半（保留至少 1）
                    tgt.Gen.Hp = System.Math.Max(1, tgt.Gen.Hp / 2);
                    Say(L.T("battle.tacticHalve", strategistD.Name, tgt.Name, t.Name, tgt.Gen.Hp));
                    break;
                default:
                    Say(L.T("battle.tacticGeneric", strategistD.Name, t.Name));
                    break;
            }
            CheckEnd();
            if (!Ended) AdvanceCommand();
            return true;
        }
        if (t.School == "support" || t.School == "special")   // special 占位（tactics.json 无 special 系数据）；assist 已独立实装（2026-11-25 #63）
        {
            c.CritNext = true;
            Say(L.T("battle.tacticCritNext", c.Name, t.Name));
            AdvanceCommand();
            return true;
        }
        var d = Enemies[targetIdx];
        if (!d.Alive) { Say(L.T("battle.targetDown2")); AdvanceCommand(); return true; }
        bool strategistInBattle = IsStrategistInBattle(Players, strategistD.Id);
        int succ = Formulas.TacticSuccess(strategistD.Int, d.Gen.Def.Int, strategistInBattle);   // P3-B：旧传字面量 true——军师未出战（位列 6~7 位/已倒地）也吃 +10 参战加成，算好的 strategistInBattle 成了死变量
        if (_rnd.Next(100) < succ)
        {
            int dmg = Formulas.TacticDamage(strategist, t.Power, d.Gen);   // P3-C：威力按军师属性（Models.TacticDamage「威力×军师智力/256」；旧取下令者 c.Gen）
            if (d.Defending) dmg = System.Math.Max(1, dmg / 2);
            d.Gen.Hp = System.Math.Max(0, d.Gen.Hp - dmg);
            Say(L.T("battle.tacticHit", strategistD.Name, d.Name, t.Name, dmg));
            if (!d.Alive) Say(L.T("battle.defeated", d.Name));
        }
        else Say(L.T("battle.tacticMiss", strategistD.Name, t.Name));
        CheckEnd();
        if (!Ended) AdvanceCommand();
        return true;
    }

    public bool ChooseItem(string itemId, int playerIdx)
    {
        if (Phase != "Command") return false;
        // 第 4 轮打磨：目标索引越界防御（P1c 同口径）。须先于 RemoveItem——旧实现先扣道具后取 Players[playerIdx]，
        // 越界时道具已扣、效果未生效（蒸发）且 ArgumentOutOfRangeException 逃逸出引擎打崩战斗界面。
        if (playerIdx < 0 || playerIdx >= Players.Count) return false;
        var it = _db.GetItem(itemId);
        var target = Players[playerIdx];
        if (it == null || it.Type != "consume") return false;
        // 第 27 轮打磨：效果白名单独立于 RemoveItem 之前——旧实现先扣后分发，未知 Effect（未来数据新增未接线效果）
        // 命中时道具已扣、无任何分支、无消息，静默蒸发（第 4 轮「先扣道具后取下标」同族：校验必须前于消耗）。
        if (it.Effect != "heal" && it.Effect != "revive" && it.Effect != "crit") return false;
        // 第 27 轮打磨：满血=零效果，必须拒之于扣费前（第 13 轮神行符「排除当前城」同族：无效果消耗不扣）——
        // 旧实现先扣后 Min 夹紧，healed=0「恢复了 0」且照扣一瓶。倒地/用错类型才走「扣了=用了」口径（P2a/第 23 轮）。
        if (it.Effect == "heal" && target.Gen.Hp >= target.Gen.MaxHp)
        {
            Say(L.T("battle.itemFull", target.Name));
            return false;   // 不 AdvanceCommand：消息排空后 Phase 仍为 Command → OnLogDrained 重开指令菜单，玩家可改选其他动作
        }
        if (!_st.RemoveItem(itemId, 1)) return false;
        if (it.Effect == "heal")
        {
            if (!target.Alive) { Say(L.T("battle.targetDown2")); AdvanceCommand(); return true; }   // 倒地武将不可用治疗类道具（P2a，与计策 heal 同口径）
            int before = target.Gen.Hp;
            target.Gen.Hp = System.Math.Min(target.Gen.MaxHp, target.Gen.Hp + it.Value);
            Say(L.T("battle.itemHeal", target.Name, it.Name, target.Gen.Hp - before));
        }
        else if (it.Effect == "revive")
        {
            if (target.Alive)
            {
                // 第 23 轮打磨：复活道具对存活目标旧实现无守卫直接 Hp=Max(1,MaxHp/2)——满血目标反被砍半（陷阱路径；
                // 现数据无 revive 道具故当前不可达，属潜伏缺陷）。与 heal 的 targetDown2 分支同口径：道具已扣=已用，提示后收尾。
                Say(L.T("battle.reviveAlive", target.Name));
                AdvanceCommand();
                return true;
            }
            target.Gen.Hp = System.Math.Max(1, target.Gen.MaxHp / 2);
            Say(L.T("battle.itemRevive", target.Name, it.Name));
        }
        else if (it.Effect == "crit")
        {
            // 第 27 轮打磨：倒地武将不可用会心丹——CritNext 只在存活单位行动时被消费（ChooseAuto/ChooseAttack 均跳过倒地），
            // 旧实现对倒地目标照扣且效果永不生效（与 heal 的 targetDown2 分支同口径：道具已扣=已用，提示后收尾）。
            if (!target.Alive) { Say(L.T("battle.targetDown2")); AdvanceCommand(); return true; }
            target.CritNext = true;
            Say(L.T("battle.itemCrit", target.Name, it.Name));
        }
        AdvanceCommand();
        return true;
    }

    public void ChooseAuto()
    {
        if (Phase != "Command") return;
        for (int i = CommandIndex; i < Players.Count; i++)
        {
            var a = Players[i];
            if (!a.Alive) continue;
            var d = FirstAlive(Enemies);
            if (d == null) break;
            bool crit = a.CritNext || _rnd.NextDouble() < CritChance(a, d);
            a.CritNext = false;
            int dmg = Formulas.PhysDamage(a.Gen, EffAtk(a), d.Gen, EffDef(d));
            if (Formation == "chongfang") dmg = dmg * 5 / 4;
            if (d.Defending) dmg = System.Math.Max(1, dmg / 2);
            if (crit) dmg *= 3;   // 会心段阶×3.0 [docs/02-设计/游戏系统.md 权威；2026-11-21 由×2校正]
            d.Gen.Hp = System.Math.Max(0, d.Gen.Hp - dmg);
            Say((crit ? L.T("battle.crit") : "") + L.T("battle.attack", a.Name, d.Name, dmg));
            if (!d.Alive) Say(L.T("battle.defeated", d.Name));
            if (CheckEnd()) return;
        }
        EndPlayerPhase();
    }

    /// 撤退成功率（2026-11-21 ffsky 速度维接入）：基础 70% + 速度差修正（双方存活均速，每 10 点差 ±5%），钳制 40%~95%；含坐骑加成（生成系统 G4，2026-11-22）
    public double FleeChance()
    {
        var aliveP = Players.FindAll(x => x.Alive);
        if (aliveP.Count == 0) return 0.40;
        double mySpd = aliveP.Select(x => (double)EffSpeed(x)).Average();
        var foes = Enemies.FindAll(x => x.Alive);
        double foeSpd = foes.Count > 0 ? foes.Average(x => (double)EffSpeed(x)) : 60;
        double diff = (mySpd - foeSpd) / 10.0 * 0.05;
        return Math.Clamp(0.70 + diff, 0.40, 0.95);
    }

    /// 会心率（2026-11-21 速度维接入）：基础 5% + 攻守速度差修正（每 10 点差 ±2%），鹤翼阵 +10%，钳制 2%~30%；任一方速度缺失按 60 计；含坐骑加成（生成系统 G4，2026-11-22）
    public double CritChance(Battler a, Battler d)
    {
        double aSpd = EffSpeed(a);
        double dSpd = EffSpeed(d);
        double p = 0.05 + (aSpd - dSpd) / 10.0 * 0.02 + (Formation == "heyi" ? 0.10 : 0);
        return Math.Clamp(p, 0.02, 0.30);
    }

    /// 先攻（2026-11-21 速度维接入）：比较双方存活均速（缺速按 60），敌方均速更高 → 敌方先手。回合级先手：先手方整段先行动；含坐骑加成（生成系统 G4，2026-11-22）
    public bool EnemiesActFirst()
    {
        var aliveP = Players.FindAll(x => x.Alive);
        if (aliveP.Count == 0) return false;
        double mySpd = aliveP.Select(x => (double)EffSpeed(x)).Average();
        var foes = Enemies.FindAll(x => x.Alive);
        double foeSpd = foes.Count > 0 ? foes.Average(x => (double)EffSpeed(x)) : 60;
        return foeSpd > mySpd;
    }

    private void EndPlayerPhase()
    {
        if (!_enemyActedThisRound) { StartEnemyPhase(); return; }
        Round++;   // 敌方先手轮：玩家阶段收尾即入下回合（敌方不重复行动）
        foreach (var p in Players) p.Defending = false;
        foreach (var e in Enemies) { e.Defending = false; e.Confused = false; e.Betrayed = false; }   // 疑心/离间状态回合末清除
        BeginRound(true);
    }

    private void BeginRound(bool announce)
    {
        if (announce) Say(L.T("battle.round", Round));
        _enemyActedThisRound = false;
        bool enemyFirst = EnemiesActFirst() && !(Formation == "baima" && Round == 1);   // 白马阵首回合保持我方先制
        if (enemyFirst) { _enemyActedThisRound = true; _awaitPlayerPhase = true; StartEnemyPhase(); return; }
        OpenPlayerPhase();
    }

    private void OpenPlayerPhase()
    {
        int idx = 0;
        while (idx < Players.Count && !Players[idx].Alive) idx++;
        if (idx >= Players.Count) { Phase = "Lost"; return; }
        CommandIndex = idx;
        Phase = "Command";
    }

    public void ChooseFlee()
    {
        if (Phase != "Command") return;
        if (!_spec.CanFlee) { Say(L.T("battle.fleeNo")); AdvanceCommand(); return; }
        if (_rnd.NextDouble() < FleeChance())
        {
            Say(L.T("battle.fleeOk"));
            Phase = "Fled";
            Result.Fled = true;
        }
        else
        {
            Say(L.T("battle.fleeFail"));
            AdvanceCommand();
        }
    }

    private void AdvanceCommand()
    {
        int i = CommandIndex + 1;
        while (i < Players.Count && !Players[i].Alive) i++;
        if (i >= Players.Count) EndPlayerPhase();
        else CommandIndex = i;
    }

    private void StartEnemyPhase()
    {
        Phase = "EnemyLog";
        if (Formation == "baima" && Round == 1) { Say(L.T("battle.formationFirst")); return; }   // 白马阵首回合先制
        Say(L.T("battle.enemyPhase"));
        foreach (var e in Enemies)
        {
            if (!e.Alive) continue;
            if (e.Confused) { Say(L.T("battle.confusedSkip", e.Name)); continue; }   // 疑心计：无法行动
            var target = PickPlayerTarget();
            if (target == null) { CheckEnd(); return; }
            if (e.Betrayed)   // 离间计：攻击己方另一名存活敌将（无存活队友则照常行动）
            {
                var mate = Enemies.FirstOrDefault(x => x != e && x.Alive);
                if (mate != null)
                {
                    int dmg = Formulas.PhysDamage(e.Gen, EffAtk(e), mate.Gen, EffDef(mate));
                    mate.Gen.Hp = System.Math.Max(0, mate.Gen.Hp - dmg);
                    Say(L.T("battle.betrayHit", e.Name, mate.Name, dmg));
                    if (!mate.Alive) Say(L.T("battle.defeated", mate.Name));
                    if (CheckEnd()) return;
                    continue;
                }
            }
            var fire = _db.GetTactic("lianHuo");
            if (e.Gen.Def.Int >= 120 && fire != null && Round % 2 == 0 && e.Gen.Msp >= fire.Mp)
            {
                e.Gen.Msp -= fire.Mp;
                int succ = Formulas.TacticSuccess(e.Gen.Def.Int, target.Gen.Def.Int, false);
                if (_rnd.Next(100) < succ)
                {
                    int dmg = Formulas.TacticDamage(e.Gen, fire.Power, target.Gen);
                    if (target.Defending) dmg = System.Math.Max(1, dmg / 2);
                    target.Gen.Hp = System.Math.Max(0, target.Gen.Hp - dmg);
                    Say(L.T("battle.tacticHit", e.Name, target.Name, fire.Name, dmg));
                }
                else Say(L.T("battle.tacticMiss", e.Name, fire.Name));
            }
            else
            {
        int dmg = Formulas.PhysDamage(e.Gen, EffAtk(e), target.Gen, EffDef(target));
        if (Formation == "chongfang") dmg = dmg * 23 / 20;   // 冲方阵代价：承受+15%
        if (Formation == "fangyuan") dmg = dmg * 4 / 5;      // 方圆阵：承受-20%
                if (target.Defending) dmg = System.Math.Max(1, dmg / 2);
                target.Gen.Hp = System.Math.Max(0, target.Gen.Hp - dmg);
                Say(L.T("battle.attack", e.Name, target.Name, dmg));
            }
            if (!target.Alive) Say(L.T("battle.targetDown", target.Name));
            if (CheckEnd()) return;
        }
    }

    private Battler? PickPlayerTarget()
    {
        int total = 0;
        for (int i = 0; i < Players.Count; i++)
        {
            if (!Players[i].Alive) continue;
            total += i < 2 ? 2 : 1;
        }
        if (total == 0) return null;
        int r = _rnd.Next(total);
        for (int i = 0; i < Players.Count; i++)
        {
            if (!Players[i].Alive) continue;
            int w = i < 2 ? 2 : 1;
            if (r < w) return Players[i];
            r -= w;
        }
        return null;
    }

    public void Continue()
    {
        if (Phase != "EnemyLog") return;
        if (_awaitPlayerPhase) { _awaitPlayerPhase = false; OpenPlayerPhase(); return; }   // 敌方先手轮：转玩家阶段（同回合）
        Round++;
        foreach (var p in Players) p.Defending = false;
        foreach (var e in Enemies) { e.Defending = false; e.Confused = false; e.Betrayed = false; }   // 疑心/离间状态回合末清除
        BeginRound(true);
    }

    private bool CheckEnd()
    {
        if (FirstAlive(Enemies) == null) { WinBattle(); return true; }
        if (FirstAlive(Players) == null) { Phase = "Lost"; return true; }
        return false;
    }

    private void WinBattle()
    {
        Phase = "Won";
        Result.Win = true;
        int totalHp = 0;
        foreach (var e in _spec.Enemies) totalHp += e.MaxHp;
        Result.Exp = (int)(totalHp * 0.3);
        Result.Gold = (int)(totalHp * 0.5);
        _st.Gold += Result.Gold;
        Result.SettleMsgs.Add(L.T("battle.win", Result.Exp, Result.Gold));
        Result.SettleMsgs.AddRange(_st.GainPartyExp(_db, Result.Exp));
        // 招降要约 [docs/03 §7]
        // 第 11 轮打磨：已在花名册（行军/预备/单人线备份）的武将不再出价。敌将 id 跨战斗复用真实存在
        // （张辽：长坂坡 trg1 战后可入队 → 汉中 trg3 再战胜仍会出价）：旧实现照出价 → 接受时
        // AddGeneral 去重返回既有实例，但金/名马照扣、「归降加入」消息与事实不符；
        // 单人线备份中的将更隐蔽——副本入队后 ExitSoloLine 按 backupIds 过滤将其蒸散（白付一笔）。
        // 同一把 HashSet 兼管同战重复：同 id 敌将多条目（数据里的成片兵种类）只保留一个要约（防双接受双扣费）。
        var roster = new HashSet<string>(_st.Party.Concat(_st.Reserve).Concat(_st.PartyBackup).Select(g => g.Id));
        foreach (var e in Enemies)
        {
            if (!e.Gen.Def.Enemy) continue;
            if (e.Gen.Def.Name.Contains("兵")) continue;
            if (!roster.Add(e.Gen.Id)) continue;   // 已在花名册或本战已出过价 → 跳过
            double r = _rnd.NextDouble();
            if (r < 0.25) Result.Offers.Add(new SurrenderOffer { EnemyId = e.Gen.Id, EnemyName = e.Name, Mode = "free" });
            else if (r < 0.70)
            {
                int cost = System.Math.Max(50, _st.Gold * 30 / 100);
                Result.Offers.Add(new SurrenderOffer { EnemyId = e.Gen.Id, EnemyName = e.Name, Mode = "gold", GoldCost = cost });
            }
            else if (_st.CountItem("mingMa") > 0)
                Result.Offers.Add(new SurrenderOffer { EnemyId = e.Gen.Id, EnemyName = e.Name, Mode = "mount" });
        }
    }
}
