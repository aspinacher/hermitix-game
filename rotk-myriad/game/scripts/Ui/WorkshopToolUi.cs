using System.Collections.Generic;
using System.Linq;
using Godot;
using Tstd.Core;
using Tstd.Systems;

namespace Tstd.Ui;

/// <summary>
/// 万相工坊（素材工坊）：标题画面入口的素材生成/管理工具。
/// 2026-11-23 用户指令：角色/地图/建筑陈设/物品/坐骑四大生成系统是
/// 「用于生成游戏素材的功能，不是游戏剧情的一部分」——入口挂标题主菜单，不进剧情即可用。
/// 与游戏内天工阁（GenWorkshopUi，掌柜/聘金玩法层）分离：本工具全程无金币、无剧情包装。
/// 生成即入库（GenManager）+ MergeToData 并入查表；地图生成同时注入世界图入口（运行时，不动原版数据文件）；
/// 每次生成/删除即 SaveAll(user://gen) 落盘（Main 启动 clear:false 分层找回，重启不丢）。
/// 万相图鉴=管理系统：五类清单查看 + 单条删除（角色/物品坐骑/地图/建筑陈设）。
/// </summary>
public static class WorkshopToolUi
{
    private const string UserGenDir = "user://gen";

    private static readonly string[] TierNames = { "凡", "良", "精", "绝", "神" };
    private static readonly string[] ArchetypeNames = { "武将", "军师", "均衡", "骁将", "辅佐" };

    // 建筑形制（key=BuildingGen.KindSpec 键，显式列出防漂移）
    private static readonly string[] BuildKindKeys = { "palace", "shop", "inn", "blacksmith", "depot", "office", "house", "watchtower" };
    private static readonly string[] BuildKindNames = { "府衙（5×3）", "店铺（2×2）", "客栈（3×2）", "铁匠铺（2×2）", "仓库（2×2）", "役所（3×2）", "民居（2×2）", "岗楼（1×2）" };

    // 陈设名（key=BuildingGen.PropKinds()；chest 走触发器不单列）
    private static readonly Dictionary<string, string> PropNames = new()
    {
        ["well"] = "水井", ["sign"] = "路牌", ["lamp"] = "石灯", ["tree"] = "老树",
        ["rock"] = "巨石", ["statue"] = "石像", ["barrel"] = "木桶",
    };

    /// 万相工坊主菜单（标题画面入口；back=返回标题）。
    public static void Open(Main main, System.Action back)
    {
        var g = main.Gen;
        int mounts = g.Items.Count(x => x.Type == "mount");
        main.Ui.ShowMenu(
            "万相工坊 · 素材生成",
            new List<string>
            {
                "角色生成（已有 " + g.Characters.Count + " 将）",
                "地图生成（已有 " + g.Maps.Count + " 张）",
                "物品生成（已有 " + (g.Items.Count - mounts) + " 件）",
                "坐骑生成（已有 " + mounts + " 匹）",
                "建筑与陈设（已有 " + (g.Buildings.Count + g.Props.Count) + " 件）",
                "万相图鉴（管理·查看/删除）",
                "返回标题",
            },
            i =>
            {
                if (i == 0) OpenCharacter(main, back);
                else if (i == 1) OpenMap(main, back);
                else if (i == 2) OpenItem(main, back);
                else if (i == 3) OpenMount(main, back);
                else if (i == 4) OpenBuild(main, back);
                else if (i == 5) OpenCatalog(main, back);
                else back();
            },
            () => back(),
            pos: new Vector2(340, 130), size: new Vector2(320, 52 + 34 * 7));
    }

    /// 每次生成都取新种子：Unix 毫秒（先对 int.MaxValue 取模再掩符号位，防越界退化为常数种子）。
    private static GenRng NewRng() =>
        new GenRng((int)(Time.GetUnixTimeFromSystem() * 1000.0 % int.MaxValue) & 0x7fffffff);

