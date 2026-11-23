using System.Collections.Generic;
using System.Linq;
using Tstd.Core;

namespace Tstd.Systems;

/// <summary>
/// G2 运行时接入：把生成秘境的入口注入世界图（只改 Db 内存对象，不动原版数据文件——原版数据级复刻红线）。
/// </summary>
public static class GenRuntime
{
    /// <summary>
    /// 对 gen.Maps 每张秘境：world 图加一条 ExitDef + 一座指路石碑 NPC。幂等（已注入的 ToMap 跳过）。
    /// 返回日志行列表。worldMapId 图不存在→返回含 "err world 缺失" 的单行列表。
    /// </summary>
    public static List<string> InjectRealmEntries(Data db, GenManager gen, string worldMapId = "world1")
    {
        var world = db.GetMap(worldMapId);
        if (world == null)
            return new List<string> { "err world 缺失: " + worldMapId };

        var log = new List<string>();
        var used = new List<(int X, int Y)>();   // 本次运行已选格（入口格∪石碑格）：格间距/占位约束用

        foreach (var m in gen.Maps)
        {

            // G4：城镇图不立秘境石碑（入口由 InjectTownEntries 注入）→ 跳过
            if (m.Id.StartsWith("gen_tw_", System.StringComparison.Ordinal))
            {
                log.Add("skip town " + m.Id);
                continue;
            }

            // 幂等：该秘境在世界图上已有出口（重复注入同一 ToMap）→ 跳过
            if (world.Exits.Any(e => e.ToMap == m.Id))
            {
                log.Add("skip dup " + m.Id);
                continue;
            }

            // 秘境自身无出口 → 无法落点，跳过
            if (m.Exits.Count == 0)
            {
                log.Add("skip no-exit " + m.Id);
                continue;
            }

            // 落点 = 秘境 Exits[0] 自身格（X,Y）：玩家从世界图出口格传入后落在秘境的出口格上，
            // MapScene 的 _exitLock = IsExitTile(spawn) 即刻生效防瞬时回弹（与城↔世界口径一致）。
            int landX = m.Exits[0].X, landY = m.Exits[0].Y;

            // 选世界图入口格：从 (2,2) 起行优先扫描，取第一个满足全部条件的格子：
            // a) 可走；b) 与 world 既有 Exits/Npcs/Triggers 曼哈顿距离 ≥3；c) 与本次已选格曼哈顿距离 ≥3。
            int ex = -1, ey = -1;
            for (int y = 2; y < world.H && ex < 0 && y < world.Tiles.Count; y++)
            {
                string row = world.Tiles[y];
                for (int x = 2; x < world.W && x < row.Length; x++)
                {
                    if (!Data.Walkable(world, row[x])) continue;
                    if (!FarFromExisting(world, x, y)) continue;
                    if (used.Any(u => Dist(u.X, u.Y, x, y) < 3)) continue;
                    ex = x; ey = y;
                    break;
                }
            }
            if (ex < 0)
            {
                log.Add("skip no-tile " + m.Id);
                continue;
            }
            used.Add((ex, ey));

            world.Exits.Add(new ExitDef { X = ex, Y = ey, ToMap = m.Id, ToX = landX, ToY = landY });

            // 指路石碑：入口格 4 邻（上下左右）找第一个可走、不与 world 既有 Exits/Npcs/Triggers
            // 及本次已用格冲突的格子；找不到则省略石碑（日志标注 npc=none）。
            int nx = -1, ny = -1;
            foreach (var (dx, dy) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })   // 上/下/左/右
            {
                int cx = ex + dx, cy = ey + dy;
                if (cx < 0 || cy < 0 || cy >= world.Tiles.Count || cx >= world.Tiles[cy].Length) continue;
                if (!Data.Walkable(world, world.Tiles[cy][cx])) continue;
                if (OccupiedByExisting(world, cx, cy)) continue;
                if (used.Any(u => u.X == cx && u.Y == cy)) continue;
                nx = cx; ny = cy;
                break;
            }
            if (nx >= 0)
            {
                world.Npcs.Add(new NpcDef
                {
                    X = nx,
                    Y = ny,
                    Name = "秘境石碑",
                    Role = "plain",
                    Dialog = new List<string>
                    {
                        "石碑：此地暗通『" + m.Name + "』，传闻深处藏有异宝与豪杰。",
                        "石碑：（踏上前方的空地便可进入。）",
                    }
                });
                used.Add((nx, ny));
            }

            log.Add("realm " + m.Id + " entry @" + worldMapId + " (" + ex + "," + ey + ") npc="
                    + (nx >= 0 ? nx + "," + ny : "none"));
        }

