using System;
using System.Collections.Generic;
using System.Linq;
using Tstd.Core;

namespace Tstd.Systems;

/// <summary>
/// 地图 POI 精修域逻辑（G4·POI 文本/数值直接改）：
/// 取光标格 POI → 生成字段检查器（字段表+读写闭包·直接改动清单内对象·无需回写）；
/// NPC：名/职/对话两段/赠金/赠粮；宝箱：模式(给金/给物)/赠金/绑定装备/台词；
/// 固定战：战名/可逃/敌将 Id 串/赏金/台词；告示：台词/Flag（Flag 改动影响一次性语义·有提示）。
/// 与 UI 分离可 selftest；UI=Ui/PoiEditUi。
/// </summary>
public static class MapPoiDetailOps
{
    /// 字段读写闭包包（Get/Adjust/SetText 直接作用于活对象）。
    public readonly record struct Accessor(FaceParamOps.Field Field, Func<string> Get, Action<int> Adj, Action<string> SetText);

    public readonly record struct Detail(MapPoiOps.PoiKind Kind, string Title, List<Accessor> Fields, int X, int Y);

    private static readonly string[] NpcRoles = { "plain", "shop", "itemShop", "inn", "pub", "depot", "office", "palace" };
    private static readonly string[] RoleLabels = { "平民", "武器铺", "道具铺", "客栈", "酒馆", "仓库", "役所", "府衙" };
    private static readonly string[] ChestModes = { "给金", "给物" };
    private static readonly string[] BoolLabels = { "否", "是" };

