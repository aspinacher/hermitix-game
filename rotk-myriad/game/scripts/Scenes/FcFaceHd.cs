using Godot;
using Tstd.Core;

namespace Tstd.Scenes;

/// <summary>
/// FC 开场人物高清头像 v2（演义原著形貌 + 央视版经典造型口径）：120x120 逻辑像素 · 多阶调色 · 程序化绘制。
/// 锚点=FcFace 原版 48x48 四色原型的构图/身份；高清重绘=在其基础上按原著描写加料：
/// 刘备「两耳垂肩·面如冠玉·唇若涂脂」· 关羽「面如重枣·丹凤眼·卧蚕眉·髯长二尺（五绺长髯）」·
/// 张飞「豹头环眼·燕颔虎须·声若巨雷」。绘制色全部注册于 NesPal HD 头像色阶。
/// </summary>
public static class FcFaceHd
{
    public const int Grid = 120;

    public static readonly string[] Ids = { "liuBei", "guanYu", "zhangFei" };

    public static bool Has(string id) => System.Array.IndexOf(Ids, id) >= 0;

    public static void Draw(Node2D d, Vector2 cell, float u, string id)
    {
        switch (id)
        {
            case "liuBei": LiuBei(d, cell, u); return;
            case "guanYu": GuanYu(d, cell, u); return;
            case "zhangFei": ZhangFei(d, cell, u); return;
            default: return;
        }
    }

    // ===== 绘制基元（坐标均为 120x120 逻辑格）=====
    static void R(Node2D d, Vector2 c, float u, float x, float y, float w, float h, Color col)
        => d.DrawRect(new Rect2(c + new Vector2(x * u, y * u), new Vector2(w * u, h * u)), col, true);

    static void C(Node2D d, Vector2 c, float u, float x, float y, float r, Color col)
        => d.DrawCircle(c + new Vector2(x * u, y * u), r * u, col);

