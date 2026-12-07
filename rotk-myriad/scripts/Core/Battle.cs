using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wanxiang.Core;

namespace Wanxiang;

/// <summary>战斗单位实例（玩家武将或敌军）。</summary>
public sealed class Battler
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public bool IsPlayer { get; init; }
    public int Hp { get; set; }
    public int MaxHp { get; init; }
    public int Mp { get; set; }
    public int MaxMp { get; init; }
    public int Str { get; init; }
    public int Def { get; init; }
    public int Spd { get; init; }
    public int Int { get; init; }
    public GeneralDef? GenDef { get; init; }
    public GeneralInst? Inst { get; init; }
    /// <summary>CL-15 鉄の弓：2 回连续攻击（装备构造时按 Equip 武器 double 标记写入）。</summary>
    public bool DoubleHit { get; init; }
    public int Exp { get; init; }
    public int Gold { get; init; }
    public bool Alive => Hp > 0;
    /// <summary>CL-10 ぼうぎょ（防御，M5）：本回合防御姿态，受击伤害减半；下次行动时清除（E 半减值）。</summary>
    public bool Defending { get; set; }
    // ===== CL-21 续批 A 组状态（E 假设，回合数制；每合末由引擎递减）=====
    /// <summary>混乱剩余合数：>0 时普攻目标随机（含敌我；即死/kill 类不受影响）。</summary>
    public int Confused { get; set; }
    /// <summary>攻降剩余合数（策减计/嘲马对速是 SpdDown）。</summary>
    public int AtkDown { get; set; }
    public int SpdDown { get; set; }
    /// <summary>物免/策免剩余合数（击免计/策免计）：对应普攻/兵法伤害归零。</summary>
    public int PhysImmune { get; set; }
    public int MagicImmune { get; set; }
    /// <summary>CL-21 续批 B 组：束缚剩余合数（縛殺/陷穽）——>0 时该单位行动被跳过。</summary>
    public int Bound { get; set; }
    /// <summary>CL-21 续批 C 组：伪退=防御反击剩余合数（受击时反伤）。</summary>
    public int Counter { get; set; }
    /// <summary>CL-21 续批 C 组：策返=策略反伤剩余合数（受兵法时反伤）。</summary>
    public int Reflect { get; set; }
}

/// <summary>战斗规格：双方阵容。</summary>
public sealed class BattleSpec
{
    public List<Battler> Players { get; } = new();
    public List<Battler> Enemies { get; } = new();
    public string Name { get; set; } = "";
    public bool CanFlee { get; set; } = true;
    // CL-158 阵型语境：地形语义串（遇敌/触发起点地图格经 tiles.json terrain 推导；水源语义='water'；CL-08 落完整地形表）
    public bool StoryDefeat { get; set; }          // CL-69：剧情战（败北=剧情撤退，不退金币）
    public string StoryDefeatTextKey { get; set; } = "story.defeatRetreat";
    public string Terrain { get; set; } = "";
    public string PlayerFormation { get; set; } = "";   // 阵型 id（空=散開）
    public string EnemyFormation { get; set; } = "";    // 敌阵型 id（空=散開；敌军分配待取证，字段预留）

