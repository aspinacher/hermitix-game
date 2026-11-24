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
            pos: new Vector2(560, 96));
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
            pos: new Vector2(560, 96));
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
                OpenCharacterStudio(main, main.Gen.Characters.Count - 1, cost);   // 生成即见人：工坊同屏微调/保存/聘入
            },
            () => Open(main),
            pos: new Vector2(560, 96));
    }

    // ===== 锻造神兵：种类（武器/防具/饰品/丹药） → 品级 → 生成展示 → 收入行囊 =====

    private static void OpenForge(Main main)
    {
        main.Ui.ShowMenu("锻造神兵·种类",
            new List<string> { "武器", "防具", "饰品", "丹药（恢复/复活/必杀）" },
            i => OpenForgeTier(main, (ItemGen.Kind)i),   // Kind 枚举序恰为 Weapon/Armor/Accessory/Consume
            () => Open(main),
            pos: new Vector2(560, 96));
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
                            pos: new Vector2(560, 96));
                    });
            },
            () => Open(main),
            pos: new Vector2(560, 96));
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
                            pos: new Vector2(560, 96));
                    });
            },
            () => Open(main),
            pos: new Vector2(560, 96));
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
            pos: new Vector2(560, 96));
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
            pos: new Vector2(560, 96));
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
            pos: new Vector2(560, 96));
    }

    // ===== 万相图鉴：生成物管理一览（武将/物品/坐骑/地图/建筑陈设） =====

    private static void OpenCatalog(Main main)
    {
        var g = main.Gen;
        int mounts = g.Items.Count(x => x.Type == "mount");
        main.Ui.ShowMenu("万相图鉴 · 素材管理台",
            new List<string>
            {
                "生成武将 " + g.Characters.Count + " 将（查看/编辑/删除）",
                "生成装备/丹药 " + (g.Items.Count - mounts) + " 件（查看/编辑/删除）",
                "生成坐骑 " + mounts + " 匹（查看/编辑/删除）",
                "生成地图 " + g.Maps.Count + " 张（查看/删除）",
                "建筑陈设 " + (g.Buildings.Count + g.Props.Count) + " 件（查看/编辑/删除）",
                "返回",
            },
            i =>
            {
                if (i == 0) PickCharacter(main, 0);
                else if (i == 1) PickItem(main, false, 0);
                else if (i == 2) PickItem(main, true, 0);
                else if (i == 3) PickMap(main, 0);
                else if (i == 4) PickBuild(main);
                else Open(main);
            },
            () => Open(main),
            pos: new Vector2(560, 96));
    }

    /// 编辑台目验入口（ShotFlow assetedit）：取首个装备（空则先锻造一件）并直接开字段编辑面板。
    public static void OpenEditDemo(Main main)
    {
        var it = main.Gen.Items.Count > 0 ? main.Gen.Items[0] : main.Gen.AddItem(main.Db, NewRng(), Tstd.Systems.ItemGen.Kind.Weapon, 3);
        if (it == null) { main.Ui.ShowMessages(new List<string> { "锻造失败，无法开编辑台。" }); return; }
        main.Gen.MergeToData(main.Db);
        int i = main.Gen.Items.IndexOf(it);
        Tstd.Systems.AffixOps.Load();
        main.Ui.Push(new AssetEditUi(main.Ui, "素材编辑台 · " + it.Id,
            AssetEditOps.ItemFields,
            f => AssetEditOps.Show(f, main.Gen.Items[i]),
            f => AssetEditOps.Raw(f, main.Gen.Items[i]),
            (f, d) => { var t = main.Gen.Items[i]; AssetEditOps.Adjust(ref t, f, d); },
            (n, v) => { var t = main.Gen.Items[i]; AssetEditOps.SetText(ref t, n, v); },
            () => AssetEditOps.Validate(main.Gen.Items[i]),
            () => { bool ok = main.Gen.SaveAll(UserGenDir); if (ok) { main.Gen.MergeToData(main.Db); Tstd.Systems.AffixOps.Save(); } return ok; },
            () => main.ShowTitle(),
            () => Tstd.Systems.AffixOps.LockableFields(main.Gen.Items[i]).Any(fl => !Tstd.Systems.AffixOps.IsLocked(main.Gen.Items[i].Id, fl)),
            () => { var changed = Tstd.Systems.AffixOps.Reroll(main.Gen.Items[i], NewRng()); GameLog.Log("[EDIT] 重掷 " + it.Id + " 改动=" + string.Join(",", changed)); },
            fl => Tstd.Systems.AffixOps.IsLocked(main.Gen.Items[i].Id, fl),
            fl => { bool on = Tstd.Systems.AffixOps.ToggleLock(main.Gen.Items[i], fl); Tstd.Systems.AffixOps.Save(); return on; }));
    }

    /// <summary>角色工坊入口（生成+捏脸合并功能）：按索引取角色，容貌配方 user://faces/<Id> 读回（无则按 Id 派生确定容貌）。
    /// hireCost>0 时工坊内 Q 键可聘入（扣金）；0=工具模式（仅保存入库）。</summary>
    public static void OpenCharacterStudio(Main main, int charIdx, int hireCost = 0, System.Action? onDone = null)
    {
        if (charIdx < 0 || charIdx >= main.Gen.Characters.Count) { main.Ui.ShowMessages(new List<string> { "名册越界。" }, () => Open(main)); return; }
        var c = main.Gen.Characters[charIdx];
        var face = Tstd.Core.FaceLibrary.Load(c.Id, "user://faces");
        if (face == null)
        {
            // 无配方：按 Id 派生确定性容貌（每个角色都「看得见」）
            face = Tstd.Core.FaceParam.Random(c.Id.GetHashCode() & 0x7fffffff, c.Id, c.Name);
            Tstd.Core.FaceParamOps.Random(face, c.Id.GetHashCode() & 0x7fffffff);
        }
        face.Id = c.Id;
        face.Name = c.Name;
        main.Ui.Push(new CharacterStudioUi(main, main.Ui, charIdx, face, onDone ?? (() => Open(main)), hireCost));
    }

    /// <summary>标题「角色工坊」入口：名册空则先掷一位（时间种子），再进工坊同屏微调。</summary>
    public static void OpenCharacterStudioFromTitle(Main main)
    {
        if (main.Gen.Characters.Count == 0)
        {
            var def = main.Gen.AddCharacter(main.Db, NewRng(), new CharacterGen.Options { Archetype = CharacterGen.Archetype.Balanced, Tier = 2 });
            if (def == null) { main.Ui.ShowMessages(new List<string> { "名册暂无合适人选，稍后再试。" }, () => main.ShowTitle()); return; }
            main.Gen.MergeToData(main.Db);
        }
        OpenCharacterStudio(main, main.Gen.Characters.Count - 1, 0, () => main.ShowTitle());   // 离开工坊回标题（不回工坊菜单·防死栈）
    }
    private const int PageRows = 9;   // 翻页每页条数（FC 菜单纵向容量）

    /// 分页选择器：items=条目；page=起始页；onPick=选中回调（结合分页规则换算全局下标）；空给提示。
    private static void ShowPaged(Main main, string title, List<string> items, int page,
        System.Func<int, System.Action> onPick, System.Action? onBack = null)
    {
        int pages = (items.Count + PageRows - 1) / PageRows;
        if (items.Count == 0)
        {
            main.Ui.ShowMessages(new List<string> { title + "：尚空——先去生成几件。" }, () => OpenCatalog(main));
            return;
        }
        page = System.Math.Clamp(page, 0, pages - 1);
        var rows = new List<string>();
        int from = page * PageRows, to = System.Math.Min(from + PageRows, items.Count);
        for (int i = from; i < to; i++) rows.Add(items[i]);
        if (page > 0) rows.Add("▲ 上页（" + (page + 1) + "/" + pages + "）");
        if (page < pages - 1) rows.Add("▼ 下页（" + (page + 1) + "/" + pages + "）");
        rows.Add("返回");
        main.Ui.ShowMenu(title + "（" + (page + 1) + "/" + pages + " 页）", rows, i =>
        {
            if (i < to - from) { onPick(from + i)(); return; }
            if (rows[i] == "返回") { if (onBack != null) onBack(); else OpenCatalog(main); return; }
            int np = rows[i].StartsWith("▲") ? page - 1 : page + 1;
            ShowPaged(main, title, items, np, onPick, onBack);
        }, () => { if (onBack != null) onBack(); else OpenCatalog(main); }, pos: new Vector2(500, 108));
    }

    private static void PickCharacter(Main main, int page)
    {
        var items = main.Gen.Characters.Select(c => c.Name + (c.Enemy ? "（敌）" : "") + " 武" + c.Str + "智" + c.Int + "速" + c.Speed + "兵" + c.Hp + "［" + c.Id + "］").ToList();
        ShowPaged(main, "生成武将", items, page, idx => () => CharacterActions(main, idx), () => OpenCatalog(main));
    }

    private static void CharacterActions(Main main, int idx)
    {
        var c = main.Gen.Characters[idx];
        main.Ui.ShowMenu("武将 · " + c.Name,
            new List<string> { "查看生平", "编辑字段（素材编辑台）", "删除此将", "返回" },
            i =>
            {
                if (i == 0) main.Ui.ShowMessages(new List<string>
                    {
                        c.Name + (c.Enemy ? "（敌将）" : "（可入队）") + " ［" + c.Id + "］",
                        "武" + c.Str + " 智" + c.Int + " 速" + c.Speed + " 兵" + c.Hp,
                        "成长 兵+" + c.GrowHp + " 武+" + c.GrowStr + " 智+" + c.GrowInt,
                        "兵器：" + (c.Weapon.Length > 0 ? c.Weapon : "无") + " 铠甲：" + (c.Armor.Length > 0 ? c.Armor : "无"),
                        "生平：" + c.Bio,
                    }, () => PickCharacter(main, idx / PageRows));
                else if (i == 1) OpenCharacterEdit(main, idx);
                else if (i == 2)
                {
                    main.Gen.RemoveCharacter(main.Db, c.Id);
                    Persist(main);
                    main.Ui.ShowMessages(new List<string> { "已删除 " + c.Name + "（清单∪查表清理，user://gen 已落盘）。" }, () => OpenCatalog(main));
                }
                else PickCharacter(main, idx / PageRows);
            },
            () => PickCharacter(main, idx / PageRows),
            pos: new Vector2(500, 108));
    }

    /// 角色编辑台（字段表 AssetEditOps.CharFields；落盘 user://gen 后合并查表）。
    private static void OpenCharacterEdit(Main main, int idx)
    {
        int i = idx;   // 面板常驻期间按索引取对象（清单只减不重排）
        main.Ui.Push(new AssetEditUi(main.Ui, "素材编辑台 · 武将 " + main.Gen.Characters[i].Id,
            AssetEditOps.CharFields,
            f => AssetEditOps.Show(f, main.Gen.Characters[i]),
            f => AssetEditOps.Raw(f, main.Gen.Characters[i]),
            (f, d) => { var t = main.Gen.Characters[i]; AssetEditOps.Adjust(ref t, f, d); },
            (n, v) => { var t = main.Gen.Characters[i]; AssetEditOps.SetText(ref t, n, v); },
            () => AssetEditOps.Validate(main.Gen.Characters[i]),
            () => { bool ok = main.Gen.SaveAll(UserGenDir); if (ok) main.Gen.MergeToData(main.Db); return ok; },
            () => PickCharacter(main, idx / PageRows)));
    }

    private static void PickItem(Main main, bool mountsOnly, int page)
    {
        var list = main.Gen.Items.Where(x => mountsOnly ? x.Type == "mount" : x.Type != "mount").ToList();
        var items = list.Select(it => it.Name + "（" + it.Type + " T" + it.Tier + "）攻" + it.Atk + "防" + it.Def + "价" + it.Price + "［" + it.Id + "］").ToList();
        ShowPaged(main, mountsOnly ? "生成坐骑" : "生成装备/丹药", items, page,
            idx => () => ItemActions(main, mountsOnly, idx), () => OpenCatalog(main));
    }

    private static void ItemActions(Main main, bool mountsOnly, int idx)
    {
        var list = main.Gen.Items.Where(x => mountsOnly ? x.Type == "mount" : x.Type != "mount").ToList();
        var it = list[idx];
        main.Ui.ShowMenu("素材 · " + it.Name,
            new List<string> { "查看详情", "编辑字段（素材编辑台）", "删除此物", "返回" },
            i =>
            {
                if (i == 0) main.Ui.ShowMessages(new List<string>
                    {
                        it.Name + "（" + it.Type + "）［" + it.Id + "］",
                        "攻" + it.Atk + " 防" + it.Def + " 特效" + (it.Effect.Length > 0 ? it.Effect : "无") + "+" + it.Value,
                        "品级 T" + it.Tier + " 售价 " + it.Price + (it.ExclusiveFor.Length > 0 ? " 专武绑定：" + it.ExclusiveFor : ""),
                        "描述：" + it.Desc,
                    }, () => PickItem(main, mountsOnly, idx / PageRows));
                else if (i == 1) OpenItemEdit(main, mountsOnly, idx);
                else if (i == 2)
                {
                    main.Gen.RemoveItem(main.Db, it.Id);
                    Persist(main);
                    main.Ui.ShowMessages(new List<string> { "已删除 " + it.Name + "（清单∪查表清理，user://gen 已落盘）。" }, () => OpenCatalog(main));
                }
                else PickItem(main, mountsOnly, idx / PageRows);
            },
            () => PickItem(main, mountsOnly, idx / PageRows),
            pos: new Vector2(500, 108));
    }

    private static void OpenItemEdit(Main main, bool mountsOnly, int idx)
    {
        int i = idx;
        System.Func<Tstd.Core.ItemDef> cur = () => main.Gen.Items.Where(x => mountsOnly ? x.Type == "mount" : x.Type != "mount").ToList()[i];
        Tstd.Systems.AffixOps.Load();
        main.Ui.Push(new AssetEditUi(main.Ui, "素材编辑台 · " + cur().Id,
            AssetEditOps.ItemFields,
            f => AssetEditOps.Show(f, cur()),
            f => AssetEditOps.Raw(f, cur()),
            (f, d) => { var t = cur(); AssetEditOps.Adjust(ref t, f, d); },
            (n, v) => { var t = cur(); AssetEditOps.SetText(ref t, n, v); },
            () => AssetEditOps.Validate(cur()),
            () => { bool ok = main.Gen.SaveAll(UserGenDir); if (ok) { main.Gen.MergeToData(main.Db); Tstd.Systems.AffixOps.Save(); } return ok; },
            () => PickItem(main, mountsOnly, idx / PageRows),
            () => Tstd.Systems.AffixOps.LockableFields(cur()).Any(fl => !Tstd.Systems.AffixOps.IsLocked(cur().Id, fl)),
            () => { var changed = Tstd.Systems.AffixOps.Reroll(cur(), NewRng()); GameLog.Log("[EDIT] 重掷 " + cur().Id + " 改动=" + string.Join(",", changed)); },
            fl => Tstd.Systems.AffixOps.IsLocked(cur().Id, fl),
            fl => { bool on = Tstd.Systems.AffixOps.ToggleLock(cur(), fl); Tstd.Systems.AffixOps.Save(); return on; }));
    }

    private static void PickMap(Main main, int page)
    {
        var items = main.Gen.Maps.Select(mp => mp.Name + "［" + mp.Id + "］" + mp.W + "×" + mp.H + (mp.Id.StartsWith("gen_tw_", System.StringComparison.Ordinal) ? " 城镇" : " 秘境")).ToList();
        items.Insert(0, "＋ 新建空白图（手绘 24×16·非世界图）");
        items.Add("＋ 以原版图为底稿仿绘（世界图/城内图·另存为生成图）");
        ShowPaged(main, "生成地图", items, page, idx => () =>
        {
            if (idx == 0)
            {
                var m = Tstd.Systems.MapEditOps.NewBlank(main.Gen.NextFreeMapId(), "无名秘境", 24, 16, false);
                main.Gen.Maps.Add(m);
                main.Ui.Push(new MapEditorUi(main, main.Ui, m, () => PickMap(main, 0)));
                return;
            }
            if (idx == items.Count - 1) { PickSourceMap(main); return; }   // 末行=底稿仿绘入口
            MapActions(main, idx - 1);
        }, () => OpenCatalog(main));
    }

    /// 原版图选择器（db.Maps·世界图+城内图+副本全列）→ 深拷贝入编辑器（底稿模式）。
    private static void PickSourceMap(Main main)
    {
        var src = main.Db.Maps.Values.OrderBy(m => m.Id).ToList();
        var items = src.Select(m => m.Name + "［" + m.Id + "］" + m.W + "×" + m.H + (m.IsWorld ? " 世界图" : " 城内/副本")).ToList();
        ShowPaged(main, "原版图底稿", items, 0, idx => () =>
        {
            var s2 = src[idx];
            var draft = Tstd.Systems.MapEditOps.CloneFrom(s2, "(draft)", s2.Name);
            main.Ui.Push(new MapEditorUi(main, main.Ui, draft, () => PickMap(main, 0)));
            GameLog.Log("[MAPEDIT] 开底稿 " + s2.Id + " " + s2.Name);
        }, () => PickMap(main, 0));
    }

    private static void MapActions(Main main, int idx)
    {
        var mp = main.Gen.Maps[idx];
        main.Ui.ShowMenu("地图 · " + mp.Name,
            new List<string> { "查看详情", "编辑网格（地图编辑器）", "删除此图", "返回" },
            i =>
            {
                if (i == 0) main.Ui.ShowMessages(new List<string>
                    {
                        mp.Name + "［" + mp.Id + "］" + mp.W + "×" + mp.H,
                        "出口 " + mp.Exits.Count + " 处，NPC " + mp.Npcs.Count + " 名，触发器 " + mp.Triggers.Count + " 处，遇敌 " + mp.Encounters.Count + " 组",
                    }, () => PickMap(main, idx / PageRows));
                else if (i == 1) main.Ui.Push(new MapEditorUi(main, main.Ui, mp, () => PickMap(main, idx / PageRows)));
                else if (i == 2)
                {
                    main.Gen.RemoveMap(main.Db, mp.Id);
                    Persist(main);
                    main.Ui.ShowMessages(new List<string> { "已删除 " + mp.Name + "（清单∪查表∪世界图出口清理，user://gen 已落盘）。" }, () => OpenCatalog(main));
                }
                else PickMap(main, idx / PageRows);
            },
            () => PickMap(main, idx / PageRows),
            pos: new Vector2(500, 108));
    }

    private static void PickBuild(Main main)
    {
        var g = main.Gen;
        var items = new List<string>();
        foreach (var b in g.Buildings) items.Add("建筑：" + b.Name + "（" + b.KindName + " " + b.W + "×" + b.H + "）［" + b.Id + "］");
        foreach (var p in g.Props) items.Add("陈设：" + p.Name + "（" + p.KindName + "）［" + p.Id + "］");
        ShowPaged(main, "建筑陈设", items, 0, idx => () =>
        {
            bool isB = idx < g.Buildings.Count;
            if (isB) BuildingActions(main, idx);
            else PropActions(main, idx - g.Buildings.Count);
        }, () => OpenCatalog(main));
    }

    private static void BuildingActions(Main main, int idx)
    {
        var b = main.Gen.Buildings[idx];
        main.Ui.ShowMenu("建筑 · " + b.Name,
            new List<string> { "查看详情", "编辑字段（素材编辑台）", "删除此建筑", "返回" },
            i =>
            {
                if (i == 0) main.Ui.ShowMessages(new List<string>
                    {
                        b.Name + "（" + b.KindName + "）［" + b.Id + "］ " + b.W + "×" + b.H,
                        "服务：" + string.Join("、", b.Services),
                        "瓦面：" + string.Join(" / ", b.Rows),
                    }, () => PickBuild(main));
                else if (i == 1) OpenBuildingEdit(main, idx);
                else if (i == 2)
                {
                    main.Gen.RemoveBuilding(b.Id);
                    Persist(main);
                    main.Ui.ShowMessages(new List<string> { "已删除建筑 " + b.Name + "（目录清理，user://gen 已落盘）。" }, () => OpenCatalog(main));
                }
                else PickBuild(main);
            },
            () => PickBuild(main),
            pos: new Vector2(500, 108));
    }

    private static void OpenBuildingEdit(Main main, int idx)
    {
        int i = idx;
        main.Ui.Push(new AssetEditUi(main.Ui, "素材编辑台 · 建筑 " + main.Gen.Buildings[i].Id,
            AssetEditOps.BuildFields,
            f => AssetEditOps.Show(f, main.Gen.Buildings[i]),
            f => AssetEditOps.Raw(f, main.Gen.Buildings[i]),
            (f, d) => { var t = main.Gen.Buildings[i]; AssetEditOps.Adjust(ref t, f, d); },
            (n, v) => { var t = main.Gen.Buildings[i]; AssetEditOps.SetText(ref t, n, v); },
            () => AssetEditOps.Validate(main.Gen.Buildings[i]),
            () => main.Gen.SaveAll(UserGenDir),
            () => PickBuild(main)));
    }

    private static void PropActions(Main main, int idx)
    {
        var p = main.Gen.Props[idx];
        main.Ui.ShowMenu("陈设 · " + p.Name,
            new List<string> { "查看详情", "编辑字段（素材编辑台）", "删除此陈设", "返回" },
            i =>
            {
                if (i == 0) main.Ui.ShowMessages(new List<string>
                    {
                        p.Name + "（" + p.KindName + "）［" + p.Id + "］",
                        "瓦面字符 '" + p.Tile + "'，阻挡：" + (p.Blocked ? "是" : "否"),
                    }, () => PickBuild(main));
                else if (i == 1) OpenPropEdit(main, idx);
                else if (i == 2)
                {
                    main.Gen.RemoveProp(p.Id);
                    Persist(main);
                    main.Ui.ShowMessages(new List<string> { "已删除陈设 " + p.Name + "（目录清理，user://gen 已落盘）。" }, () => OpenCatalog(main));
                }
                else PickBuild(main);
            },
            () => PickBuild(main),
            pos: new Vector2(500, 108));
    }

    private static void OpenPropEdit(Main main, int idx)
    {
        int i = idx;
        main.Ui.Push(new AssetEditUi(main.Ui, "素材编辑台 · 陈设 " + main.Gen.Props[i].Id,
            AssetEditOps.PropFields,
            f => AssetEditOps.Show(f, main.Gen.Props[i]),
            f => AssetEditOps.Raw(f, main.Gen.Props[i]),
            (f, d) => { var t = main.Gen.Props[i]; AssetEditOps.Adjust(ref t, f, d); },
            (n, v) => { var t = main.Gen.Props[i]; AssetEditOps.SetText(ref t, n, v); },
            () => AssetEditOps.Validate(main.Gen.Props[i]),
            () => main.Gen.SaveAll(UserGenDir),
            () => PickBuild(main)));
    }
}