        return log;
    }

    private static int Dist(int x1, int y1, int x2, int y2) =>
        System.Math.Abs(x1 - x2) + System.Math.Abs(y1 - y2);

    /// 与 world 既有 Exits/Npcs/Triggers 全部元素曼哈顿距离 ≥3。
    private static bool FarFromExisting(MapDef world, int x, int y)
    {
        foreach (var e in world.Exits) if (Dist(e.X, e.Y, x, y) < 3) return false;
        foreach (var n in world.Npcs) if (Dist(n.X, n.Y, x, y) < 3) return false;
        foreach (var t in world.Triggers) if (Dist(t.X, t.Y, x, y) < 3) return false;
        return true;
    }

    /// 格子与 world 既有 Exits/Npcs/Triggers 任一元素同格。
    private static bool OccupiedByExisting(MapDef world, int x, int y)
    {
        foreach (var e in world.Exits) if (e.X == x && e.Y == y) return true;
        foreach (var n in world.Npcs) if (n.X == x && n.Y == y) return true;
        foreach (var t in world.Triggers) if (t.X == x && t.Y == y) return true;
        return false;
    }

    /// <summary>
    /// 天工阁掌柜注入（G3）：徐州城宫殿旁一格。幂等（本图已有 Role=workshop 的 NPC 则跳过）。
    /// 只改 Db 内存对象，不动原版数据文件（原版数据级复刻红线）。返回日志行。
    /// </summary>
    public static string InjectWorkshopNpc(Data db, string mapId = "xuzhou")
    {
        var map = db.GetMap(mapId);
        if (map == null)
            return "err 缺图 " + mapId;

        // 幂等：本图已有天工阁掌柜（Role=workshop）→ 跳过
        if (map.Npcs.Any(n => n.Role == "workshop"))
            return "skip dup workshop";

        // 落点：自 (9,3)（宫殿东侧）起行优先扫描，取第一个空位。条件与 InjectRealmEntries 同款：
        // a) 可走（Data.Walkable：城内可走集只有 ".D"）；b) 不与既有 Npcs/Exits/Triggers 同格；
        // c) 与既有 POI 曼哈顿距离 ≥2（掌柜单点 NPC，间距口径较石碑 ≥3 放宽）。
        int px = -1, py = -1;
        for (int y = 3; y < map.H && px < 0 && y < map.Tiles.Count; y++)
        {
            string row = map.Tiles[y];
            for (int x = (y == 3 ? 9 : 0); x < map.W && x < row.Length; x++)
            {
                if (!Data.Walkable(map, row[x])) continue;
                if (OccupiedByExisting(map, x, y)) continue;
                if (!FarFromExistingMin(map, x, y, 2)) continue;
                px = x; py = y;
                break;
            }
        }
        if (px < 0)
            return "skip no-tile workshop";

        map.Npcs.Add(new NpcDef
        {
            X = px,
            Y = py,
            Name = "天工阁掌柜",
            Role = "workshop",
            Dialog = new List<string>
            {
                "掌柜：客官可是要召募豪杰、锻造神兵？",
                "掌柜：小店天工阁，万相皆可造。（对话即入）",
            }
        });
        return "workshop npc @" + mapId + " (" + px + "," + py + ")";
    }

    /// 天工阁落点用：与既有 Exits/Npcs/Triggers 全部元素曼哈顿距离 ≥ minDist。
    /// （InjectRealmEntries 的 FarFromExisting 固定 ≥3；不动已有方法，另立参距版。）
    private static bool FarFromExistingMin(MapDef map, int x, int y, int minDist)
    {
        foreach (var e in map.Exits) if (Dist(e.X, e.Y, x, y) < minDist) return false;
        foreach (var n in map.Npcs) if (Dist(n.X, n.Y, x, y) < minDist) return false;
        foreach (var t in map.Triggers) if (Dist(t.X, t.Y, x, y) < minDist) return false;
        return true;
    }
    /// <summary>
    /// G4：城镇入口注入（世界图出口+官府路牌；幂等；落点=城镇自身南门格）。
    /// 对 gen.Maps 中 Id 前缀 gen_tw_ 的每张城镇：world 图加一条 ExitDef（落点=城镇 Exits[0] 自身格）
    /// + 一座“官府路牌”NPC。幂等（该城镇在世界图已有出口 → 跳过）；入口格扫描与
    /// InjectRealmEntries 同款（可走 + 既有 POI 曼哈顿 ≥3 + 本次已选格 ≥3）。
    /// 返回日志行列表。worldMapId 图不存在 → 返回含 "err world 缺失" 的单行列表。
    /// </summary>
    public static List<string> InjectTownEntries(Data db, GenManager gen, string worldMapId = "world1")
    {
        var world = db.GetMap(worldMapId);
        if (world == null)
            return new List<string> { "err world 缺失: " + worldMapId };

        var log = new List<string>();
        var used = new List<(int X, int Y)>();   // 本次运行已选格（入口格∪路牌格）：格间距/占位约束用

        foreach (var m in gen.Maps)
        {
            // 只处理生成城镇（秘境入口走 InjectRealmEntries）
            if (!m.Id.StartsWith("gen_tw_", System.StringComparison.Ordinal))
                continue;

            // 幂等：该城镇在世界图上已有出口（重复注入同一 ToMap）→ 跳过
            if (world.Exits.Any(e => e.ToMap == m.Id))
            {
                log.Add("skip dup " + m.Id);
                continue;
            }

            // 城镇自身无南门出口 → 无法落点，跳过
            if (m.Exits.Count == 0)
            {
                log.Add("skip no-exit " + m.Id);
                continue;
            }

            // 落点 = 城镇南门格（Exits[0] 自身格）：与城↔世界口径一致，防瞬时回弹
            int landX = m.Exits[0].X, landY = m.Exits[0].Y;

            // 选世界图入口格：从 (2,2) 起行优先扫描，条件同 InjectRealmEntries：
            // a) 可走；b) 与 world 既有 Exits/Npcs/Triggers 曼哈顿距离 ≥3；c) 与本次已选格 ≥3。
            int ex = -1, ey = -1;
            for (int y = 2; y < world.H && ex < 0 && y < world.Tiles.Count; y++)
            {
                string row = world.Tiles[y];
                for (int x = 2; x < world.W && x < row.Length; x++)
                {
                    if (!Data.Walkable(world, row[x])) continue;
                    if (!FarFromExisting(world, x, y)) continue;
                    if (used.Any(u => Dist(u.X, u.Y, x, y) < 3)) continue;
                    ex = x; ey = y;
                    break;
                }
            }
            if (ex < 0)
            {
                log.Add("skip no-tile " + m.Id);
                continue;
            }
            used.Add((ex, ey));

            world.Exits.Add(new ExitDef { X = ex, Y = ey, ToMap = m.Id, ToX = landX, ToY = landY });

            // 官府路牌：入口格 4 邻找空位（同 InjectRealmEntries 石碑口径）；找不到则省略（日志 npc=none）
            int nx = -1, ny = -1;
            foreach (var (dx, dy) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })   // 上/下/左/右
            {
                int cx = ex + dx, cy = ey + dy;
                if (cx < 0 || cy < 0 || cy >= world.Tiles.Count || cx >= world.Tiles[cy].Length) continue;
                if (!Data.Walkable(world, world.Tiles[cy][cx])) continue;
                if (OccupiedByExisting(world, cx, cy)) continue;
                if (used.Any(u => u.X == cx && u.Y == cy)) continue;
                nx = cx; ny = cy;
                break;
            }
            if (nx >= 0)
            {
                world.Npcs.Add(new NpcDef
                {
                    X = nx,
                    Y = ny,
                    Name = "官府路牌",
                    Role = "plain",
                    Dialog = new List<string>
                    {
                        "路牌：沿此道可至『" + m.Name + "』。",
                        "路牌：（踏入前方空地即可前往。）",
                    }
                });
                used.Add((nx, ny));
            }

            log.Add("town " + m.Id + " entry @" + worldMapId + " (" + ex + "," + ey + ") npc="
                    + (nx >= 0 ? nx + "," + ny : "none"));
        }

        return log;
    }
}