    public static BattleSpec FromInfo(Data db, BattleInfo info)
    {
        var s = new BattleSpec
        {
            Name = info.Name, CanFlee = info.CanFlee, Terrain = info.Terrain ?? "",
            StoryDefeat = info.StoryDefeat, StoryDefeatTextKey = info.StoryDefeatTextKey,
            PlayerFormation = Main.I.State.FormationId,   // CL-09：入战沿用账面向当前阵
            EnemyFormation = info.EnemyFormation ?? "",
        };
        foreach (var g in Main.I.State.BattleRoster())
        {
            // 装备加成（CL-15 三槽，数值原创）：武器 +武力、护甲 +防御、坐骑 +素早
            int eqStr = 0, eqDef = 0, eqSpd = 0;
            var set = Main.I.State.EquipOf(g.Id);
            if (db.GetItem(set.Weapon) is { } w) eqStr = w.Value;
            if (db.GetItem(set.Armor) is { } a) eqDef = a.Value;
            if (db.GetItem(set.Mount) is { } m) eqSpd = m.Spd;
            s.Players.Add(new Battler
            {
                Id = g.Id, Name = g.Name, IsPlayer = true,
                Hp = g.Hp, MaxHp = g.MaxHp, Mp = g.Mp, MaxMp = g.MaxMp,
                Str = g.Def.Str + g.Level + eqStr, Def = g.Def.Def + g.Level / Rules.GrowthStatPerLvDivisor + eqDef,
                Spd = g.Def.Spd + g.Level / Rules.GrowthStatPerLvDivisor + eqSpd, Int = g.Def.Int + g.Level / Rules.GrowthStatPerLvDivisor,
                DoubleHit = db.GetItem(set.Weapon)?.Double ?? false,   // CL-15 鉄の弓双段
                GenDef = g.Def, Inst = g,
            });
        }
        foreach (var eid in info.Enemies)
        {
            var m = db.GetMonster(eid);
            if (m == null) continue;
            s.Enemies.Add(new Battler
            {
                Id = m.Id, Name = m.Name, IsPlayer = false,
                Hp = m.Hp, MaxHp = m.Hp, Str = m.Str, Def = m.Def, Spd = m.Spd,
                Exp = m.Exp, Gold = m.Gold,
            });
        }
        return s;
    }
}

/// <summary>战斗结算结果。</summary>
public sealed class BattleResult
{
    public bool Win { get; set; }
    public bool Fled { get; set; }
    public int ExpGained { get; set; }
    public int GoldGained { get; set; }
    public List<string> SettleMsgs { get; } = new();
}

/// <summary>回合制战斗引擎（纯逻辑可测）：速度排序行动，玩家指令经 UI 提交，敌军 AI 即时行动。</summary>
public sealed class BattleEngine
{
    public BattleSpec Spec { get; }
    public bool CanFlee => Spec.CanFlee;
    public string Phase { get; private set; } = "Command";   // Command | Log
    public bool Ended { get; private set; }
    public BattleResult Result { get; } = new();

    private readonly List<string> _log = new();
    private readonly List<Battler> _order = new();
    private readonly GameState _st;   // CL-15：道具使用扣行囊库存的账本
    private int _cursor;
    private Battler? _current;
    private bool _allOut;   // CL-10 そうこうげき：总攻连击态（大将开启，B 可中断）

    public BattleEngine(Data db, GameState st, BattleSpec spec)
    {
        Spec = spec;
        _st = st;
        _order.AddRange(spec.Players.Where(b => b.Alive));
        _order.AddRange(spec.Enemies.Where(b => b.Alive));
        _order.Sort((a, b) => b.Spd.CompareTo(a.Spd));
        _log.Add(T2.T("battle.start", spec.Name));   // 遭遇战播报
    }

    public Battler? Current() => _current;

    public List<string> TakeLog()
    {
        var copy = new List<string>(_log);
        _log.Clear();
        return copy;
    }

    /// <summary>推进到下一个可行动单位（或结束）。</summary>
    public void Continue()
    {
        if (Ended) return;
        while (true)
        {
            if (CheckEnd()) return;
            if (_cursor >= _order.Count)
            {
                NewRound();
                continue;
            }
            var b = _order[_cursor++];
            if (!b.Alive) continue;
            // CL-21 续批 B 组：束缚中=跳过行动（不消耗本次行动机会）
            if (b.Bound > 0)
            {
                _log.Add(T2.T("battle.boundSkip", b.Name));
                if (_log.Count > 0) return;
                continue;
            }
            if (b.IsPlayer)
            {
                b.Defending = false;                    // CL-10：防御姿态持续至下次行动为止
                _current = b;
                if (_allOut)                            // CL-10 そうこうげき：连击态下自动攻击，不给人指令窗
                {
                    AllOutHit();
                    if (_log.Count > 0 || CheckEnd()) return;
                    continue;
                }
                Phase = "Command";
                return;
            }
            EnemyAct(b);
            if (_log.Count > 0 || CheckEnd()) return;   // 敌军行动产日志 → 先播报再继续
        }
    }

