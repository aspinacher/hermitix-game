using System.Collections.Generic;
using Godot;
using Tstd.Core;

namespace Tstd.Ui;

/// 场外覆盖层：主菜单（状态/道具/设置/存档/读档）及子界面。全部文案走 L 文本配置层。
public static partial class Overlays
{
    public static void OpenFieldMenu(Main main)
    {
        main.Ui.ShowMenu(
            L.T("menu.title", Main.I.Db.GetMap(main.State.Map)?.Name ?? ""),
            new List<string> { L.T("menu.status"), L.T("menu.items"), L.T("menu.settings"), L.T("training.title"), L.T("menu.help"), L.T("menu.save"), L.T("menu.load"), L.T("menu.close") },
            i =>
            {
                switch (i)
                {
                    case 0: OpenStatus(main); break;
                    case 1: OpenBag(main); break;
                    case 2: SettingsUi.OpenSettingsMenu(main); break;
                    case 3: OpenTraining(main); break;   // Facilities.cs = partial Overlays 同类
                    case 4: OpenHelp(main); break;
                    case 5: OpenSave(main); break;
                    case 6: OpenLoad(main); break;
                    default: break;
                }
            },
            pos: new Vector2(600, 90));
    }

    /// 操作说明面板（帮助）
    public static void OpenHelp(Main main, bool backToTitle = false)
    {
        var lines = new List<string>
        {
            L.T("help.move"),
            L.T("help.confirm"),
            L.T("help.cancel"),
            L.T("help.menu"),
            L.T("help.quickSave"),
            L.T("help.quickLoad"),
            L.T("help.battle"),
            L.T("help.rebind")
        };
        main.Ui.ShowMessages(lines, () => { if (backToTitle) Main.I.ShowTitle(); else OpenFieldMenu(main); });
    }

    public static void OpenStatus(Main main)
    {
        var st = main.State;
        var opts = new List<string>();
        foreach (var g in st.Party)
            opts.Add(L.T("status.partyLine", g.Def.Name, g.Level, L.T("status.hpShort", g.Hp, g.MaxHp)));
        if (opts.Count == 0) opts.Add(L.T("menu.emptyParty"));
        main.Ui.ShowMenu(L.T("menu.selectGeneral"), opts,
            i =>
            {
                if (st.Party.Count == 0) { OpenFieldMenu(main); return; }
                var g = st.Party[i];
                var w = main.Db.GetItem(g.Weapon);
                var a = main.Db.GetItem(g.Armor);
                var acc = main.Db.GetItem(g.Accessory);
                var mnt = main.Db.GetItem(g.Mount);
                var lines = new List<string>
                {
                    L.T("status.nameBio", g.Def.Name, g.Def.Bio),
                    L.T("status.level", g.Level, g.Exp, Formulas.ExpNeed(g.Level)),
                    L.T("status.hp", g.Hp, g.MaxHp, g.Msp, g.MaxMsp),
                    w != null ? L.T("status.atk", g.Def.Str, w.Atk, g.Def.Int) : L.T("status.atkPlain", g.Def.Str, g.Def.Int),
                    L.T("status.gear4", w?.Name ?? L.T("status.none"), a?.Name ?? L.T("status.none"), acc?.Name ?? L.T("status.none"), mnt?.Name ?? L.T("status.none"))
                };
                lines.Add(g.IsStrategist ? L.T("status.strategist") : L.T("status.notStrategist"));
                // 第 13 轮打磨：先展示属性详情消息、确认后再进装备菜单——旧实现构建了 lines 却从未展示
                // （选将直接弹装备菜单，状态面板整体丢失，疑为 E5/P4 重构切割）；gear3→gear4 补坐骑槽（装备菜单有 4 槽）。
                main.Ui.ShowMessages(lines, () =>
                main.Ui.ShowMenu(L.T("equip.menu", g.Def.Name),
                    new List<string> { L.T("equip.weapon"), L.T("equip.armor"), L.T("equip.mount"), L.T("equip.accessory"), L.T("menu.close") },
                    j =>
                    {
                        if (j >= 4) { OpenStatus(main); return; }
                        OpenEquipSlot(main, g, j == 0 ? "weapon" : j == 1 ? "armor" : j == 2 ? "mount" : "accessory");
                    },
                    () => OpenStatus(main),
                    pos: new Vector2(300, 200), size: new Vector2(360, 52 + 36 * 5)));   // 行几何=MenuPanel（54+36i+字高≈42+36n）；旧 34 系数临界贴边无余量
            },
            () => OpenFieldMenu(main),
            pos: new Vector2(600, 90));
    }

