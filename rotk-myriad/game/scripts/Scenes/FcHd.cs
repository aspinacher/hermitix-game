using Godot;

namespace Tstd.Scenes;

/// FC 原版高细节素材库（参考 Nestopia 实机截图：石砖城墙/宫殿/店铺/圆树/石灯）
public static class FcHd
{
    // ===== 石砖城墙（灰色砖块+深灰缝+顶部压顶，参考徐州城墙）=====
    public static void StoneWall(Node2D d, Rect2 c, float t)
    {
        float u = Mathf.Max(1f, t / 24f);
        var baseC = new Color(0.52f, 0.53f, 0.56f);
        var brickL = new Color(0.60f, 0.61f, 0.64f);
        var brickD = new Color(0.46f, 0.47f, 0.50f);
        var mortar = new Color(0.30f, 0.31f, 0.34f);
        d.DrawRect(c, baseC, true);
        // 4 行砖，错位半砖
        float rh = t / 4f;
        for (int r = 0; r < 4; r++)
        {
            float ry = c.Position.Y + r * rh;
            d.DrawRect(new Rect2(c.Position.X, ry, t, rh * 0.86f), (r % 2 == 0) ? brickL : brickD, true);
            // 砖缝（横）
            d.DrawRect(new Rect2(c.Position.X, ry + rh * 0.86f, t, u * 0.9f), mortar, true);
            // 竖缝错位
            float off = (r % 2 == 0) ? 0f : t * 0.25f;
            for (int k = 0; k < 3; k++)
            {
                float bx = c.Position.X + off + k * t * 0.5f;
                if (bx > c.Position.X + t * 0.95f) break;
                d.DrawRect(new Rect2(bx, ry, u * 0.9f, rh * 0.86f), mortar, true);
            }
        }
        // 顶部压顶（深色带+高光线）
        d.DrawRect(new Rect2(c.Position.X, c.Position.Y, t, rh * 0.5f), mortar, true);
        d.DrawRect(new Rect2(c.Position.X, c.Position.Y + rh * 0.5f, t, u * 0.7f), new Color(0.72f, 0.73f, 0.76f), true);
    }

    // ===== 宫殿屋顶段（金黄琉璃瓦+正脊+翘角）=====
    public static void PalaceRoof(Node2D d, Rect2 c, float t)
    {
        float u = Mathf.Max(1f, t / 24f);
        var roof = new Color(0.72f, 0.55f, 0.22f);
        var roofD = new Color(0.55f, 0.40f, 0.14f);
        var roofL = new Color(0.88f, 0.72f, 0.32f);
        d.DrawRect(c, roofD, true);
        // 瓦垄（竖线明暗交替）
        for (int k = 0; k < 7; k++)
        {
            float wx = c.Position.X + t * (0.08f + k * 0.13f);
            d.DrawRect(new Rect2(wx, c.Position.Y + t * 0.12f, t * 0.06f, t * 0.76f), (k % 2 == 0) ? roofL : roof, true);
        }
        // 正脊（顶横）+ 两端翘角
        d.DrawRect(new Rect2(c.Position.X, c.Position.Y + t * 0.04f, t, t * 0.10f), roofD, true);
        d.DrawRect(new Rect2(c.Position.X - t * 0.06f, c.Position.Y + t * 0.02f, t * 0.12f, t * 0.08f), roofD, true);
        d.DrawRect(new Rect2(c.Position.X + t * 0.94f, c.Position.Y + t * 0.02f, t * 0.12f, t * 0.08f), roofD, true);
        // 檐口阴影线
        d.DrawRect(new Rect2(c.Position.X, c.Position.Y + t * 0.90f, t, t * 0.10f), roofD, true);
    }