    private void NewRound()
    {
        _cursor = 0;
        // CL-21：合末状态递减（混乱/束缚/免疫/攻降/速降各减 1 合，≤0 清除）
        foreach (var b in _order)
        {
            if (b.Confused > 0) b.Confused--;
            if (b.Bound > 0) b.Bound--;
            if (b.PhysImmune > 0) b.PhysImmune--;
            if (b.MagicImmune > 0) b.MagicImmune--;
            if (b.AtkDown > 0) b.AtkDown--;
            if (b.SpdDown > 0) b.SpdDown--;
        }
        // CL-09：行动序按阵型速修正后的速度排（Buff 类效果不存在；保留重排以支持未来状态）
        _order.Sort((a, b) => (b.Spd * SpdMul(b)).CompareTo(a.Spd * SpdMul(a)));
    }

    private bool CheckEnd()
    {
        if (Ended) return true;
        if (Spec.Enemies.All(e => !e.Alive))
        {
            Ended = true; Phase = "Log";
            Result.Win = true;
            Result.ExpGained = Spec.Enemies.Where(e => !e.Alive).Sum(e => e.Exp);
            Result.GoldGained = Spec.Enemies.Where(e => !e.Alive).Sum(e => e.Gold);
            _log.Add(T2.T("battle.win"));
            // 经验/金币逐人行播报由 BattleScene.Settle 发出（此处不重复）
            return true;
        }
        if (Spec.Players.All(p => !p.Alive))
        {
            Ended = true; Phase = "Log";
            _log.Add(T2.T("battle.defeatAll"));
            return true;
        }
        return false;
    }

    // ===== 阵型效果解析（CL-09，M8）=====
    // 实证落项：白馬>衝方大有利；静寂 vs 静寂 特性互失；背水=攻2倍+防半减+会心易出+需水源+不可退却；
    // 魚鱗/鋒矢两侧翼攻击力变化（翼位=同侧名册首/末）。无 M8 记载的参数为 E:Q-09 占位（倍率/方向/静寂特性本体）。

    private FormationDef? Form(string id) => id.Length == 0 ? null : Main.I.Db.GetFormation(id);

    /// <summary>翼位判定：同侧战斗名册的首/末位（E:Q-09——名册列两翼，中间为中央）。</summary>
    private bool IsWing(Battler b)
    {
        var side = b.IsPlayer ? Spec.Players : Spec.Enemies;
        int i = side.IndexOf(b);
        return i == 0 || i == side.Count - 1;
    }

    /// <summary>攻修正（攻方视角）：本阵 atk × 两翼倍率(翼位) × 对阵大有利(本阵 StrongVs=敌阵)。</summary>
    public double AtkMul(Battler b)
    {
        var f = b.IsPlayer ? Form(Spec.PlayerFormation) : Form(Spec.EnemyFormation);
        if (f == null) return 1.0;
        double m = f.Atk;
        if (f.Wings > 0 && IsWing(b)) m *= f.Wings;
        var foe = b.IsPlayer ? Form(Spec.EnemyFormation) : Form(Spec.PlayerFormation);
        if (foe != null && f.StrongVs.Length > 0 && f.StrongVs == foe.Id) m *= f.StrongMul;
        return m;
    }

    /// <summary>防修正（守方视角）。</summary>
    public double DefMul(Battler b) => (b.IsPlayer ? Form(Spec.PlayerFormation) : Form(Spec.EnemyFormation))?.Def ?? 1.0;

    /// <summary>速修正（行动序）。</summary>
    public double SpdMul(Battler b) => (b.IsPlayer ? Form(Spec.PlayerFormation) : Form(Spec.EnemyFormation))?.Spd ?? 1.0;

    /// <summary>会心增量（攻方视角；背水实证「会心易出」、增量值 E:Q-09）。</summary>
    public double CritBonus(Battler b) => (b.IsPlayer ? Form(Spec.PlayerFormation) : Form(Spec.EnemyFormation))?.Crit ?? 0.0;

