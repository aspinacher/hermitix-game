using System.Collections.Generic;
using System.Linq;
using Godot;
using Tstd.Core;

namespace Tstd.Ui;

/// 设施界面（Overlays 扩展）：商店（买/卖）、宿屋、编成所。
public static partial class Overlays
{
    // ===== 商店 =====
    public static void OpenShop(Main main, string kind = "weapon")
    {
        main.Ui.ShowMenu(L.T("shop.title"),
            new List<string> { L.T("shop.buy"), L.T("shop.sell"), L.T("shop.leave") },
            i =>
            {
                if (i == 0) ShopBuy(main, kind);
                else if (i == 1) ShopSell(main);
                else OpenFieldMenu(main);
            },
            () => OpenFieldMenu(main),
            pos: new Vector2(600, 90));
    }

    private static void ShopBuy(Main main, string kind = "weapon")
    {
        var st = main.State;
        var opts = new List<string>();
        var ids = new List<string>();
        foreach (var it in main.Db.Items.Values)
        {
            if (it.Price <= 0 || it.Type == "key" || it.Type == "mount") continue;
            // 武器店=武器/防具，道具店=消耗品/饰品（此前两种店混售全部 29 把武器）
            bool match = kind == "item" ? (it.Type == "consume" || it.Type == "accessory") : (it.Type == "weapon" || it.Type == "armor");
            if (!match) continue;
            opts.Add(L.T("shop.itemEntry", it.Name, it.Price, it.Desc));
            ids.Add(it.Id);
        }
        main.Ui.ShowMenu(L.T("shop.buy"), opts,
            i =>
            {
                var it = main.Db.GetItem(ids[i]);
                if (it == null) { ShopBuy(main); return; }
                if (st.Gold < it.Price)
                {
                    main.Ui.ShowMessages(new List<string> { L.T("sys.noGold", it.Price) }, () => ShopBuy(main));
                    return;
                }
                st.Gold -= it.Price;
                st.AddItem(it.Id, 1);
                main.Ui.ShowMessages(new List<string> { L.T("shop.bought", it.Name, it.Price) }, () => ShopBuy(main));
            },
            () => OpenShop(main),
            pos: new Vector2(80, 90), size: new Vector2(800, 52 + 36 * System.Math.Min(opts.Count, 14)));
    }

    private static void ShopSell(Main main)
    {
        var st = main.State;
        var opts = new List<string>();
        var ids = new List<string>();
        foreach (var kv in st.Bag)
        {
            var it = main.Db.GetItem(kv.Key);
            if (it == null || it.Price <= 0 || it.Type == "key") continue;
            opts.Add(L.T("shop.sellEntry", it.Name, kv.Value, it.Price / 2));
            ids.Add(it.Id);
        }
        if (opts.Count == 0)
        {
            main.Ui.ShowMessages(new List<string> { L.T("shop.noSellable") }, () => OpenShop(main));
            return;
        }
        main.Ui.ShowMenu(L.T("shop.sell"), opts,
            i =>
            {
                var it = main.Db.GetItem(ids[i]);
                if (it != null && st.RemoveItem(ids[i], 1))
                {
                    st.Gold += it.Price / 2;
                    main.Ui.ShowMessages(new List<string> { L.T("shop.sold", it.Name, it.Price / 2) }, () => ShopSell(main));
                }
                else ShopSell(main);
            },
            () => OpenShop(main),
            pos: new Vector2(600, 90), size: new Vector2(360, 52 + 36 * System.Math.Min(opts.Count, 14)));   // 行几何=MenuPanel 且 14 行封顶（UiLayer MaxRows 同口径）——旧实现不传 size 走默认 360×(52+38n) 无封顶
        }

    // ===== 宿屋 =====
    public static void OpenInn(Main main)
    {
        const int price = 20;
        main.Ui.ShowMenu(L.T("inn.offer", price),
            new List<string> { L.T("surrender.accept"), L.T("surrender.refuse") },
            j =>
            {
                if (j != 0) { OpenFieldMenu(main); return; }
                if (main.State.Gold < price)
                {
                    main.Ui.ShowMessages(new List<string> { L.T("sys.noGold", price) }, () => OpenFieldMenu(main));
                    return;
                }
                main.State.Gold -= price;
                main.State.HealAll();
                main.State.SpPool = main.State.SpMax;
                main.Ui.ShowMessages(new List<string> { L.T("inn.done") }, () => OpenFieldMenu(main));
            },
            () => OpenFieldMenu(main),
            pos: new Vector2(240, 300), size: new Vector2(480, 150));
    }

