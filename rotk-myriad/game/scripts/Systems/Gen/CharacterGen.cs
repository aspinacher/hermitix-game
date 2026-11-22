using System.Collections.Generic;
using Tstd.Core;

namespace Tstd.Systems;

/// <summary>
/// G1 角色生成器：按架构型产出 GeneralDef。
/// 数值口径（2026-11-22 原版底数实测）：Str/Int 0~255、Speed≤180、
/// 低阶敌将 Hp 90~500；成长 GrowHp 8~35/GrowStr 0~3/GrowInt 0~4。
/// 确定性：全部随机走传入 GenRng，同 seed 同结果。
/// </summary>
public static class CharacterGen
{
    public enum Archetype { Warrior, Strategist, Balanced, Skirmisher, Support }

    public class Options
    {
        public Archetype Archetype { get; set; } = Archetype.Warrior;
        public bool Enemy { get; set; }          // true=生成敌将（供固定战/遭遇引用）
        public bool Leader { get; set; }         // 头目（Rarely used）
        public int Tier { get; set; } = 1;       // 1~3 强度带：1 杂鱼 2 精锐 3 头目
        public string WeaponId { get; set; } = "";  // 可选绑定生成武器 Id
        public string ArmorId { get; set; } = "";
    }

    private static readonly int[][] StatBand =
    {
        // min,max × [Str, Int, Speed, Hp]
        new[] { 150, 240, 40, 120, 60, 180, 150, 260 },   // Warrior 武将
        new[] { 40, 110, 150, 245, 60, 160, 100, 180 },   // Strategist 军师
        new[] { 110, 180, 110, 180, 80, 170, 130, 210 },  // Balanced 均衡
        new[] { 120, 200, 50, 120, 140, 180, 120, 190 },  // Skirmisher 骁将（Speed≤180 原版口径）
        new[] { 60, 130, 140, 210, 70, 150, 110, 180 },   // Support 辅佐
    };

    private static readonly string[] BioPrefixEnemy =
    {
        "啸聚山林的悍匪头目","受雇于诸侯的客将","据守一方的偏将","流寇出身的百夫长","佣兵队伍的首领"
    };

    private static readonly string[] BioPrefixAlly =
    { 
        "慕名来投的义士","游历至此的豪杰","乡勇推举的头领","隐居山野的奇士","行商出身的武人"
    };

    /// 生成角色。takenNames=已占用名（原版+本批），耗尽返回 null。
    public static GeneralDef? Create(GenRng rng, string id, Options opt, ISet<string> takenNames)
    {
        string name = NameGen.NextName(rng, takenNames);
        if (name.Length == 0) return null;
        takenNames.Add(name);
        string zi = NameGen.NextCourtesyName(rng, takenNames);

        var band = StatBand[(int)opt.Archetype];
        int t = System.Math.Clamp(opt.Tier, 1, 3);
        float tMul = t switch { 3 => 1.25f, 2 => 1.1f, _ => 1f };

        int Str = Scale(rng.Range(band[0], band[1]), tMul);
        int Int = Scale(rng.Range(band[2], band[3]), tMul);
        int Spd = Scale(rng.Range(band[4], band[5]), 1f);          // 速度不随强度带膨胀（≤180 原版口径）
        int Hp = Scale(rng.Range(band[6], band[7]), tMul);

        var def = new GeneralDef
        {
            Id = id,
            Name = name,
            Str = Str,
            Int = Int,
            Speed = Spd,
            Hp = Hp,
            GrowHp = rng.Range(8, 35),
            GrowStr = rng.Range(0, 3),
            GrowInt = rng.Range(0, 4),
            Leader = opt.Leader,
            Enemy = opt.Enemy,
            Weapon = opt.WeaponId,
            Armor = opt.ArmorId,
        };

        string prefix = opt.Enemy ? NameGenLike(rng) : NameGenAlly(rng);
        string origin = NameGen.NextOrigin(rng);
        string deed = NameGen.NextDeed(rng);
        def.Bio = prefix + "，" + origin + "人氏" + (zi.Length > 0 ? "，字" + zi : "") + "，" + deed + "。";
        return def;
    }

    private static int Scale(int v, float mul) => System.Math.Min(255, (int)System.Math.Round(v * mul));
    private static string NameGenLike(GenRng rng) => rng.Pick(BioPrefixEnemy);
    private static string NameGenAlly(GenRng rng) => rng.Pick(BioPrefixAlly);
}
