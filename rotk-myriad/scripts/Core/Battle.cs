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
    public int Exp { get; init; }
    public int Gold { get; init; }
    public bool Alive => Hp > 0;
}

/// <summary>战斗规格：双方阵容。</summary>
public sealed class BattleSpec
{
    public List<Battler> Players { get; } = new();
    public List<Battler> Enemies { get; } = new();
    public string Name { get; set; } = "";
    public bool CanFlee { get; set; } = true;

    public static BattleSpec FromInfo(Data db, BattleInfo info)
    {
        var s = new BattleSpec { Name = info.Name, CanFlee = info.CanFlee };
        foreach (var g in Main.I.State.BattleRoster())
        {
            // 装备加成（数值原创）：武器 +武力、护甲 +防御
            int eqStr = 0, eqDef = 0;
            if (Main.I.State.Equip.TryGetValue(g.Id, out var eqId))
            {
                var eq = db.GetItem(eqId);
                if (eq != null)
                {
                    if (eq.Type == "weapon") eqStr = eq.Value;
                    else if (eq.Type == "armor") eqDef = eq.Value;
                }
            }
            s.Players.Add(new Battler
            {
                Id = g.Id, Name = g.Name, IsPlayer = true,
                Hp = g.Hp, MaxHp = g.MaxHp, Mp = g.Mp, MaxMp = g.MaxMp,
                Str = g.Def.Str + g.Level + eqStr, Def = g.Def.Def + g.Level / 2 + eqDef,
                Spd = g.Def.Spd + g.Level / 2, Int = g.Def.Int + g.Level / 2,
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
    private int _cursor;
    private Battler? _current;

    public BattleEngine(Data db, GameState st, BattleSpec spec)
    {
        Spec = spec;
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
            if (b.IsPlayer)
            {
                _current = b;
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
        _order.Sort((a, b) => b.Spd.CompareTo(a.Spd));   // 每轮重排（ Buff 类效果不存在，速度恒定；保留以支持未来状态）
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

    // ===== 玩家指令 =====

    public void ChooseAttack(int targetIdx)
    {
        var t = Spec.Enemies.ElementAtOrDefault(targetIdx);
        if (_current == null || t == null || !t.Alive) return;
        var (dmg, crit) = RollDamage(_current.Str * 2, t.Def);
        t.Hp = Math.Max(0, t.Hp - dmg);
        string critSfx = crit ? T2.T("battle.crit") : "";
        _log.Add(T2.T("battle.hit", _current.Name, t.Name, dmg, critSfx) + (t.Alive ? "" : T2.T("battle.down", t.Name)));
        AfterAct();
    }

    public void ChooseTactic(string tacticId, int targetIdx)
    {
        var tac = Main.I.Db.GetTactic(tacticId);
        if (_current == null || tac == null) return;
        // CL-07：消耗口径由 per-tactic mp 改为 M6 SP（CL-20 军师 SP 池即此值；
        // interim 桥接：SP 值暂由武将个人 Mp 垫付，CL-20 落地 SP 池后切换扣费源，届时本方法仅改扣费对象）
        if (_current.Mp < tac.Sp) { _log.Add(T2.T("battle.mpLack")); AfterAct(); return; }
        _current.Mp -= tac.Sp;
        // CL-07 target 口径 one|all（M6）：all=全体敌将；one=单体敌将。
        // 回復族 target=all 但其效果属 CL-21（Validate 已拦习得，当前数据流不可达 heal/special）。
        if (tac.Target == "all")
        {
            foreach (var e in Spec.Enemies.Where(e => e.Alive))
            {
                int dmg = RollDamage(tac.Power + _current.Int, e.Def).Damage;
                e.Hp = Math.Max(0, e.Hp - dmg);
                _log.Add(T2.T("battle.tacticAll", _current.Name, tac.Name, e.Name, dmg));
                if (!e.Alive) _log.Add(T2.T("battle.down", e.Name));
            }
        }
        else
        {
            var t = Spec.Enemies.ElementAtOrDefault(targetIdx);
            if (t == null || !t.Alive) { AfterAct(); return; }
            int dmg = RollDamage(tac.Power + _current.Int, t.Def).Damage;
            t.Hp = Math.Max(0, t.Hp - dmg);
            _log.Add(T2.T("battle.tacticHit", _current.Name, t.Name, tac.Name, dmg));
            if (!t.Alive) _log.Add(T2.T("battle.down", t.Name));
        }
        AfterAct();
    }

    public void ChooseItem(string itemId, int targetIdx)
    {
        var it = Main.I.Db.GetItem(itemId);
        if (_current == null || it == null) return;
        var t = Spec.Players.ElementAtOrDefault(targetIdx);
        if (t == null || !t.Alive) { AfterAct(); return; }
        if (it.Effect == "heal") t.Hp = Math.Min(t.MaxHp, t.Hp + it.Value);
        _log.Add(T2.T("battle.useItem", it.Name));
        AfterAct();
    }

    public void ChooseFlee()
    {
        if (Ended) return;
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
        int dmg = RollDamage(b.Str * 2, t.Def).Damage;
        t.Hp = Math.Max(0, t.Hp - dmg);
        _log.Add(T2.T("battle.hit", b.Name, t.Name, dmg, "") + (t.Alive ? "" : T2.T("battle.downFoe", t.Name)));
        CheckEnd();
    }

    /// <summary>伤害公式（数值原创）：基础 = 攻方 Str×2 − 守方 Def，下限 1；±15% 浮动；会心率 8% 时 ×1.75。</summary>
    public static (int Damage, bool Crit) RollDamage(int atkPower, int def)
    {
        double baseDmg = Math.Max(1, atkPower - def);
        double v = baseDmg * GD.RandRange(0.85, 1.15);
        bool crit = GD.RandRange(0.0, 1.0) < 0.08;
        if (crit) v *= 1.75;
        return (Math.Max(1, (int)Math.Round(v)), crit);
    }

    public static int ExpNeed(int level) => level * 20 + level * level * 5;
}