    /// <summary>静寂封锁玩家策略（M8 互失：仅敌静寂且我非静寂时生效；敌静寂特性本体=E:Q-09）。</summary>
    public bool TacticsBlocked =>
        (Form(Spec.EnemyFormation)?.Silence ?? false) && !(Form(Spec.PlayerFormation)?.Silence ?? false);

    /// <summary>背水实证：不可退却。</summary>
    public bool FleeBlocked => Form(Spec.PlayerFormation)?.CannotFlee ?? false;

    private int AtkPower(Battler attacker, int raw) => (int)Math.Round(raw * AtkMul(attacker));
    private int DefValue(Battler defender) => (int)Math.Round(defender.Def * DefMul(defender));

    // ===== 玩家指令 =====

    /// <summary>大将判定（CL-10，M5 そうこうげき/たいきゃく 限定）：大将=战斗名册首位
    /// （与 CL-06 队首=大将 同口径；首位阵亡不替补=E，不发明）。</summary>
    public bool IsLeader(Battler b) => b.IsPlayer && Spec.Players.Count > 0 && ReferenceEquals(Spec.Players[0], b);

    /// <summary>普通攻击（たたかう，指定敌 1 人）。鉄の弓双段（CL-15）：第二段目标续打首个存活敌
    ///（原目标已倒则转换；目标全灭=CheckEnd 收束）。单体伤害应用点，总攻连击复用。</summary>
    private void DoAttack(Battler a, Battler t)
    {
        HitOnce(a, t);
        if (!a.DoubleHit) return;
        var t2 = t.Alive ? t : Spec.Enemies.FirstOrDefault(e => e.Alive);
        if (t2 != null) HitOnce(a, t2);
    }

    private void HitOnce(Battler a, Battler t)
    {
        var (dmg, crit) = RollDamage(AtkPower(a, a.Str * 2), DefValue(t), CritBonus(a));
        t.Hp = Math.Max(0, t.Hp - dmg);
        string critSfx = crit ? T2.T("battle.crit") : "";
        _log.Add(T2.T("battle.hit", a.Name, t.Name, dmg, critSfx) + (t.Alive ? "" : T2.T("battle.down", t.Name)));
    }

    public void ChooseAttack(int targetIdx)
    {
        var t = Spec.Enemies.ElementAtOrDefault(targetIdx);
        if (_current == null || t == null || !t.Alive) return;
        DoAttack(_current, t);
        AfterAct();
    }

