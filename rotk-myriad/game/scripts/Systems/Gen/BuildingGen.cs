using System.Collections.Generic;

namespace Tstd.Systems;

/// <summary>
/// G3 建筑与场景道具生成器。
/// 建筑=占地 W×H 的瓦面组合（palace 用 p+v、店铺用 s、墙体用 S），
/// 字符全部映射 MapScene/FcTile/FcHd 现有渲染路径（R-DRAW-1 预防：不新增绘制口径）。
/// 场景道具=单格摆件（well/sign/lamp 等），chest 走触发器不落格。
/// </summary>
public static class BuildingGen
{
    public enum Kind { Palace, Shop, Inn, Blacksmith, Depot, Office, House, Watchtower }

    public class BuildingDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string KindName { get; set; } = "";
        public int W { get; set; }
        public int H { get; set; }
        public List<string> Services { get; set; } = new();
        public List<string> Rows { get; set; } = new();   // 瓦面字符矩阵（等长行）
    }

    public class PropDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string KindName { get; set; } = "";
        public char Tile { get; set; }        // 落格字符（MapScene switch 已支持）
        public bool Blocked { get; set; }     // 是否阻挡（Data.BlockedTile 同口径）
    }

    private static readonly Dictionary<string, (int w, int h, string[] services)> KindSpec = new()
    {
        ["palace"] = (5, 3, new[] { "议事" }),
        ["shop"] = (2, 2, new[] { "买卖" }),
        ["inn"] = (3, 2, new[] { "歇息", "恢复" }),
        ["blacksmith"] = (2, 2, new[] { "锻造（G4 接入）" }),
        ["depot"] = (2, 2, new[] { "仓库" }),
        ["office"] = (3, 2, new[] { "役所", "编成" }),
        ["house"] = (2, 2, new[] { "民居" }),
        ["watchtower"] = (1, 2, new[] { "瞭望" }),
    };

    private static readonly string[] PalaceNames = { "府衙", "官署", "节堂", "帅府" };
    private static readonly string[] ShopNames = { "杂货铺", "粮栈", "布庄", "药铺" };
    private static readonly string[] InnNames = { "客栈", "驿站", "酒肆" };
    private static readonly string[] SmithNames = { "铁匠铺", "锻造坊", "军械铺" };
    private static readonly string[] HouseNames = { "民宅", "小院", "瓦房" };

    /// 生成一座建筑（确定性）。kindKey ∈ KindSpec 键。
    public static BuildingDef Create(GenRng rng, string id, string kindKey, string? name = null)
    {
        var spec = KindSpec[kindKey];
        var b = new BuildingDef { Id = id, KindName = kindKey, W = spec.w, H = spec.h, Services = new List<string>(spec.services) };
        b.Name = name ?? DefaultName(rng, kindKey);

        // 瓦面矩阵：首行屋顶（p=宫殿瓦顶 / s=店铺 / S=墙），末行开门 D，其余墙面
        for (int y = 0; y < b.H; y++)
        {
            var row = new char[b.W];
            for (int x = 0; x < b.W; x++)
            {
                if (kindKey == "palace") row[x] = y == 0 ? 'p' : 'v';
                else if (kindKey == "shop" || kindKey == "inn" || kindKey == "blacksmith") row[x] = y == 0 ? 's' : 'S';
                else row[x] = y == 0 ? 'S' : 'S';
            }
            // 底行中门
            if (b.H >= 2) row[b.W / 2] = row[b.W / 2] == 'v' ? 'v' : 'D';
            b.Rows.Add(new string(row));
        }
        return b;
    }

    private static string DefaultName(GenRng rng, string kindKey)
    {
        return kindKey switch
        {
            "palace" => rng.Pick(PalaceNames),
            "shop" => rng.Pick(ShopNames),
            "inn" => rng.Pick(InnNames),
            "blacksmith" => rng.Pick(SmithNames),
            "house" => rng.Pick(HouseNames),
            "depot" => "仓库",
            "office" => "役所",
            "watchtower" => "岗楼",
            _ => "屋舍",
        };
    }

    /// 将建筑落格到 char[,] 网格（越界/压顶不落，返回 false）。
    /// town=false（洞窟）时不落宫殿/店铺瓦面（保持洞窟语汇）。
    public static bool StampBuilding(char[,] grid, int gw, int gh, BuildingDef b, int x, int y)
    {
        if (x < 0 || y < 0 || x + b.W > gw || y + b.H > gh) return false;
        for (int dy = 0; dy < b.H; dy++)
            for (int dx = 0; dx < b.W; dx++)
                grid[x + dx, y + dy] = b.Rows[dy][dx];
        return true;
    }

    // ===== 场景道具 =====

    private static readonly (string kind, char tile, bool blocked, string[] names)[] PropSpec =
    {
        ("well", 'W', true, new[] { "水井", "古井" }),
        ("sign", 'r', true, new[] { "路牌", "界碑" }),
        ("lamp", 'r', true, new[] { "石灯", "火盆" }),
        ("tree", 'h', true, new[] { "老树", "枯木" }),
        ("rock", 'S', true, new[] { "巨石", "碎石堆" }),
        ("statue", 'S', true, new[] { "石像", "香炉" }),
        ("barrel", 'S', true, new[] { "木桶", "草垛" }),
        ("chest", '.', false, new[] { "宝箱" }),   // chest 本体走触发器，此处仅目录
    };

    public static PropDef CreateProp(GenRng rng, string id, string kindKey)
    {
        foreach (var (kind, tile, blocked, names) in PropSpec)
        {
            if (kind == kindKey)
                return new PropDef { Id = id, KindName = kind, Tile = tile, Blocked = blocked, Name = rng.Pick(names) };
        }
        return new PropDef { Id = id, KindName = "rock", Tile = 'S', Blocked = true, Name = "石块" };
    }

    public static IReadOnlyList<string> PropKinds()
    {
        var list = new List<string>();
        foreach (var (kind, _, _, _) in PropSpec) list.Add(kind);
        return list;
    }
}
