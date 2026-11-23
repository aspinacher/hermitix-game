using System.Collections.Generic;
using System.Linq;
using Godot;
using Tstd.Core;
using Tstd.Systems;

namespace Tstd.Ui;

/// <summary>
/// 天工阁（G3 生成工坊）：召募生成将 / 锻造生成装备·丹药 / 选取生成坐骑 /
/// 营造新图（秘境·城镇·建筑·陈设）/ 万相图鉴（生成物管理一览）。
/// 入口两路：字段菜单「天工阁」（2026-11-23 用户指令补入口，Overlays case 5）
/// + 徐州城天工阁掌柜 NPC（Role=workshop）。两路共用本类 Open。
/// 全链走 Ui.ShowMenu/ShowMessages 菜单栈（FC 文本菜单，无自定义绘制，链式范例同 Overlays）。
/// 生成后必须 Gen.MergeToData 并入查表（Equip/存档走 Db.GetItem，不合并则装备/坐骑穿不上），
/// 并 Gen.SaveAll(user://gen) 落盘（Main 启动 clear:false 分层找回，重启不丢）。
/// </summary>
public static class GenWorkshopUi
{
    private const string UserGenDir = "user://gen";   // 局内生成产物落盘层

    // 品级名（序同 Tier 1~5）/ 架构型名（序同 CharacterGen.Archetype 枚举序）
    private static readonly string[] TierNames = { "凡", "良", "精", "绝", "神" };
    private static readonly string[] ArchetypeNames = { "武将", "军师", "均衡", "骁将", "辅佐" };

    // 价目：聘金按强度带 T1~3；工费/马资按品级 T1~5；营造按项目一口价
    private static readonly int[] HireCost = { 500, 1200, 2600 };
    private static readonly int[] ForgeCost = { 100, 300, 800, 2000, 5000 };
    private static readonly int[] MountCost = { 400, 1000, 2500, 6000, 15000 };
    private const int RealmCost = 800;      // 营造秘境
    private const int TownCost = 1200;      // 营造城镇
    private const int BuildingCost = 200;   // 添置建筑（入册）
    private const int PropCost = 50;        // 添置陈设（入册）

    // 建筑形制（key=BuildingGen.KindSpec 键，显式列出防漂移）
    private static readonly string[] BuildKindKeys = { "palace", "shop", "inn", "blacksmith", "depot", "office", "house", "watchtower" };
    private static readonly string[] BuildKindNames = { "府衙（5×3）", "店铺（2×2）", "客栈（3×2）", "铁匠铺（2×2）", "仓库（2×2）", "役所（3×2）", "民居（2×2）", "岗楼（1×2）" };

    // 陈设名（key=BuildingGen.PropKinds()；chest 走触发器不单列）
    private static readonly Dictionary<string, string> PropNames = new()
    {
        ["well"] = "水井", ["sign"] = "路牌", ["lamp"] = "石灯", ["tree"] = "老树",
        ["rock"] = "巨石", ["statue"] = "石像", ["barrel"] = "木桶",
    };

    /// 天工阁主菜单（字段菜单/掌柜 NPC 共用入口）。
    public static void Open(Main main)
    {
        main.Ui.ShowMenu(
            "天工阁·万相工坊",
            new List<string>
            {
                "召募新将（阅其生平，金聘入队）",
                "锻造神兵（兵器/甲胄/饰品/丹药）",
                "选取名驹（日行千里）",
                "营造新图（秘境/城镇/建筑/陈设）",
                "万相图鉴（已生成一览）",
                "离开",
            },
            i =>
            {
                if (i == 0) OpenRecruit(main);
                else if (i == 1) OpenForge(main);
                else if (i == 2) OpenMount(main);
                else if (i == 3) OpenBuild(main);
                else if (i == 4) OpenCatalog(main);
                // 离开：菜单已弹栈，无事可做
            },
            null,
            pos: new Vector2(600, 70));
    }

    /// 每次生成都取新种子：Unix 毫秒。GetUnixTimeFromSystem 为 double 秒，直接 ×1000 后强转 int 会越界
    /// （.NET 越界浮点转整回退为常值，种子退化为常数），先对 int.MaxValue 取模再掩符号位，保证毫秒级变化进入种子。
    private static GenRng NewRng() =>
        new GenRng((int)(Time.GetUnixTimeFromSystem() * 1000.0 % int.MaxValue) & 0x7fffffff);

    /// 局内生成落盘（user://gen）：Main 启动时 clear:false 分层找回，重启不丢。
    private static void Persist(Main main)
    {
        GameLog.Log(main.Gen.SaveAll(UserGenDir) ? "[GEN] 工坊产物已落盘 " + UserGenDir : "[GEN] 工坊产物落盘失败 " + UserGenDir);
    }

