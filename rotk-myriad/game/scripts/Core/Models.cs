using System.Collections.Generic;

namespace Tstd.Core;

// ===== 数据定义（JSON 反序列化目标，字段名与 JSON 一致）=====

public class GeneralDef : HasId
{
    public string Name { get; set; } = "";
    public int Str { get; set; }       // 武力 0-255
    public int Int { get; set; }       // 智力 0-255
    public int Speed { get; set; }      // 速度 0-255（撤退/先攻/会心，2026-11-21 ffsky 原版表对齐）
    public int Hp { get; set; }        // 初始兵力上限
    public int GrowHp { get; set; }
    public int GrowStr { get; set; }
    public int GrowInt { get; set; }
    public bool Leader { get; set; }
    public bool Enemy { get; set; }
    public string Weapon { get; set; } = "";
    public string Armor { get; set; } = "";
    public string Bio { get; set; } = "";
}

public class ItemDef : HasId
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";   // weapon / armor / mount / accessory / consume / key
    public int Atk { get; set; }
    public int Def { get; set; }
    public string Effect { get; set; } = ""; // heal / revive / crit / teleport / provision
    public int Value { get; set; }
    public int Price { get; set; }
    public int Tier { get; set; } = 1;       // E1 品级：1 凡/2 良/3 精/4 绝/5 神（缺省=1 向后兼容老存档）
    public string ExclusiveFor { get; set; } = "";  // E2 专武绑定角色 Id（空=通用装备）
    public string Desc { get; set; } = "";
}

public class TacticDef : HasId
{
    public string Name { get; set; } = "";
    public string School { get; set; } = ""; // fire / water / stone / heal / assist / special（对齐 tactics.json 实际值，2026-11-22 修 R1 注释漂移）
    public int Mp { get; set; }
    public double Power { get; set; }
    public string Target { get; set; } = "one"; // one / allEnemies / oneAlly / allAllies / self
    public int LearnLevel { get; set; }
    public int? IntMin { get; set; }   // 军师智力区间，null = 无门槛
    public int? IntMax { get; set; }
    public string Desc { get; set; } = "";
}

public class NpcDef
{
    public int X { get; set; }
    public int Y { get; set; }
    public string Name { get; set; } = "";
    public string Role { get; set; } = "plain"; // plain / shop / itemShop / inn / pub / depot / office / palace
    public List<string> Dialog { get; set; } = new();
    public string? RequiresFlag { get; set; }
    public string? SetFlag { get; set; }
    public List<string>? LeaveIds { get; set; }
    public List<string>? JoinIds { get; set; }
    public int GiveGold { get; set; }
    public int GiveProvisions { get; set; }
    public List<string>? GiveItems { get; set; }  // 形如 "itemId:count"
    public List<string>? DialogAfter { get; set; }
    public List<ChoiceDef>? Choices { get; set; }   // 剧情选项（分支）
    public string? ChoiceTitle { get; set; }         // 选项面板标题（缺省用 story.choice）
}

public class ExitDef
{
    public int X { get; set; }
    public int Y { get; set; }
    public string ToMap { get; set; } = "";
    public int ToX { get; set; }
    public int ToY { get; set; }
}

public class TriggerDef
{
    public int X { get; set; }
    public int Y { get; set; }
    public string Flag { get; set; } = "";       // 完成标记（一次性依据）
    public List<string> Before { get; set; } = new();
    public List<string>? JoinIds { get; set; }
    public string? SetFlag { get; set; }
    public List<string>? SetFlags { get; set; }   // 多旗标（终章链：ch9_end → pt{cycle}_flag_clear → pt{cycle}_flag_ng）
    public int GiveGold { get; set; }
    public int GiveProvisions { get; set; }
    public List<string>? GiveItems { get; set; }
    public BattleInfo? Battle { get; set; }   // 固定战：胜利后才结算奖励与旗标
    public string? NeedFlag { get; set; }     // 门控：该旗标存在时才触发
    public List<string>? LeaveIds { get; set; }
    public string? PartyMode { get; set; }   // 双线切换：single:<武将Id> 切单人线；restore 恢复备份队伍
    public List<ChoiceDef>? Choices { get; set; }   // 剧情选项（分支）
    public string? ChoiceTitle { get; set; }         // 选项面板标题（缺省用 story.choice）
    public List<string> After { get; set; } = new();
    public ExitDef? Warp { get; set; }   // 结算后传送（跨章/副本入口；复用 ExitDef 的 ToMap/ToX/ToY；#63 走查修复）
}

