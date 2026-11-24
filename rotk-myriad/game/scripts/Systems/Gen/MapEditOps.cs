using System;
using System.Collections.Generic;
using System.Linq;

namespace Tstd.Systems;

/// <summary>
/// 地图网格编辑器域逻辑（G4·用户定调「能编辑游戏素材」的地图逐格编辑）：
/// 双调色板（世界图/非世界图·字符合法集镜像 Data.LegalChars）+ 逐格读写 + 尺寸变更 + 落盘前校验。
/// 与 UI 分离可 selftest；POI（出口/NPC/触发器）放置另立节点（本版仅瓦网格+元信息）。
/// </summary>
public static class MapEditOps
{
    public readonly record struct Tile(char Ch, string Label, string Color);   // Color=NES hex（仅编辑器可视化）

    // 世界图调色板（字符合法集 ",.fmwTbC"）
    public static readonly Tile[] WorldPalette =
    {
        new(',',  "平地(空",  "#2C5F2D"),
        new('.',  "草地",    "#1F7A33"),
        new('f',  "树林",    "#0D5C1E"),
        new('m',  "山",      "#6B6D6B"),
        new('w',  "水",      "#1F4FBF"),
        new('T',  "路",      "#A08B5C"),
        new('b',  "桥",      "#8A5A2B"),
        new('C',  "城",      "#B8B0A0"),
    };

    // 非世界图调色板（字符合法集 "#.DWTCKBXZGYLSsPpVvHhRr"·秘境/城镇）
    public static readonly Tile[] RealmPalette =
    {
        new('#',  "墙",      "#3A3A3A"),
        new('.',  "地",      "#5C4A38"),
        new('D',  "门/出口", "#B88A3A"),
        new('W',  "井",      "#3A6B8A"),
        new('r',  "灯",      "#C8A02B"),
        new('T',  "坛",      "#8A3A5A"),
        new('C',  "箱",      "#B87A2A"),
        new('K',  "床",      "#7A4A2A"),
        new('B',  "桌",      "#8A5A2A"),
        new('X',  "架",      "#6B4A2A"),
        new('Z',  "柱",      "#7A6A4A"),
        new('G',  "碑",      "#9A9A9A"),
        new('Y',  "甲",      "#5A6B8A"),
        new('L',  "廊",      "#4A4A5A"),
        new('S',  "外墙",    "#4A4A4A"),
        new('s',  "店铺瓦",  "#A85A2A"),
        new('P',  "宫殿顶",  "#8A2A2A"),
        new('p',  "宫殿墙",  "#6A5A8A"),
        new('V',  "衙署墙",  "#5A5A7A"),
        new('v',  "衙署内",  "#4A4A6A"),
        new('H',  "树",      "#1F6B2A"),
        new('h',  "草丛",    "#2D7A3D"),
        new('R',  "巨石",    "#7A7A7A"),
    };

    public static Tile[] PaletteFor(bool isWorld) => isWorld ? WorldPalette : RealmPalette;

    /// 该字符在当前图型下的默认底色（编辑器网格绘制用；集外=黑）。
    public static string ColorOf(bool isWorld, char c)
    {
        foreach (var t in PaletteFor(isWorld)) if (t.Ch == c) return t.Color;
        return "#101018";
    }

    /// 字符合法集（镜像 Data.LegalChars·防漂移）。
    public static bool Legal(bool isWorld, char c) => isWorld ? ",.fmwTbC".Contains(c) : "#.DWTCKBXZGYLSsPpVvHhRr".Contains(c);

    public static char At(Tstd.Core.MapDef m, int x, int y)
    {
        if (y < 0 || y >= m.Tiles.Count) return '#';
        string row = m.Tiles[y];
        if (x < 0 || x >= row.Length) return '#';
        return row[x];
    }

    /// 逐格写（越界/非法字符返回 false；行不等长先补齐到 W·保持数据不变式）。
    public static bool Set(Tstd.Core.MapDef m, int x, int y, char c)
    {
        if (!Legal(m.IsWorld, c)) return false;
        if (y < 0 || y >= m.Tiles.Count) return false;
        string row = m.Tiles[y];
        if (x < 0 || x >= row.Length) return false;
        m.Tiles[y] = row.Substring(0, x) + c + row.Substring(x + 1);
        return true;
    }

    /// 默认底格：擦除键用（世界图草地 '.'·非世界图地 '.'）。
    public static char DefaultTile(bool isWorld) => '.';

    /// 尺寸变更（护边：非世界图四边填 '#'·世界图四边填 'm'；内容保留·裁切/扩展居中对齐从 (0,0) 起）。
    public static void Resize(Tstd.Core.MapDef m, int w, int h)
    {
        w = Math.Clamp(w, 8, 96);
        h = Math.Clamp(h, 8, 96);
        var rows = new List<string>();
        for (int y = 0; y < h; y++)
        {
            var row = new char[w];
            for (int x = 0; x < w; x++)
            {
                char c = x < m.Tiles.Count && y < m.Tiles.Count && x < m.Tiles[y].Length ? m.Tiles[y][x] : '\0';
                if (c == '\0')
                {
                    bool border = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                    c = border ? (m.IsWorld ? 'm' : '#') : DefaultTile(m.IsWorld);
                }
                row[x] = c;
            }
            rows.Add(new string(row));
        }
        m.W = w;
        m.H = h;
        m.Tiles = rows;
    }