    // ===== 训练所（E-P1 补原作机制：500 金练至 LV5）=====
    public static void OpenTraining(Main main)
    {
        var st = main.State;
        const int price = 500;
        const int targetLv = 5;
        var eligible = st.Party.Where(g => g.Level < targetLv).ToList();
        if (eligible.Count == 0)
        {
            main.Ui.ShowMessages(new List<string> { L.T("training.full", targetLv) }, () => OpenFieldMenu(main));
            return;
        }
        var names = string.Join("、", eligible.Select(g => L.T("training.eligibleLine", g.Def.Name, g.Level)));
        main.Ui.ShowMenu(L.T("training.toLv", price, targetLv, names),
            new List<string> { L.T("training.go"), L.T("training.leave") },
            j =>
            {
                if (j != 0) { OpenFieldMenu(main); return; }
                if (st.Gold < price)
                {
                    main.Ui.ShowMessages(new List<string> { L.T("training.noGold", price) }, () => OpenFieldMenu(main));
                    return;
                }
                st.Gold -= price;
                int lvUp = TrainPartyToLevel(st, targetLv);
                main.Ui.ShowMessages(new List<string> { L.T("training.doneLv", targetLv, lvUp) }, () => OpenFieldMenu(main));
            },
            () => OpenFieldMenu(main),
            pos: new Vector2(120, 280), size: new Vector2(800, 170));   // 宽 800：待训名单最坏 7 人（含诸葛亮）=708px，旧 480 宽面板标题第二行冲出面板背景、末 8px 削出 960 屏右缘
    }

    /// 练兵核心（纯状态变更，可测）：行军全员练至 targetLv——升级回复至复利上限（E-HP，与 GainPartyExp/ NPC 训练所同口径），
    /// 并刷新军师 SP 池。第 17 轮打磨：SpMax=20+Int/5+Level*2 随等级增长，旧实现只改 Level 不 RecomputeSp，
    /// 场外菜单练级后 SP 上限陈旧到下次任命/读档（NPC 训练所 MapScene.TrainingDialog 第 5 轮已补三件套，此入口同款口径分裂）。
    public static int TrainPartyToLevel(GameState st, int targetLv)
    {
        int lvUp = 0;
        foreach (var g in st.Party)
        {
            while (g.Level < targetLv) { g.Level++; g.Hp = g.MaxHp; lvUp++; }   // E-HP：升级回复至复利上限（原作行为，与 GainPartyExp 同口径）
        }
        st.RecomputeSp();      // 等级变了 SP 上限必须重算（与 MapScene.TrainingDialog（NPC 训练所）同口径）
        st.SpPool = st.SpMax;  // 重算即回满（RecomputeSp 内置同式，显式兜底）
        return lvUp;
    }

    // ===== 编成所 =====
    public static void OpenDepot(Main main)
    {
        var st = main.State;
        var opts = new List<string>();
        for (int i = 0; i < st.Party.Count; i++)
        {
            var g = st.Party[i];
            string tag = i < 5 ? L.T("depot.tagFront") : L.T("depot.tagBackup");
            if (g.Id == st.StrategistId) tag += L.T("depot.tagStrategist");
            opts.Add(tag + L.T("depot.memberLine", g.Def.Name, g.Level));
        }
        foreach (var g in st.Reserve) opts.Add(L.T("depot.tagReserve") + L.T("depot.memberLine", g.Def.Name, g.Level));
        opts.Add(L.T("depot.close"));
        main.Ui.ShowMenu(L.T("depot.title"), opts,
            i =>
            {
                if (i >= st.Party.Count + st.Reserve.Count) { OpenFieldMenu(main); return; }
                if (i < st.Party.Count) DepotMemberMenu(main, i);
                else DepotReserveMenu(main, i - st.Party.Count);
            },
            () => OpenFieldMenu(main),
            pos: new Vector2(80, 90), size: new Vector2(820, 52 + 36 * System.Math.Min(opts.Count, 14)));   // 行几何=MenuPanel（首行 54+行距 36+字高≈42+36n）且 14 行封顶（MaxRows 同口径）——旧 60+30n 系数与 36 行距不符，≥5 个选项时底部行渲染到面板背景之外；与 ShopBuy/OpenEquipSlot 同一公式
    }

    private static void DepotMemberMenu(Main main, int idx)
    {
        var st = main.State;
        var g = st.Party[idx];
        var opts = new List<string> { L.T("depot.out"), L.T("depot.strategist"), L.T("depot.dismiss"), L.T("depot.close") };
        main.Ui.ShowMenu(L.T("depot.titleMember", g.Def.Name), opts,
            i =>
            {
                switch (i)
                {
                    case 0:
                        if (st.MoveToReserve(idx)) main.Ui.ShowMessages(new List<string> { L.T("depot.moved", g.Def.Name) }, () => OpenDepot(main));
                        else main.Ui.ShowMessages(new List<string> { L.T("depot.moveFail") }, () => OpenDepot(main));   // 保底留 1 人：失败不再弹成功
                        break;
                    case 1:
                        if (st.SetStrategist(g.Id)) main.Ui.ShowMessages(new List<string> { L.T("depot.appointed", g.Def.Name) }, () => OpenDepot(main));
                        else main.Ui.ShowMessages(new List<string> { L.T("strategist.notQualified") }, () => OpenDepot(main));   // 智≤武任命→SP 池归零计策全禁的修复
                        break;
                    case 2:
                        bool dismissedP = st.Dismiss(g.Id, out var dMsgP);
                        main.Ui.ShowMessages(new List<string> { dismissedP ? L.T("depot.dismissed", g.Def.Name) : dMsgP ?? L.T("depot.moveFail") }, () => OpenDepot(main));   // 失败不再弹成功（与调动/任命同口径；null 兜底仅理论可达：模态流中成员必在场）
                        break;
                    default: OpenDepot(main); break;
                }
            },
            () => OpenDepot(main),
            pos: new Vector2(300, 200), size: new Vector2(360, 52 + 36 * 4));
    }

