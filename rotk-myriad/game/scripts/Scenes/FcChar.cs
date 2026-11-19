using Godot;
using Tstd.Core;

namespace Tstd.Scenes;

/// FC 原版复刻角色像素库：16x16 逻辑像素小人（冠盔/铠甲/腰带/佩剑/4向2帧行走）
public static class FcChar
{
    public class Palette
    {
        public Color Crown;    // 冠/盔
        public Color Hair;     // 发
        public Color Skin;     // 肤
        public Color Cloth;    // 袍/甲主体
        public Color Cloth2;   // 甲片暗部
        public Color Belt;     // 腰带
        public Color Pants;    // 裤
        public Color Boot;     // 靴
        public Color Outline;  // 轮廓
    }

    /// 预设调色板（按身份）
    public static Palette Lord() => new() { Crown = new(0.95f, 0.80f, 0.30f), Hair = new(0.15f, 0.12f, 0.10f), Skin = new(0.96f, 0.80f, 0.64f), Cloth = new(0.30f, 0.55f, 0.30f), Cloth2 = new(0.22f, 0.42f, 0.22f), Belt = new(0.16f, 0.13f, 0.10f), Pants = new(0.85f, 0.82f, 0.74f), Boot = new(0.30f, 0.22f, 0.14f), Outline = new(0.10f, 0.08f, 0.08f) };
    public static Palette General() => new() { Crown = new(0.45f, 0.48f, 0.55f), Hair = new(0.12f, 0.10f, 0.10f), Skin = new(0.96f, 0.80f, 0.64f), Cloth = new(0.55f, 0.22f, 0.20f), Cloth2 = new(0.42f, 0.16f, 0.15f), Belt = new(0.16f, 0.13f, 0.10f), Pants = new(0.35f, 0.33f, 0.30f), Boot = new(0.25f, 0.20f, 0.16f), Outline = new(0.10f, 0.08f, 0.08f) };
    public static Palette Strategist() => new() { Crown = new(0.90f, 0.88f, 0.82f), Hair = new(0.15f, 0.12f, 0.10f), Skin = new(0.96f, 0.80f, 0.64f), Cloth = new(0.28f, 0.34f, 0.55f), Cloth2 = new(0.20f, 0.26f, 0.42f), Belt = new(0.16f, 0.13f, 0.10f), Pants = new(0.80f, 0.78f, 0.70f), Boot = new(0.30f, 0.24f, 0.18f), Outline = new(0.10f, 0.08f, 0.08f) };
    public static Palette Civilian() => new() { Crown = new(0.35f, 0.28f, 0.20f), Hair = new(0.15f, 0.12f, 0.10f), Skin = new(0.94f, 0.78f, 0.62f), Cloth = new(0.62f, 0.55f, 0.42f), Cloth2 = new(0.50f, 0.44f, 0.33f), Belt = new(0.30f, 0.25f, 0.18f), Pants = new(0.55f, 0.48f, 0.36f), Boot = new(0.32f, 0.26f, 0.18f), Outline = new(0.10f, 0.08f, 0.08f) };
    public static Palette Enemy() => new() { Crown = new(0.38f, 0.40f, 0.45f), Hair = new(0.12f, 0.10f, 0.10f), Skin = new(0.92f, 0.74f, 0.58f), Cloth = new(0.45f, 0.45f, 0.50f), Cloth2 = new(0.34f, 0.34f, 0.38f), Belt = new(0.15f, 0.13f, 0.11f), Pants = new(0.30f, 0.28f, 0.26f), Boot = new(0.22f, 0.18f, 0.15f), Outline = new(0.10f, 0.08f, 0.08f) };

