using System.Collections.Generic;
using Godot;
using Tstd.Core;

namespace Tstd.Ui;

/// 场外覆盖层：主菜单（状态/道具/成就/设置/存档/读档）及子界面。全部文案走 L 文本配置层。
public static partial class Overlays
{
    public static void OpenFieldMenu(Main main)
    {
        main.Ui.ShowMenu(
            L.T("menu.title", Main.I.Db.GetMap(main.State.Map)?.Name ?? ""),
            new List<string> { L.T("menu.status"), L.T("menu.items"), L.T("menu.ach"), L.T("menu.settings"), "训练所", L.T("menu.help"), L.T("menu.save"), L.T("menu.load"), L.T("menu.close") },
            i =>
            {
                switch (i)
                {
                    case 0: OpenStatus(main); break;
                    case 1: OpenBag(main); break;
                    case 2: OpenAchievements(main); break;
                    case 3: SettingsUi.OpenSettingsMenu(main); break;
                    case 4: OpenTraining(main); break;   // Facilities.cs = partial Overlays 同类
                    case 5: OpenHelp(main); break;
                    case 6: OpenSave(main); break;
                    case 7: OpenLoad(main); break;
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
            opts.Add(g.Def.Name + "  Lv" + g.Level + "  " + L.T("status.hpShort", g.Hp, g.MaxHp));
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
                    g.Def.Name + "　" + g.Def.Bio,
                    L.T("status.level", g.Level, g.Exp, Formulas.ExpNeed(g.Level)),
                    L.T("status.hp", g.Hp, g.MaxHp, g.Msp, g.MaxMsp),
                    w != null ? L.T("status.atk", g.Def.Str, w.Atk, g.Def.Int) : L.T("status.atkPlain", g.Def.Str, g.Def.Int),
                    L.T("status.gear3", w?.Name ?? L.T("status.none"), a?.Name ?? L.T("status.none"), acc?.Name ?? L.T("status.none"))
                };
                if (st.Ach.Equipped.TryGetValue("title", out var tid))
                {
                    var t = main.Db.GetCosmetic(tid);
                    if (t != null) lines.Add(L.T("status.title", t.Name));
                }
                lines.Add(g.IsStrategist ? L.T("status.strategist") : L.T("status.notStrategist"));
                main.Ui.ShowMenu(L.T("equip.menu", g.Def.Name),
                    new List<string> { L.T("equip.weapon"), L.T("equip.armor"), L.T("equip.mount"), L.T("equip.accessory"), L.T("menu.close") },
                    j =>
                    {
                        if (j >= 4) { OpenStatus(main); return; }
                        OpenEquipSlot(main, g, j == 0 ? "weapon" : j == 1 ? "armor" : j == 2 ? "mount" : "accessory");
                    },
                    () => OpenStatus(main),
                    pos: new Vector2(300, 200), size: new Vector2(360, 52 + 34 * 5));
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
            opts.Add((it?.Name ?? kv.Key) + " ×" + kv.Value);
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
                var names = new List<string>();
                foreach (var g in st.Party) names.Add(g.Def.Name + "  " + g.Hp + "/" + g.MaxHp);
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
                        main.Ui.ShowMessages(new List<string> { it.Name + "：", it.Desc }, () => OpenBag(main));
            return;
        }
        if (it.Type == "weapon" || it.Type == "armor" || it.Type == "mount")
        {
            main.Ui.ShowMessages(new List<string> { L.T("menu.equipP4"), it.Name + "：" + it.Desc }, () => OpenBag(main));
            return;
        }
        main.Ui.ShowMessages(new List<string> { it.Name + "：" + it.Desc }, () => OpenBag(main));
    }

    /// 成就界面：进度总览 + 光环外观装备（领取须找游方奇人）。
    public static void OpenAchievements(Main main)
    {
        var st = main.State;
        var db = main.Db;
        int total = db.Achievements.Count;
        main.Ui.ShowMenu(L.T("ach.title", st.Ach.Unlocked.Count, total),
            new List<string> { L.T("ach.viewProgress"), L.T("ach.equipAura"), L.T("menu.close") },
            i =>
            {
                if (i == 0)
                {
                    var lines = new List<string>();
                    foreach (var a in db.Achievements.Values)
                    {
                        string mark = st.Ach.Claimed.Contains(a.Id) ? "★" : (st.Ach.Unlocked.Contains(a.Id) ? "◐" : (st.Ach.Accepted.Contains(a.Id) ? "▸" : "·"));
                        lines.Add(mark + " " + a.Name + "：" + a.Desc);
                    }
                    main.Ui.ShowMessages(lines, () => OpenAchievements(main));
                }
                else if (i == 1)
                {
                    var owned = new List<string>();
                    foreach (var cid in st.Ach.Cosmetics)
                    {
                        var c = db.GetCosmetic(cid);
                        if (c != null && c.Slot == "aura") owned.Add(c.Name);
                    }
                    if (owned.Count == 0)
                    {
                        main.Ui.ShowMessages(new List<string> { L.T("ach.none") }, () => OpenAchievements(main));
                        return;
                    }
                    main.Ui.ShowMenu(L.T("ach.equipAura"), owned,
                        j =>
                        {
                            int n = 0;
                            foreach (var cid in st.Ach.Cosmetics)
                            {
                                var c = db.GetCosmetic(cid);
                                if (c != null && c.Slot == "aura")
                                {
                                    if (n == j) st.Ach.Equipped["aura"] = c.Id;
                                    n++;
                                }
                            }
                            var eq = db.GetCosmetic(st.Ach.Equipped.GetValueOrDefault("aura", ""));
                            main.Ui.ShowMessages(new List<string> { L.T("ach.equipped", eq?.Name ?? L.T("ach.none")) }, () => OpenAchievements(main));
                        },
                        () => OpenAchievements(main),
                        pos: new Vector2(600, 90));
                }
                else OpenFieldMenu(main);
            },
            () => OpenFieldMenu(main),
            pos: new Vector2(600, 90));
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
            string code = sd != null ? RecordCode.Encode(sd) : "";
            opts.Add(L.T("menu.slot", n) + L.T("menu.slotExists") + (code.Length > 0 ? "　" + L.T("record.slot", code) : ""));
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
            string code = sd0 != null ? RecordCode.Encode(sd0) : "";
            opts.Add(L.T("menu.slot", n) + L.T("menu.slotExists") + (code.Length > 0 ? "　" + L.T("record.slot", code) : ""));
        }
        main.Ui.ShowMenu(L.T("menu.loadTitle"), opts,
            i =>
            {
                var sd = SaveLoad.Load(SaveLoad.SlotPath(i + 1));
                if (sd == null)
                {
                    main.Ui.ShowMessages(new List<string> { L.T("menu.slotMissing") }, () => OpenLoad(main, backToField));
                    return;
                }
                main.LoadFromData(sd);
            },
            backToField ? () => OpenFieldMenu(main) : (System.Action?)null,
            pos: new Vector2(600, 90));
    }
}
