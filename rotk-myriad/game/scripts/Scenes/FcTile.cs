using Godot;
using Tstd.Core;

namespace Tstd.Scenes;

/// FC 原版复刻纹理库：程序化绘制 16x16 逻辑格细节（docs/11 P1-1，评审通过）
public static class FcTile
{
    /// 固定伪随机（同格每帧稳定）
    private static uint Hash(int x, int y, uint salt)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + salt * 2246822519);
        h = (h ^ (h >> 13)) * 1274126177;
        return h ^ (h >> 16);
    }

    /// 城内木地板：暖黄底 + 横向木纹线 + 纵向接缝
    public static void Floor(Node2D d, Rect2 c, float t)
    {
        // NES 调色板对齐：城内地面用 FC 灰褐（C17 棕橙淡化）
        d.DrawRect(c, new Color(0xAD/255f, 0x9E/255f, 0x88/255f), true);
        float lw = System.Math.Max(1f, t / 24f);
        // 横向木纹（三条渐深线）
        var wood = new Color(0.78f, 0.58f, 0.30f);
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.30f), new Vector2(t, lw)), wood, true);
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.62f), new Vector2(t, lw)), wood, true);
        // 纵向接缝（隔格错位）
        d.DrawRect(new Rect2(c.Position + new Vector2(t * 0.5f, 0), new Vector2(lw, t)), new Color(0.72f, 0.52f, 0.26f), true);
    }

    /// 墙：上半灰瓦顶（弧形瓦纹）+ 下半砖墙立面 + 檐口
    /// 墙：精修版——正脊+吻兽翘角+双弧叠瓦+檐口+丁砖立面
    public static void Wall(Node2D d, Rect2 c, float t)
    {
        float roofH = t * 0.52f;
        float u = lw(t);
        // 瓦顶底色（青灰渐变两层）
        d.DrawRect(new Rect2(c.Position, new Vector2(t, roofH)), new Color(0.30f, 0.32f, 0.38f), true);
        d.DrawRect(new Rect2(c.Position + new Vector2(0, roofH * 0.55f), new Vector2(t, roofH * 0.45f)), new Color(0.26f, 0.28f, 0.34f), true);
        // 正脊（顶部横梁+两端吻兽翘角）
        d.DrawRect(new Rect2(c.Position + new Vector2(0, 0), new Vector2(t, u * 1.6f)), new Color(0.20f, 0.21f, 0.26f), true);
        d.DrawRect(new Rect2(c.Position + new Vector2(-u * 0.5f, -u * 0.8f), new Vector2(u * 1.2f, u * 2.2f)), new Color(0.20f, 0.21f, 0.26f), true);
        d.DrawRect(new Rect2(c.Position + new Vector2(t - u * 0.7f, -u * 0.8f), new Vector2(u * 1.2f, u * 2.2f)), new Color(0.20f, 0.21f, 0.26f), true);
        // 双弧叠瓦（三行，每行半圆交替错位，亮青灰勾边）
        var tileHi = new Color(0.54f, 0.57f, 0.64f);
        int rows = 3;
        // 直线叠瓦（每行三段折线：左斜-短横-右斜，行间错位半瓦）
        // 直线叠瓦（每行三段折线：左斜-短横-右斜，行间错位半瓦）
        for (int r = 0; r < rows; r++)
        {
            float ry = c.Position.Y + u * 1.8f + r * (roofH - u * 1.8f) / rows;
            float rw = t / 4f;
            var a = new Vector2(c.Position.X, ry);
            var b = new Vector2(c.Position.X + t * 0.25f, ry - (roofH - u * 1.8f) / rows * 0.45f);
            var cc = new Vector2(c.Position.X + t * 0.75f, ry - (roofH - u * 1.8f) / rows * 0.45f);
            var dd = new Vector2(c.Position.X + t, ry);
            d.DrawLine(a, b, tileHi, u);
            d.DrawLine(b, cc, tileHi, u);
            d.DrawLine(cc, dd, tileHi, u);
            // 第二行错位半瓦，形成鳞片交错
            float r2y = ry + (roofH - u * 1.8f) / rows * 0.45f;
            if (r < rows - 1)
            {
                d.DrawLine(new Vector2(c.Position.X + t * 0.125f, r2y), new Vector2(c.Position.X + t * 0.375f, r2y), new Color(0.34f, 0.36f, 0.42f), u);
                d.DrawLine(new Vector2(c.Position.X + t * 0.625f, r2y), new Vector2(c.Position.X + t * 0.875f, r2y), new Color(0.34f, 0.36f, 0.42f), u);
            }
        }
        // 檐口双层阴影
        d.DrawRect(new Rect2(c.Position + new Vector2(0, roofH - u * 1.2f), new Vector2(t, u * 1.2f)), new Color(0.14f, 0.15f, 0.19f), true);
        d.DrawRect(new Rect2(c.Position + new Vector2(0, roofH), new Vector2(t, u * 0.8f)), new Color(0.40f, 0.42f, 0.48f), true);
        // 砖墙立面：丁砖排布（长砖+丁砖交错）+ 顶部窗（精修）
        var brickR = new Rect2(c.Position + new Vector2(0, roofH + u * 0.8f), new Vector2(t, t - roofH - u * 0.8f));
        d.DrawRect(brickR, new Color(0.64f, 0.44f, 0.33f), true);
        var mortar = new Color(0.84f, 0.78f, 0.70f);
        float bh = (t - roofH - u * 0.8f) / 3f;
        for (int r2 = 1; r2 < 3; r2++)
            d.DrawRect(new Rect2(c.Position + new Vector2(0, roofH + u * 0.8f + r2 * bh), new Vector2(t, u)), mortar, true);
        for (int r3 = 0; r3 < 3; r3++)
        {
            float off = (r3 % 2 == 0) ? t * 0.42f : t * 0.70f;
            d.DrawRect(new Rect2(c.Position + new Vector2(off, roofH + u * 0.8f + r3 * bh), new Vector2(u, bh)), mortar, true);
        }
        // 墙面高光（左上受光面）
        d.DrawRect(new Rect2(c.Position + new Vector2(0, roofH + u * 0.8f), new Vector2(t * 0.12f, t - roofH - u * 0.8f)), new Color(0.72f, 0.52f, 0.40f), true);
    }


    /// 门：精修——门楣匾额+双扇木纹+兽首门环+门槛
    public static void Door(Node2D d, Rect2 c, float t)
    {
        float u = lw(t);
        // 门框（石质）
        d.DrawRect(c, new Color(0.52f, 0.50f, 0.46f), true);
        // 门楣匾额（黑底金字）
        d.DrawRect(new Rect2(c.Position + new Vector2(t * 0.18f, t * 0.06f), new Vector2(t * 0.64f, t * 0.16f)), new Color(0.12f, 0.10f, 0.08f), true);
        d.DrawRect(new Rect2(c.Position + new Vector2(t * 0.28f, t * 0.10f), new Vector2(t * 0.10f, t * 0.08f)), new Color(0.90f, 0.78f, 0.35f), true);
        d.DrawRect(new Rect2(c.Position + new Vector2(t * 0.46f, t * 0.10f), new Vector2(t * 0.10f, t * 0.08f)), new Color(0.90f, 0.78f, 0.35f), true);
        d.DrawRect(new Rect2(c.Position + new Vector2(t * 0.62f, t * 0.10f), new Vector2(t * 0.08f, t * 0.08f)), new Color(0.90f, 0.78f, 0.35f), true);
        // 双扇门（各半，木纹竖条 + 边框）
        var doorCol = new Rect2(c.Position + new Vector2(t * 0.10f, t * 0.26f), new Vector2(t * 0.80f, t * 0.62f));
        d.DrawRect(doorCol, new Color(0.44f, 0.29f, 0.16f), true);
        var plank = new Color(0.36f, 0.23f, 0.12f);
        for (int k = 1; k < 6; k++)
            d.DrawRect(new Rect2(c.Position + new Vector2(t * 0.10f + t * 0.80f * k / 6f, t * 0.26f), new Vector2(u, t * 0.62f)), plank, true);
        // 中缝
        d.DrawRect(new Rect2(c.Position + new Vector2(t * 0.495f, t * 0.26f), new Vector2(u * 0.8f, t * 0.62f)), new Color(0.20f, 0.13f, 0.07f), true);
        // 兽首门环（双环+底座）
        var ring = new Color(0.88f, 0.72f, 0.28f);
        var ringD = new Color(0.62f, 0.48f, 0.16f);
        for (int s = 0; s < 2; s++)
        {
            float cx = c.Position.X + t * (s == 0 ? 0.32f : 0.68f);
            d.DrawCircle(new Vector2(cx, c.Position.Y + t * 0.50f), t * 0.055f, ringD);
            d.DrawArc(new Vector2(cx, c.Position.Y + t * 0.56f), t * 0.06f, 0, 6.28318f, 10, ring, u, false);
            d.DrawCircle(new Vector2(cx, c.Position.Y + t * 0.50f), t * 0.03f, ring);
        }
        // 门槛
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.90f), new Vector2(t, t * 0.10f)), new Color(0.58f, 0.55f, 0.50f), true);
    }


    /// 井：精修——辘轳支架+吊桶绳+石圈分段高光+深水反光
    public static void Well(Node2D d, Rect2 c, float t)
    {
        float u = lw(t);
        // 地面底（草色，井台是圆石台）
        d.DrawRect(c, new Color(0.36f, 0.52f, 0.30f), true);
        // 石台（圆形大石盘，两层）
        d.DrawCircle(c.Position + new Vector2(t * 0.5f, t * 0.55f), t * 0.46f, new Color(0.58f, 0.58f, 0.60f));
        d.DrawCircle(c.Position + new Vector2(t * 0.5f, t * 0.55f), t * 0.36f, new Color(0.48f, 0.48f, 0.52f));
        // 深水面 + 高光波
        d.DrawCircle(c.Position + new Vector2(t * 0.5f, t * 0.55f), t * 0.26f, new Color(0.12f, 0.18f, 0.28f));
        d.DrawArc(new Vector2(c.Position.X + t * 0.42f, c.Position.Y + t * 0.50f), t * 0.10f, 3.5f, 5.5f, 8, new Color(0.40f, 0.55f, 0.75f), u, false);
        // 石圈分段（8 块石头拼环，间隔亮缝）
        var stone = new Color(0.62f, 0.63f, 0.66f);
        for (int k = 0; k < 8; k++)
        {
            float ang = k * 0.7854f;
            d.DrawCircle(c.Position + new Vector2(t * 0.5f, t * 0.55f) + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * t * 0.42f, t * 0.085f, stone);
        }
        // 辘轳支架（两根斜柱+横轴）
        var wood = new Color(0.42f, 0.30f, 0.18f);
        d.DrawLine(new Vector2(c.Position.X + t * 0.18f, c.Position.Y + t * 0.52f), new Vector2(c.Position.X + t * 0.30f, c.Position.Y + t * 0.05f), wood, u * 2);
        d.DrawLine(new Vector2(c.Position.X + t * 0.82f, c.Position.Y + t * 0.52f), new Vector2(c.Position.X + t * 0.70f, c.Position.Y + t * 0.05f), wood, u * 2);
        d.DrawLine(new Vector2(c.Position.X + t * 0.28f, c.Position.Y + t * 0.06f), new Vector2(c.Position.X + t * 0.72f, c.Position.Y + t * 0.06f), wood, u * 2);
        // 吊绳+吊桶
        d.DrawLine(new Vector2(c.Position.X + t * 0.5f, c.Position.Y + t * 0.06f), new Vector2(c.Position.X + t * 0.5f, c.Position.Y + t * 0.36f), new Color(0.30f, 0.24f, 0.16f), u);
        d.DrawRect(new Rect2(c.Position + new Vector2(t * 0.42f, t * 0.34f), new Vector2(t * 0.16f, t * 0.12f)), new Color(0.48f, 0.34f, 0.20f), true);
    }


    /// 草地：精修——双色草底+多层草簇+三色野花丛+明暗微地形
    /// 草地：density 1=城内精修 / 0.4=世界图素雅（草簇/野花/微地形按密度缩放）
    public static void Grass(Node2D d, Rect2 c, float t, int gx, int gy, float density = 1f)
    {
        float u = lw(t);
        // NES 调色板对齐：C1A(12,147,0) 主草 + C19(56,135,0) 暗草
        d.DrawRect(c, new Color(0x0C/255f, 0x93/255f, 0x00/255f), true);
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.5f), new Vector2(t, t * 0.5f)), new Color(0x38/255f, 0x87/255f, 0x00/255f), true);
        if (density < 1f)
        {
        if (density < 1f)
        {
            // 世界图（FC 原版偏素）：双色底 + 1/2 概率 2 根草
            var g1 = new Color(0.24f, 0.48f, 0.20f);
            uint hg = Hash(gx, gy, 7);
            if (hg % 2 == 0)
            {
                for (int k = 0; k < 2; k++)
                {
                    uint h = Hash(gx, gy, (uint)k);
                    float px = c.Position.X + (h % 1000) / 1000f * (t - t * 0.2f) + t * 0.1f;
                    float py = c.Position.Y + ((h >> 10) % 1000) / 1000f * (t - t * 0.25f) + t * 0.12f;
                    d.DrawLine(new Vector2(px, py), new Vector2(px, py - t * 0.16f), g1, u);
                    d.DrawLine(new Vector2(px, py), new Vector2(px + t * 0.06f, py - t * 0.11f), g1, u);
                }
            }
            return;
        }
        
        // 深色斑块（自然草地感）
        uint hb = Hash(gx, gy, 77);
        d.DrawRect(new Rect2(c.Position + new Vector2((hb % 40) / 100f * t, ((hb >> 8) % 40) / 100f * t), new Vector2(t * 0.3f, t * 0.2f)), new Color(0.27f, 0.50f, 0.23f), true);
        // 草簇（5-7 根三笔小草，两色分层）
        var gc1 = new Color(0.24f, 0.48f, 0.20f);
        var gc2 = new Color(0.42f, 0.68f, 0.34f);
        int tufts = 5 + (int)(Hash(gx, gy, 1) % 3);
        for (int k = 0; k < tufts; k++)
        {
            uint h = Hash(gx, gy, (uint)k);
            float px = c.Position.X + (h % 1000) / 1000f * (t - t * 0.2f) + t * 0.1f;
            float py = c.Position.Y + ((h >> 10) % 1000) / 1000f * (t - t * 0.25f) + t * 0.12f;
            var col = (h >> 20) % 2 == 0 ? gc1 : gc2;
            d.DrawLine(new Vector2(px, py), new Vector2(px - t * 0.05f, py - t * 0.14f), col, u);
            d.DrawLine(new Vector2(px, py), new Vector2(px, py - t * 0.17f), col, u);
            d.DrawLine(new Vector2(px, py), new Vector2(px + t * 0.05f, py - t * 0.13f), col, u);
        }
        // 野花丛
        uint hf = Hash(gx, gy, 88);
        if (hf % 6 == 0)
        {
            var fc = hf % 3 == 0 ? new Color(0.95f, 0.92f, 0.95f) : hf % 3 == 1 ? new Color(0.95f, 0.85f, 0.40f) : new Color(0.90f, 0.60f, 0.80f);
            float fx = c.Position.X + (hf % 55) / 100f * t + t * 0.15f;
            float fy = c.Position.Y + ((hf >> 6) % 55) / 100f * t + t * 0.15f;
            d.DrawCircle(new Vector2(fx, fy), t * 0.045f, fc);
        }
    }
    }


    public static void Road(Node2D d, Rect2 c, float t, int gx, int gy)
    {
        float u = lw(t);
        d.DrawRect(c, new Color(0.82f, 0.70f, 0.48f), true);
        // 上层浅土（中央亮带）
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.15f), new Vector2(t, t * 0.7f)), new Color(0.86f, 0.75f, 0.53f), true);
        // 双车辙（深土色平行线）
        var rut = new Color(0.64f, 0.52f, 0.33f);
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.32f), new Vector2(t, u)), rut, true);
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.66f), new Vector2(t, u)), rut, true);
        // 碎石板（固定随机 4-5 块小石板）
        var slab = new Color(0.74f, 0.62f, 0.42f);
        for (int k = 0; k < 5; k++)
        {
            uint h = Hash(gx, gy, (uint)(30 + k));
            float px = c.Position.X + (h % 1000) / 1000f * (t - t * 0.18f);
            float py = c.Position.Y + ((h >> 10) % 1000) / 1000f * (t - t * 0.14f);
            d.DrawRect(new Rect2(new Vector2(px, py), new Vector2(t * 0.13f, t * 0.09f)), slab, true);
        }
        // 路边草侵（上下边缘小草，连接草地）
        var eg = new Color(0.34f, 0.58f, 0.28f);
        uint he = Hash(gx, gy, 41);
        d.DrawLine(new Vector2(c.Position.X + (he % 50) / 100f * t, c.Position.Y), new Vector2(c.Position.X + (he % 50) / 100f * t + t * 0.2f, c.Position.Y), eg, u);
        d.DrawLine(new Vector2(c.Position.X + ((he >> 8) % 50) / 100f * t, c.Position.Y + t), new Vector2(c.Position.X + ((he >> 8) % 50) / 100f * t - t * 0.2f, c.Position.Y + t), eg, u);
    }

    /// 山：精修——三层山脊+积雪顶光+岩壁纹理
    public static void Mountain(Node2D d, Rect2 c, float t)
    {
        float u = lw(t);
        d.DrawRect(c, new Color(0.50f, 0.44f, 0.40f), true);
        // 远山（浅）
        float bx1 = c.Position.X + t * 0.25f, by1 = c.Position.Y + t * 0.72f;
        d.DrawLine(new Vector2(bx1 - t * 0.24f, by1), new Vector2(bx1, by1 - t * 0.30f), new Color(0.62f, 0.56f, 0.52f), u);
        d.DrawLine(new Vector2(bx1, by1 - t * 0.30f), new Vector2(bx1 + t * 0.24f, by1), new Color(0.62f, 0.56f, 0.52f), u);
        // 主山（深+雪顶）
        float bx2 = c.Position.X + t * 0.62f, by2 = c.Position.Y + t * 0.80f;
        var mC = new Color(0.56f, 0.46f, 0.42f);
        d.DrawLine(new Vector2(bx2 - t * 0.30f, by2), new Vector2(bx2, by2 - t * 0.42f), mC, u * 2);
        d.DrawLine(new Vector2(bx2, by2 - t * 0.42f), new Vector2(bx2 + t * 0.30f, by2), mC, u * 2);
        // 雪顶（小三角白）
        d.DrawLine(new Vector2(bx2 - t * 0.07f, by2 - t * 0.325f), new Vector2(bx2, by2 - t * 0.42f), new Color(0.92f, 0.93f, 0.95f), u);
        d.DrawLine(new Vector2(bx2, by2 - t * 0.42f), new Vector2(bx2 + t * 0.07f, by2 - t * 0.325f), new Color(0.92f, 0.93f, 0.95f), u);
        // 岩壁横纹
        var rock = new Color(0.44f, 0.37f, 0.34f);
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.84f), new Vector2(t, u)), rock, true);
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.92f), new Vector2(t, u)), rock, true);
    }

    /// 林：精修——三树冠层次+高光斑+双树干+根部阴影
    public static void Forest(Node2D d, Rect2 c, float t)
    {
        float u = lw(t);
        d.DrawRect(c, new Color(0.14f, 0.30f, 0.16f), true);
        // 地面落叶（浅斑）
        d.DrawCircle(c.Position + new Vector2(t * 0.3f, t * 0.8f), t * 0.10f, new Color(0.24f, 0.40f, 0.22f));
        // 后树（暗）
        d.DrawCircle(c.Position + new Vector2(t * 0.30f, t * 0.36f), t * 0.26f, new Color(0.18f, 0.38f, 0.20f));
        // 前树（亮三层：外冠/中冠/高光斑）
        d.DrawCircle(c.Position + new Vector2(t * 0.66f, t * 0.44f), t * 0.28f, new Color(0.24f, 0.48f, 0.26f));
        d.DrawCircle(c.Position + new Vector2(t * 0.60f, t * 0.38f), t * 0.16f, new Color(0.30f, 0.56f, 0.32f));
        d.DrawCircle(c.Position + new Vector2(t * 0.55f, t * 0.32f), t * 0.06f, new Color(0.42f, 0.66f, 0.42f));
        // 双树干（粗细+根部阴影）
        d.DrawRect(new Rect2(c.Position + new Vector2(t * 0.62f, t * 0.66f), new Vector2(t * 0.08f, t * 0.24f)), new Color(0.38f, 0.27f, 0.16f), true);
        d.DrawRect(new Rect2(c.Position + new Vector2(t * 0.27f, t * 0.58f), new Vector2(t * 0.06f, t * 0.20f)), new Color(0.32f, 0.23f, 0.14f), true);
        d.DrawRect(new Rect2(c.Position + new Vector2(t * 0.20f, t * 0.80f), new Vector2(t * 0.55f, t * 0.06f)), new Color(0.10f, 0.22f, 0.12f), true);
    }

    /// 水：精修——三阶波光+岸线泡沫+闪光点（frame 动画）
    public static void Water(Node2D d, Rect2 c, float t, int frame, int gx, int gy)
    {
        float u = lw(t);
        d.DrawRect(c, new Color(0.20f, 0.42f, 0.68f), true);
        // 深水层
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.55f), new Vector2(t, t * 0.45f)), new Color(0.16f, 0.36f, 0.60f), true);
        // 三阶波纹线（frame 交替错位）
        var w1 = new Color(0.42f, 0.62f, 0.86f);
        var w2 = new Color(0.55f, 0.74f, 0.92f);
        float o1 = frame % 2 == 0 ? 0f : t * 0.22f;
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.22f + o1), new Vector2(t, u)), w1, true);
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.48f - o1), new Vector2(t, u)), w1, true);
        d.DrawRect(new Rect2(c.Position + new Vector2(0, t * 0.72f + o1 * 0.5f), new Vector2(t, u)), w2, true);
        // 闪光点（固定随机 2 处，亮白）
        uint h = Hash(gx, gy, 66);
        d.DrawCircle(c.Position + new Vector2((h % 1000) / 1000f * t, ((h >> 10) % 1000) / 1000f * t * 0.5f), t * 0.035f, new Color(0.95f, 0.98f, 1f));
    }



    private static float lw(float t) => System.Math.Max(1f, t / 24f);
}