    // ===== 宫殿墙段（朱红柱+白墙+窗）=====
    public static void PalaceWall(Node2D d, Rect2 c, float t)
    {
        float u = Mathf.Max(1f, t / 24f);
        d.DrawRect(c, new Color(0.85f, 0.80f, 0.68f), true);          // 白墙
        d.DrawRect(new Rect2(c.Position.X, c.Position.Y + t * 0.72f, t, t * 0.28f), new Color(0.55f, 0.24f, 0.18f), true); // 红裙
        // 左右红柱
        d.DrawRect(new Rect2(c.Position.X + t * 0.06f, c.Position.Y + t * 0.16f, t * 0.16f, t * 0.84f), new Color(0.62f, 0.24f, 0.18f), true);
        d.DrawRect(new Rect2(c.Position.X + t * 0.78f, c.Position.Y + t * 0.16f, t * 0.16f, t * 0.84f), new Color(0.62f, 0.24f, 0.18f), true);
        // 中窗（木棂格）
        float wx = c.Position.X + t * 0.30f; float wy = c.Position.Y + t * 0.34f; float ws = t * 0.40f;
        d.DrawRect(new Rect2(wx, wy, ws, ws * 0.7f), new Color(0.30f, 0.18f, 0.10f), true);
        d.DrawRect(new Rect2(wx + ws * 0.45f, wy, ws * 0.1f, ws * 0.7f), new Color(0.75f, 0.60f, 0.35f), true);
        d.DrawRect(new Rect2(wx, wy + ws * 0.32f, ws, ws * 0.1f), new Color(0.75f, 0.60f, 0.35f), true);
        // 裙板上的金饰
        d.DrawRect(new Rect2(c.Position.X + t * 0.30f, c.Position.Y + t * 0.80f, t * 0.40f, t * 0.10f), new Color(0.85f, 0.70f, 0.30f), true);
    }

    // ===== 店铺（土墙+深褐瓦顶+招牌位+大门）=====
    public static void Shop(Node2D d, Rect2 c, float t, string sign = "")
    {
        float u = Mathf.Max(1f, t / 24f);
        d.DrawRect(c, new Color(0.78f, 0.60f, 0.36f), true);            // 土墙
        // 深褐瓦顶（上半）
        float rh = t * 0.34f;
        d.DrawRect(new Rect2(c.Position.X, c.Position.Y, t, rh), new Color(0.34f, 0.20f, 0.12f), true);
        for (int k = 0; k < 5; k++)                                        // 瓦垄
        {
            float wx = c.Position.X + t * (0.08f + k * 0.20f);
            d.DrawRect(new Rect2(wx, c.Position.Y + rh * 0.25f, t * 0.10f, rh * 0.6f), new Color(0.46f, 0.28f, 0.16f), true);
        }
        d.DrawRect(new Rect2(c.Position.X, c.Position.Y + rh, t, u * 0.9f), new Color(0.20f, 0.12f, 0.07f), true); // 檐线
        // 门（黑洞）
        float dw = t * 0.34f; float dx = c.Position.X + (t - dw) / 2f;
        d.DrawRect(new Rect2(dx, c.Position.Y + t * 0.50f, dw, t * 0.50f), new Color(0.14f, 0.09f, 0.06f), true);
        d.DrawRect(new Rect2(dx, c.Position.Y + t * 0.50f, dw, u * 0.7f), new Color(0.55f, 0.42f, 0.24f), true); // 门楣
        // 招牌位（白底黑字）
        if (sign.Length > 0)
        {
            float sw = t * 0.52f; float sx = c.Position.X + (t - sw) / 2f; float sy = c.Position.Y + rh + t * 0.06f;
            d.DrawRect(new Rect2(sx - u, sy - u, sw + u * 2, t * 0.16f + u * 2), new Color(0.25f, 0.18f, 0.10f), true);
            d.DrawRect(new Rect2(sx, sy, sw, t * 0.16f), new Color(0.93f, 0.89f, 0.78f), true);
            d.DrawString(Main.I.CnFont, new Vector2(sx + sw / 2f, sy + t * 0.16f), sign,
                HorizontalAlignment.Center, -1, Mathf.Max(9, (int)(t * 0.13f)), new Color(0.12f, 0.10f, 0.08f));
        }
    }

