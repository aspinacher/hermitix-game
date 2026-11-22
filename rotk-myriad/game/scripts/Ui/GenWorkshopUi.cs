using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Systems;

namespace Tstd.Ui;

/// <summary>
/// 天工阁（G3 生成工坊）：召募生成将 / 锻造生成装备 / 选取生成坐骑。
/// 全链走 Ui.ShowMenu/ShowMessages 菜单栈（FC 文本菜单，无自定义绘制，链式范例同 Overlays）。
/// 生成后必须 Gen.MergeToData 并入查表（Equip/存档走 Db.GetItem，不合并则装备/坐骑穿不上）。
/// </summary>
public static class GenWorkshopUi
{
    // 品级名（序同 Tier 1~5）/ 架构型名（序同 CharacterGen.Archetype 枚举序）
    private static readonly string[] TierNames = { "凡", "良", "精", "绝", "神" };
    private static readonly string[] ArchetypeNames = { "武将", "军师", "均衡", "骁将", "辅佐" };

    // 价目：聘金按强度带 T1~3；工费/马资按品级 T1~5
    private static readonly int[] HireCost = { 500, 1200, 2600 };
    private static readonly int[] ForgeCost = { 100, 300, 800, 2000, 5000 };
    private static readonly int[] MountCost = { 400, 1000, 2500, 6000, 15000 };

    /// 天工阁（G3 生成工坊）：召募生成将/锻造生成装备/选取生成坐骑。全部走 Ui.ShowMenu 菜单链（FC 文本菜单，无自定义绘制）。
    public static void Open(Main main)
    {
        main.Ui.ShowMenu(
            "天工阁·万相工坊",
            new List<string> { "召募新将（阅其生平，金聘入队）", "锻造神兵（兵器/甲胄/饰品）", "选取名驹（日行千里）", "离开" },
            i =>
            {
                if (i == 0) OpenRecruit(main);
                else if (i == 1) OpenForge(main);
                else if (i == 2) OpenMount(main);
                // 离开：菜单已弹栈，无事可做
            },
            null,
            pos: new Vector2(600, 90));
    }

    /// 每次生成都取新种子：Unix 毫秒。GetUnixTimeFromSystem 为 double 秒，直接 ×1000 后强转 int 会越界
    /// （.NET 越界浮点转整回退为常值，种子退化为常数），先对 int.MaxValue 取模再掩符号位，保证毫秒级变化进入种子。
    private static GenRng NewRng() =>
        new GenRng((int)(Time.GetUnixTimeFromSystem() * 1000.0 % int.MaxValue) & 0x7fffffff);

    // ===== 召募新将：架构型 → 强度带 → 生成展示 → 聘入 =====

    private static void OpenRecruit(Main main)
    {
        main.Ui.ShowMenu("召募新将·架构型",
            new List<string> { "武将", "军师", "均衡", "骁将", "辅佐" },
            i => OpenRecruitTier(main, (CharacterGen.Archetype)i),
            () => Open(main),
            pos: new Vector2(600, 90));
    }

    private static void OpenRecruitTier(Main main, CharacterGen.Archetype arch)
    {
        main.Ui.ShowMenu("召募新将·强度带",
            new List<string> { "寻常（T1）", "精锐（T2）", "头目（T3）" },
            i =>
            {
                int tier = i + 1;
                int cost = HireCost[i];
                if (main.State.Gold < cost)
                {
                    main.Ui.ShowMessages(new List<string> { "掌柜：聘金 " + cost + " 文，客官带够再来。" }, () => Open(main));
                    return;
                }
                var def = main.Gen.AddCharacter(main.Db, NewRng(), new CharacterGen.Options { Archetype = arch, Tier = tier });
                if (def == null)
                {
                    main.Ui.ShowMessages(new List<string> { "掌柜：名册暂无合适人选，改日再来。" }, () => Open(main));
                    return;
                }
                main.Gen.MergeToData(main.Db);   // 并入查表（装备/存档依赖）
                main.Ui.ShowMessages(new List<string>
                    {
                        def.Name + "（" + ArchetypeNames[(int)arch] + " T" + tier + "）",
                        "武 " + def.Str + " / 智 " + def.Int + " / 速 " + def.Speed + " / 兵 " + def.Hp,
                        "成长：兵+" + def.GrowHp + " 武+" + def.GrowStr + " 智+" + def.GrowInt,
                        def.Bio,
                    }, () =>
                    {
                        main.Ui.ShowMenu("新将亮相",
                            new List<string> { "聘入队伍（聘金 " + cost + " 文）", "作罢" },
                            j =>
                            {
                                if (j == 0)
                                {
                                    main.State.AddGeneral(def);   // 满编自动入后备
                                    main.State.Gold -= cost;
                                    main.Ui.ShowMessages(new List<string> { def.Name + " 已收入麾下！" }, () => Open(main));
                                }
                                else Open(main);
                            },
                            () => Open(main),
                            pos: new Vector2(600, 90));
                    });
            },
            () => Open(main),
            pos: new Vector2(600, 90));
    }