    public void ChooseTactic(string tacticId, int targetIdx)
    {
        var tac = Main.I.Db.GetTactic(tacticId);
        if (_current == null || tac == null) return;
        // CL-09：静寂阵封锁策略（M8 互失规则见 TacticsBlocked；静寂特性本体=E:Q-09）
        if (TacticsBlocked) { _log.Add(T2.T("battle.silenced")); AfterAct(); return; }
        // CL-07：消耗口径由 per-tactic mp 改为 M6 SP（CL-20 军师 SP 池即此值；
        // interim 桥接：SP 值暂由武将个人 Mp 垫付，CL-20 落地 SP 池后切换扣费源，届时本方法仅改扣费对象）
        if (_current.Mp < tac.Sp) { _log.Add(T2.T("battle.mpLack")); AfterAct(); return; }
        _current.Mp -= tac.Sp;
        // CL-21 效果门（M6）：回復族=治疗友军（target=ally 单体 / allyAll 全体）；
        // 特殊族效果逐条属 CL-21 续批，本批先通恢復疗链路（E 假设 healValue，正本导入后回验）。
        if (tac.Effect == "heal")
        {
            var allies = tac.Target == "allyAll" ? Spec.Players.Where(p => p.Alive).ToList() : Spec.Players.Where(p => p.Alive).Skip(targetIdx).Take(1).ToList();
            foreach (var a in allies)
            {
                int before = a.Hp;
                a.Hp = Math.Min(a.MaxHp, a.Hp + Math.Max(1, tac.Power));   // CL-21 统一口径：回復量=tac.Power（同野外 UseFieldHeal）
                _log.Add(T2.T("battle.tacticHeal", _current.Name, tac.Name, a.Name, a.Hp - before));
            }
            AfterAct();
            return;
        }
        // CL-21 续批 A 组：状态/瞬发效果（E 假设，正本导入后回验）
        if (ResolveSpecial(tac, targetIdx))
        {
            AfterAct();
            return;
        }
        // CL-07 target 口径 one|all（M6）：all=全体敌将；one=单体敌将。
        if (tac.Target == "all")
        {
            foreach (var e in Spec.Enemies.Where(e => e.Alive))
            {
                int dmg = RollDamage(AtkPower(_current, tac.Power + _current.Int), DefValue(e), CritBonus(_current)).Damage;
                e.Hp = Math.Max(0, e.Hp - dmg);
                _log.Add(T2.T("battle.tacticAll", _current.Name, tac.Name, e.Name, dmg));
                if (!e.Alive) _log.Add(T2.T("battle.down", e.Name));
            }
        }
        else
        {
            var t = Spec.Enemies.ElementAtOrDefault(targetIdx);
            if (t == null || !t.Alive) { AfterAct(); return; }
            int dmg = RollDamage(AtkPower(_current, tac.Power + _current.Int), DefValue(t), CritBonus(_current)).Damage;
            t.Hp = Math.Max(0, t.Hp - dmg);
            _log.Add(T2.T("battle.tacticHit", _current.Name, t.Name, tac.Name, dmg));
            if (!t.Alive) _log.Add(T2.T("battle.down", t.Name));
        }
        AfterAct();
    }

