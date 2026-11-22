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
}