    /// 取光标格 POI 的检查器（无 POI 返回 null）。
    public static Detail? Get(Tstd.Core.MapDef m, Tstd.Core.Data db, int x, int y)
    {
        var npc = m.Npcs.FirstOrDefault(n => n.X == x && n.Y == y);
        if (npc != null)
        {
            var fields = new List<Accessor>
            {
                new(new("Name",  "姓名",   FaceParamOps.Kind.Text, 0, 0, 0, Array.Empty<string>()), () => npc.Name, _ => { }, v => npc.Name = v),
                new(new("Role",  "职司",   FaceParamOps.Kind.Enum, 0, NpcRoles.Length - 1, 1, RoleLabels),
                    () => Array.IndexOf(NpcRoles, npc.Role).ToString(),
                    d => { int i = Array.IndexOf(NpcRoles, npc.Role); npc.Role = NpcRoles[(i + d + NpcRoles.Length) % NpcRoles.Length]; },
                    _ => { }),
                new(new("Dialog", "对话·首句", FaceParamOps.Kind.Text, 0, 0, 0, Array.Empty<string>()), () => npc.Dialog.Count > 0 ? npc.Dialog[0] : "", _ => { }, v => { if (npc.Dialog.Count > 0) npc.Dialog[0] = v; else npc.Dialog.Add(v); }),
                new(new("Dialog", "对话·次句", FaceParamOps.Kind.Text, 0, 0, 0, Array.Empty<string>()), () => npc.Dialog.Count > 1 ? npc.Dialog[1] : "", _ => { }, v => { if (npc.Dialog.Count > 1) npc.Dialog[1] = v; else npc.Dialog.Add(v); }),
                new(new("GiveGold", "赠金", FaceParamOps.Kind.Int, 0, 9999, 50, Array.Empty<string>()), () => npc.GiveGold.ToString(), d => npc.GiveGold = Math.Clamp(npc.GiveGold + d * 50, 0, 9999), _ => { }),
                new(new("GiveProvisions", "赠粮", FaceParamOps.Kind.Int, 0, 999, 10, Array.Empty<string>()), () => npc.GiveProvisions.ToString(), d => npc.GiveProvisions = Math.Clamp(npc.GiveProvisions + d * 10, 0, 999), _ => { }),
            };
            return new Detail(MapPoiOps.PoiKind.Npc, "NPC「" + npc.Name + "」", fields, x, y);
        }
        var trg = m.Triggers.FirstOrDefault(t => t.X == x && t.Y == y);
        if (trg == null) return null;
        if (trg.Battle != null)
        {
            var fields = new List<Accessor>
            {
                new(new("Name",  "战名",   FaceParamOps.Kind.Text, 0, 0, 0, Array.Empty<string>()), () => trg.Battle.Name, _ => { }, v => trg.Battle.Name = v),
                new(new("CanFlee", "可撤退", FaceParamOps.Kind.Bool, 0, 1, 1, BoolLabels), () => trg.Battle.CanFlee ? "1" : "0", d => trg.Battle.CanFlee = !trg.Battle.CanFlee, _ => { }),
                new(new("Enemies", "敌将 Id 串（逗号分隔）", FaceParamOps.Kind.Text, 0, 0, 0, Array.Empty<string>()), () => string.Join(",", trg.Battle.Enemies), _ => { }, v => trg.Battle.Enemies = v.Split(',', System.StringSplitOptions.RemoveEmptyEntries).Select(s2 => s2.Trim()).Where(s2 => s2.Length > 0).ToList()),
                new(new("GiveGold", "赏金", FaceParamOps.Kind.Int, 0, 99999, 100, Array.Empty<string>()), () => trg.GiveGold.ToString(), d => trg.GiveGold = Math.Clamp(trg.GiveGold + d * 100, 0, 99999), _ => { }),
                new(new("Before", "战前台词", FaceParamOps.Kind.Text, 0, 0, 0, Array.Empty<string>()), () => trg.Before.Count > 0 ? trg.Before[0] : "", _ => { }, v => { if (trg.Before.Count > 0) trg.Before[0] = v; else trg.Before.Add(v); }),
            };
            return new Detail(MapPoiOps.PoiKind.Battle, "固定战「" + trg.Battle.Name + "」", fields, x, y);
        }
        bool chest = trg.GiveItems != null || trg.GiveGold > 0;
        if (chest)
        {
            var genItems = db.Items.Values.Where(i => i.Id.StartsWith("gen_", System.StringComparison.Ordinal)).OrderBy(i => i.Id).Take(9).ToList();
            var itemLabels = genItems.Select(i => i.Name + "［" + i.Id + "］").ToList();
            if (itemLabels.Count == 0) itemLabels.Add("（无生成装备）");
            var fields = new List<Accessor>
            {
                new(new("Mode",  "模式",   FaceParamOps.Kind.Enum, 0, 1, 1, ChestModes),
                    () => trg.GiveItems != null ? "1" : "0",
                    d => { bool toItem = trg.GiveItems == null ? d > 0 : d < 0; if (toItem) { var gi = db.Items.Values.FirstOrDefault(i => i.Id.StartsWith("gen_wp_")) ?? db.Items.Values.FirstOrDefault(i => i.Id.StartsWith("gen_")); trg.GiveItems = gi != null ? new List<string> { gi.Id + ":1" } : null; trg.GiveGold = 0; } else { trg.GiveItems = null; trg.GiveGold = 200; } },
                    _ => { }),
                new(new("GiveGold", "赠金（给物模式无效）", FaceParamOps.Kind.Int, 0, 99999, 100, Array.Empty<string>()), () => trg.GiveGold.ToString(), d => { if (trg.GiveItems == null) trg.GiveGold = Math.Clamp(trg.GiveGold + d * 100, 0, 99999); }, _ => { }),
                new(new("Item",  "绑定装备", FaceParamOps.Kind.Enum, 0, System.Math.Max(0, genItems.Count - 1), 1, itemLabels.ToArray()),
                    () => { var cur = trg.GiveItems != null && trg.GiveItems.Count > 0 ? trg.GiveItems[0].Split(':')[0] : ""; int idx = genItems.FindIndex(i => i.Id == cur); return (idx < 0 ? 0 : idx).ToString(); },
                    d => { if (genItems.Count == 0) return; int cur = genItems.FindIndex(i => i.Id == (trg.GiveItems != null && trg.GiveItems.Count > 0 ? trg.GiveItems[0].Split(':')[0] : "")); if (cur < 0) cur = 0; int nx = (cur + d + genItems.Count) % genItems.Count; trg.GiveItems = new List<string> { genItems[nx].Id + ":1" }; trg.GiveGold = 0; },
                    _ => { }),
                new(new("Before", "开匣台词", FaceParamOps.Kind.Text, 0, 0, 0, Array.Empty<string>()), () => trg.Before.Count > 0 ? trg.Before[0] : "", _ => { }, v => { if (trg.Before.Count > 0) trg.Before[0] = v; else trg.Before.Add(v); }),
            };
            return new Detail(MapPoiOps.PoiKind.Chest, "宝箱", fields, x, y);
        }
        var notice = new List<Accessor>
        {
            new(new("Before", "告示文字", FaceParamOps.Kind.Text, 0, 0, 0, Array.Empty<string>()), () => trg.Before.Count > 0 ? trg.Before[0] : "", _ => { }, v => { if (trg.Before.Count > 0) trg.Before[0] = v; else trg.Before.Add(v); }),
            new(new("Flag", "完成旗标（影响一次性）", FaceParamOps.Kind.Text, 0, 0, 0, Array.Empty<string>()), () => trg.Flag, _ => { }, v => trg.Flag = v),
        };
        return new Detail(MapPoiOps.PoiKind.Notice, "告示牌", notice, x, y);
    }
}