    public static void OpenBag(Main main)
    {
        var st = main.State;
        if (st.Bag.Count == 0)
        {
            main.Ui.ShowMessages(new List<string> { L.T("menu.bagEmpty") }, () => OpenFieldMenu(main));
            return;
        }
        var opts = new List<string>();
        foreach (var kv in st.Bag)
        {
            var it = main.Db.GetItem(kv.Key);
            opts.Add(L.T("menu.bagLine", it?.Name ?? kv.Key, kv.Value));
        }
        var ids = new List<string>(st.Bag.Keys);
        main.Ui.ShowMenu(L.T("menu.bagTitle"), opts,
            i => { UseItem(main, ids[i]); },
            () => OpenFieldMenu(main),
            pos: new Vector2(600, 90), size: new Vector2(360, 52 + 36 * System.Math.Min(opts.Count, 14)));   // 行几何=MenuPanel 且 14 行封顶（UiLayer MaxRows 同口径）——旧实现不传 size 走默认 52+38n 无封顶：全收集背包可达 39 种 distinct 物品 → 默认高 1534px 冲出 720 视口底缘
    }

    private static void UseItem(Main main, string itemId)
    {
        var st = main.State;
        var it = main.Db.GetItem(itemId);
        if (it == null) { OpenBag(main); return; }
        if (it.Type == "consume")
        {
            if (it.Effect == "heal")
            {
                // 第 27 轮打磨：目标菜单只列「存活且未满血」武将——旧实现列全队（含倒地/满血）：
                // ①倒地目标选中后 Hp=Min(MaxHp,0+Value)，一瓶伤药把倒地武将直接拉到 300（免费半复活，
                //   绕开 revive 半血语义与战斗内 targetDown2 口径）；②满血目标 Min 夹紧 healed=0「恢复了 0」且照扣一瓶。
                // 与战斗内选靶（NextAlive 只走存活位）及第 13 轮神行符「排除当前城」同族：不提供无效果选项。
                var names = new List<string>();
                var targets = new List<GeneralState>();
                foreach (var g in st.Party)
                    if (g.Hp > 0 && g.Hp < g.MaxHp) { names.Add(L.T("menu.healTarget", g.Def.Name, g.Hp, g.MaxHp)); targets.Add(g); }
                if (names.Count == 0)   // 含空队/全满/全倒地：不开 0 选项菜单（UiLayer 已有保底，此处更利落）
                {
                    main.Ui.ShowMessages(new List<string> { L.T("menu.noHealTarget") }, () => OpenBag(main));
                    return;
                }
                main.Ui.ShowMenu(L.T("menu.useWho", it.Name), names,
                    j =>
                    {
                        var g = targets[j];
                        if (st.RemoveItem(itemId, 1))
                        {
                            int before = g.Hp;
                            g.Hp = System.Math.Min(g.MaxHp, g.Hp + it.Value);
                            main.Ui.ShowMessages(new List<string> { L.T("menu.healed", g.Def.Name, g.Hp - before) }, () => OpenBag(main));
                        }
                        else OpenBag(main);
                    },
                    () => OpenBag(main),
                    pos: new Vector2(600, 90));
                return;
            }
            if (it.Effect == "provision")
            {
                main.Ui.ShowMessages(new List<string> { L.T("menu.provisionGone") }, () => OpenBag(main));
                return;
            }
            if (it.Effect == "teleport")
            {
                // 第 13 轮打磨：消耗改由 OpenTeleport 选中目标后执行——旧实现此处预扣 1 张、
                // 选目标回调再扣 1 张（双重消耗）：持 1 张时选目标反被 sys.noItem 拒绝且符已消失；
                // 持多张时一次传送扣 2 张；取消目标选择也白扣 1 张。
                OpenTeleport(main);
                return;
            }
                        main.Ui.ShowMessages(new List<string> { L.T("menu.itemName", it.Name), it.Desc }, () => OpenBag(main));
            return;
        }
        if (it.Type == "weapon" || it.Type == "armor" || it.Type == "mount")
        {
            // 第 13 轮打磨：去掉过期占位文案「装备管理将在 P4 实装。」——装备管理早已实装
            // （状态→成员→槽位四槽全通，Equip 引擎第 6 轮已审）；同第 11 轮 palace NPC 的 P2-11 修法。
            main.Ui.ShowMessages(new List<string> { L.T("menu.itemDesc", it.Name, it.Desc) }, () => OpenBag(main));
            return;
        }
        main.Ui.ShowMessages(new List<string> { L.T("menu.itemDesc", it.Name, it.Desc) }, () => OpenBag(main));
    }

