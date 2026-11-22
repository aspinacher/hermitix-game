using System.Collections.Generic;
using Tstd.Core;

namespace Tstd.Systems;

/// <summary>
/// G4 坐骑生成器：ItemDef Type=mount / Effect=speed / Value=速度加成。
/// 战斗接线（本版实装）：BattleEngine.EffSpeed=Def.Speed+坐骑 Value。
/// 命名：穆王八骏风格名驹池，与原版名马/赤兔马重名过滤（IP 红线）。
/// </summary>
public static class MountGen
{
    public class Options
    {
        public int Tier { get; set; } = 1;   // 1~5
    }

    private static readonly int[] TierWeights = { 42, 28, 17, 9, 4 };

    private static readonly string[] MountNames =
    {
        "踏雪", "追风", "绝尘", "逐日", "凌云", "越影", "奔霄", "超光",
        "逾辉", "腾雾", "赤骥", "盗骊", "白义", "渠黄", "华骝", "绿耳",
        "惊帆", "铜爵", "紫骍", "飞黄", "骅骝", "玉螭", "墨驹", "汗血"
    };

    private static readonly string[] Suffix = { "驹", "马", "骝" };

    private static readonly string[] TierDesc =
    {
        "脚力扎实的代步好马，行军稍快。",
        "驯良矫健，冲锋时抢得先手。",
        "千里挑一的良驹，嘶风踏尘。",
        "名驹！战场先攻如影随形。",
        "传说中的神骏，日行千里夜行八百。"
    };

    /// 生成坐骑。takenNames=原版+本批占用名。失败返回 null。
    public static ItemDef? Create(GenRng rng, string id, Options opt, ISet<string> takenNames)
    {
        int tier = System.Math.Clamp(opt.Tier, 1, 5);
        // 速度加成带：T1 3~5 → T5 24~28（原版名马 Value=10/赤兔 Spd=20 中间口径）
        int speed = tier switch
        {
            1 => rng.Range(3, 5),
            2 => rng.Range(6, 9),
            3 => rng.Range(10, 14),
            4 => rng.Range(15, 20),
            _ => rng.Range(24, 28),
        };
        int price = tier switch
        {
            1 => rng.Range(300, 600),
            2 => rng.Range(800, 1600),
            3 => rng.Range(2400, 4800),
            4 => rng.Range(6000, 12000),
            _ => rng.Range(12000, 24000),
        };

        string name = "";
        for (int attempt = 0; attempt < 48 && (name.Length == 0 || takenNames.Contains(name)); attempt++)
            name = rng.Pick(MountNames) + rng.Pick(Suffix);
        if (name.Length == 0 || takenNames.Contains(name)) return null;

        var def = new ItemDef
        {
            Id = id,
            Name = name,
            Type = "mount",
            Effect = "speed",
            Value = speed,
            Price = price,
            Tier = tier,
            Desc = TierDesc[tier - 1] + "（速度+" + speed + "）",
        };
        takenNames.Add(name);
        return def;
    }

    /// 按掉落权重随机品级。
    public static int RollTier(GenRng rng) => rng.PickWeighted(new[] { 1, 2, 3, 4, 5 }, TierWeights);
}