    /// 既有图名占用集（db∪gen，防重名城镇/秘境）。
    private static ISet<string> MapNames(Main main)
    {
        var taken = new HashSet<string>();
        foreach (var mp in main.Db.Maps.Values)
            if (mp.Name.Length > 0) taken.Add(mp.Name);
        foreach (var mp in main.Gen.Maps)
            if (mp.Name.Length > 0) taken.Add(mp.Name);
        return taken;
    }

    /// 世界图入口坐标行（注入后取日志中的 (x,y)；失败回落提示）。
    private static string WorldEntryLine(Main main, string mapId, string kind)
    {
        var log = kind == "town"
            ? GenRuntime.InjectTownEntries(main.Db, main.Gen)
            : GenRuntime.InjectRealmEntries(main.Db, main.Gen);
        foreach (var l in log)
        {
            if (!l.Contains(mapId)) continue;
            int a = l.IndexOf('(');
            int b = l.IndexOf(')');
            if (a >= 0 && b > a) return "世界图入口已立（" + l.Substring(a + 1, b - a - 1) + "），石碑指路，即刻可往。";
        }
        return "世界图入口注入未成（详见日志）。";
    }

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
                                    Persist(main);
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

    // ===== 锻造神兵：种类（武器/防具/饰品/丹药） → 品级 → 生成展示 → 收入行囊 =====