    private static void OpenSave(Main main)
    {
        var opts = new List<string>();
        for (int n = 1; n <= 3; n++)
        {
            string p = SaveLoad.SlotPath(n);
            if (!SaveLoad.Has(p)) { opts.Add(L.T("menu.slot", n) + L.T("menu.slotEmpty")); continue; }
            // 有档：附上该槽的记录码（记录码系统的对外标识，玩家据此在标题「记录码」处续局）
            var sd = SaveLoad.Load(p);
            if (sd == null) { opts.Add(L.T("menu.slot", n) + L.T("menu.slotCorrupt")); continue; }   // 损坏档显式标记，不冒充「已有存档」无码态（与 OpenLoad 口径一致）
            string code = RecordCode.Encode(sd);
            opts.Add(L.T("menu.slot", n) + L.T("menu.slotExists") + (code.Length > 0 ? L.T("menu.slotCode", code) : ""));
        }
        main.Ui.ShowMenu(L.T("menu.saveTitle"), opts,
            i =>
            {
                var sd = main.State.ToSaveData();
                bool ok = SaveLoad.Save(sd, SaveLoad.SlotPath(i + 1));
                main.Ui.ShowMessages(new List<string> { L.T(ok ? "menu.saved" : "menu.saveFail", i + 1) }, () => OpenFieldMenu(main));
            },
            () => OpenFieldMenu(main),
            pos: new Vector2(522, 90), size: new Vector2(430, 52 + 36 * System.Math.Min(opts.Count, 14)));   // 第 21 轮打磨：显式几何——不传 size 回落默认 360×(52+38n) 时，「已有存档+记录码」行实测最坏 357px（三语），24+357=381 冲出面板且右缘 981>960 视口被裁（记录码后缀不可见）；430 宽+左移 522（右缘 952）+ 行距 36 封顶公式
    }

    public static void OpenLoad(Main main, bool backToField = true)
    {
        var opts = new List<string>();
        for (int n = 1; n <= 3; n++)
        {
            string p = SaveLoad.SlotPath(n);
            if (!SaveLoad.Has(p)) { opts.Add(L.T("menu.slot", n) + L.T("menu.slotEmpty")); continue; }
            var sd0 = SaveLoad.Load(p);
            if (sd0 == null) { opts.Add(L.T("menu.slot", n) + L.T("menu.slotCorrupt")); continue; }   // 损坏档≠空槽：显式标损坏，不冒充 used
            string code = RecordCode.Encode(sd0);
            opts.Add(L.T("menu.slot", n) + L.T("menu.slotExists") + (code.Length > 0 ? L.T("menu.slotCode", code) : ""));
        }
        main.Ui.ShowMenu(L.T("menu.loadTitle"), opts,
            i =>
            {
                var sd = SaveLoad.Load(SaveLoad.SlotPath(i + 1));
                if (sd == null)
                {
                    // 损坏与不存在分流（D-09 口径：解析失败→报「存档损坏」，而非「不存在」）
                    bool exists = SaveLoad.Has(SaveLoad.SlotPath(i + 1));
                    main.Ui.ShowMessages(new List<string> { L.T(exists ? "menu.slotCorruptMsg" : "menu.slotMissing") }, () => OpenLoad(main, backToField));
                    return;
                }
                main.LoadFromData(sd);
            },
            backToField ? () => OpenFieldMenu(main) : (System.Action?)null,
            pos: new Vector2(522, 90), size: new Vector2(430, 52 + 36 * System.Math.Min(opts.Count, 14)));   // 第 21 轮打磨：同 OpenSave 显式几何（记录码行 357px 实测溢出默认 360 面板/960 视口）；430×(522,90) 右缘 952、24+357=381 ≤ 430
    }
}