    static void E(Node2D d, Vector2 c, float u, float x, float y, float rx, float ry, Color col)
    {
        d.DrawSetTransform(c + new Vector2(x * u, y * u), 0f, new Vector2(rx * u, ry * u));
        d.DrawCircle(Vector2.Zero, 1f, col);
        d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    static void A(Node2D d, Vector2 c, float u, float x, float y, float rx, float ry, float a0, float a1, Color col, float w)
    {
        d.DrawSetTransform(c + new Vector2(x * u, y * u), 0f, new Vector2(rx * u, ry * u));
        d.DrawArc(Vector2.Zero, 1f, a0, a1, 28, col, w / ((rx + ry) * 0.5f), false);   // 线宽按变换缩放折算
        d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    static void L(Node2D d, Vector2 c, float u, float x1, float y1, float x2, float y2, Color col, float w)
        => d.DrawLine(c + new Vector2(x1 * u, y1 * u), c + new Vector2(x2 * u, y2 * u), col, w * u);

    // 一根弧形粗须丝（二次贝塞尔·实体刷感）
    static void Strand(Node2D d, Vector2 c, float u, float x1, float y1, float x2, float y2, float bow, Color col, float w)
    {
        const int N = 14;
        for (int i = 0; i < N; i++)
        {
            float t0 = i / (float)N, t1 = (i + 1) / (float)N;
            float dx = x2 - x1, dy = y2 - y1;
            float len = Mathf.Sqrt(dx * dx + dy * dy);
            float nx = -dy / (len == 0 ? 1 : len), ny = dx / (len == 0 ? 1 : len);
            float cxb = Mathf.Lerp(x1, x2, (t0 + t1) * 0.5f);
            float cyb = Mathf.Lerp(y1, y2, (t0 + t1) * 0.5f);
            float qx = cxb + nx * bow, qy = cyb + ny * bow;
            float ta = t0, tb = t1;
            float ax = (1 - ta) * (1 - ta) * x1 + 2 * (1 - ta) * ta * qx + ta * ta * x2;
            float ay = (1 - ta) * (1 - ta) * y1 + 2 * (1 - ta) * ta * qy + ta * ta * y2;
            float bx = (1 - tb) * (1 - tb) * x1 + 2 * (1 - tb) * tb * qx + tb * tb * x2;
            float by = (1 - tb) * (1 - tb) * y1 + 2 * (1 - tb) * tb * qy + tb * tb * y2;
            L(d, c, u, ax, ay, bx, by, col, w);
        }
    }

    // ===== 刘备：面如冠玉 · 两耳垂肩 · 唇若涂脂 · 白锦甲 ===== 
    static void LiuBei(Node2D d, Vector2 c, float u)
    {
        E(d, c, u, 60, 116, 40, 5, new Color(0f, 0f, 0f, 0.45f));   // 地影

        // ===== 白锦甲（红里·金饰）=====
        R(d, c, u, 24, 90, 72, 30, NesPal.Ink);
        R(d, c, u, 26, 92, 68, 26, NesPal.ArmorBase);
        R(d, c, u, 80, 92, 14, 26, NesPal.ArmorShd);
        R(d, c, u, 26, 92, 10, 26, new Color(1f, 1f, 1f, 0.20f));
        R(d, c, u, 46, 88, 28, 12, NesPal.Ink);                  // 红里领
        R(d, c, u, 48, 89, 24, 9, NesPal.FaceRed);
        R(d, c, u, 48, 89, 24, 2.6f, NesPal.RedLit);
        C(d, c, u, 60, 93, 2.8f, NesPal.GoldBase);
        C(d, c, u, 60, 92.4f, 1.6f, NesPal.GoldLit);
        L(d, c, u, 32, 104, 52, 104, NesPal.GoldBase, 1.8f);     // 甲片金线
        L(d, c, u, 68, 104, 88, 104, NesPal.GoldBase, 1.8f);
        L(d, c, u, 32, 110, 52, 110, NesPal.GoldShd, 1.4f);
        L(d, c, u, 68, 110, 88, 110, NesPal.GoldShd, 1.4f);
        R(d, c, u, 36, 114, 48, 6, NesPal.Leather);
        R(d, c, u, 36, 114, 48, 2, new Color(1f, 1f, 1f, 0.12f));
        C(d, c, u, 60, 117, 3.2f, NesPal.GoldShd);
        C(d, c, u, 60, 116.4f, 2f, NesPal.GoldLit);

        // ===== 垂肩长耳（招牌：两耳垂肩）=====
        E(d, c, u, 33, 56, 6f, 15.5f, NesPal.Ink);
        E(d, c, u, 33, 56, 4.8f, 14.4f, NesPal.FaceSkin);
        E(d, c, u, 32, 56, 2.2f, 10f, NesPal.RedShd);
        L(d, c, u, 30, 46, 29.4f, 66, NesPal.FaceSkin, 1.4f);
        E(d, c, u, 87, 56, 6f, 15.5f, NesPal.Ink);
        E(d, c, u, 87, 56, 4.8f, 14.4f, NesPal.FaceSkin);
        E(d, c, u, 88, 56, 2.2f, 10f, NesPal.RedShd);
        L(d, c, u, 90, 46, 90.6f, 66, NesPal.FaceSkin, 1.4f);

        // ===== 冠玉面 ===== 
        E(d, c, u, 60, 58, 25, 29, NesPal.Ink);
        E(d, c, u, 60, 58, 23, 27, NesPal.FaceSkin);
        E(d, c, u, 54, 52, 15, 16, NesPal.SkinLit);
        E(d, c, u, 73, 62, 10, 16, NesPal.SkinShd);
        E(d, c, u, 60, 76, 12, 8, NesPal.SkinShd);

        // ===== 眉（儒雅浓眉）=====
        Strand(d, c, u, 43, 48, 52, 46.4f, 1.4f, NesPal.HairBase, 3.4f);
        Strand(d, c, u, 77, 48, 68, 46.4f, 1.4f, NesPal.HairBase, 3.4f);

        // ===== 眼（温和淡定）=====
        E(d, c, u, 48, 56, 7f, 4.2f, NesPal.FaceBg);
        E(d, c, u, 48, 56, 6f, 3.4f, NesPal.FaceWhite);
        C(d, c, u, 48.8f, 56.4f, 2.2f, NesPal.Ink);
        C(d, c, u, 49.8f, 55.2f, 0.8f, NesPal.FaceWhite);
        L(d, c, u, 41.5f, 52.6f, 54.5f, 53.6f, NesPal.Ink, 1.9f);
        E(d, c, u, 72, 56, 7f, 4.2f, NesPal.FaceBg);
        E(d, c, u, 72, 56, 6f, 3.4f, NesPal.FaceWhite);
        C(d, c, u, 71.2f, 56.4f, 2.2f, NesPal.Ink);
        C(d, c, u, 70.2f, 55.2f, 0.8f, NesPal.FaceWhite);
        L(d, c, u, 65.5f, 53.6f, 78.5f, 52.6f, NesPal.Ink, 1.9f);

        // ===== 鼻 / 口 / 须 ===== 
        L(d, c, u, 60, 57, 59, 65, NesPal.SkinShd, 2f);
        E(d, c, u, 58.6f, 65, 1.8f, 1.6f, NesPal.SkinDeep);
        L(d, c, u, 55, 71, 65, 71, NesPal.SkinDeep, 1.7f);
        E(d, c, u, 54, 69, 7, 2.4f, NesPal.HairBase);
        E(d, c, u, 66, 69, 7, 2.4f, NesPal.HairBase);
        E(d, c, u, 60, 75, 7, 4.2f, NesPal.HairBase);
        E(d, c, u, 60, 74.6f, 4.6f, 2.6f, NesPal.HairLit);

        // ===== 冠（盔 + 金箍 + 垂带）=====
        E(d, c, u, 60, 26, 28, 17, NesPal.Ink);
        E(d, c, u, 60, 26, 26, 15, NesPal.SteelBase);
        E(d, c, u, 54, 21, 15, 6, NesPal.SteelLit);
        R(d, c, u, 36, 32, 48, 5, NesPal.GoldBase);
        R(d, c, u, 36, 32, 48, 1.6f, NesPal.GoldLit);
        R(d, c, u, 55.5f, 30, 9, 9, NesPal.GoldBase);          // 正面金饰
        C(d, c, u, 60, 34, 2.2f, NesPal.RedShd);               // 红宝石
        L(d, c, u, 36, 38, 31, 54, NesPal.FaceRed, 2.6f);      // 左垂带
        L(d, c, u, 84, 38, 89, 54, NesPal.FaceRed, 2.6f);      // 右垂带
        C(d, c, u, 31, 56, 1.8f, NesPal.RedShd);
        C(d, c, u, 89, 56, 1.8f, NesPal.RedShd);
    }

    // ===== 关羽：面如重枣 · 丹凤眼 · 卧蚕眉 · 髯长二尺（五绺长髯）· 绿巾绿袍 ===== 
    static void GuanYu(Node2D d, Vector2 c, float u)
    {
        E(d, c, u, 60, 116, 40, 5, new Color(0f, 0f, 0f, 0.45f));   // 地影

        // ===== 巾后摆（两侧垂巾·实体团）=====
        R(d, c, u, 22, 26, 9, 42, NesPal.GreenShd);
        R(d, c, u, 24, 28, 4.6f, 36, NesPal.GreenBase);
        R(d, c, u, 89, 26, 9, 42, NesPal.GreenShd);
        R(d, c, u, 91.4f, 28, 4.6f, 36, NesPal.GreenBase);

        // ===== 绿袍领 + 金线肩甲 ===== 
        R(d, c, u, 20, 108, 80, 12, NesPal.Ink);
        R(d, c, u, 22, 110, 76, 8, NesPal.GreenBase);
        R(d, c, u, 22, 110, 76, 2.4f, NesPal.GreenLit);
        L(d, c, u, 24, 114, 96, 114, NesPal.GreenShd, 2f);
        R(d, c, u, 20, 96, 80, 12, NesPal.Ink);                  // 肩甲
        R(d, c, u, 22, 98, 76, 8, NesPal.SteelBase);
        R(d, c, u, 80, 98, 18, 8, NesPal.SteelShd);
        L(d, c, u, 24, 103, 78, 103, NesPal.GoldBase, 1.8f);
        L(d, c, u, 24, 105.6f, 78, 105.6f, NesPal.GoldShd, 1.2f);

        // ===== 绿巾（覆额 + 右上巾结飘带）=====
        E(d, c, u, 60, 26, 30, 16, NesPal.Ink);
        E(d, c, u, 60, 26, 28, 14, NesPal.GreenBase);
        E(d, c, u, 55, 21, 16, 5, NesPal.GreenLit);
        R(d, c, u, 32, 33, 56, 8, NesPal.GreenShd);             // 覆额带
        L(d, c, u, 36, 37, 84, 37, NesPal.GreenLit, 1.2f);
        L(d, c, u, 36, 39.6f, 84, 39.6f, NesPal.GreenShd, 1.2f);
        C(d, c, u, 82, 12, 7.4f, NesPal.Ink);                   // 巾结
        C(d, c, u, 82, 11.4f, 6f, NesPal.GreenBase);
        C(d, c, u, 79.8f, 9.6f, 2f, NesPal.GreenLit);
        L(d, c, u, 84, 15, 96, 26, NesPal.Ink, 3.6f);           // 飘带一
        L(d, c, u, 84.4f, 15.6f, 95.4f, 25.4f, NesPal.GreenBase, 2f);
        L(d, c, u, 86, 13, 92, 3, NesPal.Ink, 3.2f);            // 飘带二
        L(d, c, u, 86.3f, 13.6f, 91.4f, 3.8f, NesPal.GreenBase, 1.8f);

        // ===== 重枣脸 ===== 
        E(d, c, u, 60, 58, 26, 31, NesPal.Ink);
        E(d, c, u, 60, 58, 24, 29, NesPal.RedJujube);
        E(d, c, u, 55, 53, 15.5f, 16, NesPal.RedLit);
        E(d, c, u, 73, 63, 10, 16, NesPal.RedShd);
        E(d, c, u, 60, 79, 13, 8, NesPal.RedShd);
        // 耳（大耳·收于巾后）
        E(d, c, u, 35, 58, 5.4f, 8, NesPal.RedShd);
        E(d, c, u, 35, 58, 2.8f, 4.6f, NesPal.RedDeep);
        E(d, c, u, 85, 58, 5.4f, 8, NesPal.RedShd);
        E(d, c, u, 85, 58, 2.8f, 4.6f, NesPal.RedDeep);

        // ===== 卧蚕眉（粗圆如卧蚕）=====
        Strand(d, c, u, 41, 49, 53, 46.6f, 1.8f, NesPal.BrowDeep, 4.2f);
        Strand(d, c, u, 79, 49, 67, 46.6f, 1.8f, NesPal.BrowDeep, 4.2f);
        Strand(d, c, u, 43, 48.2f, 51, 46.4f, 1.8f, NesPal.RedShd, 1.2f);
        Strand(d, c, u, 77, 48.2f, 69, 46.4f, 1.8f, NesPal.RedShd, 1.2f);

        // ===== 丹凤眼（细长威仪·半阖）=====
        L(d, c, u, 38.5f, 55.4f, 54.5f, 57.6f, NesPal.Ink, 2.4f);   // 上睑长线
        L(d, c, u, 40, 59.4f, 52, 59.2f, NesPal.RedShd, 1.2f);      // 下睑细线
        E(d, c, u, 47, 58, 4.6f, 2.2f, NesPal.FaceBg);              // 瞳区
        C(d, c, u, 47, 58, 1.7f, NesPal.Ink);                       // 瞳
        L(d, c, u, 65.5f, 57.6f, 81.5f, 55.4f, NesPal.Ink, 2.4f);   // 右上睑（镜像）
        L(d, c, u, 68, 59.2f, 80, 59.4f, NesPal.RedShd, 1.2f);
        E(d, c, u, 73, 58, 4.6f, 2.2f, NesPal.FaceBg);
        C(d, c, u, 73, 58, 1.7f, NesPal.Ink);

        // ===== 鼻（鼻梁挺直）=====
        L(d, c, u, 60, 59, 58.6f, 69, NesPal.RedShd, 2.2f);
        E(d, c, u, 58, 69, 3, 2.4f, NesPal.RedDeep);
        L(d, c, u, 55, 69.4f, 61, 69.4f, NesPal.Ink, 1.2f);

        // ===== 五绺长髯（髯长二尺·铺胸）=====
        E(d, c, u, 60, 93, 28, 26, NesPal.Ink);                  // 髯囊轮廓
        E(d, c, u, 60, 91, 26, 24, NesPal.HairBase);
        E(d, c, u, 55, 86, 19, 17, NesPal.HairLit);
        // 上须（唇上）
        E(d, c, u, 54, 74, 9, 3.4f, NesPal.Ink);
        E(d, c, u, 54, 73.4f, 7, 2.2f, NesPal.HairBase);
        E(d, c, u, 66, 74, 9, 3.4f, NesPal.Ink);
        E(d, c, u, 66, 73.4f, 7, 2.2f, NesPal.HairBase);
        // 五绺（实体粗须丝）
        Strand(d, c, u, 45, 80, 43, 111, -2f, NesPal.HairBase, 2.6f);
        Strand(d, c, u, 52.5f, 80, 51.5f, 112, 0.5f, NesPal.HairBase, 2.6f);
        Strand(d, c, u, 60, 80, 60, 112, 0f, NesPal.HairBase, 2.6f);
        Strand(d, c, u, 67.5f, 80, 68.5f, 112, -0.5f, NesPal.HairBase, 2.6f);
        Strand(d, c, u, 75, 80, 77, 111, 2f, NesPal.HairBase, 2.6f);
        Strand(d, c, u, 46, 80, 45, 110, -2f, NesPal.HairHi, 0.9f);
        Strand(d, c, u, 53.5f, 80, 53, 111, 0.5f, NesPal.HairHi, 0.9f);
        Strand(d, c, u, 61, 80, 61, 111, 0f, NesPal.HairHi, 0.9f);
        Strand(d, c, u, 68.5f, 80, 69, 111, -0.5f, NesPal.HairHi, 0.9f);
        Strand(d, c, u, 76, 80, 77.6f, 110, 2f, NesPal.HairHi, 0.9f);
        // 口（半掩）
        L(d, c, u, 55, 80, 65, 80, NesPal.Ink, 1.8f);
    }
    // ===== 张飞：豹头环眼 · 燕颔虎须 · 声若巨雷 · 黑缨盔 ===== 
    static void ZhangFei(Node2D d, Vector2 c, float u)
    {
        E(d, c, u, 60, 116, 40, 5, new Color(0f, 0f, 0f, 0.45f));   // 地影

        // ===== 身甲（深色 + 金铆钉）=====
        R(d, c, u, 24, 90, 72, 30, NesPal.Ink);
        R(d, c, u, 26, 92, 68, 26, NesPal.SteelShd);
        R(d, c, u, 80, 92, 14, 26, NesPal.Ink);
        R(d, c, u, 26, 92, 10, 26, new Color(1f, 1f, 1f, 0.10f));
        R(d, c, u, 42, 88, 36, 14, NesPal.Ink);                  // 黑袍领
        R(d, c, u, 44, 89, 32, 11, NesPal.HairBase);
        R(d, c, u, 44, 89, 32, 3, NesPal.HairLit);
        for (int i = 0; i < 5; i++)
        {
            float xx = 34 + i * 13;
            C(d, c, u, xx, 108, 2.4f, NesPal.GoldShd);
            C(d, c, u, xx, 107.4f, 1.4f, NesPal.GoldLit);
        }
        R(d, c, u, 36, 114, 48, 6, NesPal.Leather);
        R(d, c, u, 36, 114, 48, 2, new Color(1f, 1f, 1f, 0.10f));
        C(d, c, u, 60, 117, 3.2f, NesPal.GoldShd);
        C(d, c, u, 60, 116.4f, 2f, NesPal.GoldLit);

        // ===== 黑缨盔 ===== 
        E(d, c, u, 60, 26, 30, 16, NesPal.Ink);
        E(d, c, u, 60, 26, 28, 14, NesPal.HairBase);
        E(d, c, u, 55, 21, 15, 5, NesPal.HairLit);
        R(d, c, u, 32, 32, 56, 6, NesPal.GoldBase);              // 金箍
        R(d, c, u, 32, 32, 56, 1.8f, NesPal.GoldLit);
        C(d, c, u, 60, 9, 3.4f, NesPal.RedShd);                  // 红缨
        C(d, c, u, 60, 8.4f, 2.2f, NesPal.RedLit);
        Strand(d, c, u, 60, 6, 58, 1, 0.6f, NesPal.RedShd, 1.4f);

        // ===== 豹头（宽额）· 黑红脸 ===== 
        E(d, c, u, 60, 55, 27, 28, NesPal.Ink);
        E(d, c, u, 60, 55, 25, 26, NesPal.FaceBrown);
        E(d, c, u, 54, 50, 16, 15, NesPal.FaceBrLit);
        E(d, c, u, 74, 60, 10, 15, NesPal.FaceBrShd);
        // 燕颔（收颌成尖）
        E(d, c, u, 60, 66, 20, 16, NesPal.FaceBrown);
        E(d, c, u, 60, 82, 9, 6, NesPal.FaceBrown);
        E(d, c, u, 60, 86, 6, 4, NesPal.FaceBrShd);
        // 大耳
        E(d, c, u, 35, 58, 5.6f, 8, NesPal.FaceBrShd);
        E(d, c, u, 35, 58, 2.8f, 4.4f, NesPal.RedDeep);
        E(d, c, u, 85, 58, 5.6f, 8, NesPal.FaceBrShd);
        E(d, c, u, 85, 58, 2.8f, 4.4f, NesPal.RedDeep);

        // ===== 环眼（圆睁暴目·分色虹膜）=====
        C(d, c, u, 45, 54, 8.4f, NesPal.Ink);
        C(d, c, u, 45, 54, 7.2f, NesPal.FaceWhite);
        C(d, c, u, 45.4f, 54.4f, 4.2f, NesPal.IrisBrown);
        C(d, c, u, 45.6f, 54.6f, 2.2f, NesPal.Ink);
        C(d, c, u, 47.4f, 52.2f, 1.4f, NesPal.FaceWhite);
        C(d, c, u, 75, 54, 8.4f, NesPal.Ink);
        C(d, c, u, 75, 54, 7.2f, NesPal.FaceWhite);
        C(d, c, u, 74.6f, 54.4f, 4.2f, NesPal.IrisBrown);
        C(d, c, u, 76.6f, 52.2f, 1.4f, NesPal.FaceWhite);

        // ===== 怒眉 + 额纹 ===== 
        L(d, c, u, 32, 42, 49, 46.6f, NesPal.Ink, 4.8f);
        L(d, c, u, 32.6f, 40.4f, 48.4f, 45f, NesPal.FaceBrown, 1.4f);
        L(d, c, u, 88, 42, 71, 46.6f, NesPal.Ink, 4.8f);
        L(d, c, u, 87.4f, 40.4f, 71.6f, 45f, NesPal.FaceBrown, 1.4f);
        L(d, c, u, 46, 34.6f, 54, 33.6f, NesPal.FaceBrShd, 1.4f);
        L(d, c, u, 66, 33.6f, 74, 34.6f, NesPal.FaceBrShd, 1.4f);

        // ===== 狮鼻 ===== 
        L(d, c, u, 60, 56, 57, 65, NesPal.FaceBrShd, 2.6f);
        E(d, c, u, 57, 65, 5, 4, NesPal.FaceBrShd);
        C(d, c, u, 54.4f, 65, 1.2f, NesPal.Ink);
        C(d, c, u, 59.8f, 65, 1.2f, NesPal.Ink);

        // ===== 吼口（声若巨雷）=====
        E(d, c, u, 60, 74, 11.4f, 7.4f, NesPal.Ink);
        E(d, c, u, 60, 74.8f, 9.6f, 6f, NesPal.MouthDeep);
        R(d, c, u, 51, 68.8f, 18, 3.6f, NesPal.FaceWhite);         // 齿列
        for (int i = 0; i < 3; i++)
            L(d, c, u, 56 + i * 4, 69, 56 + i * 4, 72.2f, NesPal.Ink, 0.8f);
        E(d, c, u, 60, 78.6f, 5.4f, 3.2f, NesPal.TongueCol);       // 舌
        // 虎须（唇上两撮）
        E(d, c, u, 51, 67, 8, 2.8f, NesPal.Ink);
        E(d, c, u, 51, 66.4f, 6.2f, 1.8f, NesPal.HairBase);
        E(d, c, u, 69, 67, 8, 2.8f, NesPal.Ink);
        E(d, c, u, 69, 66.4f, 6.2f, 1.8f, NesPal.HairBase);

        // ===== 燕颔虎须（实心虬须团盖颌）=====
        E(d, c, u, 60, 86, 19, 10, NesPal.Ink);
        E(d, c, u, 60, 85, 17, 8.4f, NesPal.HairBase);
        E(d, c, u, 58, 82.4f, 12, 5.4f, NesPal.HairLit);
        A(d, c, u, 53, 84, 6f, 3.4f, 0.2f, 2.9f, NesPal.HairHi, 1.2f);   // 须卷
        A(d, c, u, 67, 84, 6f, 3.4f, 0.2f, 2.9f, NesPal.HairHi, 1.2f);
        A(d, c, u, 60, 88, 8f, 4f, 0.2f, 2.9f, NesPal.HairHi, 1.2f);
        // 连腮虬须
        L(d, c, u, 40, 76, 36, 84, NesPal.Ink, 3.4f);
        L(d, c, u, 40.4f, 76.6f, 36.6f, 83.4f, NesPal.HairBase, 1.8f);
        L(d, c, u, 80, 76, 84, 84, NesPal.Ink, 3.4f);
        L(d, c, u, 79.6f, 76.6f, 83.4f, 83.4f, NesPal.HairBase, 1.8f);
    }
}




