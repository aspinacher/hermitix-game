using Godot;
using Tstd.Core;

namespace Tstd.Scenes;

/// FC 原版复刻角色像素库 v2（精修）：16x16 逻辑网格，圆脸弧盔+甲片明暗+披风垂坠+描边
public static class FcChar
{
    public class Palette
    {
        public Color Crown;    // 冠/盔
        public Color Hair;
        public Color Skin;
        public Color Cloth;
        public Color Cloth2;   // 暗部
        public Color Belt;
        public Color Pants;
        public Color Boot;
        public Color Outline;
    }

    public static Palette Lord() => new() { Crown = new(0.95f, 0.80f, 0.30f), Hair = new(0.15f, 0.12f, 0.10f), Skin = new(0.97f, 0.83f, 0.67f), Cloth = new(0.30f, 0.55f, 0.30f), Cloth2 = new(0.20f, 0.42f, 0.21f), Belt = new(0.16f, 0.13f, 0.10f), Pants = new(0.88f, 0.85f, 0.78f), Boot = new(0.30f, 0.22f, 0.14f), Outline = new(0.09f, 0.08f, 0.07f) };
    public static Palette General() => new() { Crown = new(0.48f, 0.51f, 0.58f), Hair = new(0.12f, 0.10f, 0.10f), Skin = new(0.97f, 0.83f, 0.67f), Cloth = new(0.58f, 0.24f, 0.22f), Cloth2 = new(0.42f, 0.16f, 0.15f), Belt = new(0.16f, 0.13f, 0.10f), Pants = new(0.36f, 0.34f, 0.31f), Boot = new(0.25f, 0.20f, 0.16f), Outline = new(0.09f, 0.08f, 0.07f) };
    public static Palette Strategist() => new() { Crown = new(0.92f, 0.90f, 0.84f), Hair = new(0.15f, 0.12f, 0.10f), Skin = new(0.97f, 0.83f, 0.67f), Cloth = new(0.30f, 0.36f, 0.58f), Cloth2 = new(0.20f, 0.26f, 0.42f), Belt = new(0.16f, 0.13f, 0.10f), Pants = new(0.82f, 0.80f, 0.72f), Boot = new(0.30f, 0.24f, 0.18f), Outline = new(0.09f, 0.08f, 0.07f) };
    public static Palette Civilian() => new() { Crown = new(0.36f, 0.29f, 0.21f), Hair = new(0.15f, 0.12f, 0.10f), Skin = new(0.96f, 0.81f, 0.65f), Cloth = new(0.65f, 0.58f, 0.44f), Cloth2 = new(0.50f, 0.44f, 0.33f), Belt = new(0.30f, 0.25f, 0.18f), Pants = new(0.56f, 0.49f, 0.37f), Boot = new(0.32f, 0.26f, 0.18f), Outline = new(0.09f, 0.08f, 0.07f) };
    public static Palette Enemy() => new() { Crown = new(0.40f, 0.42f, 0.48f), Hair = new(0.12f, 0.10f, 0.10f), Skin = new(0.94f, 0.78f, 0.62f), Cloth = new(0.48f, 0.48f, 0.53f), Cloth2 = new(0.36f, 0.36f, 0.40f), Belt = new(0.15f, 0.13f, 0.11f), Pants = new(0.31f, 0.29f, 0.27f), Boot = new(0.22f, 0.18f, 0.15f), Outline = new(0.09f, 0.08f, 0.07f) };

