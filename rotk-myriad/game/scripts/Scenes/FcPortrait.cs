using Godot;

namespace Tstd.Scenes;

/// FC 原版复刻敌将大立绘 v2（精修）：64x72 逻辑像素，圆脸弧盔+披风垂坠+甲片明暗+描边
public static class FcPortrait
{
    /// 稳定字符串哈希（FNV-1a 变体）：跨进程/跨运行确定——string.GetHashCode() 在 .NET 按进程随机化，
    /// 同战斗每次启动背景色/立绘配色会变（P2-7）。对外公开供战斗背景选型等同类需求复用。
    public static uint Hash(string s)
    {
        uint h = 2166136261;
        foreach (var ch in s) { h ^= ch; h *= 16777619; }
        return (h ^ (h >> 15)) * 2246822519u;
    }

    public static void Draw(Node2D d, Vector2 cell, float u, string id, bool dead)
    {
        uint h = Hash(id);
        var templates = new (Color armor, Color cloth, Color trim, int weapon)[]
        {
            (new(0.60f, 0.24f, 0.22f), new(0.36f, 0.17f, 0.15f), new(0.88f, 0.74f, 0.30f), 0),
            (new(0.34f, 0.38f, 0.48f), new(0.22f, 0.24f, 0.32f), new(0.88f, 0.88f, 0.92f), 1),
            (new(0.30f, 0.46f, 0.34f), new(0.19f, 0.32f, 0.22f), new(0.92f, 0.78f, 0.35f), 2),
            (new(0.47f, 0.42f, 0.56f), new(0.30f, 0.27f, 0.38f), new(0.75f, 0.85f, 0.92f), 3)
        };
        var (armor, cloth, trim, weapon) = templates[h % 4];
        var skin = new Color(0.94f, 0.78f, 0.62f);
        var hair = new Color(0.13f, 0.11f, 0.10f);
        var dark = new Color(0.09f, 0.08f, 0.08f);
        var gold = new Color(0.92f, 0.78f, 0.32f);
        if (dead) { armor = new Color(0.34f, 0.34f, 0.37f); cloth = new Color(0.24f, 0.24f, 0.27f); trim = new Color(0.42f, 0.42f, 0.44f); gold = new Color(0.55f, 0.50f, 0.42f); }

        void R(float x, float y, float w, float hh, Color c)
            => d.DrawRect(new Rect2(cell + new Vector2(x * u, y * u), new Vector2(w * u, hh * u)), c, true);
        void C(float x, float y, float r, Color c)
            => d.DrawCircle(cell + new Vector2(x * u, y * u), r * u, c);
        void Arc(float x, float y, float r, float a0, float a1, Color c, float w)
            => d.DrawArc(cell + new Vector2(x * u, y * u), r * u, a0, a1, 12, c, w * u, false);
        void Line(float x1, float y1, float x2, float y2, Color c, float w)
            => d.DrawLine(cell + new Vector2(x1 * u, y1 * u), cell + new Vector2(x2 * u, y2 * u), c, w * u);

        // ===== 底影 =====
        d.DrawSetTransform(cell + new Vector2(32 * u, 71 * u), 0f, new Vector2(1f, 0.3f));
        d.DrawCircle(Vector2.Zero, 22 * u, new Color(0f, 0f, 0f, 0.5f));
        d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // ===== 披风（背后，下摆弧垂）=====
        R(13, 16, 38, 44, dark);              // 轮廓
        R(14, 18, 36, 40, cloth);             // 主体
        R(43, 18, 7, 40, new Color(0f, 0f, 0f, 0.18f));  // 右侧暗
        Arc(32, 57, 18f, 0.05f, 3.14f, cloth, 5f);       // 下摆圆弧
        Arc(32, 56, 19f, 0.05f, 3.14f, trim, 1.2f);      // 下摆金边

        // ===== 头（圆脸）=====
        C(32, 16, 13, dark);                   // 轮廓
        C(32, 16, 12, skin);                   // 脸
        Arc(32, 16, 12f, 4.2f, 5.6f, new Color(0.82f, 0.62f, 0.46f), 2.4f);  // 右下侧影
        // 巾/盔下半
        R(18, 12, 28, 4, hair);
        // 眉（威眉）
        Line(23, 21, 29, 24, hair, 1.6f);
        Line(35, 24, 41, 21, hair, 1.6f);
        // 眼（瞪眼+白）
        R(24, 24, 5, 3, new Color(0.95f, 0.95f, 0.95f));
        R(35, 24, 5, 3, new Color(0.95f, 0.95f, 0.95f));
        R(26, 25, 2, 2, dark);
        R(36, 25, 2, 2, dark);
        // 鼻
        Line(32, 27, 32, 31, new Color(0.80f, 0.60f, 0.44f), 1.2f);
        // 胡须（络腮）
        R(24, 35, 16, 5, hair);
        Arc(32, 34, 7.5f, 0.1f, 3.04f, hair, 2.2f);
        // 嘴
        Line(28, 38, 36, 38, new Color(0.52f, 0.30f, 0.24f), 1.2f);

        // ===== 头盔（圆顶+顶缨+面甲）=====
        R(16, 1, 32, 12, dark);
        d.DrawSetTransform(cell + new Vector2(32 * u, 8 * u), 0f, Vector2.One);
        d.DrawCircle(Vector2.Zero, 15 * u, armor);
        d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        R(16, 8, 32, 5, armor);
        // 盔前沿（金属亮带）
        Arc(32, 12, 15f, 3.25f, 6.08f, trim, 2.2f);
        // 顶缨（红缨+金座）
        C(32, -1, 2.2f, gold);
        C(32, -3, 2.6f, new Color(0.90f, 0.28f, 0.22f));
        C(31, -3.5f, 1.0f, new Color(1f, 0.55f, 0.45f));
        // 两侧盔叶（护耳）
        C(15, 12, 4.2f, armor);
        C(49, 12, 4.2f, armor);
        C(15, 12, 2.2f, cloth);
        C(49, 12, 2.2f, cloth);

        // ===== 身甲 =====
        R(16, 24, 32, 28, dark);               // 轮廓
        R(17, 25, 30, 26, armor);
        R(38, 25, 9, 26, new Color(0f, 0f, 0f, 0.16f));  // 右侧暗
        // 甲片（三横排）
        for (int r2 = 0; r2 < 3; r2++)
        {
            float yy = 27 + r2 * 8;
            R(19, yy, 26, 3, trim);
            R(19, yy + 3, 26, 5, armor);
        }
        // 中心深缝（前开襟）
        R(31, 27, 2, 24, cloth);
        // 甲环（左右）
        C(19, 38, 2.6f, trim);
        C(45, 38, 2.6f, trim);
        // 腰带+玉佩
        R(18, 50, 28, 4, new Color(0.17f, 0.14f, 0.11f));
        C(32, 52, 2.2f, gold);
        Line(32, 54, 32, 60, new Color(0.85f, 0.72f, 0.30f), 1.2f);
        // 腿甲
        R(18, 54, 12, 12, cloth);
        R(34, 54, 12, 12, cloth);
        // 战靴
        R(18, 66, 14, 4, dark);
        R(32, 66, 14, 4, dark);
        R(18, 66, 14, 1.4f, new Color(1f, 1f, 1f, 0.10f));
        R(32, 66, 14, 1.4f, new Color(1f, 1f, 1f, 0.10f));

        // ===== 武器剪影 =====
        var steel = new Color(0.82f, 0.86f, 0.92f);
        switch (weapon)
        {
            case 0: // 大刀
                Line(47, 6, 58, 46, new Color(0.30f, 0.21f, 0.14f), 3f);
                Arc(45, 7, 8f, 0.3f, 2.1f, steel, 3f);
                C(47, 6, 2f, gold);
                break;
            case 1: // 长枪
                Line(55, -3, 55, 66, new Color(0.35f, 0.25f, 0.16f), 2.4f);
                Line(55, -5, 55, 9, steel, 3f);
                C(55, -6, 1.6f, new Color(0.90f, 0.30f, 0.24f));
                break;
            case 2: // 双剑
                Line(9, 20, 15, 46, steel, 2.6f);
                Line(15, 20, 9, 46, steel, 2.6f);
                C(12, 18, 2f, gold);
                break;
            default: // 羽扇
                for (int f2 = 0; f2 < 5; f2++)
                    Line(46, 25 + f2 * 3, 53 + f2 * 1.5f, 21 + f2 * 3.6f, new Color(0.92f, 0.90f, 0.80f), 1.8f);
                C(46, 25, 2f, gold);
                break;
        }

        // 倒地影
        if (dead)
        {
            d.DrawSetTransform(cell + new Vector2(32 * u, 71 * u), 0f, new Vector2(1f, 0.3f));
            d.DrawCircle(Vector2.Zero, 22 * u, new Color(0f, 0f, 0f, 0.55f));
            d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
