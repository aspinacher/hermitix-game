using System.Collections.Generic;
using System.Linq;
using Tstd.Core;

namespace Tstd.Systems;

/// <summary>
/// G2 秘境/洞窟地图生成器（v1 洞窟型）。
/// 产出 MapDef：'#' 墙 '.' 地 'r' 灯 'W' 井 + 房间/L 形走廊；
/// 内容物=宝箱触发器（引用生成装备）+守卫战+Boss 战（引用原版敌将∪生成敌将）+NPC。
/// 口径对齐：非世界图可走集=".D"（Data.Walkable）；洞窟不用 Encounters
/// （MapScene 仅世界图触发，原版 cave1 同口径）；出口落回世界图可走格。
/// 确定性：全部随机走传入 GenRng；不可连通抛 GenException 由调用方换子种子重试。
/// </summary>
public static class MapGen
{
    public class GenException : System.Exception
    {
        public GenException(string msg) : base(msg) { }
    }

    public class Options
    {
        public int MaxRooms { get; set; } = 8;
        public int Difficulty { get; set; } = 1;      // 1~3：敌池 HP 上限 300/450/600
        public string ReturnMap { get; set; } = "world1";
        public List<string> ChestItemIds { get; set; } = new();   // 生成装备 Id（GiveItems 引用）
        public List<string> ExtraEnemyIds { get; set; } = new();  // 生成敌将 Id（优先作 Boss）
        public string AllyRewardId { get; set; } = "";   // 生成我方将 Id：Boss 战胜利后经 TriggerDef.JoinIds 入队（MapScene.ApplyGains）
    }

    private struct Room
    {
        public int X, Y, W, H;
        public int CX => X + W / 2;
        public int CY => Y + H / 2;
        public bool Intersects(Room o, int gap)
        {
            return X - gap < o.X + o.W && o.X - gap < X + W
                && Y - gap < o.Y + o.H && o.Y - gap < Y + H;
        }
    }