/// <summary>剧情选项（分支）：条件满足才可选；选中后写旗标 / 给奖励 / 记一次仁善。
/// 旗标字符串支持 <c>{cycle}</c> 占位，运行时替换为当前周目号（旗标网 pt{n}_flag_* 同口径）。</summary>
public class ChoiceDef
{
    public string Text { get; set; } = "";
    public string? SetFlag { get; set; }          // 选中后写入的旗标（支持 {cycle}）
    public bool Mercy { get; set; }               // 记一次仁善 → 写 pt{cycle}_mercy_{n}
    public int GiveGold { get; set; }
    public List<string>? GiveItems { get; set; }   // 形如 "itemId:count"
    public List<string>? Note { get; set; }        // 选中后的叙述行
    public List<string>? RequireFlags { get; set; }// 前置旗标（须全部存在）
    public int MinMercy { get; set; }             // 需要的累计仁善次数（河北遗民结局口径：≥2）
}

public class EncounterDef
{
    public string Name { get; set; } = "";
    public List<string> Chars { get; set; } = new();  // 触发的 tile 字符
    public List<string> Enemies { get; set; } = new();
    public int Rate { get; set; }                     // 1-100 每步触发概率 %
    public int Exp { get; set; }
    public int Gold { get; set; }
}

public class MapDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsWorld { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public List<string> Tiles { get; set; } = new();
    public List<ExitDef> Exits { get; set; } = new();
    public List<NpcDef> Npcs { get; set; } = new();
    public List<TriggerDef> Triggers { get; set; } = new();
    public List<EncounterDef> Encounters { get; set; } = new();
}

public class ChapterDef
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string StartFlag { get; set; } = "";
    public string EndFlag { get; set; } = "";
    public List<string> Intro { get; set; } = new();
}

// ===== 运行时状态 =====

public class GeneralState
{
    public string Id { get; set; } = "";
    public int Level { get; set; } = 1;
    public int Exp { get; set; }
    public int Hp { get; set; }
    public int Msp { get; set; }
    public string Weapon { get; set; } = "";
    public string Armor { get; set; } = "";
    public string Mount { get; set; } = "";   // 坐骑
    public string Accessory { get; set; } = "";   // 饰品槽（E5 接线，一周目闭环）
    public GeneralDef Def { get; set; } = new();

    // E-HP 校准：复利成长 12%/级（原作吞2 兵力指数成长——线性成长导致 ch8 敌 HP 11289 不可战胜）
    public int MaxHp => (int)(Def.Hp * System.Math.Pow(1.12, Level - 1));
    public int MaxMsp => 8 + 4 * Level + Def.Int / 10;
    public bool IsStrategist => Formulas.IsStrategist(Def);
}

// ===== 存档 DTO =====

public class SaveData
{
    /// 当前存档结构版本（v2 = 增周目/修仙层字段；v1 为旧结构，读入时按迁移兜底，见 Core/SaveLoad.cs）。
    public const int CurrentSaveVersion = 2;