    // ===== 圆树（深绿三层冠+棕干+黑轮廓）=====
    public static void Tree(Node2D d, Rect2 c, float t)
    {
        float u = Mathf.Max(1f, t / 24f);
        var cx = c.Position.X + t * 0.5f; var cy = c.Position.Y + t * 0.42f;
        // 干
        d.DrawRect(new Rect2(c.Position.X + t * 0.42f, c.Position.Y + t * 0.55f, t * 0.16f, t * 0.42f), new Color(0.40f, 0.27f, 0.14f), true);
        // 轮廓+冠（三层圆）
        var outline = new Color(0.08f, 0.14f, 0.08f);
        d.DrawCircle(new Vector2(cx, cy), t * 0.40f, outline);
        d.DrawCircle(new Vector2(cx, cy), t * 0.36f, new Color(0.20f, 0.48f, 0.22f));
        d.DrawCircle(new Vector2(cx - t * 0.10f, cy - t * 0.10f), t * 0.20f, new Color(0.30f, 0.62f, 0.28f));
        d.DrawCircle(new Vector2(cx + t * 0.12f, cy + t * 0.06f), t * 0.16f, new Color(0.16f, 0.42f, 0.20f));
        // 底部投影
        d.DrawSetTransform(new Vector2(cx, c.Position.Y + t * 0.95f), 0f, new Vector2(1f, 0.3f));
        d.DrawCircle(Vector2.Zero, t * 0.28f, new Color(0, 0, 0, 0.3f));
        d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    // ===== 石灯（白石座+火盆）=====
    public static void Lamp(Node2D d, Rect2 c, float t)
    {
        float u = Mathf.Max(1f, t / 24f);
        var cx = c.Position.X + t * 0.5f;
        // 底座
        d.DrawRect(new Rect2(c.Position.X + t * 0.28f, c.Position.Y + t * 0.86f, t * 0.44f, t * 0.12f), new Color(0.55f, 0.56f, 0.58f), true);
        // 柱身
        d.DrawRect(new Rect2(c.Position.X + t * 0.42f, c.Position.Y + t * 0.44f, t * 0.16f, t * 0.44f), new Color(0.80f, 0.80f, 0.82f), true);
        // 火盆（外深内亮）
        d.DrawRect(new Rect2(c.Position.X + t * 0.22f, c.Position.Y + t * 0.28f, t * 0.56f, t * 0.18f), new Color(0.50f, 0.50f, 0.53f), true);
        d.DrawRect(new Rect2(c.Position.X + t * 0.28f, c.Position.Y + t * 0.31f, t * 0.44f, t * 0.11f), new Color(0.92f, 0.55f, 0.20f), true);
        // 顶盖
        d.DrawRect(new Rect2(c.Position.X + t * 0.16f, c.Position.Y + t * 0.16f, t * 0.68f, t * 0.12f), new Color(0.60f, 0.60f, 0.63f), true);
        d.DrawCircle(new Vector2(cx, c.Position.Y + t * 0.12f), t * 0.07f, new Color(0.70f, 0.70f, 0.73f));
    }

    // ===== 高质量草地（深斑+双色+碎草点）=====
    public static void GrassHd(Node2D d, Rect2 c, float t, int gx, int gy)
    {
        d.DrawRect(c, new Color(0.36f, 0.64f, 0.30f), true);
        d.DrawRect(new Rect2(c.Position, new Vector2(t, t * 0.5f)), new Color(0.32f, 0.59f, 0.27f), true);
        // 深斑
        uint hb = Hash(gx, gy, 5);
        d.DrawRect(new Rect2(c.Position + new Vector2((hb % 42) / 100f * t, ((hb >> 8) % 42) / 100f * t),
            new Vector2(t * 0.28f, t * 0.20f)), new Color(0.27f, 0.52f, 0.24f), true);
        // 碎草点（亮）
        float u = Mathf.Max(1f, t / 24f);
        for (int k = 0; k < 7; k++)
        {
            uint h = Hash(gx, gy, (uint)k);
            float px = c.Position.X + (h % 1000) / 1000f * t;
            float py = c.Position.Y + ((h >> 10) % 1000) / 1000f * t;
            d.DrawRect(new Rect2(px, py, u, u), new Color(0.46f, 0.74f, 0.38f), true);
        }
    }

    // ===== 高质量水面（深蓝+波纹点阵+亮纹）=====
    public static void WaterHd(Node2D d, Rect2 c, float t, int frame, int gx, int gy)
    {
        d.DrawRect(c, new Color(0.16f, 0.42f, 0.72f), true);
        float u = Mathf.Max(1f, t / 24f);
        for (int k = 0; k < 5; k++)
        {
            uint h = Hash(gx, gy, (uint)k);
            float px = c.Position.X + (h % 900) / 1000f * t;
            float py = c.Position.Y + ((h >> 10) % 900) / 1000f * t;
            float wob = Mathf.Sin((frame + k) * 0.8f + gx + gy) * t * 0.06f;
            d.DrawRect(new Rect2(px + wob, py, t * 0.12f, u * 1.2f), new Color(0.55f, 0.78f, 0.95f), true);
        }
        // 两道亮横纹
        d.DrawRect(new Rect2(c.Position.X + t * 0.1f, c.Position.Y + t * 0.35f, t * 0.35f, u), new Color(0.70f, 0.88f, 1f, 0.8f), true);
        d.DrawRect(new Rect2(c.Position.X + t * 0.55f, c.Position.Y + t * 0.7f, t * 0.3f, u), new Color(0.70f, 0.88f, 1f, 0.8f), true);
    }

    private static uint Hash(int x, int y, uint salt)
    {
        uint h = (uint)(x * 374761393 + y * 668265263) ^ (salt * 2246822519u);
        h = (h ^ (h >> 13)) * 1274126177u;
        return h ^ (h >> 16);
    }
}