    /// 生成秘境地图。失败（房间放不下/不连通/落点无）抛 GenException。
    public static MapDef Create(GenRng rng, string id, string name, Options opt, Data db)
    {
        int W = 52, H = 40;
        var grid = new char[W, H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                grid[x, y] = '#';

        // 1) 房间布置（1 格间隔防贴脸）
        var rooms = new List<Room>();
        for (int attempt = 0; attempt < 80 && rooms.Count < opt.MaxRooms; attempt++)
        {
            var r = new Room
            {
                W = rng.Range(5, 9),
                H = rng.Range(4, 7),
                X = rng.Range(1, W - 10),
                Y = rng.Range(1, H - 8),
            };
            if (r.X + r.W >= W - 1 || r.Y + r.H >= H - 1) continue;
            bool clash = rooms.Any(o => r.Intersects(o, 1));
            if (clash) continue;
            rooms.Add(r);
        }
        if (rooms.Count < 4) throw new GenException("房间数量不足: " + rooms.Count);

        // 2) 雕房间地面
        foreach (var r in rooms)
            for (int y = r.Y; y < r.Y + r.H; y++)
                for (int x = r.X; x < r.X + r.W; x++)
                    grid[x, y] = '.';

        // 3) L 形走廊：按布置序连 i-1→i，再补一条环回走廊（60%）
        void CarveH(int x1, int x2, int y)
        {
            for (int x = System.Math.Min(x1, x2); x <= System.Math.Max(x1, x2); x++) grid[x, y] = '.';
        }
        void CarveV(int y1, int y2, int x)
        {
            for (int y = System.Math.Min(y1, y2); y <= System.Math.Max(y1, y2); y++) grid[x, y] = '.';
        }
        for (int i = 1; i < rooms.Count; i++)
        {
            var a = rooms[i - 1]; var b = rooms[i];
            if (rng.Chance(50)) { CarveH(a.CX, b.CX, a.CY); CarveV(a.CY, b.CY, b.CX); }
            else { CarveV(a.CY, b.CY, a.CX); CarveH(a.CX, b.CX, b.CY); }
        }
        if (rooms.Count >= 5 && rng.Chance(60))
        {
            var a = rooms[0]; var b = rooms[rng.Range(2, rooms.Count - 1)];
            if (rng.Chance(50)) { CarveH(a.CX, b.CX, a.CY); CarveV(a.CY, b.CY, b.CX); }
            else { CarveV(a.CY, b.CY, a.CX); CarveH(a.CX, b.CX, b.CY); }
        }

        // 4) 出口（入口房中心）+ 回落世界图可走格
        var entrance = rooms[0];
        var exit = new ExitDef { X = entrance.CX, Y = entrance.CY, ToMap = opt.ReturnMap, ToX = 0, ToY = 0 };
        var ret = db.GetMap(opt.ReturnMap);
        if (ret == null) throw new GenException("回落地图不存在: " + opt.ReturnMap);
        bool found = false;
        for (int ring = 0; ring < System.Math.Max(ret.W, ret.H) && !found; ring++)
        {
            for (int dy = -ring; dy <= ring && !found; dy++)
                for (int dx = -ring; dx <= ring && !found; dx++)
                {
                    int lx = ret.W / 2 + dx, ly = ret.H / 2 + dy;
                    if (lx < 0 || ly < 0 || lx >= ret.W || ly >= ret.Tiles.Count) continue;
                    if (Data.Walkable(ret, ret.Tiles[ly][lx]))
                    {
                        exit.ToX = lx; exit.ToY = ly; found = true;
                    }
                }
        }
        if (!found) throw new GenException("回落地图无可走落点: " + opt.ReturnMap);

        // 5) POI 占用表（格子不可复用）
        var used = new HashSet<string> { exit.X + "," + exit.Y };
        bool Take(int x, int y)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return false;
            if (grid[x, y] != '.') return false;
            return used.Add(x + "," + y);
        }

        // 6) Boss 房=离入口最远房间；敌池=原版低阶敌将（HP 带）∪生成敌将
        var bossRoom = rooms.OrderByDescending(r => (r.CX - entrance.CX) * (r.CX - entrance.CX) + (r.CY - entrance.CY) * (r.CY - entrance.CY)).First();
        int hpCap = opt.Difficulty switch { 3 => 600, 2 => 450, _ => 300 };
        var pool = db.Generals.Values.Where(g => g.Enemy && g.Hp <= hpCap).OrderBy(g => g.Id).Select(g => g.Id).ToList();
        if (pool.Count == 0) throw new GenException("敌池为空（HP<=" + hpCap + "）");
        string minion = pool[0];
        string boss = opt.ExtraEnemyIds.Count > 0 ? opt.ExtraEnemyIds[0] : pool.OrderByDescending(pid => db.GetGeneral(pid)!.Hp).First();

        var triggers = new List<TriggerDef>();
        int chestNo = 0;

        // Boss 战（Boss 房中心，不可逃跑）
        var bossTrig = new TriggerDef
        {
            X = bossRoom.CX,
            Y = bossRoom.CY,
            Flag = id + "_boss",
            Before = new List<string> { "秘境深处，" + bossName(db, boss) + "挡住去路：", "『此地道藏头露尾，尔等安敢擅闯！』" },
            Battle = new BattleInfo { Name = name + "·镇守战", Enemies = new List<string> { boss, minion }, CanFlee = false },
            SetFlag = id + "_boss",
            GiveGold = 60 * opt.Difficulty,
            After = new List<string> { "镇守授首，秘境已定。往前探，或有所获。" },
        };
        // [G2 秘境奖励链] 指定生成我方将时：Boss 战胜利经 JoinIds 入队（MapScene.ApplyGains），战利文案同步
        if (opt.AllyRewardId.Length > 0)
        {
            bossTrig.JoinIds = new List<string> { opt.AllyRewardId };
            bossTrig.After.Add("降将愿追随左右，共图大业。");
        }
        if (!Take(bossTrig.X, bossTrig.Y)) throw new GenException("Boss 位被占");
        triggers.Add(bossTrig);

        // 守卫战：中间房 1~2 处（可逃跑）
        int guards = rng.Range(1, System.Math.Min(2, rooms.Count - 2) + 1);
        var midRooms = rooms.Where(r => !(r.X == entrance.X && r.Y == entrance.Y) && !(r.X == bossRoom.X && r.Y == bossRoom.Y)).ToList();
        for (int gi = 0; gi < guards && midRooms.Count > 0; gi++)
        {
            var room = midRooms[rng.Next(midRooms.Count)];
            midRooms.Remove(room);
            int tx = room.CX, ty = room.CY;
            if (!Take(tx, ty)) continue;
            triggers.Add(new TriggerDef
            {
                X = tx, Y = ty,
                Flag = id + "_guard" + gi,
                Before = new List<string> { "前方传来叱喝——" + bossName(db, minion) + "率众拦路！" },
                Battle = new BattleInfo { Name = name + "·遭遇战", Enemies = new List<string> { minion, minion }, CanFlee = true },
                SetFlag = id + "_guard" + gi,
                GiveGold = 25 * opt.Difficulty,
                After = new List<string> { "守卒溃散，道路畅通。" },
            });
        }

        // 宝箱：2~4 只（GiveItems 引用生成装备；无装备则给金）
        int chestCount = rng.Range(2, 4);   // 箱数 2~4：有生成装备给装备，无则给金
        var chestRooms = rooms.Where(r => !(r.X == entrance.X && r.Y == entrance.Y)).ToList();
        for (int ci = 0; ci < chestCount; ci++)
        {
            var room = chestRooms[rng.Next(chestRooms.Count)];
            int tries = 0;
            int tx = 0, ty = 0; bool ok = false;
            while (tries++ < 24 && !ok)
            {
                tx = rng.Range(room.X, room.X + room.W - 1);
                ty = rng.Range(room.Y, room.Y + room.H - 1);
                ok = Take(tx, ty);
            }
            if (!ok) continue;
            var trig = new TriggerDef
            {
                X = tx, Y = ty,
                Flag = id + "_chest" + (chestNo++),
                Before = new List<string> { "石台上放着一只落灰的木箱……" },
                SetFlag = id + "_chest" + (chestNo - 1),
            };
            if (ci < opt.ChestItemIds.Count) trig.GiveItems = new List<string> { opt.ChestItemIds[ci] + ":1" };
            else trig.GiveGold = 40 * opt.Difficulty;
            triggers.Add(trig);
        }

        // NPC：入口房游方商人（不行走，占 1 格）
        var npcs = new List<NpcDef>();
        {
            int tries = 0; int nx = 0, ny = 0; bool ok = false;
            while (tries++ < 24 && !ok)
            {
                nx = rng.Range(entrance.X, entrance.X + entrance.W - 1);
                ny = rng.Range(entrance.Y, entrance.Y + entrance.H - 1);
                ok = Take(nx, ny);
            }
            if (ok)
            {
                npcs.Add(new NpcDef
                {
                    X = nx, Y = ny,
                    Name = "游方商人",
                    Role = "wanderer",
                    Dialog = new List<string>
                    {
                        "游方商人：这秘境凶险，小老儿只在此做些残血的买卖。",
                        "游方商人：（他压低声音）深处那位，可不是好惹的。",
                    },
                });
            }
        }

        // 7) 点缀：井（30%/房）+ Boss 房角灯（不压 POI）
        foreach (var r in rooms)
        {
            if (rng.Chance(30))
            {
                int wx = rng.Range(r.X + 1, r.X + r.W - 2), wy = rng.Range(r.Y + 1, r.Y + r.H - 2);
                if (Take(wx, wy)) grid[wx, wy] = 'W';   // 阻挡格保持占用（防 POI 落在阻挡格）
            }
        }
        if (grid[bossRoom.X, bossRoom.Y] == '.' && !used.Contains(bossRoom.X + "," + bossRoom.Y)) grid[bossRoom.X, bossRoom.Y] = 'r';
        int lampX = bossRoom.X + bossRoom.W - 1;
        if (grid[lampX, bossRoom.Y] == '.' && !used.Contains(lampX + "," + bossRoom.Y)) grid[lampX, bossRoom.Y] = 'r';

        // 8) 连通性自检：出口格 BFS 覆盖全部 POI（NPC/触发器/出口）
        var poi = new List<(int x, int y)> { (exit.X, exit.Y) };
        foreach (var n in npcs) poi.Add((n.X, n.Y));
        foreach (var t in triggers) poi.Add((t.X, t.Y));
        if (!Connected(grid, W, H, exit.X, exit.Y, poi))
            throw new GenException("POI 不连通（重试种子）");

        // 9) 组装 MapDef
        var tiles = new List<string>();
        for (int y = 0; y < H; y++)
        {
            var sb = new System.Text.StringBuilder(W);
            for (int x = 0; x < W; x++) sb.Append(grid[x, y]);
            tiles.Add(sb.ToString());
        }
        return new MapDef
        {
            Id = id,
            Name = name,
            IsWorld = false,
            W = W,
            H = H,
            Tiles = tiles,
            Exits = new List<ExitDef> { exit },
            Npcs = npcs,
            Triggers = triggers,
            Encounters = new List<EncounterDef>(),   // 洞窟固定战口径
        };
    }

    private static string bossName(Data db, string id)
    {
        var g = db.GetGeneral(id);
        return g != null ? g.Name : id;
    }

    /// BFS：从 (sx,sy) 沿可走格（'.'/'D'）出发，是否覆盖全部 POI。
    public static bool Connected(char[,] grid, int w, int h, int sx, int sy, List<(int x, int y)> pois)
    {
        var seen = new bool[w, h];
        var q = new Queue<(int x, int y)>();
        q.Enqueue((sx, sy));
        seen[sx, sy] = true;
        var targets = new HashSet<string>(pois.Select(p => p.x + "," + p.y));
        while (q.Count > 0 && targets.Count > 0)
        {
            var (x, y) = q.Dequeue();
            targets.Remove(x + "," + y);
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= w || ny >= h || seen[nx, ny]) continue;
                char c = grid[nx, ny];
                if (c != '.' && c != 'D') continue;
                seen[nx, ny] = true;
                q.Enqueue((nx, ny));
            }
        }
        return targets.Count == 0;
    }
}