    /// 新建空白图（非世界图=墙环+空地；世界图=草地+山边）。
    public static Tstd.Core.MapDef NewBlank(string id, string name, int w, int h, bool isWorld)
    {
        w = Math.Clamp(w, 8, 96);
        h = Math.Clamp(h, 8, 96);
        var m = new Tstd.Core.MapDef { Id = id, Name = name, IsWorld = isWorld, W = w, H = h };
        for (int y = 0; y < h; y++)
        {
            var row = new char[w];
            for (int x = 0; x < w; x++)
            {
                bool border = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                row[x] = isWorld ? (border ? 'm' : '.') : (border ? '#' : '.');
            }
            m.Tiles.Add(new string(row));
        }
        return m;
    }

    /// 以原版图为底稿深拷贝（JSON 往返·瓦片/出口/NPC/触发器/遭遇全部独立副本·改副本不动原版）。
    public static Tstd.Core.MapDef CloneFrom(Tstd.Core.MapDef src, string newId, string newName)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(src);
        var m = System.Text.Json.JsonSerializer.Deserialize<Tstd.Core.MapDef>(json)!;
        m.Id = newId;
        m.Name = newName;
        return m;
    }

    /// 落盘前校验（镜像 Data.Validate 的行/字两道；空串=通过）。
    public static string Validate(Tstd.Core.MapDef m)
    {
        if (m.Name.Length == 0) return "图名不能为空";
        if (m.Tiles.Count != m.H) return "行数 " + m.Tiles.Count + " != H " + m.H;
        for (int y = 0; y < m.Tiles.Count; y++)
        {
            if (m.Tiles[y].Length != m.W) return "第 " + y + " 行长度 " + m.Tiles[y].Length + " != W " + m.W;
            foreach (char c in m.Tiles[y])
                if (!Legal(m.IsWorld, c)) return "第 " + y + " 行非法字符 '" + c + "'";
        }
        return "";
    }

    /// 连通性警告（非世界图·从出口格 BFS 必须覆盖全部可走格；返回警告文案·无问题空串）。
    /// 口径同 GenManager.ValidateMap：不可达可走格>0 才报（站在阻挡格上的 POI 不参与）。
    public static string ConnectivityWarning(Tstd.Core.MapDef m)
    {
        if (m.IsWorld) return "";
        if (m.Exits.Count == 0) return "未放置出口（保存后游戏内暂不可进入）";
        var walk = new HashSet<(int, int)>();
        var start = (m.Exits[0].X, m.Exits[0].Y);
        if (!InBounds(m, start) || !Tstd.Core.Data.Walkable(m, At(m, start.Item1, start.Item2)))
            return "出口格不可走（'D' 或 '.'）";
        var q = new Queue<(int, int)>();
        q.Enqueue(start);
        walk.Add(start);
        while (q.Count > 0)
        {
            var (cx, cy) = q.Dequeue();
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = cx + dx, ny = cy + dy;
                if (!InBounds(m, (nx, ny))) continue;
                var key = (nx, ny);
                if (walk.Contains(key)) continue;
                if (!Tstd.Core.Data.Walkable(m, At(m, nx, ny))) continue;
                walk.Add(key);
                q.Enqueue(key);
            }
        }
        int total = 0;
        for (int y = 0; y < m.H; y++)
            for (int x = 0; x < m.W; x++)
                if (Tstd.Core.Data.Walkable(m, At(m, x, y))) total++;
        int unreachable = total - walk.Count;
        return unreachable > 0 ? "有 " + unreachable + " 个可走格不可达（从出口出发）" : "";
    }

    private static bool InBounds(Tstd.Core.MapDef m, (int X, int Y) p) => p.X >= 0 && p.Y >= 0 && p.X < m.W && p.Y < m.H;

    /// 在光标格放置回落出口（ToMap 指定世界图·落点=中心螺旋首个可走格；已有出口则替换）。
    public static bool PlaceExit(Tstd.Core.MapDef m, Tstd.Core.Data db, int x, int y, string returnMap = "world1")
    {
        if (!InBounds(m, (x, y))) return false;
        if (!Tstd.Core.Data.Walkable(m, At(m, x, y))) return false;
        var world = db.GetMap(returnMap);
        if (world == null) return false;
        int lx = 0, ly = 0;
        bool found = false;
        for (int ring = 0; ring < Math.Max(world.W, world.H) && !found; ring++)
            for (int dy = -ring; dy <= ring && !found; dy++)
                for (int dx = -ring; dx <= ring && !found; dx++)
                {
                    int cx = world.W / 2 + dx, cy = world.H / 2 + dy;
                    if (cx < 0 || cy < 0 || cx >= world.W || cy >= world.Tiles.Count) continue;
                    if (Tstd.Core.Data.Walkable(world, world.Tiles[cy][cx])) { lx = cx; ly = cy; found = true; }
                }
        if (!found) return false;
        m.Exits.Clear();
        m.Exits.Add(new Tstd.Core.ExitDef { X = x, Y = y, ToMap = returnMap, ToX = lx, ToY = ly });
        return true;
    }
}
