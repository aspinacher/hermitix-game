using Godot;

namespace Tstd.Scenes;

/// 星露谷式家具像素库：每类家具独立造型（顶面+立面+投影），16x16 逻辑网格
public static class FcFurniture
{
    private static void Shadow(Node2D d, Vector2 o, float u, float w, float a = 0.28f)
    {
        d.DrawSetTransform(o + new Vector2(8 * u, 15.2f * u), 0f, new Vector2(1f, 0.3f));
        d.DrawCircle(Vector2.Zero, w * u, new Color(0, 0, 0, a));
        d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// <summary>绘制家具：kind=t桌/c椅/k柜台/b床/x箱/z灶/w武器架/y药柜/l灯笼</summary>
    public static void Draw(Node2D d, Vector2 cell, float u, string kind)
    {
        var O = cell;
        void R(float x, float y, float w, float h, Color c) => d.DrawRect(new Rect2(O + new Vector2(x * u, y * u), new Vector2(w * u, h * u)), c, true);
        void C(float x, float y, float r, Color c) => d.DrawCircle(O + new Vector2(x * u, y * u), r * u, c);
        void L(float x1, float y1, float x2, float y2, Color c, float w) => d.DrawLine(O + new Vector2(x1 * u, y1 * u), O + new Vector2(x2 * u, y2 * u), c, w * u);
        var wood = new Color(0.52f, 0.36f, 0.22f);
        var wood2 = new Color(0.38f, 0.25f, 0.15f);
        var woodHi = new Color(0.66f, 0.48f, 0.30f);
        var dark = new Color(0.09f, 0.07f, 0.05f);
        var cloth = new Color(0.72f, 0.24f, 0.22f);
        var cloth2 = new Color(0.52f, 0.16f, 0.15f);

        Shadow(d, O, u, 5.5f);
        switch (kind)
        {
            case "t": // 方桌：亮木主导+厚桌面+细四腿+桌上书卷
                R(3.4f, 10.4f, 1.2f, 3.2f, wood); R(11.4f, 10.4f, 1.2f, 3.2f, wood); // 细腿
                R(3.4f, 13.2f, 1.2f, 0.6f, dark); R(11.4f, 13.2f, 1.2f, 0.6f, dark);
                R(2.4f, 8.4f, 11.2f, 2.0f, wood2);        // 桌沿暗（薄 2.0）
                R(2.4f, 6.2f, 11.2f, 2.4f, new Color(0.80f, 0.60f, 0.36f)); // 桌面（暖亮宽主导）
                R(2.4f, 6.2f, 11.2f, 0.5f, new Color(1, 1, 1, 0.25f));
                L(5.4f, 7.4f, 5.4f, 8.8f, wood2, 0.5f); L(10.6f, 7.4f, 10.6f, 8.8f, wood2, 0.5f); // 板缝
                R(4.6f, 5.0f, 2.2f, 1.6f, new Color(0.90f, 0.88f, 0.78f));   // 桌上书卷
                R(4.6f, 5.0f, 2.2f, 0.5f, new Color(1, 1, 1, 0.4f));
                L(5.7f, 5.0f, 5.7f, 6.6f, new Color(0.55f, 0.42f, 0.28f), 0.4f); // 卷绳
                R(9.4f, 5.4f, 1.4f, 1.2f, new Color(0.55f, 0.35f, 0.25f));  // 茶杯
                break;
            case "c": // 圆凳：座面+三足
                C(8, 8.4f, 3.4f, woodHi);
                C(8, 8.4f, 3.4f, new Color(1, 1, 1, 0.05f));
                R(6.9f, 10.4f, 2.2f, 4.2f, wood);
                L(5.2f, 14.0f, 6.9f, 12.4f, wood2, 1.0f); L(10.8f, 14.0f, 9.1f, 12.4f, wood2, 1.0f); // 两斜足
                break;
            case "k": // 柜台（商店）：宽台面+裙板+货物
                R(1.2f, 6.4f, 13.6f, 1.6f, wood2);
                R(1.2f, 6.2f, 13.6f, 1.0f, new Color(0.60f, 0.42f, 0.26f));
                R(1.2f, 6.2f, 13.6f, 0.4f, new Color(1, 1, 1, 0.2f));
                R(1.2f, 8.0f, 13.6f, 6.2f, wood);          // 裙板
                R(1.2f, 8.0f, 13.6f, 0.5f, new Color(1, 1, 1, 0.10f));
                R(1.2f, 12.4f, 13.6f, 1.8f, wood2);
                // 台上货物（瓶/卷/盒）
                R(3.0f, 4.8f, 1.4f, 1.4f, new Color(0.35f, 0.55f, 0.40f));   // 药瓶
                R(3.1f, 4.2f, 1.2f, 0.6f, new Color(0.55f, 0.42f, 0.28f));
                R(6.4f, 4.6f, 1.8f, 1.6f, new Color(0.60f, 0.55f, 0.45f));   // 纸卷
                R(6.4f, 4.6f, 1.8f, 0.5f, new Color(0.85f, 0.82f, 0.72f));
                R(10.6f, 4.9f, 1.6f, 1.3f, new Color(0.55f, 0.35f, 0.25f));  // 木盒
                R(10.6f, 5.3f, 1.6f, 0.5f, new Color(0.85f, 0.70f, 0.30f));
                break;
            case "b": // 床：框+被+枕
                R(1.4f, 7.2f, 13.2f, 6.6f, wood2);
                R(1.4f, 7.2f, 13.2f, 0.8f, woodHi);
                R(2.0f, 7.8f, 3.2f, 5.6f, new Color(0.94f, 0.92f, 0.85f));   // 枕（亮）
                R(2.0f, 7.8f, 3.2f, 1.2f, new Color(1, 1, 1, 0.5f));
                R(5.2f, 8.0f, 9.2f, 5.4f, cloth);                            // 被（大）
                R(5.2f, 8.0f, 9.2f, 1.4f, cloth2);
                L(8.6f, 8.2f, 8.6f, 13.2f, cloth2, 0.5f);                    // 被缝
                R(1.4f, 13.2f, 13.2f, 0.8f, dark);
                break;
            case "x": // 箱子：体+盖+锁
                R(2.6f, 7.2f, 10.8f, 6.6f, wood2);
                R(2.6f, 7.2f, 10.8f, 1.4f, woodHi);
                R(2.6f, 7.2f, 10.8f, 0.4f, new Color(1, 1, 1, 0.18f));
                R(2.6f, 10.4f, 10.8f, 1.0f, new Color(0.85f, 0.70f, 0.30f)); // 锁带
                C(8, 11.0f, 0.7f, new Color(0.95f, 0.85f, 0.40f));
                R(6.9f, 10.6f, 2.2f, 0.6f, dark);
                break;
            case "z": // 灶：灶台+火口+烟
                R(2.2f, 8.4f, 11.6f, 5.4f, new Color(0.42f, 0.42f, 0.44f));
                R(2.2f, 8.4f, 11.6f, 0.5f, new Color(1, 1, 1, 0.15f));
                R(2.2f, 12.4f, 11.6f, 1.4f, new Color(0.30f, 0.30f, 0.32f));
                C(8, 10.4f, 2.2f, dark);                                    // 火口
                C(8, 10.4f, 1.4f, new Color(0.95f, 0.55f, 0.20f));
                C(8, 10.4f, 0.7f, new Color(1f, 0.85f, 0.40f));
                R(1.6f, 7.2f, 2.2f, 1.2f, wood2);                           // 柴
                R(12.2f, 7.2f, 2.2f, 1.2f, wood2);
                break;
            case "w": // 武器架：架+刀枪剑
                R(2.4f, 12.0f, 11.2f, 1.2f, wood2);
                R(2.4f, 10.8f, 1.4f, 1.2f, wood); R(12.2f, 10.8f, 1.4f, 1.2f, wood); // 立柱
                R(2.4f, 7.2f, 11.2f, 0.8f, woodHi);                          // 横杆
                L(4.4f, 7.2f, 4.4f, 12.4f, new Color(0.75f, 0.79f, 0.85f), 1.0f); // 剑
                R(3.9f, 6.2f, 1.0f, 1.0f, new Color(0.55f, 0.42f, 0.28f));
                L(8.0f, 3.2f, 8.0f, 12.4f, new Color(0.55f, 0.42f, 0.28f), 1.0f); // 枪
                L(8.0f, 3.2f, 8.0f, 5.0f, new Color(0.80f, 0.84f, 0.90f), 1.4f);
                L(11.2f, 6.6f, 11.2f, 12.4f, new Color(0.60f, 0.42f, 0.24f), 1.0f); // 刀柄
                R(10.5f, 6.0f, 1.4f, 1.2f, new Color(0.80f, 0.84f, 0.90f));
                break;
            case "y": // 药柜：多格抽屉
                R(2.2f, 5.6f, 11.6f, 8.4f, wood2);
                R(2.2f, 5.6f, 11.6f, 8.4f, new Color(0.50f, 0.34f, 0.20f));
                R(2.2f, 5.6f, 11.6f, 0.5f, new Color(1, 1, 1, 0.12f));
                for (int r2 = 0; r2 < 3; r2++)                                 // 3x2 抽屉
                    for (int c2 = 0; c2 < 2; c2++)
                    {
                        float px = 2.8f + c2 * 5.6f, py = 6.4f + r2 * 2.7f;
                        R(px, py, 4.8f, 2.2f, new Color(0.60f, 0.42f, 0.26f));
                        R(px, py, 4.8f, 0.4f, new Color(1, 1, 1, 0.15f));
                        C(px + 2.4f, py + 1.1f, 0.4f, new Color(0.85f, 0.72f, 0.35f));
                    }
                // 顶部药瓶
                R(3.4f, 4.2f, 1.2f, 1.4f, new Color(0.35f, 0.55f, 0.40f));
                R(11.4f, 4.2f, 1.2f, 1.4f, new Color(0.55f, 0.35f, 0.35f));
                break;
            case "l": // 灯笼：杆+灯笼
                R(7.6f, 6.4f, 0.8f, 8.0f, wood2);
                R(6.4f, 13.6f, 3.2f, 0.8f, dark);
                C(8, 5.0f, 2.4f, new Color(0.90f, 0.30f, 0.24f));
                C(8, 5.0f, 1.6f, new Color(1f, 0.85f, 0.45f));
                R(6.2f, 4.2f, 3.6f, 0.6f, new Color(0.55f, 0.42f, 0.24f));
                R(6.2f, 5.8f, 3.6f, 0.6f, new Color(0.55f, 0.42f, 0.24f));
                break;
            default: // 木桶
                R(3.2f, 7.2f, 9.6f, 7.2f, wood);
                R(3.2f, 7.2f, 9.6f, 0.8f, wood2); R(3.2f, 12.6f, 9.6f, 0.8f, wood2);
                R(3.2f, 9.4f, 9.6f, 1.0f, new Color(0.60f, 0.44f, 0.28f));
                R(3.2f, 11.0f, 9.6f, 1.0f, new Color(0.60f, 0.44f, 0.28f));
                break;
        }
    }
}