    private static void DepotReserveMenu(Main main, int idx)
    {
        var st = main.State;
        var g = st.Reserve[idx];
        main.Ui.ShowMenu(L.T("depot.titleMember", g.Def.Name),
            new List<string> { L.T("depot.in"), L.T("depot.dismiss"), L.T("depot.close") },
            i =>
            {
                switch (i)
                {
                    case 0:
                        if (st.MoveToParty(idx)) main.Ui.ShowMessages(new List<string> { L.T("depot.moved", g.Def.Name) }, () => OpenDepot(main));
                        else main.Ui.ShowMessages(new List<string> { L.T("depot.moveFail") }, () => OpenDepot(main));   // 出战已满 7 人：失败不再弹成功
                        break;
                    case 1:
                        bool dismissedR = st.Dismiss(g.Id, out var dMsgR);
                        main.Ui.ShowMessages(new List<string> { dismissedR ? L.T("depot.dismissed", g.Def.Name) : dMsgR ?? L.T("depot.moveFail") }, () => OpenDepot(main));   // 失败不再弹成功（同行军成员解雇口径）
                        break;
                    default: OpenDepot(main); break;
                }
            },
            () => OpenDepot(main),
            pos: new Vector2(300, 200), size: new Vector2(360, 52 + 36 * 3));
    }
    /// 装备槽更换：列出背包中对应类型的装备。
    public static void OpenEquipSlot(Main main, GeneralState g, string slot)
    {
        var st = main.State;
        var opts = new List<string> { L.T("equip.keep") };
        var ids = new List<string>();
        foreach (var kv in st.Bag)
        {
            var it = main.Db.GetItem(kv.Key);
            if (it == null) continue;
            bool match = slot == "weapon" ? it.Type == "weapon" : slot == "armor" ? it.Type == "armor" : slot == "accessory" ? it.Type == "accessory" : it.Type == "mount";
            if (!match) continue;
            opts.Add(L.T("equip.slotLine", TierLabel(it), it.Name, it.ExclusiveFor.Length > 0 ? L.T("equip.exclusiveMark") : "", kv.Value, it.Desc));
            ids.Add(it.Id);
        }
        main.Ui.ShowMenu(L.T("equip.menu", g.Def.Name), opts,
            i =>
            {
                if (i == 0) { OpenStatus(main); return; }
                var err = st.Equip(main.Db, g, slot, ids[i - 1]);
                var it = main.Db.GetItem(ids[i - 1]);
                main.Ui.ShowMessages(new List<string> { err == null ? L.T("equip.done", g.Def.Name, it?.Name ?? "") : L.T(err) }, () => OpenStatus(main));
            },
            () => OpenStatus(main),
            pos: new Vector2(300, 110), size: new Vector2(560, 52 + 36 * System.Math.Min(opts.Count, 14)));
    }

    /// E4 品级色标（T1 凡/T2 良/T3 精/T4 绝/T5 神——纯文本前缀，ShowMenu 无色文字用符号标识）。
    private static string TierLabel(ItemDef it) => it.Tier is >= 2 and <= 5 ? L.T("tier." + it.Tier) : "";

    /// 神行符：传送至已到访城镇。
    public static void OpenTeleport(Main main)
    {
        var st = main.State;
        var opts = new List<string>();
        var targets = new List<(string Map, int X, int Y)>();
        foreach (var tid in st.VisitedTowns)
        {
            var map = main.Db.GetMap(tid);
            if (map == null || map.IsWorld || map.Exits.Count == 0) continue;
            if (tid == st.Map) continue;   // 第 13 轮打磨：排除当前所在城镇——自传送=白耗一张神行符只移动到本城出口格（传送门语义无意义）
            var e = map.Exits[0];
            opts.Add(map.Name);
            targets.Add((tid, e.X, e.Y));   // 落点=本图出口格（城门）：此前误用 e.ToX/ToY（目的图坐标）→ 徐州落石墙、仙人居/山洞越界全封锁
        }
        if (opts.Count == 0)
        {
            main.Ui.ShowMessages(new List<string> { L.T("teleport.none") }, () => OpenBag(main));
            return;
        }
        main.Ui.ShowMenu(L.T("teleport.title"), opts,
            i =>
            {
                if (!st.RemoveItem("shenXingFu", 1)) { main.Ui.ShowMessages(new List<string> { L.T("sys.noItem") }, () => OpenBag(main)); return; }
                var t = targets[i];
                Main.I.EnterMap(t.Map, t.X, t.Y);
            },
            () => OpenBag(main),
            pos: new Vector2(320, 130), size: new Vector2(340, 52 + 36 * System.Math.Min(opts.Count, 14)));   // 14 行封顶与 MenuPanel MaxRows 同口径（城镇数现状 10 不触顶，公式对齐 UiLayer 不变量声明）
    }
}