    /// 生成/删除后统一落盘。
    private static void Persist(Main main)
    {
        GameLog.Log(main.Gen.SaveAll(UserGenDir) ? "[GEN] 工坊素材已落盘 " + UserGenDir : "[GEN] 工坊素材落盘失败 " + UserGenDir);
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
            if (a >= 0 && b > a) return "世界图入口已立（" + l.Substring(a + 1, b - a - 1) + "），新开档即可从石碑/路牌进入。";
        }
        return "世界图入口注入未成（详见日志）。";
    }

    // ===== 角色生成：架构型 → 强度带 → 生成入库 =====

    private static void OpenCharacter(Main main, System.Action back)
    {
        main.Ui.ShowMenu("角色生成 · 架构型",
            new List<string> { "武将", "军师", "均衡", "骁将", "辅佐" },
            i => OpenCharacterTier(main, back, (CharacterGen.Archetype)i),
            () => Open(main, back),
            pos: new Vector2(340, 130), size: new Vector2(280, 52 + 34 * 5));
    }

    private static void OpenCharacterTier(Main main, System.Action back, CharacterGen.Archetype arch)
    {
        main.Ui.ShowMenu("角色生成 · 强度带",
            new List<string> { "寻常（T1）", "精锐（T2）", "头目（T3）" },
            i =>
            {
                var def = main.Gen.AddCharacter(main.Db, NewRng(), new CharacterGen.Options { Archetype = arch, Tier = i + 1 });
                if (def == null)
                {
                    main.Ui.ShowMessages(new List<string> { "名册空间耗尽，请重试或删除旧条目。" }, () => OpenCharacter(main, back));
                    return;
                }
                main.Gen.MergeToData(main.Db);
                Persist(main);
                Persist(main);
                Tstd.Ui.GenWorkshopUi.OpenCharacterStudio(main, main.Gen.Characters.Count - 1, 0, () => OpenCharacter(main, back));   // 生成即见人：工坊同屏微调/保存（用户定调合并生成+捏脸）
            },
            () => OpenCharacter(main, back),
            pos: new Vector2(340, 130), size: new Vector2(280, 52 + 34 * 3));
    }

    // ===== 地图生成：秘境/城镇 =====

    private static void OpenMap(Main main, System.Action back)
    {
        main.Ui.ShowMenu("地图生成",
            new List<string> { "营造秘境（52×40 洞窟·宝箱·守将）", "营造城镇（24×16 官署·店铺·民居）", "手绘新图（逐格编辑）", "底稿仿绘（原版图改绘·另存为）", "返回" },
            i =>
            {
                if (i == 0) BuildRealm(main, back);
                else if (i == 1) BuildTown(main, back);
                else if (i == 2)
                {
                    var m = Tstd.Systems.MapEditOps.NewBlank(main.Gen.NextFreeMapId(), "无名秘境", 24, 16, false);
                    main.Gen.Maps.Add(m);
                    main.Ui.Push(new MapEditorUi(main, main.Ui, m, () => OpenMap(main, back)));
                }
                else if (i == 3)
                {
                    // 底稿仿绘：以原版图为底稿深拷贝进编辑器（保存=另存为生成图·原版零改动）
                    var src = main.Db.Maps.Values.OrderBy(mm => mm.Id).ToList();
                    var rows = src.Select(mm => mm.Name + "［" + mm.Id + "］" + mm.W + "×" + mm.H + (mm.IsWorld ? " 世界图" : " 城内/副本")).ToList();
                    main.Ui.ShowMenu("原版图底稿", rows, j =>
                    {
                        var draft = Tstd.Systems.MapEditOps.CloneFrom(src[j], "(draft)", src[j].Name);
                        main.Ui.Push(new MapEditorUi(main, main.Ui, draft, () => OpenMap(main, back)));
                    }, () => OpenMap(main, back), pos: new Vector2(300, 100));
                }
                else Open(main, back);
            },
            () => Open(main, back),
            pos: new Vector2(340, 120), size: new Vector2(340, 52 + 34 * 5));
    }

    private static void BuildRealm(Main main, System.Action back)
    {
        var rng = NewRng();
        string name = NameGen.NextRealmName(rng, MapNames(main));
        if (name.Length == 0)
        {
            main.Ui.ShowMessages(new List<string> { "秘境名号池耗尽，请删除旧条目后重试。" }, () => OpenMap(main, back));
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
            main.Ui.ShowMessages(new List<string> { "秘境生成失败（" + e.Message + "），已自动重试仍不可行。" }, () => OpenMap(main, back));
            return;
        }
        string entry = WorldEntryLine(main, map.Id, "realm");
        main.Gen.MergeToData(main.Db);
        Persist(main);
        main.Ui.ShowMessages(new List<string>
        {
            "已生成秘境：" + map.Name + "（" + map.Id + "，" + map.W + "×" + map.H + "）",
            "宝箱 " + chest.Count + " 只"
                + (foe != null ? "，镇守者 " + foe.Name : "")
                + (ally != null ? "，深处可纳 " + ally.Name : "") + "。",
            entry,
        }, () => OpenMap(main, back));
    }

    private static void BuildTown(Main main, System.Action back)
    {
        var rng = NewRng();
        string name = NameGen.NextTownName(rng, MapNames(main));
        if (name.Length == 0)
        {
            main.Ui.ShowMessages(new List<string> { "城镇名号池耗尽，请删除旧条目后重试。" }, () => OpenMap(main, back));
            return;
        }
        MapDef map;
        try
        {
            map = main.Gen.AddTown(main.Db, rng, name);
        }
        catch (TownGen.GenException e)
        {
            main.Ui.ShowMessages(new List<string> { "城镇生成失败（" + e.Message + "），已自动重试仍不可行。" }, () => OpenMap(main, back));
            return;
        }
        string entry = WorldEntryLine(main, map.Id, "town");
        main.Gen.MergeToData(main.Db);
        Persist(main);
        main.Ui.ShowMessages(new List<string>
        {
            "已生成城镇：" + map.Name + "（" + map.Id + "，" + map.W + "×" + map.H + "）",
            "官署/店铺×3/客栈/铁匠铺/民居×3/岗楼×2 俱全，南门回落世界图。",
            entry,
        }, () => OpenMap(main, back));
    }

    // ===== 物品生成：种类 → 品级 =====

    private static void OpenItem(Main main, System.Action back)
    {
        main.Ui.ShowMenu("物品生成 · 种类",
            new List<string> { "武器", "防具", "饰品", "丹药（恢复/复活/必杀）" },
            i => OpenItemTier(main, back, (ItemGen.Kind)i),
            () => Open(main, back),
            pos: new Vector2(340, 130), size: new Vector2(280, 52 + 34 * 4));
    }

    private static void OpenItemTier(Main main, System.Action back, ItemGen.Kind kind)
    {
        main.Ui.ShowMenu("物品生成 · 品级",
            new List<string> { "凡（T1）", "良（T2）", "精（T3）", "绝（T4）", "神（T5）" },
            i =>
            {
                var def = main.Gen.AddItem(main.Db, NewRng(), kind, i + 1);
                if (def == null)
                {
                    main.Ui.ShowMessages(new List<string> { "生成失败（名词空间耗尽），请重试。" }, () => OpenItem(main, back));
                    return;
                }
                main.Gen.MergeToData(main.Db);
                Persist(main);
                string stat = kind == ItemGen.Kind.Armor ? "防 " + def.Def
                    : kind == ItemGen.Kind.Accessory ? "攻 " + def.Atk + " / 防 " + def.Def
                    : kind == ItemGen.Kind.Consume ? (def.Effect == "heal" ? "回复兵力 " + def.Value
                        : def.Effect == "revive" ? "复活 " + def.Value + "%"
                        : "战斗必杀")
                    : "攻 " + def.Atk;
                main.Ui.ShowMessages(new List<string>
                {
                    "已生成：" + def.Name + "（" + TierNames[i] + " T" + (i + 1) + "，" + def.Id + "）",
                    stat,
                    def.Desc,
                    "已入库并落盘；新开档后天工阁可购得。",
                }, () => OpenItem(main, back));
            },
            () => OpenItem(main, back),
            pos: new Vector2(340, 130), size: new Vector2(280, 52 + 34 * 5));
    }

    // ===== 坐骑生成：品级 =====

    private static void OpenMount(Main main, System.Action back)
    {
        main.Ui.ShowMenu("坐骑生成 · 品级",
            new List<string> { "凡（T1）", "良（T2）", "精（T3）", "绝（T4）", "神（T5）" },
            i =>
            {
                var def = main.Gen.AddMount(main.Db, NewRng(), i + 1);
                if (def == null)
                {
                    main.Ui.ShowMessages(new List<string> { "生成失败（名词空间耗尽），请重试。" }, () => OpenMount(main, back));
                    return;
                }
                main.Gen.MergeToData(main.Db);
                Persist(main);
                main.Ui.ShowMessages(new List<string>
                {
                    "已生成：" + def.Name + "（" + TierNames[i] + " T" + (i + 1) + "，" + def.Id + "）",
                    "速度 +" + def.Value,
                    def.Desc,
                    "已入库并落盘；新开档后天工阁可购得。",
                }, () => OpenMount(main, back));
            },
            () => OpenMount(main, back),
            pos: new Vector2(340, 130), size: new Vector2(280, 52 + 34 * 5));
    }

    // ===== 建筑与陈设：目录级生成（营造城镇时取用落格） =====

    private static void OpenBuild(Main main, System.Action back)
    {
        main.Ui.ShowMenu("建筑与陈设",
            new List<string> { "生成建筑（8 形制）", "生成陈设（7 种）", "返回" },
            i =>
            {
                if (i == 0) OpenBuildKind(main, back);
                else if (i == 1) OpenPropKind(main, back);
                else Open(main, back);
            },
            () => Open(main, back),
            pos: new Vector2(340, 130), size: new Vector2(280, 52 + 34 * 3));
    }

    private static void OpenBuildKind(Main main, System.Action back)
    {
        main.Ui.ShowMenu("生成建筑 · 形制",
            new List<string>(BuildKindNames),
            i =>
            {
                var b = main.Gen.AddBuilding(NewRng(), BuildKindKeys[i]);
                Persist(main);
                main.Ui.ShowMessages(new List<string>
                {
                    "已生成：" + b.Name + "（" + b.Id + "，" + b.W + "×" + b.H + "）",
                    "功用：" + string.Join("、", b.Services) + "。",
                    "已入营造册并落盘；生成城镇时随机取用落格。",
                }, () => OpenBuild(main, back));
            },
            () => OpenBuild(main, back),
            pos: new Vector2(340, 130), size: new Vector2(280, 52 + 34 * 8));
    }

    private static void OpenPropKind(Main main, System.Action back)
    {
        var kinds = BuildingGen.PropKinds().Where(k => k != "chest").ToList();
        main.Ui.ShowMenu("生成陈设 · 种类",
            kinds.Select(k => PropNames.GetValueOrDefault(k, k)).ToList(),
            i =>
            {
                var p = main.Gen.AddProp(NewRng(), kinds[i]);
                Persist(main);
                main.Ui.ShowMessages(new List<string>
                {
                    "已生成：" + p.Name + "（" + p.Id + "）",
                    PropNames.GetValueOrDefault(p.KindName, p.KindName) + "·" + (p.Blocked ? "阻挡格" : "可绕行"),
                    "已入营造册并落盘。",
                }, () => OpenBuild(main, back));
            },
            () => OpenBuild(main, back),
            pos: new Vector2(340, 130), size: new Vector2(280, 52 + 34 * 7));
    }

    // ===== 万相图鉴：五类清单 + 删除管理 =====

    private static void OpenCatalog(Main main, System.Action back)
    {
        var g = main.Gen;
        int mounts = g.Items.Count(x => x.Type == "mount");
        main.Ui.ShowMenu("万相图鉴 · 管理",
            new List<string>
            {
                "生成武将 " + g.Characters.Count + " 将",
                "生成物品 " + (g.Items.Count - mounts) + " 件",
                "生成坐骑 " + mounts + " 匹",
                "生成地图 " + g.Maps.Count + " 张",
                "建筑陈设 " + (g.Buildings.Count + g.Props.Count) + " 件",
                "返回",
            },
            i =>
            {
                if (i == 0) CatalogCharacters(main, back);
                else if (i == 1) CatalogItems(main, back, false);
                else if (i == 2) CatalogItems(main, back, true);
                else if (i == 3) CatalogMaps(main, back);
                else if (i == 4) CatalogBuilds(main, back);
                else Open(main, back);
            },
            () => Open(main, back),
            pos: new Vector2(340, 130), size: new Vector2(300, 52 + 34 * 6));
    }

    private static void CatalogCharacters(Main main, System.Action back)
    {
        var list = main.Gen.Characters;
        if (list.Count == 0)
        {
            main.Ui.ShowMessages(new List<string> { "名册尚空——回「角色生成」添几位豪杰。" }, () => OpenCatalog(main, back));
            return;
        }
        var show = list.Skip(System.Math.Max(0, list.Count - 14)).ToList();   // 面板高度上限：近 14 条（新条目在尾，最常用）
        var opts = show.Select(c => c.Name + (c.Enemy ? "（敌）" : "") + "：武" + c.Str + " 智" + c.Int + " 速" + c.Speed + " 兵" + c.Hp).ToList();
        var ids = show.Select(c => c.Id).ToList();
        main.Ui.ShowMenu("生成武将 · 近 " + show.Count + "/" + list.Count + " 条（取消=返回）", opts,
            i => EntryMenu(main, back, () => CatalogCharacters(main, back),
                () =>
                {
                    var lines = new List<string>();
                    var c = main.Gen.Characters.FirstOrDefault(x => x.Id == ids[i]);
                    if (c == null) lines.Add("条目已不存在。");
                    else
                    {
                        lines.Add(c.Name + "（" + c.Id + (c.Enemy ? "，敌将" : "") + "）");
                        lines.Add("武 " + c.Str + " / 智 " + c.Int + " / 速 " + c.Speed + " / 兵 " + c.Hp);
                        lines.Add("成长：兵+" + c.GrowHp + " 武+" + c.GrowStr + " 智+" + c.GrowInt);
                        lines.Add(c.Bio);
                    }
                    main.Ui.ShowMessages(lines, () => CatalogCharacters(main, back));
                },
                () =>
                {
                    bool ok = main.Gen.RemoveCharacter(main.Db, ids[i]);
                    Persist(main);
                    main.Ui.ShowMessages(new List<string> { ok ? "已从名册删除（已入队武将不受影响）。" : "条目不存在。" },
                        () => CatalogCharacters(main, back));
                }),
            () => OpenCatalog(main, back),
            pos: new Vector2(300, 90), size: new Vector2(420, 52 + 34 * System.Math.Min(opts.Count, 14)));
    }

    private static void CatalogItems(Main main, System.Action back, bool mountsOnly)
    {
        var list = main.Gen.Items.Where(x => mountsOnly ? x.Type == "mount" : x.Type != "mount").ToList();
        if (list.Count == 0)
        {
            main.Ui.ShowMessages(new List<string> { mountsOnly ? "马厩尚空——回「坐骑生成」挑一匹。" : "图录尚空——回「物品生成」铸几件。" }, () => OpenCatalog(main, back));
            return;
        }
        var show = list.Skip(System.Math.Max(0, list.Count - 14)).ToList();
        var opts = show.Select(it =>
        {
            string stat = it.Type == "weapon" ? "攻" + it.Atk
                : it.Type == "armor" ? "防" + it.Def
                : it.Type == "mount" ? "速+" + it.Value
                : it.Type == "accessory" ? "攻" + it.Atk + "/防" + it.Def
                : it.Effect == "heal" ? "回复" + it.Value
                : it.Effect == "revive" ? "复活" + it.Value + "%"
                : "必杀";
            return it.Name + "（" + TierNames[System.Math.Clamp(it.Tier, 1, 5) - 1] + "）：" + stat;
        }).ToList();
        var ids = show.Select(x => x.Id).ToList();
        main.Ui.ShowMenu((mountsOnly ? "生成坐骑 · 近 " : "生成物品 · 近 ") + show.Count + "/" + list.Count + " 条（取消=返回）", opts,
            i => EntryMenu(main, back, () => CatalogItems(main, back, mountsOnly),
                () =>
                {
                    var lines = new List<string>();
                    var it = main.Gen.Items.FirstOrDefault(x => x.Id == ids[i]);
                    if (it == null) lines.Add("条目已不存在。");
                    else
                    {
                        lines.Add(it.Name + "（" + it.Id + "）");
                        lines.Add(it.Type + " · " + it.Desc);
                        lines.Add("价 " + it.Price + " 文。");
                    }
                    main.Ui.ShowMessages(lines, () => CatalogItems(main, back, mountsOnly));
                },
                () =>
                {
                    bool ok = main.Gen.RemoveItem(main.Db, ids[i]);
                    Persist(main);
                    main.Ui.ShowMessages(new List<string> { ok ? "已删除（若已被装备将回落为空槽）。" : "条目不存在。" },
                        () => CatalogItems(main, back, mountsOnly));
                }),
            () => OpenCatalog(main, back),
            pos: new Vector2(300, 90), size: new Vector2(420, 52 + 34 * System.Math.Min(opts.Count, 14)));
    }

    private static void CatalogMaps(Main main, System.Action back)
    {
        var list = main.Gen.Maps;
        if (list.Count == 0)
        {
            main.Ui.ShowMessages(new List<string> { "舆图尚空——回「地图生成」开一块地。" }, () => OpenCatalog(main, back));
            return;
        }
        var show = list.Skip(System.Math.Max(0, list.Count - 14)).ToList();
        var opts = show.Select(mp => mp.Name + "（" + mp.Id + "，" + mp.W + "×" + mp.H
            + (mp.Id.StartsWith("gen_tw_", System.StringComparison.Ordinal) ? "，城镇）" : "，秘境）")).ToList();
        var ids = show.Select(mp => mp.Id).ToList();
        main.Ui.ShowMenu("生成地图 · 近 " + show.Count + "/" + list.Count + " 条（取消=返回）", opts,
            i => EntryMenu(main, back, () => CatalogMaps(main, back),
                () =>
                {
                    var lines = new List<string>();
                    var mp = main.Gen.Maps.FirstOrDefault(x => x.Id == ids[i]);
                    if (mp == null) lines.Add("条目已不存在。");
                    else
                    {
                        lines.Add(mp.Name + "（" + mp.Id + "）");
                        lines.Add(mp.W + "×" + mp.H + (mp.Id.StartsWith("gen_tw_", System.StringComparison.Ordinal) ? "，城镇" : "，秘境"));
                        lines.Add("出口 " + mp.Exits.Count + " / NPC " + mp.Npcs.Count + " / 触发器 " + mp.Triggers.Count);
                    }
                    main.Ui.ShowMessages(lines, () => CatalogMaps(main, back));
                },
                () =>
                {
                    bool ok = main.Gen.RemoveMap(main.Db, ids[i]);
                    Persist(main);
                    main.Ui.ShowMessages(new List<string> { ok ? "已删除，世界图指向它的出口一并清除（石碑/路牌留存，文案失效）。" : "条目不存在。" },
                        () => CatalogMaps(main, back));
                }),
            () => OpenCatalog(main, back),
            pos: new Vector2(300, 90), size: new Vector2(420, 52 + 34 * System.Math.Min(opts.Count, 14)));
    }

    private static void CatalogBuilds(Main main, System.Action back)
    {
        var g = main.Gen;
        var entries = new List<(string Id, string Kind, string Label)>();
        foreach (var b in g.Buildings)
            entries.Add((b.Id, "bd", b.Name + "（" + b.W + "×" + b.H + "）：" + string.Join("、", b.Services)));
        foreach (var p in g.Props)
            entries.Add((p.Id, "pr", p.Name + "（" + PropNames.GetValueOrDefault(p.KindName, p.KindName) + "）"));
        if (entries.Count == 0)
        {
            main.Ui.ShowMessages(new List<string> { "营造册尚空——回「建筑与陈设」添置。" }, () => OpenCatalog(main, back));
            return;
        }
        var show = entries.Skip(System.Math.Max(0, entries.Count - 14)).ToList();
        var opts = show.Select(e => (e.Kind == "bd" ? "[建] " : "[陈] ") + e.Label).ToList();
        main.Ui.ShowMenu("建筑陈设 · 近 " + show.Count + "/" + entries.Count + " 条（取消=返回）", opts,
            i => EntryMenu(main, back, () => CatalogBuilds(main, back),
                () =>
                {
                    var e2 = entries[i];
                    var b = g.Buildings.FirstOrDefault(x => x.Id == e2.Id);
                    var p = g.Props.FirstOrDefault(x => x.Id == e2.Id);
                    var lines = new List<string>();
                    if (b != null)
                    {
                        lines.Add(b.Name + "（" + b.Id + "）");
                        lines.Add(b.W + "×" + b.H + "：" + string.Join("、", b.Services));
                    }
                    else if (p != null)
                    {
                        lines.Add(p.Name + "（" + p.Id + "）");
                        lines.Add(PropNames.GetValueOrDefault(p.KindName, p.KindName) + "·" + (p.Blocked ? "阻挡格" : "可绕行"));
                    }
                    else lines.Add("条目已不存在。");
                    main.Ui.ShowMessages(lines, () => CatalogBuilds(main, back));
                },
                () =>
                {
                    var e2 = entries[i];
                    bool ok = e2.Kind == "bd" ? main.Gen.RemoveBuilding(e2.Id) : main.Gen.RemoveProp(e2.Id);
                    Persist(main);
                    main.Ui.ShowMessages(new List<string> { ok ? "已从营造册删除。" : "条目不存在。" },
                        () => CatalogBuilds(main, back));
                }),
            () => OpenCatalog(main, back),
            pos: new Vector2(300, 90), size: new Vector2(420, 52 + 34 * System.Math.Min(opts.Count, 14)));
    }

    /// 图鉴条目二级菜单：查看详情 / 删除该条 / 返回列表。
    private static void EntryMenu(Main main, System.Action back,
        System.Action backToList, System.Action onView, System.Action onDelete)
    {
        main.Ui.ShowMenu("条目操作",
            new List<string> { "查看详情", "删除该条", "返回列表" },
            i =>
            {
                if (i == 0) onView();
                else if (i == 1) onDelete();
                else backToList();
            },
            () => backToList(),
            pos: new Vector2(380, 200), size: new Vector2(260, 52 + 34 * 3));
    }
}