    /// <summary>
    /// CL-21 续批 A 组效果解析（E 假设，正本导入后回验）。
    /// kill=即死一击（对 Boss E-04 无效）/confuse=混乱 N 合（下回合普攻任意目标）/
    /// atkDown/spdDown=攻/速降 N 合/physImmune/magicImmune=物免/策免 N 合/reviveAlly=复活首位倒地友军。
    /// </summary>
    private bool ResolveSpecial(TacticDef tac, int targetIdx)
    {
        // A 组白名单（未收录=未实装，走原伤害路径）
        var t = Spec.Enemies.ElementAtOrDefault(targetIdx);
        switch (tac.Effect)
        {
            case "kill":
                if (t == null || !t.Alive) return true;
                if (Spec.Enemies.Count == 1) _log.Add(T2.T("battle.tacticBossImmune"));   // E-04：单体 Boss 战不可即死
                else
                {
                    t.Hp = 0;
                    _log.Add(T2.T("battle.tacticDown", _current!.Name, t.Name));
                }
                return true;
            case "confuse":
                if (t == null || !t.Alive) return true;
                t!.Confused = Math.Max(t!.Confused, Math.Max(1, tac.Duration));
                _log.Add(T2.T("battle.tacticConfuse", _current!.Name, t.Name, Math.Max(1, tac.Duration)));
                return true;
            case "atkDown":
                if (t == null || !t.Alive) return true;
                t!.AtkDown = Math.Max(t!.AtkDown, Math.Max(1, tac.Duration));
                _log.Add(T2.T("battle.tacticAtkDown", _current!.Name, t.Name, Math.Max(1, tac.Duration)));
                return true;
            case "spdDown":
                if (t == null || !t.Alive) return true;
                t!.SpdDown = Math.Max(t!.SpdDown, Math.Max(1, tac.Duration));
                _log.Add(T2.T("battle.tacticSpdDown", _current!.Name, t.Name, Math.Max(1, tac.Duration)));
                return true;
            case "physImmune":
                if (t == null || !t.Alive) return true;
                t!.PhysImmune = Math.Max(t!.PhysImmune, Math.Max(1, tac.Duration));
                _log.Add(T2.T("battle.tacticPhysImmune", _current!.Name, t.Name, Math.Max(1, tac.Duration)));
                return true;
            case "magicImmune":
                if (t == null || !t.Alive) return true;
                t!.MagicImmune = Math.Max(t!.MagicImmune, Math.Max(1, tac.Duration));
                _log.Add(T2.T("battle.tacticMagicImmune", _current!.Name, t.Name, Math.Max(1, tac.Duration)));
                return true;
            // ===== CL-21 续批 B 组：控场（E 假设）=====
            case "charm":
                if (t == null || !t.Alive) return true;
                t!.Confused = Math.Max(t.Confused, Math.Max(1, tac.Duration));
                _log.Add(T2.T("battle.tacticCharm", _current!.Name, t.Name, Math.Max(1, tac.Duration)));
                return true;
            case "bind":
                if (t == null || !t.Alive) return true;
                t!.Bound = Math.Max(t.Bound, Math.Max(1, tac.Duration));
                _log.Add(T2.T("battle.tacticBind", _current!.Name, t.Name, Math.Max(1, tac.Duration)));
                return true;
            case "trap":
                int trapped = 0;
                foreach (var e in Spec.Enemies.Where(e => e.Alive))
                {
                    e.Bound = Math.Max(e.Bound, Math.Max(1, tac.Duration));
                    trapped++;
                }
                _log.Add(T2.T("battle.tacticTrap", _current!.Name, trapped));
                return true;
            // ===== CL-21 续批 C 组：场景/脱逃/反伤（E 假设）=====
            case "escape":
                // M5 退逃指令同径：脚本战不可逃时血路/烟遁亦拒（引擎层已判 CanFlee）
                if (!Spec.CanFlee) { _log.Add(T2.T("battle.fleeLocked")); return true; }
                Ended = true;
                Phase = "Log";
                Result.Fled = true;   // CL-21 C 组：血路/烟遁=必定脱逃（同 ChooseFlee 成功径）
                _log.Add(T2.T("battle.tacticEscape", _current!.Name, tac.Name));
                return true;
            case "counter":
                var me = _current!;
                me.Counter = Math.Max(me.Counter, Math.Max(1, tac.Duration));
                _log.Add(T2.T("battle.tacticCounter", me.Name, Math.Max(1, tac.Duration)));
                return true;
            case "reflect":
                var me2 = _current!;
                me2.Reflect = Math.Max(me2.Reflect, Math.Max(1, tac.Duration));
                _log.Add(T2.T("battle.tacticReflect", me2.Name, Math.Max(1, tac.Duration)));
                return true;
            case "cleanse":
                // 解策=清除**全场**状态（混乱/束缚/免疫/降攻速/反伤）
                int cleared = 0;
                foreach (var b in Spec.Players.Concat(Spec.Enemies))
                {
                    if (b.Confused + b.Bound + b.PhysImmune + b.MagicImmune + b.AtkDown + b.SpdDown + b.Counter + b.Reflect == 0) continue;
                    b.Confused = 0; b.Bound = 0; b.PhysImmune = 0; b.MagicImmune = 0;
                    b.AtkDown = 0; b.SpdDown = 0; b.Counter = 0; b.Reflect = 0;
                    cleared++;
                }
                _log.Add(T2.T("battle.tacticCleanse", _current!.Name, cleared));
                return true;
            case "breakForm":
                if (Spec.EnemyFormation.Length == 0) { _log.Add(T2.T("battle.noEnemyFormation")); return true; }
                Spec.EnemyFormation = "";
                _log.Add(T2.T("battle.tacticBreakForm", _current!.Name));
                return true;
            case "poisonImmune":
            case "dungeonExit":
                // M6 野外场景计：战场内使用=标记状态（场景层野外生效另走 CL-13/CL-12 机制）
                _log.Add(T2.T("battle.tacticFieldOnly", tac.Name));
                return true;
            case "defect":
                // M6 離反：诱敌倒戈=转为我方战斗单位（E 简化：直接削减其 HP 至 1 并标 Bound 1 合=「叛离混乱」表现）
                if (t == null || !t.Alive) return true;
                t!.Bound = Math.Max(t.Bound, 1);
                t.Hp = Math.Max(1, t.Hp / 2);
                _log.Add(T2.T("battle.tacticDefect", _current!.Name, t.Name));
                return true;
            case "reviveAlly":
                var dead = Spec.Players.FirstOrDefault(p => !p.Alive);
                if (dead == null) { _log.Add(T2.T("battle.noReviveTarget")); return true; }
                dead.Hp = Math.Max(1, dead.MaxHp / 2);   // 同招魂丹半血 E 口径
                _log.Add(T2.T("battle.tacticRevive", _current!.Name, dead.Name));
                return true;
            default:
                return false;   // 未实装效果=走原伤害路径
        }
    }
    public void ChooseItem(string itemId, int targetIdx)
    {
        var it = Main.I.Db.GetItem(itemId);
        if (_current == null || it == null) return;
        // CL-15：revive 目标=倒地者（BattleScene 目标选择已放行死者），heal 目标=存活者；
        // 无效目标一律不消耗回合外不扣库存；行囊无货=拒绝（同 heal 满血拒绝路径）。
        var t = Spec.Players.ElementAtOrDefault(targetIdx);
        if ((it.Effect == "revive" && (t == null || t.Alive))
            || (it.Effect == "heal" && (t == null || !t.Alive)))
        {
            _log.Add(T2.T(it.Effect == "revive" ? "battle.noReviveTarget" : "field.noTarget"));
            AfterAct(); return;
        }
        if (!_st.Bag.TryGetValue(itemId, out var has) || has < 1)
        { _log.Add(T2.T("field.bagEmpty")); AfterAct(); return; }
        if (it.Effect == "heal")
        {
            t!.Hp = Math.Min(t.MaxHp, t.Hp + it.Value);
            _log.Add(T2.T("battle.useItem", it.Name));
        }
        else if (it.Effect == "revive")
        {
            t!.Hp = Math.Max(1, t.MaxHp / Rules.ReviveHpDivisor);   // CL-15 招魂丹：半血还生（E-原创，正本导入后回验；除数=rules.revive.hpDivisor）
            _log.Add(T2.T("battle.itemRevived", t.Name, it.Name));
        }
        else
        {
            // smoke/gill/map=P2 未实装效果（CL-15 存在性阶段）：数据在表、使用即拒，不扣库存
            _log.Add(T2.T("battle.itemUnavail", it.Name));
            AfterAct(); return;
        }
        _st.RemoveItem(itemId, 1);   // CL-15 修复：战斗中使用道具须离囊（旧实现不扣库存）
        AfterAct();
    }