    /// 绘制像素小人（cell=tile 左上角，t=格尺寸，facing 0下/1上/2左/3右，frame 行走帧）
    public static void Draw(Node2D d, Vector2 cell, float t, int facing, int frame, Palette p)
    {
        float pu = t / 16f;   // 逻辑像素
        var O = cell;

        void R(float cx, float cy, float w, float h, Color col)
            => d.DrawRect(new Rect2(O + new Vector2(cx * pu, cy * pu), new Vector2(w * pu, h * pu)), col, true);

        // 底影（椭圆近似：扁矩形）
        R(4, 14.6f, 8, 1.2f, new Color(0f, 0f, 0f, 0.30f));

        // 轮廓底（深色略大块，让角色浮出背景）
        R(4.2f, 1.2f, 7.6f, 13.6f, p.Outline);

        bool back = facing == 1;
        bool side = facing == 2 || facing == 3;

        // ===== 头部（行 2~7）=====
        // 冠/盔（主公金冠 / 武将铁盔 / 文士方巾 / 百姓髻）
        if (!back) R(4.5f, 1.4f, 7, 2.2f, p.Crown);
        else R(4.5f, 1.4f, 7, 3.4f, p.Crown);
        // 盔缨（武将特征：顶上红点）——由 Crown 色亮暗区分，此处统一画顶珠
        R(7.4f, 0.7f, 1.2f, 1.2f, p.Crown);

        // 脸
        if (!back)
        {
            R(5.2f, 3.6f, 5.6f, 3.2f, p.Skin);
            // 眼睛（正面两点 / 侧面一点）
            if (!side)
            {
                R(6.1f, 4.5f, 1.0f, 1.0f, p.Hair);
                R(8.9f, 4.5f, 1.0f, 1.0f, p.Hair);
            }
            else
            {
                float ex = facing == 3 ? 8.9f : 6.1f;
                R(ex, 4.5f, 1.0f, 1.0f, p.Hair);
            }
        }
        else
        {
            // 背面：后脑发
            R(5.2f, 3.6f, 5.6f, 3.2f, p.Hair);
        }

        // ===== 身体（行 7~12）=====
        R(5.0f, 7.0f, 6.0f, 4.6f, p.Cloth);
        // 肩甲（两侧突出）
        R(4.2f, 7.2f, 1.0f, 2.0f, p.Cloth2);
        R(10.8f, 7.2f, 1.0f, 2.0f, p.Cloth2);
        // 甲片暗部（胸前两道）
        R(6.2f, 8.2f, 3.6f, 0.8f, p.Cloth2);
        // 腰带 + 金扣
        R(5.0f, 10.6f, 6.0f, 1.0f, p.Belt);
        R(7.4f, 10.6f, 1.2f, 1.0f, new Color(0.90f, 0.75f, 0.30f));
        // 佩剑（腰侧：金柄+深鞘）
        float sx = facing == 3 ? 11.2f : 3.6f;
        R(sx, 8.6f, 1.0f, 1.0f, new Color(0.90f, 0.75f, 0.30f));
        R(sx, 9.6f, 1.0f, 2.2f, p.Outline);

        // ===== 手臂（行走摆动）=====
        float armSw = frame == 1 ? 0.6f : -0.2f;
        if (!side)
        {
            R(4.2f, 7.4f + armSw, 0.9f, 3.2f, p.Cloth2);
            R(10.9f, 7.4f - armSw, 0.9f, 3.2f, p.Cloth2);
        }
        else
        {
            float ax = facing == 3 ? 10.9f : 4.2f;
            R(ax, 7.4f + armSw, 0.9f, 3.2f, p.Cloth2);
        }

        // ===== 腿与靴（行 11.6~14.5，两帧行走交替）=====
        if (frame == 1)
        {
            R(5.4f, 11.6f, 2.0f, 2.0f, p.Pants);
            R(8.6f, 11.6f, 2.0f, 1.6f, p.Pants);
            R(5.3f, 13.4f, 2.2f, 1.2f, p.Boot);
            R(8.5f, 13.0f, 2.2f, 1.2f, p.Boot);
        }
        else
        {
            R(5.4f, 11.6f, 2.0f, 1.6f, p.Pants);
            R(8.6f, 11.6f, 2.0f, 2.0f, p.Pants);
            R(5.3f, 13.0f, 2.2f, 1.2f, p.Boot);
            R(8.5f, 13.4f, 2.2f, 1.2f, p.Boot);
        }
    }
}
