using System;
using System.Collections.Generic;
using System.Linq;

namespace Tstd.Systems;

/// <summary>
/// 地图 POI 编辑器域逻辑（G4·NPC/宝箱/固定战/告示 四处放置）：
/// 一格一 POI（放置前清同格）；POI 必须落在可走格（NPC 要能走到·箱子要能开）；
/// 触发器 Flag 自动取 <地图Id>_t<序号>（一次性依据·防重名）。
/// 遇敌（EncounterDef 按瓦片字符触发·无坐标）不适用逐格放置，另立节点。
/// </summary>
public static class MapPoiOps
{
    public enum PoiKind { Npc, Chest, Battle, Notice }

    public readonly record struct PoiDef(PoiKind Kind, string Label, string Color, string Hint);

    public static readonly PoiDef[] PoiPalette =
    {
        new(PoiKind.Npc,    "NPC（有名有姓）",   "#3AA6A6", "角色/对话"),
        new(PoiKind.Chest,  "宝箱（给物/金）",   "#D8A020", "触发器"),
        new(PoiKind.Battle, "固定战（敌将）",    "#C03030", "触发器"),
        new(PoiKind.Notice, "告示牌（只言）",    "#7878C8", "触发器"),
    };

    // NPC 名池/对白池（生成默认值·之后可由用户改——文本精修另立节点）
    private static readonly string[] NpcNames = { "游方商人", "邑中长老", "江湖术士", "守窟兵丁", "采药童子", "云游僧", "酒肆伙计", "驿使" };
    private static readonly string[] NpcRoles = { "plain", "plain", "plain", "shop", "inn" };
    private static readonly string[][] NpcDialogs =
    {
        new[]{ "此去山路崎岖，客官小心则个。", "若有缘，他处再会。" },
        new[]{ "老朽在此候了三十年哟。", "窟中夜有异响，莫近西廊。" },
        new[]{ "天机不可尽泄——喏，这包丹药你且拿去。", "（获得回魂丹×1）" },
    };

    /// 该格当前 POI 类型（无=null）。
    public static PoiKind? PoiAt(Tstd.Core.MapDef m, int x, int y)
    {
        if (m.Npcs.Any(n => n.X == x && n.Y == y)) return PoiKind.Npc;
        foreach (var t in m.Triggers)
            if (t.X == x && t.Y == y)
                return t.Battle != null ? PoiKind.Battle : (t.GiveItems != null || t.GiveGold > 0) ? PoiKind.Chest : PoiKind.Notice;
        return null;
    }

    public static int Count(Tstd.Core.MapDef m)
    {
        var pts = new HashSet<(int, int)>(m.Npcs.Select(n => (n.X, n.Y)));
        pts.UnionWith(m.Triggers.Select(t => (t.X, t.Y)));
        return pts.Count;
    }