    public int SaveVersion { get; set; } = CurrentSaveVersion;
    public string SavedAt { get; set; } = "";
    public int Chapter { get; set; }
    public List<string> Flags { get; set; } = new();
    public int Gold { get; set; }
    public int Provisions { get; set; }
    public string Map { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public List<string> VisitedTowns { get; set; } = new();
    public List<string> LearnedTactics { get; set; } = new();
    public string TownReturnMap { get; set; } = "";
    public List<SaveGeneral>? PartyBackup { get; set; }   // 双线切换时备份的编队
    public int PlayThrough { get; set; }   // 多周目计数（0=一周目）
    public int Cycle { get; set; } = 1;   // 当前所在周目的 cycle 号（1=一周目；= PlayThrough+1）
    public string Realm { get; set; } = "";   // 境界（修仙层 §4.5；""=凡人/一周目）
    public int RealmTier { get; set; }   // 境界内序号 1-6（0=无）
    public List<int> HeavensCleared { get; set; } = new();   // 已通过重天 k 列表（跨周目共享坐标系）
    public int DaoMarks { get; set; }   // 本周目累计道痕（周目内数值）
    public int TownReturnX { get; set; }
    public int TownReturnY { get; set; }
    public string StrategistId { get; set; } = "";
    public List<string> AchUnlocked { get; set; } = new();
    public List<string> AchClaimed { get; set; } = new();
    public List<string> AchAccepted { get; set; } = new();
    public List<string> AchCosmetics { get; set; } = new();
    public Dictionary<string, string> AchEquipped { get; set; } = new();
    public Dictionary<string, int> AchStats { get; set; } = new();
    public List<SaveGeneral> Party { get; set; } = new();
    public List<SaveGeneral> Reserve { get; set; } = new();
    public List<BagEntry> Bag { get; set; } = new();
}

public class SaveGeneral
{
    public string Id { get; set; } = "";
    public int Level { get; set; }
    public int Exp { get; set; }
    public int Hp { get; set; }
    public int Msp { get; set; }
    public string Weapon { get; set; } = "";
    public string Armor { get; set; } = "";
    public string Mount { get; set; } = "";
    public string Accessory { get; set; } = "";   // 饰品槽（E5 接线；旧档缺字段反序列化为空串，向后兼容）
}

public class BagEntry
{
    public string Id { get; set; } = "";
    public int Count { get; set; }
}

// ===== 公式（docs/03 §2/§6/§7）=====

public static class Formulas
{

    private static readonly System.Random Rnd = new();
    // E1 品级乘区（装备系统扩展方案 §2）：T1 凡 ×1.0 / T2 良 ×1.15 / T3 精 ×1.3 / T4 绝 ×1.5 / T5 神 ×1.75
    private static readonly float[] TierMul = { 1f, 1f, 1.15f, 1.3f, 1.5f, 1.75f };

    public static int TierAtk(int baseAtk, int tier)
    {
        var t = System.Math.Clamp(tier, 1, 5);
        return (int)System.Math.Round(baseAtk * TierMul[t]);
    }

    public static int TierDef(int baseDef, int tier)
    {
        var t = System.Math.Clamp(tier, 1, 5);
        return (int)System.Math.Round(baseDef * TierMul[t]);
    }

    public static int ExpNeed(int level) => 30 * level;

    public static double NextDouble(double a, double b) => a + Rnd.NextDouble() * (b - a);

    public static bool IsStrategist(GeneralDef d) => d.Int > d.Str;

    /// 物理伤害 [吞2 原版公式，docs/07 §5]：威力×(2560/守备)/256×兵力/256×65/256×乱数×等级系数
    public static int PhysDamage(GeneralState atk, int atkWeaponPower, GeneralState def, int defArmorPower)
    {
        double wp = atkWeaponPower > 0 ? atkWeaponPower : 1;
        double defEff = System.Math.Max(4, defArmorPower + def.Level);
        double v = wp * (2560.0 / defEff) / 256.0;
        v *= System.Math.Max(1, atk.Hp) / 256.0;
        v *= 65.0 / 256.0;
        v *= (20 + Rnd.Next(11)) / 20.0;          // 乱数 20~30 → 0.78~1.17 等效
        v *= 2 + (atk.Level - 1) * 0.025;
        return System.Math.Max(1, (int)System.Math.Round(v));
    }

    /// 策略伤害 [吞2 原版公式]：威力 × 军师智力/256 × 乱数(0.6~1.4)
    public static int TacticDamage(GeneralState caster, double power, GeneralState target)
    {
        double v = power * System.Math.Max(caster.Def.Str, caster.Def.Int) / 256.0 * (0.6 + Rnd.NextDouble() * 0.8);
        return System.Math.Max(1, (int)System.Math.Round(v));
    }

    /// 计策成功率 [复刻采用]：clamp(55+(施智−目智)×0.4+军师参战加成10, 30, 95)
    public static int TacticSuccess(int casterInt, int targetInt, bool strategistInBattle)
    {
        int v = (int)(55 + (casterInt - targetInt) * 0.4 + (strategistInBattle ? 10 : 0));
        return System.Math.Clamp(v, 30, 95);
    }
}
