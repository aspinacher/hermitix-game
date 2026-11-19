using Godot;

namespace Tstd.Scenes;

/// FC 原版复刻敌将大立绘：64x72 逻辑像素（盔/脸/披风/铠甲/武器剪影，按 id hash 定型配色与武器）
public static class FcPortrait
{
    private static uint Hash(string s)
    {
        uint h = 2166136261;
        foreach (var ch in s) { h ^= ch; h *= 16777619; }
        return (h ^ (h >> 15)) * 2246822519u;
    }

    /// <summary>绘制敌将立绘。cell=左上角，u=像素单位，id 决定配色/武器，dead=灰色倒地影</summary>
    public static void Draw(Node2D d, Vector2 cell, float u, string id, bool dead)
    {
        uint h = Hash(id);
        // 配色（按 hash 从 4 套敌将模板取）
        var templates = new (Color armor, Color cloth, Color trim, int weapon)[]
        {
            (new(0.58f, 0.24f, 0.22f), new(0.36f, 0.18f, 0.16f), new(0.85f, 0.72f, 0.30f), 0),
            (new(0.34f, 0.38f, 0.48f), new(0.22f, 0.24f, 0.32f), new(0.88f, 0.88f, 0.92f), 1),
            (new(0.30f, 0.45f, 0.34f), new(0.20f, 0.32f, 0.22f), new(0.92f, 0.78f, 0.35f), 2),
            (new(0.47f, 0.42f, 0.55f), new(0.30f, 0.27f, 0.38f), new(0.75f, 0.85f, 0.92f), 3)
        };
        var (armor, cloth, trim, weapon) = templates[h % 4];
        var skin = new Color(0.92f, 0.76f, 0.60f);
        var hair = new Color(0.13f, 0.11f, 0.10f);
        var dark = new Color(0.10f, 0.09f, 0.09f);
        if (dead) { armor = new Color(0.35f, 0.35f, 0.38f); cloth = new Color(0.25f, 0.25f, 0.28f); trim = new Color(0.4f, 0.4f, 0.42f); }

        void R(float x, float y, float w, float hh, Color c)
            => d.DrawRect(new Rect2(cell + new Vector2(x * u, y * u), new Vector2(w * u, hh * u)), c, true);

        // 轮廓底（深色大块）
        R(12, 2, 40, 68, dark);
        // 披风（肩后大块）
        R(14, 18, 36, 46, cloth);
        // 头盔（主盔+顶缨）
        R(16, 2, 32, 16, armor);
        R(16, 2, 32, 5, trim);
        R(28, -1, 8, 5, trim);          // 盔缨
        // 面甲缝
        R(18, 12, 28, 3, dark);
        // 脸
        R(20, 8, 24, 12, skin);
        // 眼（两点+眉）
        R(24, 12, 4, 2, dark);
        R(36, 12, 4, 2, dark);
        // 胡子（武将特征）
        R(24, 18, 16, 5, hair);
        // 身甲（胸前甲片+中心亮缝）
        R(16, 24, 32, 26, armor);
        R(16, 24, 32, 4, trim);
        R(28, 28, 8, 22, cloth);        // 中心深缝
        // 甲环（左右）
        R(16, 34, 6, 12, trim);
        R(42, 34, 6, 12, trim);
        // 腰带+玉佩
        R(18, 50, 28, 4, new Color(0.18f, 0.15f, 0.12f));
        R(24, 50, 5, 7, trim);
        // 腿甲
        R(18, 54, 10, 14, cloth);
        R(36, 54, 10, 14, cloth);
        // 战靴
        R(18, 66, 12, 4, dark);
        R(34, 66, 12, 4, dark);
        // 武器剪影（0刀 1枪 2剑 3扇）
        var steel = new Color(0.80f, 0.84f, 0.90f);
        var gold = trim;
        switch (weapon)
        {
            case 0: // 大刀（右肩后斜背）
                d.DrawLine(new Vector2(cell.X + 46 * u, cell.Y + 8 * u), new Vector2(cell.X + 58 * u, cell.Y + 48 * u), new Color(0.28f, 0.20f, 0.14f), 2.5f * u * 0.6f);
                d.DrawArc(new Vector2(cell.X + 46 * u, cell.Y + 8 * u), 7 * u, 0.4f, 2.2f, 8, steel, 2.2f * u * 0.6f, false);
                break;
            case 1: // 长枪（竖直）
                d.DrawLine(new Vector2(cell.X + 54 * u, cell.Y + -2 * u), new Vector2(cell.X + 54 * u, cell.Y + 66 * u), new Color(0.34f, 0.24f, 0.15f), 2f * u * 0.6f);
                d.DrawLine(new Vector2(cell.X + 54 * u, cell.Y + -4 * u), new Vector2(cell.X + 54 * u, cell.Y + 8 * u), steel, 2.6f * u * 0.6f);
                break;
            case 2: // 双剑（交叉）
                d.DrawLine(new Vector2(cell.X + 10 * u, cell.Y + 20 * u), new Vector2(cell.X + 16 * u, cell.Y + 48 * u), steel, 2.2f * u * 0.6f);
                d.DrawLine(new Vector2(cell.X + 16 * u, cell.Y + 20 * u), new Vector2(cell.X + 10 * u, cell.Y + 48 * u), steel, 2.2f * u * 0.6f);
                break;
            default: // 羽扇（右侧展开）
                for (int f = 0; f < 5; f++)
                    d.DrawLine(new Vector2(cell.X + 46 * u, cell.Y + (24 + f * 2) * u), new Vector2(cell.X + (52 + f * 2) * u, cell.Y + (20 + f * 3) * u), new Color(0.90f, 0.88f, 0.78f), 1.6f * u * 0.6f);
                break;
        }
        // 倒地影（dead）
        if (dead)
        {
            d.DrawSetTransform(cell + new Vector2(32 * u, 70 * u), 0f, new Vector2(1f, 0.3f));
            d.DrawCircle(Vector2.Zero, 22 * u, new Color(0f, 0f, 0f, 0.5f));
            d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