    /// <summary>CL-10 ぼうぎょ（防御，M5，非大将限定=全员可用）：本回合防御姿态，受击伤害减半；
    /// 姿态持续至本人下次行动（Continue 玩家分支清除）。无 M5 数值记载，减半=E:CL-10。</summary>
    public void ChooseDefend()
    {
        if (Ended || _current == null) return;
        _current.Defending = true;
        _log.Add(T2.T("battle.defendSet", _current.Name));
        AfterAct();
    }

    /// <summary>CL-10 そうこうげき（总攻，M5）：大将限定；全体连击直到一方全灭；B 键可中断重选。
    /// 实现=引擎连击态 _allOut：Continue 中玩家分支自动攻击（不给人指令窗），CheckEnd 收束；
    /// InterruptAllOut 清态后下一位按指令窗重选（中断不消耗回合）。</summary>
    public bool AllOut => _allOut;

    public void ChooseAllOut()
    {
        if (Ended) return;
        if (_current == null || !_current.IsPlayer) return;
        if (!IsLeader(_current)) { _log.Add(T2.T("battle.leaderOnly")); AfterAct(); return; }   // 大将限定
        _allOut = true;
        _log.Add(T2.T("battle.allOutStart"));
        AllOutHit();
    }

    /// <summary>连击一步：当前行动者对首个存活敌自动攻击。总攻开启与 Continue 驱动两路径共用。</summary>
    private void AllOutHit()
    {
        var a = _current;
        var t = Spec.Enemies.FirstOrDefault(e => e.Alive);
        if (a == null || t == null) { AfterAct(); return; }
        DoAttack(a, t);
        AfterAct();
    }