    /// <summary>绘制像素小人（cell=tile 左上，t=格像素，facing 0下/1上/2左/3右，frame 行走帧）</summary>
    public static void Draw(Node2D d, Vector2 cell, float t, int facing, int frame, Palette p)
    {
        float pu = t / 16f;
        var O = cell;
        float u = pu;

        void R(float x, float y, float w, float h, Color c)
            => d.DrawRect(new Rect2(O + new Vector2(x * u, y * u), new Vector2(w * u, h * u)), c, true);
        void C(float x, float y, float r, Color c)
            => d.DrawCircle(O + new Vector2(x * u, y * u), r * u, c);
        void Arc(float x, float y, float r, float a0, float a1, Color c, float w)
            => d.DrawArc(O + new Vector2(x * u, y * u), r * u, a0, a1, 10, c, w * u, false);
        void Line(float x1, float y1, float x2, float y2, Color c, float w)
            => d.DrawLine(O + new Vector2(x1 * u, y1 * u), O + new Vector2(x2 * u, y2 * u), c, w * u);

        bool back = facing == 1;

        // ===== 底影（椭圆：竖椭圆 transform）=====
        d.DrawSetTransform(O + new Vector2(8 * u, 15.4f * u), 0f, new Vector2(1f, 0.36f));
        d.DrawCircle(Vector2.Zero, 4.6f * u, new Color(0f, 0f, 0f, 0.30f));
        d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // ===== 靴（最后层先画，两帧前后错位）=====
        float bootY = frame == 1 ? 13.2f : 13.0f;
        R(5.4f, 11.4f, 2.2f, 1.9f, p.Pants);
        R(8.4f, 11.4f, 2.2f, frame == 1 ? 1.6f : 1.9f, p.Pants);
        // 靴头（圆润）
        C(6.4f, 13.5f, 1.15f, p.Boot);
        C(9.5f, frame == 1 ? 12.9f : 13.5f, 1.15f, p.Boot);
        // 靴底亮线
        Line(5.2f, 14.4f, 7.6f, 14.4f, new Color(1f, 1f, 1f, 0.12f), 0.7f);
        Line(9.0f, 14.4f, 10.9f, 14.4f, new Color(1f, 1f, 1f, 0.12f), 0.7f);

        // ===== 袍/甲主体（上肩收-下摆张的梯形层次）=====
        // 轮廓底
        R(4.4f, 7.0f, 7.2f, 5.0f, p.Outline);
        // 主体
        R(4.8f, 7.2f, 6.4f, 4.6f, p.Cloth);
        // 右侧暗部（体积感）
        R(9.4f, 7.2f, 1.6f, 4.6f, p.Cloth2);
        // 下摆（外张）
        R(4.4f, 10.4f, 7.2f, 1.8f, p.Cloth);
        R(9.4f, 10.4f, 1.8f, 1.8f, p.Cloth2);
        // 下摆圆弧线（垂坠感）
        Arc(8f, 11.9f, 3.5f, 0.15f, 2.99f, p.Cloth2, 0.6f);
        // 胸前甲片亮线
        Line(6.2f, 8.2f, 9.8f, 8.2f, new Color(1f, 1f, 1f, 0.18f), 0.7f);
        Line(6.2f, 9.4f, 9.8f, 9.4f, new Color(1f, 1f, 1f, 0.10f), 0.7f);

        // ===== 肩甲（两侧鼓包）=====
        C(4.9f, 7.8f, 1.15f, p.Cloth2);
        C(11.1f, 7.8f, 1.15f, p.Cloth2);
        C(4.9f, 7.7f, 0.8f, new Color(1f, 1f, 1f, 0.15f));
        C(11.1f, 7.7f, 0.8f, new Color(1f, 1f, 1f, 0.15f));

        // ===== 手臂（行走摆动）=====
        float sw = frame == 1 ? 0.7f : -0.2f;
        C(4.6f, 8.9f + sw * 0.6f, 0.85f, p.Cloth2);
        C(11.4f, 8.9f - sw * 0.6f, 0.85f, p.Cloth2);

        // ===== 腰带 + 金扣 =====
        R(4.8f, 9.9f, 6.4f, 1.0f, p.Belt);
        C(8.0f, 10.4f, 0.75f, new Color(0.92f, 0.78f, 0.32f));
        C(7.7f, 10.2f, 0.3f, new Color(1f, 0.95f, 0.7f));
        // 佩剑（腰侧）
        float sx = facing == 3 ? 11.6f : 4.2f;
        R(sx - 0.4f, 7.8f, 0.9f, 0.9f, new Color(0.90f, 0.75f, 0.30f));
        R(sx - 0.4f, 8.7f, 0.9f, 2.2f, p.Outline);

        // ===== 头 =====
        if (!back)
        {
            // 脸（圆）
            C(8f, 5.4f, 2.75f, p.Skin);
            // 右侧暗部
                       d.DrawSetTransform(O + new Vector2(9.4f * u, 5.9f * u), 0f, Vector2.One);
            d.DrawCircle(Vector2.Zero, 1.7f * u, new Color(0.85f, 0.66f, 0.50f));
            d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            // 发际/眉
            R(5.4f, 3.4f, 5.2f, 0.7f, p.Hair);
            // 眼（侧面单眼）
            float ex = facing == 3 ? 9.2f : facing == 2 ? 6.8f : 7.0f;
            R(ex, 5.2f, 1.0f, 1.1f, new Color(0.12f, 0.10f, 0.10f));
            if (!sideView(facing)) R(8.9f, 5.2f, 1.0f, 1.1f, new Color(0.12f, 0.10f, 0.10f));
            // 嘴
            Line(facing == 3 ? 9.4f : facing == 2 ? 6.5f : 7.6f, 6.7f, facing == 3 ? 10.1f : facing == 2 ? 7.2f : 8.4f, 6.7f, new Color(0.55f, 0.35f, 0.28f), 0.5f);
        }
        else
        {
            // 背面：全发
            C(8f, 5.4f, 2.75f, p.Hair);
            // 发中缝
            Line(8f, 3.0f, 8f, 5.0f, new Color(0.08f, 0.07f, 0.06f), 0.5f);
        }

        // ===== 冠/盔（圆顶+两侧盔叶+顶珠）=====
        R(5.4f, 1.6f, 5.2f, 2.2f, p.Outline);
        d.DrawSetTransform(O + new Vector2(8f * u, 3.4f * u), 0f, Vector2.One);
        d.DrawCircle(Vector2.Zero, 2.9f * u, p.Crown);
        d.DrawCircle(new Vector2(-2.3f * u, 0.5f * u), 2.1f * u, p.Crown);
        d.DrawRect(new Rect2(new Vector2(-2.9f * u, 0.5f * u), new Vector2(5.8f * u, 1.4f * u)), p.Crown, true);
        d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        // 盔顶珠
        C(8f, 1.2f, 0.8f, new Color(0.95f, 0.45f, 0.35f));
        // 盔前沿亮线
        Arc(8f, 3.2f, 2.7f, 3.3f, 6.1f, new Color(1f, 1f, 1f, 0.25f), 0.7f);
        // 两侧盔叶（护耳）
        C(5.2f, 4.2f, 1.0f, p.Crown);
        C(10.8f, 4.2f, 1.0f, p.Crown);
        C(5.2f, 4.2f, 0.55f, p.Cloth2);
        C(10.8f, 4.2f, 0.55f, p.Cloth2);

    }

    private static bool sideView(int facing) => facing == 2 || facing == 3;
}
