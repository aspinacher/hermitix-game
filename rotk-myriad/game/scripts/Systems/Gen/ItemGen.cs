using System.Collections.Generic;
using Tstd.Core;

namespace Tstd.Systems;

/// <summary>
/// G3 装备/道具生成器：武器/防具/饰品/消耗品，T1~T5 品级乘区。
/// 口径：基础值 roll 后经 Formulas.TierAtk/TierDef 乘区=最终入库值
/// （与 E2 专武 ex_guanYu Atk48=T4×32 同口径）。
/// 饰品 Type=accessory：槽位已接线（E5 完成，一周目闭环 #63），可装备至武将第四槽。
/// </summary>
public static class ItemGen
{
    public enum Kind { Weapon, Armor, Accessory, Consume }

    public class Options
    {
        public Kind Kind { get; set; } = Kind.Weapon;
        public int Tier { get; set; } = 1;          // 1~5（装备系统扩展方案 §2）
        public string ExclusiveFor { get; set; } = "";
    }

    // 基础值带（T1 原版口径：武器 8~30/防具 15~45；E2 专武基础 10~50）
    private static readonly int[] WeaponBase = { 8, 30 };
    private static readonly int[] ArmorBase = { 15, 45 };
    private static readonly int[] AccessoryBase = { 5, 20 };   // 全属性微值

    // 品级权重（掉落权重 §2：T1 商店/普通掉落 → T5 神装稀有）
    private static readonly int[] TierWeights = { 40, 28, 18, 10, 4 };

    private static readonly string[] WeaponNouns = { "刀", "枪", "剑", "戟", "斧", "鞭", "锏", "弓", "矛", "槊" };
    private static readonly string[] ArmorNouns = { "铠", "甲", "袍", "护腕", "战靴" };
    private static readonly string[] AccessoryNouns = { "玉佩", "护符", "兵符", "发簪", "扳指", "香囊", "护心镜", "玉璧" };
    private static readonly string[] ConsumeNouns = { "金疮药", "行军散", "清心丹", "还魂香", "壮力丸" };
    private static readonly string[] ConsumeEffects = { "heal", "revive", "crit" };

    private static readonly string[][] TierPrefix =
    {
        new[] { "铁制", "木杆", "粗布", "青铜" },          // T1
        new[] { "精钢", "淬火", "鞣皮", "錾银" },          // T2
        new[] { "百炼", "寒铁", "锁子", "错金" },          // T3
        new[] { "玄铁", "陨铁", "明光", "嵌玉" },          // T4
        new[] { "龙纹", "凤翎", "天工", "星辰" },          // T5
    };

    private static readonly string[] TierDescTail =
    {
        "寻常工匠的手笔，胜在皮实。",
        "炉火纯青的锻造，颇有名气。",
        "百炼成钢，非名将不可驭。",
        "天外玄铁所铸，寒光慑人。",
        "传世神工，得之可定一方。"
    };

    /// 生成一件装备/道具。takenNames=原版+本批占用名。失败（名字耗尽）返回 null。
    public static ItemDef? Create(GenRng rng, string id, Options opt, ISet<string> takenNames)
    {
        int tier = System.Math.Clamp(opt.Tier, 1, 5);
        string name = "";
        var def = new ItemDef { Id = id, Tier = tier, ExclusiveFor = opt.ExclusiveFor };

        switch (opt.Kind)
        {
            case Kind.Weapon:
            {
                int baseAtk = rng.Range(WeaponBase[0], WeaponBase[1]);
                def.Type = "weapon";
                def.Atk = Formulas.TierAtk(baseAtk, tier);
                def.Price = 20 + def.Atk * 6;
                name = Prefix(rng, tier) + rng.Pick(WeaponNouns);
                def.Desc = "可装备武器（T" + tier + "）。" + TierDescTail[tier - 1];
                break;
            }
            case Kind.Armor:
            {
                int baseDef = rng.Range(ArmorBase[0], ArmorBase[1]);
                def.Type = "armor";
                def.Def = Formulas.TierDef(baseDef, tier);
                def.Price = 15 + def.Def * 5;
                name = Prefix(rng, tier) + rng.Pick(ArmorNouns);
                def.Desc = "可装备防具（T" + tier + "）。" + TierDescTail[tier - 1];
                break;
            }
            case Kind.Accessory:
            {
                int baseV = rng.Range(AccessoryBase[0], AccessoryBase[1]);
                def.Type = "accessory";
                def.Atk = Formulas.TierAtk(baseV / 2, tier);
                def.Def = Formulas.TierDef(baseV / 2, tier);
                def.Price = 50 + (def.Atk + def.Def) * 8;
                name = rng.Pick(TierPrefix[tier - 1]) + rng.Pick(AccessoryNouns);
                def.Desc = "饰品（T" + tier + "，槽位接线待 E5）。" + TierDescTail[tier - 1];
                break;
            }
            case Kind.Consume:
            {
                def.Type = "consume";
                def.Effect = rng.Pick(ConsumeEffects);
                def.Value = def.Effect == "heal" ? rng.Range(200, 900) : def.Effect == "revive" ? rng.Range(30, 60) : 0;
                def.Price = 30 + def.Value / 4;
                name = rng.Pick(ConsumeNouns);
                def.Desc = def.Effect == "heal" ? "恢复单体兵力 " + def.Value + "。" :
                           def.Effect == "revive" ? "复活倒下的武将并恢复 " + def.Value + "% 兵力。" :
                           "战斗中下次攻击必会心。";
                break;
            }
        }

        // 重名重试（最多 40 次；纯名词组合空间足够）
        for (int attempt = 0; attempt < 40 && (name.Length == 0 || takenNames.Contains(name)); attempt++)
        {
            name = AltName(rng, def.Type, tier);
        }
        if (name.Length == 0 || takenNames.Contains(name)) return null;
        def.Name = name;
        takenNames.Add(name);
        return def;
    }

    private static string Prefix(GenRng rng, int tier) => rng.Pick(TierPrefix[tier - 1]);

    private static string AltName(GenRng rng, string type, int tier)
    {
        return type switch
        {
            "weapon" => Prefix(rng, tier) + rng.Pick(WeaponNouns),
            "armor" => Prefix(rng, tier) + rng.Pick(ArmorNouns),
            "accessory" => rng.Pick(TierPrefix[tier - 1]) + rng.Pick(AccessoryNouns),
            _ => rng.Pick(ConsumeNouns) + (rng.Chance(50) ? "·改" : "·精"),
        };
    }

    /// 按掉落权重随机品级（生成宝箱/掉落内容时用）。
    public static int RollTier(GenRng rng) => rng.PickWeighted(new[] { 1, 2, 3, 4, 5 }, TierWeights);
}
