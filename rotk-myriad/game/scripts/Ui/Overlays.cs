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
                var lines = new List<string>
                {
                    L.T("status.nameBio", g.Def.Name, g.Def.Bio),
                    L.T("status.level", g.Level, g.Exp, Formulas.ExpNeed(g.Level)),
                    L.T("status.hp", g.Hp, g.MaxHp, g.Msp, g.MaxMsp),
                    w != null ? L.T("status.atk", g.Def.Str, w.Atk, g.Def.Int) : L.T("status.atkPlain", g.Def.Str, g.Def.Int),
                    L.T("status.gear3", w?.Name ?? L.T("status.none"), a?.Name ?? L.T("status.none"), acc?.Name ?? L.T("status.none"))
                };
                lines.Add(g.IsStrategist ? L.T("status.strategist") : L.T("status.notStrategist"));
                main.Ui.ShowMenu(L.T("equip.menu", g.Def.Name),
                    new List<string> { L.T("equip.weapon"), L.T("equip.armor"), L.T("equip.mount"), L.T("equip.accessory"), L.T("menu.close") },
                    j =>
                    {
                        if (j >= 4) { OpenStatus(main); return; }
                        OpenEquipSlot(main, g, j == 0 ? "weapon" : j == 1 ? "armor" : j == 2 ? "mount" : "accessory");
                    },
                    () => OpenStatus(main),
                    pos: new Vector2(300, 200), size: new Vector2(360, 52 + 36 * 5));   // 行几何=MenuPanel（54+36i+字高≈42+36n）；旧 34 系数临界贴边无余量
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
            pos: new Vector2(600, 90));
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
                if (st.Party.Count == 0) { OpenBag(main); return; }   // 空队无可选目标：不开 0 选项菜单（UiLayer 已有保底，此处更利落）
                var names = new List<string>();
                foreach (var g in st.Party) names.Add(L.T("menu.healTarget", g.Def.Name, g.Hp, g.MaxHp));
                main.Ui.ShowMenu(L.T("menu.useWho", it.Name), names,
                    j =>
                    {
                        var g = st.Party[j];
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
                if (st.RemoveItem(itemId, 1)) OpenTeleport(main);
                else OpenBag(main);
                return;
            }
                        main.Ui.ShowMessages(new List<string> { L.T("menu.itemName", it.Name), it.Desc }, () => OpenBag(main));
            return;
        }
        if (it.Type == "weapon" || it.Type == "armor" || it.Type == "mount")
        {
            main.Ui.ShowMessages(new List<string> { L.T("menu.equipP4"), L.T("menu.itemDesc", it.Name, it.Desc) }, () => OpenBag(main));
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
            pos: new Vector2(600, 90));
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
            pos: new Vector2(600, 90));
    }
}
