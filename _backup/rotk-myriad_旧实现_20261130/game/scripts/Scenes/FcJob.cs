using Godot;

namespace Tstd.Scenes;

/// 星露谷式职业造型库：每个职业独立像素造型（头饰/脸型/服饰/随身道具），16x16 逻辑网格
public static class FcJob
{
    private struct Pal { public Color Hat, Hair, Skin, Cloth, Cloth2, Trim, Boot; }

    private static Pal Smith() => new() { Hat = new(0.30f, 0.22f, 0.16f), Hair = new(0.10f, 0.09f, 0.08f), Skin = new(0.88f, 0.70f, 0.55f), Cloth = new(0.55f, 0.36f, 0.24f), Cloth2 = new(0.40f, 0.25f, 0.16f), Trim = new(0.45f, 0.45f, 0.50f), Boot = new(0.22f, 0.18f, 0.14f) };
    private static Pal Herb() => new() { Hat = new(0.72f, 0.66f, 0.45f), Hair = new(0.20f, 0.18f, 0.14f), Skin = new(0.94f, 0.79f, 0.63f), Cloth = new(0.36f, 0.55f, 0.42f), Cloth2 = new(0.26f, 0.42f, 0.31f), Trim = new(0.85f, 0.60f, 0.30f), Boot = new(0.25f, 0.21f, 0.15f) };
    private static Pal Landlady() => new() { Hat = new(0.88f, 0.42f, 0.45f), Hair = new(0.16f, 0.12f, 0.12f), Skin = new(0.97f, 0.84f, 0.68f), Cloth = new(0.88f, 0.55f, 0.60f), Cloth2 = new(0.70f, 0.40f, 0.46f), Trim = new(0.98f, 0.90f, 0.70f), Boot = new(0.45f, 0.30f, 0.22f) };
    private static Pal Trainer() => new() { Hat = new(0.55f, 0.18f, 0.18f), Hair = new(0.10f, 0.09f, 0.08f), Skin = new(0.90f, 0.73f, 0.57f), Cloth = new(0.36f, 0.42f, 0.55f), Cloth2 = new(0.26f, 0.30f, 0.42f), Trim = new(0.85f, 0.85f, 0.90f), Boot = new(0.20f, 0.17f, 0.14f) };
    private static Pal Strategist() => new() { Hat = new(0.92f, 0.90f, 0.84f), Hair = new(0.35f, 0.30f, 0.24f), Skin = new(0.97f, 0.85f, 0.69f), Cloth = new(0.42f, 0.48f, 0.62f), Cloth2 = new(0.30f, 0.35f, 0.48f), Trim = new(0.60f, 0.55f, 0.42f), Boot = new(0.24f, 0.20f, 0.16f) };
    private static Pal Scholar() => new() { Hat = new(0.20f, 0.18f, 0.16f), Hair = new(0.14f, 0.12f, 0.11f), Skin = new(0.95f, 0.82f, 0.66f), Cloth = new(0.60f, 0.58f, 0.50f), Cloth2 = new(0.45f, 0.43f, 0.37f), Trim = new(0.30f, 0.28f, 0.22f), Boot = new(0.22f, 0.19f, 0.15f) };
    private static Pal Commoner() => new() { Hat = new(0.45f, 0.38f, 0.28f), Hair = new(0.15f, 0.13f, 0.11f), Skin = new(0.94f, 0.79f, 0.63f), Cloth = new(0.62f, 0.55f, 0.42f), Cloth2 = new(0.48f, 0.42f, 0.32f), Trim = new(0.35f, 0.30f, 0.24f), Boot = new(0.25f, 0.21f, 0.16f) };

    /// NPC 数据 Role → 造型库 job 键（此前直接透传 n.Role：shop/itemShop/training/palace 均不在 FcJob.Draw  switch 内 → 除宿屋外全部回落百姓）
    public static string JobKey(string role) => role switch
    {
        "shop" => "shopWeapon",
        "itemShop" => "shopItem",
        "training" => "train",
        "office" or "palace" => "scholar",
        _ => "common",
    };