    /// <summary>中断总攻（M5：B 键中断重选）。仅清连击态+播报——下一位行动者照常进指令窗，回合不消耗。</summary>
    public void InterruptAllOut()
    {
        if (!_allOut) return;
        _allOut = false;
        _log.Add(T2.T("battle.allOutStop"));
    }

    /// <summary>CL-10 ぶしょう（敌情报，M5）：只读快照——不推进相位、不产日志、不改变战斗态（UI 情报窗数据源）。</summary>
    public (string Name, int Hp, int MaxHp, int Str, int Def, int Spd)? EnemyInfoAt(int idx)
    {
        var e = Spec.Enemies.ElementAtOrDefault(idx);
        if (e == null || !e.Alive) return null;
        return (e.Name, e.Hp, e.MaxHp, e.Str, e.Def, e.Spd);
    }

    public void ChooseFlee()
    {
        if (Ended) return;
        // CL-10：たいきゃく（退逃）大将限定（M5）。UI 主防=非大将不显示该项；此处为引擎安全网，
        // 拒绝播报并消耗回合（与 noFlee 等既有拒答路径同型；E：是否改为不消耗回合待 U 取证）。
        if (_current != null && !IsLeader(_current))
        {
            _log.Add(T2.T("battle.leaderOnly"));
            AfterAct();
            return;
        }
        if (FleeBlocked)   // CL-09 背水实证：不可退却
        {
            _log.Add(T2.T("battle.fleeBlocked"));
            AfterAct();
            return;
        }
        if (!CanFlee)
        {
            _log.Add(T2.T("battle.noFlee"));
            AfterAct();
            return;
        }
        double rate = 0.35 + _current!.Spd * 0.01;
        bool ok = GD.RandRange(0.0, 1.0) < Math.Clamp(rate, 0.1, 0.9);
        _log.Add(ok ? T2.T("battle.fleeOk") : T2.T("battle.fleeFail"));
        if (ok)
        {
            Ended = true; Phase = "Log";
            Result.Fled = true;
        }
        else AfterAct();
    }

    private void AfterAct()
    {
        Phase = "Log";
        CheckEnd();
    }

    // ===== 敌军 AI：优先攻击残血/随机目标，低概率用法术 =====
    private void EnemyAct(Battler b)
    {
        var targets = Spec.Players.Where(p => p.Alive).ToList();
        if (targets.Count == 0) { CheckEnd(); return; }
        var t = targets.OrderBy(x => (double)x.Hp / x.MaxHp).First();
        int dmg = RollDamage(AtkPower(b, b.Str * 2), DefValue(t), CritBonus(b)).Damage;
        if (t.Defending) dmg = Math.Max(1, dmg / Rules.DefendDamageDivisor);   // CL-10 ぼうぎょ：防御姿态受击减半（E:CL-10；除数=rules.battle.defendDamageDivisor）
        t.Hp = Math.Max(0, t.Hp - dmg);
        _log.Add(T2.T("battle.hit", b.Name, t.Name, dmg, "") + (t.Alive ? "" : T2.T("battle.downFoe", t.Name)));
        CheckEnd();
    }

    /// <summary>伤害公式（数值原创）：基础 = 攻方 Str×2 − 守方 Def，下限 1；±15% 浮动；会心率 8%（+阵型增量，CL-09）时 ×1.75。</summary>
    public static (int Damage, bool Crit) RollDamage(int atkPower, int def, double critBonus = 0)
    {
        double baseDmg = Math.Max(1, atkPower - def);
        double v = baseDmg * GD.RandRange(0.85, 1.15);
        bool crit = GD.RandRange(0.0, 1.0) < 0.08 + critBonus;
        if (crit) v *= 1.75;
        return (Math.Max(1, (int)Math.Round(v)), crit);
    }

    public static int ExpNeed(int level) => level * 20 + level * level * 5;
}