using System.Collections.Generic;
using Godot;
using Tstd.Core;

namespace Tstd.Scenes;

/// <summary>
/// 地图网格渲染节点（地图编辑器左侧）：按 MapDef.Tiles 逐格上色（MapEditOps.ColorOf·随图型取色）+网格线+光标高亮。
/// 只读瓦片字符→颜色（不画 POI；出口以红角标提示）。_Draw 内调用（R-DRAW-2）。
/// </summary>
public partial class MapGridLive : Node2D
{
    private readonly System.Func<Tstd.Core.MapDef> _get;
    private readonly System.Func<(int X, int Y)> _cursor;
    private readonly float _w;
    private readonly float _h;

    public MapGridLive(System.Func<Tstd.Core.MapDef> get, System.Func<(int X, int Y)> cursor, float w, float h)
    {
        _get = get; _cursor = cursor; _w = w; _h = h;
    }

    public override void _Draw()
    {
        var m = _get();
        if (m == null || m.Tiles.Count == 0) return;
        float cw = _w / m.W, chh = _h / m.H;
        for (int y = 0; y < m.H && y < m.Tiles.Count; y++)
        {
            string row = m.Tiles[y];
            for (int x = 0; x < m.W && x < row.Length; x++)
            {
                var col = new Color(Tstd.Systems.MapEditOps.ColorOf(m.IsWorld, row[x]));
                DrawRect(new Rect2(x * cw, y * chh, cw, chh), col, true);
            }
        }
        // 网格线
        for (int x = 0; x <= m.W; x++) DrawLine(new Vector2(x * cw, 0), new Vector2(x * cw, _h), new Color(0, 0, 0, 0.25f), 1f);
        for (int y = 0; y <= m.H; y++) DrawLine(new Vector2(0, y * chh), new Vector2(_w, y * chh), new Color(0, 0, 0, 0.25f), 1f);
        // 出口角标（红）
        foreach (var e in m.Exits)
            DrawRect(new Rect2(e.X * cw + cw * 0.25f, e.Y * chh + chh * 0.25f, cw * 0.5f, chh * 0.5f), new Color(0.9f, 0.2f, 0.2f), true);
        // POI 标牌（格心 60% 色块·金箱/红战/青人/蓝告示）
        foreach (var n in m.Npcs)
            DrawRect(new Rect2(n.X * cw + cw * 0.2f, n.Y * chh + chh * 0.2f, cw * 0.6f, chh * 0.6f), new Color(0.23f, 0.65f, 0.67f), true);
        foreach (var t in m.Triggers)
        {
            var col = t.Battle != null ? new Color(0.75f, 0.19f, 0.19f)
                : (t.GiveItems != null || t.GiveGold > 0) ? new Color(0.85f, 0.63f, 0.13f)
                : new Color(0.47f, 0.47f, 0.78f);
            DrawRect(new Rect2(t.X * cw + cw * 0.2f, t.Y * chh + chh * 0.2f, cw * 0.6f, chh * 0.6f), col, true);
        }
        // 遭遇区字符格（红描边·整片草地/林地同遇时连片）
        if (m.Encounters.Count > 0)
        {
            var encChars = new HashSet<string>();
            foreach (var e2 in m.Encounters)
                foreach (var cs in e2.Chars) encChars.Add(cs);
            for (int y = 0; y < m.H && y < m.Tiles.Count; y++)
            {
                string row = m.Tiles[y];
                for (int x = 0; x < m.W && x < row.Length; x++)
                    if (encChars.Contains(row[x].ToString()))
                        DrawRect(new Rect2(x * cw, y * chh, cw, chh), new Color(0.85f, 0.2f, 0.2f, 0.55f), true);
            }
        }
        // 光标（白半透明+白框）
        var (cx, cy) = _cursor();
        DrawRect(new Rect2(cx * cw, cy * chh, cw, chh), new Color(1, 1, 1, 0.18f), true);
        DrawRect(new Rect2(cx * cw, cy * chh, cw, chh), new Color(1, 1, 1, 0.85f), false, 2f);
    }
}