    private static void OpenForge(Main main)
    {
        main.Ui.ShowMenu("锻造神兵·种类",
            new List<string> { "武器", "防具", "饰品", "丹药（恢复/复活/必杀）" },
            i => OpenForgeTier(main, (ItemGen.Kind)i),   // Kind 枚举序恰为 Weapon/Armor/Accessory/Consume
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
                    : kind == ItemGen.Kind.Consume ? (def.Effect == "heal" ? "回复兵力 " + def.Value
                        : def.Effect == "revive" ? "复活 " + def.Value + "%"
                        : "战斗必杀")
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
                                    Persist(main);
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
                                    Persist(main);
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

    // ===== 营造新图：秘境/城镇（生成地图+世界图入口注入）/ 建筑/陈设（入册） =====

    private static void OpenBuild(Main main)
    {
        main.Ui.ShowMenu("营造新图",
            new List<string> { "营造秘境（洞窟·宝箱·守将）", "营造城镇（官署·店铺·民居）", "添置建筑（入册图鉴）", "添置陈设（入册图鉴）", "返回" },
            i =>
            {
                if (i == 0) BuildRealm(main);
                else if (i == 1) BuildTown(main);
                else if (i == 2) OpenBuildKind(main);
                else if (i == 3) OpenPropKind(main);
                else Open(main);
            },
            () => Open(main),
            pos: new Vector2(600, 90));
    }

    /// 营造秘境：配套生成装备×2（宝箱）+敌将（Boss）+友将（战胜入队）→ AddMap → 入口注入 → 落盘。
    private static void BuildRealm(Main main)
    {
        if (main.State.Gold < RealmCost)
        {
            main.Ui.ShowMessages(new List<string> { "掌柜：营造秘境工费 " + RealmCost + " 文，客官带够再来。" }, () => OpenBuild(main));
            return;
        }
        var rng = NewRng();
        string name = NameGen.NextRealmName(rng, MapNames(main));
        if (name.Length == 0)
        {
            main.Ui.ShowMessages(new List<string> { "掌柜：舆图名号都想绝了，改日再来。" }, () => OpenBuild(main));
            return;
        }
        var w1 = main.Gen.AddItem(main.Db, rng, ItemGen.Kind.Weapon, ItemGen.RollTier(rng));
        var a1 = main.Gen.AddItem(main.Db, rng, ItemGen.Kind.Armor, ItemGen.RollTier(rng));
        var foe = main.Gen.AddCharacter(main.Db, rng, new CharacterGen.Options { Archetype = CharacterGen.Archetype.Warrior, Tier = 2, Enemy = true });
        var ally = main.Gen.AddCharacter(main.Db, rng, new CharacterGen.Options { Archetype = CharacterGen.Archetype.Balanced, Tier = 2 });
        var chest = new List<string>();
        if (w1 != null) chest.Add(w1.Id);
        if (a1 != null) chest.Add(a1.Id);
        MapDef map;
        try
        {
            map = main.Gen.AddMap(main.Db, rng, name, new MapGen.Options
            {
                Difficulty = rng.Range(1, 2),
                ReturnMap = "world1",
                ChestItemIds = chest,
                ExtraEnemyIds = foe != null ? new List<string> { foe.Id } : new List<string>(),
                AllyRewardId = ally?.Id ?? "",
            });
        }
        catch (MapGen.GenException e)
        {
            main.Ui.ShowMessages(new List<string> { "掌柜：此地脉不佳，造不出来（" + e.Message + "）。" }, () => OpenBuild(main));
            return;
        }
        main.State.Gold -= RealmCost;
        string entry = WorldEntryLine(main, map.Id, "realm");   // 先注入（世界图出口+石碑）
        main.Gen.MergeToData(main.Db);                           // 并入查表（宝箱 GiveItems/敌将引用）
        Persist(main);
        main.Ui.ShowMessages(new List<string>
        {
            "掌柜：『" + map.Name + "』营造完毕！（" + map.W + "×" + map.H + "）",
            "宝箱 " + chest.Count + " 只"
                + (foe != null ? "，镇守者 " + foe.Name : "")
                + (ally != null ? "，传闻深处有奇士 " + ally.Name + " 可纳" : "") + "。",
            entry,
        }, () => Open(main));
    }

    /// 营造城镇：AddTown（建筑目录落格）→ 入口注入 → 落盘。
    private static void BuildTown(Main main)
    {
        if (main.State.Gold < TownCost)
        {
            main.Ui.ShowMessages(new List<string> { "掌柜：营造城镇工费 " + TownCost + " 文，客官带够再来。" }, () => OpenBuild(main));
            return;
        }
        var rng = NewRng();
        string name = NameGen.NextTownName(rng, MapNames(main));
        if (name.Length == 0)
        {
            main.Ui.ShowMessages(new List<string> { "掌柜：舆图名号都想绝了，改日再来。" }, () => OpenBuild(main));
            return;
        }
        MapDef map;
        try
        {
            map = main.Gen.AddTown(main.Db, rng, name);
        }
        catch (TownGen.GenException e)
        {
            main.Ui.ShowMessages(new List<string> { "掌柜：此地基不实，造不出来（" + e.Message + "）。" }, () => OpenBuild(main));
            return;
        }
        main.State.Gold -= TownCost;
        string entry = WorldEntryLine(main, map.Id, "town");
        main.Gen.MergeToData(main.Db);
        Persist(main);
        main.Ui.ShowMessages(new List<string>
        {
            "掌柜：『" + map.Name + "』落成！（" + map.W + "×" + map.H + "，官署/店铺/客栈/铁匠俱全）",
            entry,
        }, () => Open(main));
    }

    /// 添置建筑（入册图鉴；营造城镇时由 TownGen 取用落格）。
    private static void OpenBuildKind(Main main)
    {
        main.Ui.ShowMenu("添置建筑·形制",
            new List<string>(BuildKindNames),
            i =>
            {
                if (main.State.Gold < BuildingCost)
                {
                    main.Ui.ShowMessages(new List<string> { "掌柜：添置建筑工费 " + BuildingCost + " 文，客官带够再来。" }, () => OpenBuild(main));
                    return;
                }
                var b = main.Gen.AddBuilding(NewRng(), BuildKindKeys[i]);
                main.State.Gold -= BuildingCost;
                Persist(main);
                main.Ui.ShowMessages(new List<string>
                {
                    "掌柜：『" + b.Name + "』图样入册（" + b.W + "×" + b.H + "）。",
                    "功用：" + string.Join("、", b.Services) + "。营造城镇时随机取用落格。",
                }, () => OpenBuild(main));
            },
            () => OpenBuild(main),
            pos: new Vector2(600, 90));
    }

    /// 添置陈设（入册图鉴；单格摆件目录）。
    private static void OpenPropKind(Main main)
    {
        var kinds = BuildingGen.PropKinds().Where(k => k != "chest").ToList();
        var opts = kinds.Select(k => PropNames.GetValueOrDefault(k, k)).ToList();
        main.Ui.ShowMenu("添置陈设·种类",
            opts,
            i =>
            {
                if (main.State.Gold < PropCost)
                {
                    main.Ui.ShowMessages(new List<string> { "掌柜：添置陈设工费 " + PropCost + " 文，客官带够再来。" }, () => OpenBuild(main));
                    return;
                }
                var p = main.Gen.AddProp(NewRng(), kinds[i]);
                main.State.Gold -= PropCost;
                Persist(main);
                main.Ui.ShowMessages(new List<string>
                {
                    "掌柜：『" + p.Name + "』已入陈设册。",
                    "（" + PropNames.GetValueOrDefault(p.KindName, p.KindName) + "·" + (p.Blocked ? "阻挡" : "可绕行") + "）",
                }, () => OpenBuild(main));
            },
            () => OpenBuild(main),
            pos: new Vector2(600, 90));
    }

    // ===== 万相图鉴：生成物管理一览（武将/物品/坐骑/地图/建筑陈设） =====

    private static void OpenCatalog(Main main)
    {
        var g = main.Gen;
        int mounts = g.Items.Count(x => x.Type == "mount");
        main.Ui.ShowMenu("万相图鉴",
            new List<string>
            {
                "生成武将 " + g.Characters.Count + " 将",
                "生成装备/丹药 " + (g.Items.Count - mounts) + " 件",
                "生成坐骑 " + mounts + " 匹",
                "生成地图 " + g.Maps.Count + " 张",
                "建筑陈设 " + (g.Buildings.Count + g.Props.Count) + " 件",
                "返回",
            },
            i =>
            {
                if (i == 0) CatalogCharacters(main);
                else if (i == 1) CatalogItems(main, false);
                else if (i == 2) CatalogItems(main, true);
                else if (i == 3) CatalogMaps(main);
                else if (i == 4) CatalogBuilds(main);
                else Open(main);
            },
            () => Open(main),
            pos: new Vector2(600, 90));
    }

    private static void CatalogCharacters(Main main)
    {
        var list = main.Gen.Characters;
        var lines = new List<string>();
        if (list.Count == 0) lines.Add("名册尚空——去「召募新将」添几位豪杰。");
        for (int i = 0; i < list.Count && i < 12; i++)
        {
            var c = list[i];
            lines.Add(c.Name + (c.Enemy ? "（敌）" : "") + "：武" + c.Str + " 智" + c.Int + " 速" + c.Speed + " 兵" + c.Hp);
        }
        if (list.Count > 12) lines.Add("……其余 " + (list.Count - 12) + " 将略。");
        if (list.Count > 0) lines.Add("合计 " + list.Count + " 将（含库藏，聘入需另付聘金）。");
        main.Ui.ShowMessages(lines, () => OpenCatalog(main));
    }

    private static void CatalogItems(Main main, bool mountsOnly)
    {
        var list = main.Gen.Items.Where(x => mountsOnly ? x.Type == "mount" : x.Type != "mount").ToList();
        var lines = new List<string>();
        if (list.Count == 0) lines.Add(mountsOnly ? "马厩尚空——去「选取名驹」挑一匹。" : "图录尚空——去「锻造神兵」铸几件。");
        for (int i = 0; i < list.Count && i < 12; i++)
        {
            var it = list[i];
            string stat = it.Type == "weapon" ? "攻" + it.Atk
                : it.Type == "armor" ? "防" + it.Def
                : it.Type == "mount" ? "速+" + it.Value
                : it.Type == "accessory" ? "攻" + it.Atk + "/防" + it.Def
                : it.Effect == "heal" ? "回复" + it.Value
                : it.Effect == "revive" ? "复活" + it.Value + "%"
                : "必杀";
            lines.Add(it.Name + "（" + TierNames[System.Math.Clamp(it.Tier, 1, 5) - 1] + "）：" + stat);
        }
        if (list.Count > 12) lines.Add("……其余 " + (list.Count - 12) + " 件略。");
        if (list.Count > 0) lines.Add("合计 " + list.Count + " 件（已并入查表，行囊/装备可用）。");
        main.Ui.ShowMessages(lines, () => OpenCatalog(main));
    }

    private static void CatalogMaps(Main main)
    {
        var list = main.Gen.Maps;
        var lines = new List<string>();
        if (list.Count == 0) lines.Add("舆图尚空——去「营造新图」开一块地。");
        for (int i = 0; i < list.Count && i < 12; i++)
        {
            var mp = list[i];
            lines.Add(mp.Name + "（" + mp.Id + "，" + mp.W + "×" + mp.H
                + (mp.Id.StartsWith("gen_tw_", System.StringComparison.Ordinal) ? "，城镇）" : "，秘境）"));
        }
        if (list.Count > 12) lines.Add("……其余 " + (list.Count - 12) + " 张略。");
        if (list.Count > 0) lines.Add("合计 " + list.Count + " 张，均已并入世界图（石碑/路牌指路）。");
        main.Ui.ShowMessages(lines, () => OpenCatalog(main));
    }

    private static void CatalogBuilds(Main main)
    {
        var g = main.Gen;
        int total = g.Buildings.Count + g.Props.Count;
        var lines = new List<string>();
        if (total == 0) lines.Add("营造册尚空——去「营造新图」添置建筑/陈设。");
        int shown = 0;
        foreach (var b in g.Buildings)
        {
            if (shown >= 12) break;
            lines.Add(b.Name + "（" + b.W + "×" + b.H + "）：" + string.Join("、", b.Services));
            shown++;
        }
        foreach (var p in g.Props)
        {
            if (shown >= 12) break;
            lines.Add(p.Name + "（" + PropNames.GetValueOrDefault(p.KindName, p.KindName) + "）");
            shown++;
        }
        if (total > 12) lines.Add("……其余 " + (total - 12) + " 件略。");
        if (total > 0) lines.Add("合计建筑 " + g.Buildings.Count + " 座、陈设 " + g.Props.Count + " 件（营造城镇时取用）。");
        main.Ui.ShowMessages(lines, () => OpenCatalog(main));
    }
}