    // ===== 锻造神兵：种类 → 品级 → 生成展示 → 收入行囊 =====

    private static void OpenForge(Main main)
    {
        main.Ui.ShowMenu("锻造神兵·种类",
            new List<string> { "武器", "防具", "饰品" },
            i => OpenForgeTier(main, (ItemGen.Kind)i),   // Kind 枚举序恰为 Weapon/Armor/Accessory
            () => Open(main),
            pos: new Vector2(600, 90));
    }

    private static void OpenForgeTier(Main main, ItemGen.Kind kind)
    {
        main.Ui.ShowMenu("锻造神兵·品级",
            new List<string> { "凡（T1）", "良（T2）", "精（T3）", "绝（T4）", "神（T5）" },
            i =>
            {
                int tier = i + 1;
                int cost = ForgeCost[i];
                if (main.State.Gold < cost)
                {
                    main.Ui.ShowMessages(new List<string> { "掌柜：工费 " + cost + " 文，客官带够再来。" }, () => Open(main));
                    return;
                }
                var def = main.Gen.AddItem(main.Db, NewRng(), kind, tier);
                if (def == null)
                {
                    main.Ui.ShowMessages(new List<string> { "掌柜：炉火今日不济，铸不出来，改日再来。" }, () => Open(main));
                    return;
                }
                main.Gen.MergeToData(main.Db);   // 并入查表（Equip 走 Db.GetItem，不合并穿不上）
                string stat = kind == ItemGen.Kind.Armor ? "防 " + def.Def
                    : kind == ItemGen.Kind.Accessory ? "攻 " + def.Atk + " / 防 " + def.Def
                    : "攻 " + def.Atk;
                main.Ui.ShowMessages(new List<string>
                    {
                        def.Name + "（" + TierNames[tier - 1] + " T" + tier + "）",
                        stat,
                        def.Desc,
                    }, () =>
                    {
                        main.Ui.ShowMenu("新兵出炉",
                            new List<string> { "收入行囊（工费 " + cost + " 文）", "作罢" },
                            j =>
                            {
                                if (j == 0)
                                {
                                    main.State.AddItem(def.Id, 1);
                                    main.State.Gold -= cost;
                                    main.Ui.ShowMessages(new List<string> { def.Name + " 已收入行囊！" }, () => Open(main));
                                }
                                else Open(main);
                            },
                            () => Open(main),
                            pos: new Vector2(600, 90));
                    });
            },
            () => Open(main),
            pos: new Vector2(600, 90));
    }

    // ===== 选取名驹：品级 → 生成展示 → 牵走 =====

    private static void OpenMount(Main main)
    {
        main.Ui.ShowMenu("选取名驹·品级",
            new List<string> { "凡（T1）", "良（T2）", "精（T3）", "绝（T4）", "神（T5）" },
            i =>
            {
                int tier = i + 1;
                int cost = MountCost[i];
                if (main.State.Gold < cost)
                {
                    main.Ui.ShowMessages(new List<string> { "掌柜：马资 " + cost + " 文，客官带够再来。" }, () => Open(main));
                    return;
                }
                var def = main.Gen.AddMount(main.Db, NewRng(), tier);
                if (def == null)
                {
                    main.Ui.ShowMessages(new List<string> { "掌柜：马厩今日无良驹，改日再来。" }, () => Open(main));
                    return;
                }
                main.Gen.MergeToData(main.Db);   // 并入查表（装备坐骑走 Db.GetItem，不合并穿不上）
                main.Ui.ShowMessages(new List<string>
                    {
                        def.Name + "（" + TierNames[tier - 1] + " T" + tier + "）",
                        "速度 +" + def.Value,
                        def.Desc,
                    }, () =>
                    {
                        main.Ui.ShowMenu("名驹当前",
                            new List<string> { "牵走（马资 " + cost + " 文）", "作罢" },
                            j =>
                            {
                                if (j == 0)
                                {
                                    main.State.AddItem(def.Id, 1);
                                    main.State.Gold -= cost;
                                    main.Ui.ShowMessages(new List<string> { def.Name + " 已牵至店外，随行听用。" }, () => Open(main));
                                }
                                else Open(main);
                            },
                            () => Open(main),
                            pos: new Vector2(600, 90));
                    });
            },
            () => Open(main),
            pos: new Vector2(600, 90));
    }
}