    /// 放 POI（成功返回描述；失败返回 null·原因见 out）。
    public static string? Place(Tstd.Core.MapDef m, Tstd.Core.Data db, PoiKind kind, int x, int y, out string? fail)
    {
        fail = null;
        if (x < 0 || y < 0 || x >= m.W || y >= m.H) { fail = "越界"; return null; }
        if (!Tstd.Core.Data.Walkable(m, MapEditOps.At(m, x, y))) { fail = "该格不可走（墙/水面/装置）"; return null; }
        ClearAt(m, x, y);
        switch (kind)
        {
            case PoiKind.Npc:
                int seed = (x * 31 + y * 17 + m.Id.GetHashCode()) & 0x7fffffff;
                var r = new Random(seed);
                string nm = NpcNames[r.Next(NpcNames.Length)];
                m.Npcs.Add(new Tstd.Core.NpcDef
                {
                    X = x, Y = y,
                    Name = nm,
                    Role = NpcRoles[r.Next(NpcRoles.Length)],
                    Dialog = new List<string>(NpcDialogs[r.Next(NpcDialogs.Length)]),
                });
                return "NPC「" + nm + "」";
            case PoiKind.Chest:
                var items = new List<string>();
                // 引用首个生成装备（有则给物·无则给金 200）
                var first = db.Items.Values.FirstOrDefault(i => i.Id.StartsWith("gen_wp_"));
                if (first != null) items.Add(first.Id + ":1");
                m.Triggers.Add(new Tstd.Core.TriggerDef
                {
                    X = x, Y = y,
                    Flag = NextFlag(m),
                    Before = new List<string> { "启匣之瞬，宝光流溢——" },
                    GiveGold = first != null ? 0 : 200,
                    GiveItems = items.Count > 0 ? items : null,
                });
                return first != null ? "宝箱（" + first.Name + "）" : "宝箱（金 200）";
            case PoiKind.Battle:
                var foe = PickEnemy(db);
                if (foe == null) { ClearAt(m, x, y); fail = "敌池为空（原版无低阶敌将？）"; return null; }
                m.Triggers.Add(new Tstd.Core.TriggerDef
                {
                    X = x, Y = y,
                    Flag = NextFlag(m),
                    Before = new List<string> { "窟中杀机四伏——" },
                    Battle = new Tstd.Core.BattleInfo { Name = "伏兵战", Enemies = new List<string> { foe }, CanFlee = true },
                    GiveGold = 300,
                });
                return "固定战（" + foe + "）";
            default:
                m.Triggers.Add(new Tstd.Core.TriggerDef
                {
                    X = x, Y = y,
                    Flag = NextFlag(m),
                    Before = new List<string> { "（壁上刻铭：擅入者，慎之。）" },
                });
                return "告示牌";
        }
    }

    private static string PickEnemy(Tstd.Core.Data db)
    {
        // 低阶敌将（HP≤300·按 Id 序取首个·确定性）
        return db.Generals.Values.Where(g => g.Enemy && g.Hp <= 300).OrderBy(g => g.Id).Select(g => g.Id).FirstOrDefault() ?? "";
    }

    private static string NextFlag(Tstd.Core.MapDef m)
    {
        int n = m.Triggers.Count(t => t.Flag.StartsWith(m.Id + "_t", System.StringComparison.Ordinal)) + 1;
        return m.Id + "_t" + n.ToString("D2");
    }

    /// 清掉该格全部 POI（返回清除数量）。
    public static int ClearAt(Tstd.Core.MapDef m, int x, int y)
    {
        int n = m.Npcs.RemoveAll(p => p.X == x && p.Y == y);
        n += m.Triggers.RemoveAll(t => t.X == x && t.Y == y);
        return n;
    }

    /// 校验：每格至多 1 POI·POI 在界内（可走性在放置时已卡·此处兜底坏数据）。
    public static string Validate(Tstd.Core.MapDef m)
    {
        var seen = new HashSet<(int, int)>();
        foreach (var n in m.Npcs)
        {
            if (!seen.Add((n.X, n.Y))) return "NPC 坐标重复 (" + n.X + "," + n.Y + ")";
            if (n.X < 0 || n.Y < 0 || n.X >= m.W || n.Y >= m.H) return "NPC 越界 (" + n.X + "," + n.Y + ")";
            if (n.Name.Length == 0) return "NPC 名为空 (" + n.X + "," + n.Y + ")";
        }
        foreach (var t in m.Triggers)
        {
            if (!seen.Add((t.X, t.Y))) return "触发器坐标重复 (" + t.X + "," + t.Y + ")";
            if (t.X < 0 || t.Y < 0 || t.X >= m.W || t.Y >= m.H) return "触发器越界 (" + t.X + "," + t.Y + ")";
            if (t.Battle != null && (t.Battle.Enemies == null || t.Battle.Enemies.Count == 0)) return "固定战无敌将 (" + t.X + "," + t.Y + ")";
        }
        return "";
    }
}