    public static void Draw(Node2D d, Vector2 cell, float u, string job, int frame = 0)
    {
        Pal p = job switch
        {
            "shopWeapon" => Smith(),
            "shopItem" => Herb(),
            "inn" => Landlady(),
            "train" => Trainer(),
            "strategist" => Strategist(),
            "scholar" => Scholar(),
            _ => Commoner()
        };
        var O = cell;
        void R(float x, float y, float w, float h, Color c) => d.DrawRect(new Rect2(O + new Vector2(x * u, y * u), new Vector2(w * u, h * u)), c, true);
        void C(float x, float y, float r, Color c) => d.DrawCircle(O + new Vector2(x * u, y * u), r * u, c);
        void L(float x1, float y1, float x2, float y2, Color c, float w) => d.DrawLine(O + new Vector2(x1 * u, y1 * u), O + new Vector2(x2 * u, y2 * u), c, w * u);
        var outline = new Color(0.07f, 0.06f, 0.05f);
        float bob = frame == 1 ? 0.4f : 0f;

        d.DrawSetTransform(O + new Vector2(8 * u, 15.5f * u), 0f, new Vector2(1f, 0.34f));
        d.DrawCircle(Vector2.Zero, 4.8f * u, new Color(0, 0, 0, 0.32f));
        d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        R(5.4f, 11.4f, 2.2f, 2.2f, p.Cloth2);
        R(8.4f, 11.4f, 2.2f, frame == 1 ? 1.8f : 2.2f, p.Cloth2);
        C(6.4f, 13.7f, 1.15f, p.Boot);
        C(9.5f, frame == 1 ? 13.1f : 13.7f, 1.15f, p.Boot);

        R(4.4f + bob, 7.2f, 7.2f, 4.8f, outline);
        R(4.9f + bob, 7.6f, 6.2f, 4.2f, p.Cloth);
        R(8.9f + bob, 7.6f, 1.4f, 4.2f, p.Cloth2);
        R(4.9f + bob, 7.6f, 6.2f, 0.7f, new Color(1, 1, 1, 0.12f));
        R(4.9f + bob, 10.2f, 6.2f, 0.8f, p.Trim);
        C(8f + bob, 10.6f, 0.55f, new Color(0.92f, 0.78f, 0.32f));

        C(8, 5.6f - bob, 2.9f, p.Skin);
        C(9.6f, 6.2f - bob, 1.6f, new Color(p.Skin.R * 0.86f, p.Skin.G * 0.72f, p.Skin.B * 0.60f));

        switch (job)
        {
            case "shopWeapon":
                R(6.4f - bob, 3.4f, 5.2f, 2.2f, p.Hat);
                R(6.4f - bob, 3.4f, 5.2f, 0.5f, new Color(p.Hat.R * 0.7f, p.Hat.G * 0.7f, p.Hat.B * 0.7f));
                L(7.2f, 4.8f - bob, 8.4f, 4.5f - bob, outline, 0.9f);
                L(8.8f, 4.8f - bob, 9.6f, 4.5f - bob, outline, 0.9f);
                R(6.9f, 5.3f - bob, 1.0f, 1.1f, outline); R(8.9f, 5.3f - bob, 1.0f, 1.1f, outline);
                R(6.6f, 6.6f - bob, 2.8f, 1.2f, new Color(0.55f, 0.35f, 0.24f));
                L(10.6f, 8.4f, 10.6f, 11.6f, new Color(0.40f, 0.28f, 0.18f), 1.1f);
                R(9.9f, 7.6f, 1.4f, 1.2f, p.Trim);
                break;
            case "shopItem":
                R(4.6f - bob, 3.0f, 6.8f, 1.2f, p.Hat);
                C(8, 3.4f - bob, 2.2f, p.Hat);
                R(6.9f, 5.3f - bob, 1.0f, 1.0f, outline); R(8.9f, 5.3f - bob, 1.0f, 1.0f, outline);
                R(6.6f, 6.5f - bob, 2.6f, 0.8f, new Color(0.60f, 0.42f, 0.32f));
                R(4.2f, 8.4f, 1.8f, 2.2f, p.Trim);
                C(5.1f, 8.6f, 0.5f, new Color(0.90f, 0.85f, 0.55f));
                break;
            case "inn":
                C(8, 5.4f - bob, 2.9f, p.Hair);
                R(4.6f - bob, 3.2f, 6.8f, 1.4f, p.Hat);
                C(5.6f, 5.9f - bob, 0.9f, p.Hair); C(10.4f, 5.9f - bob, 0.9f, p.Hair);
                C(7.0f, 5.6f - bob, 0.45f, outline); C(9.0f, 5.6f - bob, 0.45f, outline);
                R(7.5f, 6.6f - bob, 1.0f, 0.6f, new Color(0.80f, 0.40f, 0.38f));
                R(4.9f, 8.6f, 6.2f, 3.0f, p.Cloth);
                C(11.2f, 9.2f, 1.3f, p.Trim);
                L(11.2f, 9.2f, 11.2f, 10.4f, outline, 0.5f);
                break;
            case "train":
                R(5.4f - bob, 3.0f, 5.2f, 2.4f, p.Hat);
                C(8, 2.6f - bob, 0.8f, p.Trim);
                R(6.9f, 5.2f - bob, 1.0f, 1.1f, outline); R(8.9f, 5.2f - bob, 1.0f, 1.1f, outline);
                L(6.5f, 6.7f - bob, 9.5f, 6.7f - bob, new Color(0.55f, 0.35f, 0.25f), 0.6f);
                R(4.3f, 8.2f, 1.4f, 1.4f, p.Trim);
                R(4.3f, 8.2f, 1.4f, 0.5f, new Color(1, 1, 1, 0.2f));
                L(11.2f, 6.6f, 11.2f, 11.0f, new Color(0.55f, 0.42f, 0.28f), 1.0f);
                break;
            case "strategist":
                R(5.2f - bob, 3.0f, 5.6f, 2.2f, p.Hat);
                R(5.2f - bob, 3.0f, 5.6f, 0.5f, new Color(p.Hat.R * 0.8f, p.Hat.G * 0.8f, p.Hat.B * 0.8f));
                R(6.9f, 5.3f - bob, 1.0f, 1.0f, outline); R(8.9f, 5.3f - bob, 1.0f, 1.0f, outline);
                R(6.6f, 6.6f - bob, 2.6f, 1.4f, p.Hair);
                R(4.3f, 7.2f, 7.4f, 4.8f, p.Cloth2);
                R(4.3f, 7.2f, 7.4f, 0.8f, new Color(1, 1, 1, 0.14f));
                for (int f2 = 0; f2 < 5; f2++)
                    L(11.0f, 8.4f + f2 * 0.6f, 13.0f + f2 * 0.4f, 7.8f + f2 * 0.9f, new Color(0.94f, 0.92f, 0.82f), 0.6f);
                break;
            case "scholar":
                R(5.4f - bob, 3.2f, 5.2f, 1.8f, p.Hat);
                R(6.9f, 5.3f - bob, 1.0f, 1.0f, outline); R(8.9f, 5.3f - bob, 1.0f, 1.0f, outline);
                R(6.6f, 6.6f - bob, 2.6f, 0.8f, new Color(0.60f, 0.42f, 0.32f));
                R(4.3f, 7.2f, 7.4f, 4.6f, p.Cloth);
                R(4.3f, 7.2f, 7.4f, 0.6f, new Color(1, 1, 1, 0.12f));
                R(10.6f, 8.6f, 1.4f, 1.8f, p.Trim);
                L(11.3f, 8.6f, 11.3f, 10.4f, outline, 0.5f);
                break;
            default:
                R(5.4f - bob, 3.4f, 5.2f, 1.8f, p.Hair);
                R(6.9f, 5.3f - bob, 1.0f, 1.1f, outline); R(8.9f, 5.3f - bob, 1.0f, 1.1f, outline);
                R(6.9f, 6.7f - bob, 2.2f, 0.6f, new Color(0.60f, 0.42f, 0.32f));
                break;
        }
    }
}
