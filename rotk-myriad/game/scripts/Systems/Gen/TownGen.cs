using System.Collections.Generic;
using Tstd.Core;

namespace Tstd.Systems;

/// <summary>
/// G4 城镇布局生成器：把 BuildingGen 的建筑目录落进可玩城镇 MapDef
/// （官署/店铺/客栈/铁匠/民居/岗楼 + 井灯树 + 掌柜/商人/居民 + 南门出口）。
/// W24×H16 固定骨架（'S' 全墙环+内部空地）+ 种子微扰（建筑名/居民落位），保证可玩性；
/// 连通性自检不过抛 GenException，由 GenManager.AddTown 换子种子重试。
/// 口径对齐：城镇可走集 ".D"（Data.Walkable 非世界图）；瓦面字符全在非世界合法集
/// "#.DWTCKBXZGYLSsPpVvHhRr" 内（MapScene/FcTile 现有渲染路径，R-DRAW-1 预防同 BuildingGen）；
/// 出口回落世界图 = MapGen 出口同款中心螺旋扫描。确定性：全部随机走传入 GenRng。
/// </summary>
public static class TownGen
{
    public class GenException : System.Exception { public GenException(string m) : base(m) { } }

    /// 生成城镇。失败（落格冲突/不连通/回落图缺失或无可走落点）抛 GenException。
    public static MapDef Create(GenRng rng, string id, string name, Data db)
    {
        const int W = 24, H = 16;
        var grid = new char[W, H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                grid[x, y] = 'S';
        for (int y = 1; y <= H - 2; y++)
            for (int x = 1; x <= W - 2; x++)
                grid[x, y] = '.';

        // 占位表：建筑瓦面/装饰/NPC 逐格登记（格不可复用；MapGen POI 占用表同款）
        var used = new HashSet<string>();
        bool Take(int x, int y)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return false;
            if (grid[x, y] != '.') return false;
            return used.Add(x + "," + y);
        }

        // 1) 建筑落格（BuildingGen 目录 → StampBuilding；压顶/越界即骨架非法，抛错走重试）
        void Place(string kindKey, int seq, int x, int y)
        {
            var b = BuildingGen.Create(rng, id + "_bd_" + kindKey + seq, kindKey);
            if (!BuildingGen.StampBuilding(grid, W, H, b, x, y))
                throw new GenException("建筑落格失败: " + kindKey + " @" + x + "," + y);
            for (int dy = 0; dy < b.H; dy++)
                for (int dx = 0; dx < b.W; dx++)
                    used.Add((x + dx) + "," + (y + dy));
        }

        Place("palace", 0, 9, 1);       // 官署（p 顶 + v 墙）
        Place("shop", 0, 3, 4);         // 店铺 ×3（s 顶）
        Place("shop", 1, 12, 4);
        Place("shop", 2, 18, 4);
        Place("inn", 0, 7, 7);          // 客栈
        Place("blacksmith", 0, 16, 7);  // 铁匠铺
        Place("house", 0, 3, 10);       // 民居 ×3
        Place("house", 1, 19, 10);
        Place("house", 2, 12, 11);
        Place("watchtower", 0, 1, 1);   // 岗楼 ×2（1x2）
        Place("watchtower", 1, 22, 1);

        // 2) 装饰：井/灯/树（单格阻挡摆件；瓦面字符同 BuildingGen.PropSpec 落格口径）
        void SetProp(int x, int y, char tile, string what)
        {
            if (!Take(x, y))
                throw new GenException("装饰落格失败: " + what + " @" + x + "," + y);
            grid[x, y] = tile;
        }
        SetProp(11, 6, 'W', "well");
        SetProp(6, 6, 'r', "lamp");
        SetProp(15, 6, 'r', "lamp");
        SetProp(11, 10, 'r', "lamp");
        SetProp(2, 13, 'h', "tree");
        SetProp(21, 13, 'h', "tree");
        SetProp(17, 13, 'h', "tree");

        // 3) 南门：边墙上开门（唯一出口），回落世界图中心螺旋首个可走格（MapGen 出口同款扫描）
        grid[11, H - 1] = 'D';
        used.Add("11," + (H - 1));
        var southGate = new ExitDef { X = 11, Y = H - 1, ToMap = "world1", ToX = 0, ToY = 0 };
        var world = db.GetMap("world1");
        if (world == null)
            throw new GenException("回落地图不存在: world1");
        bool found = false;
        for (int ring = 0; ring < System.Math.Max(world.W, world.H) && !found; ring++)
        {
            for (int dy = -ring; dy <= ring && !found; dy++)
                for (int dx = -ring; dx <= ring && !found; dx++)
                {
                    int lx = world.W / 2 + dx, ly = world.H / 2 + dy;
                    if (lx < 0 || ly < 0 || lx >= world.W || ly >= world.Tiles.Count) continue;
                    if (Data.Walkable(world, world.Tiles[ly][lx]))
                    {
                        southGate.ToX = lx;
                        southGate.ToY = ly;
                        found = true;
                    }
                }
        }
        if (!found)
            throw new GenException("回落地图无可走落点: world1");

        // 4) NPC（落格须 '.' 且不与建筑/装饰冲突，走占位表）
        var npcs = new List<NpcDef>();

        // 天工阁掌柜：井下方闹市位；被占则 (10,8)/(12,8) 顺延（固定骨架下不会全占，兜底抛错走重试）
        var keeper = new NpcDef
        {
            Name = "天工阁掌柜",
            Role = "workshop",
            Dialog = new List<string>
            {
                "掌柜：客官可是要召募豪杰、锻造神兵？",
                "掌柜：小店天工阁，万相皆可造。（对话即入）",
            }
        };
        bool keeperPlaced = false;
        foreach (var (cx, cy) in new[] { (11, 8), (10, 8), (12, 8) })
        {
            if (!Take(cx, cy)) continue;
            keeper.X = cx;
            keeper.Y = cy;
            npcs.Add(keeper);
            keeperPlaced = true;
            break;
        }
        if (!keeperPlaced)
            throw new GenException("天工阁掌柜落位失败");

        // 杂货商人：店铺前
        if (!Take(4, 6))
            throw new GenException("杂货商人落位失败");
        npcs.Add(new NpcDef
        {
            X = 4,
            Y = 6,
            Name = "杂货商人",
            Role = "shop",
            Dialog = new List<string>
            {
                "商人：针头线脑、干粮草鞋，客官随意挑。",
                "商人：（城中买卖，先记在账上便是。）",
            }
        });

        // 居民 ×2：南部街区空位随机（市井口吻对白，原创）
        string[][] residentDialogs =
        {
            new[]
            {
                "居民：今年秋收还成，就是城门口的兵又添了一拨。",
                "居民：（压低声音）南边官道最近不太平，客官赶路当心。",
            },
            new[]
            {
                "居民：井水甜，灯火亮，铁匠铺的锤子半夜都响。",
                "居民：（老者眯眼打量）外乡人？走累了城里有客栈。",
            },
        };
        for (int i = 0; i < 2; i++)
        {
            int tries = 0;
            int rx = 0, ry = 0;
            bool ok = false;
            while (tries++ < 24 && !ok)
            {
                rx = rng.Range(2, 20);
                ry = rng.Range(9, 13);
                ok = Take(rx, ry);
            }
            if (!ok)
                throw new GenException("居民落位失败");
            npcs.Add(new NpcDef
            {
                X = rx,
                Y = ry,
                Name = "居民",
                Role = "plain",
                Dialog = new List<string>(residentDialogs[i]),
            });
        }

        // 5) 连通性自检：南门 BFS 须覆盖全部 NPC（MapGen.Connected 同款；不连通抛错换种子重试）
        var poi = new List<(int x, int y)>();
        foreach (var n in npcs) poi.Add((n.X, n.Y));
        if (!MapGen.Connected(grid, W, H, 11, H - 1, poi))
            throw new GenException("城镇 POI 不连通（重试种子）");

        // 6) 组装 MapDef（触发器/遭遇留空：城镇固定战/遭遇口径不在 G4 蓝图内）
        var tiles = new List<string>();
        for (int y = 0; y < H; y++)
        {
            var sb = new System.Text.StringBuilder(W);
            for (int x = 0; x < W; x++)
                sb.Append(grid[x, y]);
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
            Exits = new List<ExitDef> { southGate },
            Npcs = npcs,
            Triggers = new List<TriggerDef>(),
            Encounters = new List<EncounterDef>(),
        };
    }
}
