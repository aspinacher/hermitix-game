using Godot;
using Tstd.Core;

namespace Tstd.Scenes;

/// <summary>
/// FC 开场人物高清头像 v1（FcFaceHd）：120x120 逻辑像素 · 多阶调色 · 程序化绘制。
/// 锚点=FcFace 原版 48x48 四色抖动原型的形制/身份（刘备双翼盔·关羽绿巾红脸长须·张飞乱发环眼吼口），
/// 高清重绘在其上加料：更高逻辑分辨率、连贯 shading（去抖动）、眉眼鼻口须发分层笔触、盔甲金饰细节。
/// 绘制色全部注册于 NesPal 高清头像色阶（HD 线）。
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
        d.DrawArc(Vector2.Zero, 1f, a0, a1, 28, col, w / ((rx + ry) * 0.5f), false);   // 线宽按变换缩放折算，否则被二次放大
        d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    static void L(Node2D d, Vector2 c, float u, float x1, float y1, float x2, float y2, Color col, float w)
        => d.DrawLine(c + new Vector2(x1 * u, y1 * u), c + new Vector2(x2 * u, y2 * u), col, w * u);

    // 一根弧形须丝（三点二次采样近似）
    static void Strand(Node2D d, Vector2 c, float u, float x1, float y1, float x2, float y2, float bow, Color col, float w)
    {
        const int N = 14;
        for (int i = 0; i < N; i++)
        {
            float t0 = i / (float)N, t1 = (i + 1) / (float)N;
            float x0 = Mathf.Lerp(x1, x2, t0), y0 = Mathf.Lerp(y1, y2, t0);
            float x1b = Mathf.Lerp(x1, x2, t1), y1b = Mathf.Lerp(y1, y2, t1);
            float cxb = Mathf.Lerp(x1, x2, (t0 + t1) * 0.5f);
            float cyb = Mathf.Lerp(y1, y2, (t0 + t1) * 0.5f);
            // 二次贝塞尔控制点 = 中点 + 法向偏移
            float dx = x2 - x1, dy = y2 - y1;
            float len = Mathf.Sqrt(dx * dx + dy * dy);
            float nx = -dy / (len == 0 ? 1 : len), ny = dx / (len == 0 ? 1 : len);
            float qx = cxb + nx * bow, qy = cyb + ny * bow;
            float t = t0;
            // 二次贝塞尔：B(t) = (1-t)^2 P0 + 2(1-t)t Q + t^2 P1
            float bx0 = (1 - t) * (1 - t) * x1 + 2 * (1 - t) * t * qx + t * t * x2;
            float by0 = (1 - t) * (1 - t) * y1 + 2 * (1 - t) * t * qy + t * t * y2;
            t = t1;
            float bx1 = (1 - t) * (1 - t) * x1 + 2 * (1 - t) * t * qx + t * t * x2;
            float by1 = (1 - t) * (1 - t) * y1 + 2 * (1 - t) * t * qy + t * t * y2;
            L(d, c, u, bx0, by0, bx1, by1, col, w);
        }
    }

    // ===== 刘备：双翼盔 · tan 脸 · 米色甲 ===== 
    static void LiuBei(Node2D d, Vector2 c, float u)
    {
        // 地影
        E(d, c, u, 60, 116, 40, 5, new Color(0f, 0f, 0f, 0.45f));

        // ===== 身甲（米色·红绦·金饰）=====
        R(d, c, u, 24, 92, 72, 28, NesPal.Ink);            // 外轮廓
        R(d, c, u, 26, 94, 68, 24, NesPal.ArmorBase);      // 甲体
        R(d, c, u, 80, 94, 14, 24, NesPal.ArmorShd);       // 右侧暗
        R(d, c, u, 26, 94, 10, 24, new Color(1f, 1f, 1f, 0.18f)); // 左侧亮
        // 领巾（红）
        R(d, c, u, 44, 90, 32, 10, NesPal.Ink);
        R(d, c, u, 46, 91, 28, 7, NesPal.FaceRed);
        R(d, c, u, 46, 91, 28, 2.5f, NesPal.RedLit);
        C(d, c, u, 60, 95, 3f, NesPal.GoldBase);           // 领扣
        C(d, c, u, 60, 94.4f, 1.4f, NesPal.GoldLit);
        // 甲片两排 + 金线
        for (int i = 0; i < 2; i++)
        {
            float yy = 103 + i * 8;
            R(d, c, u, 32, yy, 22, 4, NesPal.ArmorShd);
            R(d, c, u, 66, yy, 22, 4, NesPal.ArmorShd);
            L(d, c, u, 32, yy, 54, yy, NesPal.GoldBase, 1.6f);
            L(d, c, u, 66, yy, 88, yy, NesPal.GoldBase, 1.6f);
            R(d, c, u, 32, yy + 4, 22, 1.4f, NesPal.Ink);
            R(d, c, u, 66, yy + 4, 22, 1.4f, NesPal.Ink);
        }
        // 腰带
        R(d, c, u, 36, 114, 48, 6, NesPal.Leather);
        R(d, c, u, 36, 114, 48, 2, new Color(1f, 1f, 1f, 0.12f));
        C(d, c, u, 60, 117, 3.4f, NesPal.GoldShd);
        C(d, c, u, 60, 116.4f, 2.2f, NesPal.GoldLit);

        // ===== 颈影 ===== 
        E(d, c, u, 60, 86, 10, 6, NesPal.SkinShd);

        // ===== 头 ===== 
        E(d, c, u, 60, 54, 26, 30, NesPal.Ink);            // 轮廓
        E(d, c, u, 60, 54, 24, 28, NesPal.FaceSkin);       // 脸
        E(d, c, u, 54, 49, 17, 19, NesPal.SkinLit);        // 左高光
        E(d, c, u, 73, 58, 11, 17, NesPal.SkinShd);        // 右阴影
        E(d, c, u, 60, 70, 14, 9, NesPal.SkinShd);         // 下颌影
        // 耳（红内）
        E(d, c, u, 36, 57, 5, 8, NesPal.FaceSkin);
        E(d, c, u, 36, 57, 2.6f, 4.4f, NesPal.RedDeep);
        E(d, c, u, 84, 57, 5, 8, NesPal.FaceSkin);
        E(d, c, u, 84, 57, 2.6f, 4.4f, NesPal.RedDeep);
        // 眉（威严浓眉）
        L(d, c, u, 41, 45, 54, 49, NesPal.Ink, 3.6f);
        L(d, c, u, 79, 45, 66, 49, NesPal.Ink, 3.6f);
        L(d, c, u, 43, 43.4f, 52, 46.8f, NesPal.Ink, 2.2f);
        L(d, c, u, 77, 43.4f, 68, 46.8f, NesPal.Ink, 2.2f);
        // 眼（和善杏眼）
        E(d, c, u, 48, 54, 7.6f, 4.8f, NesPal.FaceBg);
        E(d, c, u, 48, 54, 6.6f, 3.8f, NesPal.FaceWhite);
        C(d, c, u, 48.6f, 54.4f, 2.6f, NesPal.Ink);
        C(d, c, u, 49.6f, 53.2f, 0.9f, NesPal.FaceWhite);
        L(d, c, u, 41, 50.4f, 55, 51.4f, NesPal.Ink, 1.8f);     // 上睑
        E(d, c, u, 72, 54, 7.6f, 4.8f, NesPal.FaceBg);
        E(d, c, u, 72, 54, 6.6f, 3.8f, NesPal.FaceWhite);
        C(d, c, u, 71.4f, 54.4f, 2.6f, NesPal.Ink);
        C(d, c, u, 70.4f, 53.2f, 0.9f, NesPal.FaceWhite);
        L(d, c, u, 65, 51.4f, 79, 50.4f, NesPal.Ink, 1.8f);
        // 鼻
        L(d, c, u, 60, 56, 59, 66, NesPal.SkinShd, 2.2f);
        C(d, c, u, 58.6f, 66, 1.8f, NesPal.SkinDeep);
        L(d, c, u, 61.4f, 66, 64, 64, NesPal.SkinDeep, 1.2f);
        // 口 + 须
        L(d, c, u, 54, 72, 66, 72, NesPal.SkinDeep, 1.8f);
        E(d, c, u, 54, 70, 7, 2.6f, NesPal.Ink);
        E(d, c, u, 66, 70, 7, 2.6f, NesPal.Ink);
        E(d, c, u, 60, 77, 8, 5, NesPal.Ink);               // 颏须
        E(d, c, u, 60, 76, 5.6f, 3.2f, NesPal.HairLit);

        // ===== 双翼盔（招牌双翼 + 金箍）=====
        E(d, c, u, 60, 28, 28, 18, NesPal.Ink);            // 盔轮廓
        E(d, c, u, 60, 28, 26, 16, NesPal.SteelBase);      // 盔体
        E(d, c, u, 55, 23, 16, 7, NesPal.SteelLit);        // 顶高光
        E(d, c, u, 60, 34, 26, 6, NesPal.SteelShd);        // 下沿影
        A(d, c, u, 60, 28, 26f, 16f, 0.05f, 3.05f, NesPal.GoldBase, 2.2f); // 金箍
        A(d, c, u, 60, 28, 26f, 16f, 0.05f, 3.05f, NesPal.GoldLit, 0.8f);
        // 左翼（三支羽）
        L(d, c, u, 40, 24, 22, 8, NesPal.Ink, 4.2f);
        L(d, c, u, 40, 24, 22.6f, 8.6f, NesPal.SteelLit, 2.2f);
        L(d, c, u, 43, 25, 30, 3, NesPal.Ink, 3.8f);
        L(d, c, u, 43, 25, 30.4f, 3.6f, NesPal.SteelLit, 1.9f);
        L(d, c, u, 46, 25.4f, 38, 1, NesPal.Ink, 3.2f);
        L(d, c, u, 46, 25.4f, 38.3f, 1.5f, NesPal.SteelLit, 1.5f);
        // 右翼（镜像）
        L(d, c, u, 80, 24, 98, 8, NesPal.Ink, 4.2f);
        L(d, c, u, 80, 24, 97.4f, 8.6f, NesPal.SteelLit, 2.2f);
        L(d, c, u, 77, 25, 90, 3, NesPal.Ink, 3.8f);
        L(d, c, u, 77, 25, 89.6f, 3.6f, NesPal.SteelLit, 1.9f);
        L(d, c, u, 74, 25.4f, 82, 1, NesPal.Ink, 3.2f);
        L(d, c, u, 74, 25.4f, 81.7f, 1.5f, NesPal.SteelLit, 1.5f);
        // 盔顶红缨座
        C(d, c, u, 60, 11, 2.6f, NesPal.GoldShd);
        C(d, c, u, 60, 10.4f, 1.8f, NesPal.GoldLit);
    }

    // ===== 关羽：绿巾 · 红脸 · 蚕眉 · 长须 ===== 
    static void GuanYu(Node2D d, Vector2 c, float u)
    {
        // 地影
        E(d, c, u, 60, 116, 40, 5, new Color(0f, 0f, 0f, 0.45f));

        // ===== 袍甲（绿袍领 + 灰蓝肩甲）=====
        R(d, c, u, 24, 92, 72, 28, NesPal.Ink);
        R(d, c, u, 26, 94, 68, 24, NesPal.SteelShd);
        R(d, c, u, 80, 94, 14, 24, NesPal.Ink);
        R(d, c, u, 26, 94, 10, 24, new Color(1f, 1f, 1f, 0.12f));
        // 绿袍领
        R(d, c, u, 40, 88, 40, 14, NesPal.Ink);
        R(d, c, u, 42, 89, 36, 11, NesPal.GreenBase);
        R(d, c, u, 42, 89, 36, 3, NesPal.GreenLit);
        L(d, c, u, 44, 99, 76, 99, NesPal.GreenShd, 2f);
        // 肩甲金线
        L(d, c, u, 32, 106, 52, 106, NesPal.GoldBase, 1.8f);
        L(d, c, u, 68, 106, 88, 106, NesPal.GoldBase, 1.8f);
        C(d, c, u, 32, 110, 2.2f, NesPal.GoldShd);
        C(d, c, u, 32, 109.4f, 1.4f, NesPal.GoldLit);
        C(d, c, u, 88, 110, 2.2f, NesPal.GoldShd);
        C(d, c, u, 88, 109.4f, 1.4f, NesPal.GoldLit);
        // 腰带
        R(d, c, u, 36, 114, 48, 6, NesPal.Leather);
        R(d, c, u, 36, 114, 48, 2, new Color(1f, 1f, 1f, 0.12f));
        C(d, c, u, 60, 117, 3.4f, NesPal.GoldShd);
        C(d, c, u, 60, 116.4f, 2.2f, NesPal.GoldLit);

        // ===== 巾后摆（两侧垂巾）=====
        R(d, c, u, 22, 26, 8, 40, NesPal.GreenShd);
        L(d, c, u, 24, 30, 24, 62, NesPal.GreenBase, 2.2f);
        L(d, c, u, 26.6f, 30, 26.6f, 62, NesPal.GreenLit, 1f);
        R(d, c, u, 90, 26, 8, 40, NesPal.GreenShd);
        L(d, c, u, 92, 30, 92, 62, NesPal.GreenBase, 2.2f);
        L(d, c, u, 94.6f, 30, 94.6f, 62, NesPal.GreenLit, 1f);

        // ===== 头巾（绿巾覆额 + 右側巾结）=====
        E(d, c, u, 60, 25, 29, 15, NesPal.Ink);
        E(d, c, u, 60, 25, 27, 13, NesPal.GreenBase);
        E(d, c, u, 55, 21, 18, 6, NesPal.GreenLit);
        A(d, c, u, 60, 25, 27f, 13f, 0.05f, 3.05f, NesPal.GreenShd, 2f);
        // 巾结（右上）
        C(d, c, u, 80, 13, 6f, NesPal.Ink);
        C(d, c, u, 80, 12.4f, 4.8f, NesPal.GreenBase);
        C(d, c, u, 78.6f, 11f, 1.8f, NesPal.GreenLit);
        // 结尾双飘带
        L(d, c, u, 82, 15, 92, 24, NesPal.Ink, 3.4f);
        L(d, c, u, 82.2f, 15.4f, 91.2f, 23.6f, NesPal.GreenBase, 1.8f);
        L(d, c, u, 84, 14, 90, 6, NesPal.Ink, 3f);
        L(d, c, u, 84.2f, 14.4f, 89.4f, 6.6f, NesPal.GreenBase, 1.6f);

        // ===== 红脸 ===== 
        E(d, c, u, 60, 54, 26, 30, NesPal.Ink);
        E(d, c, u, 60, 54, 24, 28, NesPal.FaceRed);
        E(d, c, u, 55, 50, 17, 19, NesPal.RedLit);
        E(d, c, u, 73, 58, 11, 17, NesPal.RedShd);
        E(d, c, u, 60, 70, 14, 9, NesPal.RedShd);
        // 耳
        E(d, c, u, 36, 57, 5, 8, NesPal.RedShd);
        E(d, c, u, 36, 57, 2.6f, 4.4f, NesPal.RedDeep);
        E(d, c, u, 84, 57, 5, 8, NesPal.RedShd);
        E(d, c, u, 84, 57, 2.6f, 4.4f, NesPal.RedDeep);

        // ===== 蚕眉（长而威）=====
        L(d, c, u, 36, 44, 54, 50, NesPal.Ink, 3.4f);
        L(d, c, u, 36.6f, 41.8f, 54.4f, 48.4f, NesPal.FaceRed, 1.2f);
        L(d, c, u, 84, 44, 66, 50, NesPal.Ink, 3.4f);
        L(d, c, u, 83.4f, 41.8f, 65.6f, 48.4f, NesPal.FaceRed, 1.2f);

        // ===== 丹凤眼（半阖威目）=====
        E(d, c, u, 48, 55, 8f, 5f, NesPal.Ink);
        E(d, c, u, 48, 55.2f, 7f, 4f, NesPal.FaceWhite);
        C(d, c, u, 48, 55.6f, 2.4f, NesPal.Ink);
        L(d, c, u, 41, 51.4f, 55, 53.4f, NesPal.Ink, 2.2f);
        L(d, c, u, 42, 58f, 54, 58.8f, NesPal.RedShd, 1.2f);
        E(d, c, u, 72, 55, 8f, 5f, NesPal.Ink);
        E(d, c, u, 72, 55.2f, 7f, 4f, NesPal.FaceWhite);
        C(d, c, u, 72, 55.6f, 2.4f, NesPal.Ink);
        L(d, c, u, 65, 53.4f, 79, 51.4f, NesPal.Ink, 2.2f);
        L(d, c, u, 66, 58.8f, 78, 58f, NesPal.RedShd, 1.2f);

        // ===== 鼻 ===== 
        L(d, c, u, 60, 57, 59, 67, NesPal.RedShd, 2.2f);
        C(d, c, u, 58.6f, 67, 1.8f, NesPal.RedDeep);
        L(d, c, u, 61.4f, 67, 64, 65, NesPal.RedDeep, 1.2f);

        // ===== 长须（招牌·分层须丝）=====
        // 须座（颊须连接）
        E(d, c, u, 48, 70, 9, 5, NesPal.Ink);
        E(d, c, u, 72, 70, 9, 5, NesPal.Ink);
        E(d, c, u, 48, 69, 6.6f, 3.4f, NesPal.HairBase);
        E(d, c, u, 72, 69, 6.6f, 3.4f, NesPal.HairBase);
        // 上须（鼻孔下的人中须）
        E(d, c, u, 60, 73, 4, 3.4f, NesPal.Ink);
        E(d, c, u, 60, 72.4f, 2.6f, 2.2f, NesPal.HairBase);
        // 髯囊
        E(d, c, u, 60, 90, 26, 24, NesPal.Ink);
        E(d, c, u, 60, 88, 24, 22, NesPal.HairBase);
        E(d, c, u, 57, 84, 20, 18, NesPal.HairLit);
        // 须丝（左旋）
        for (int i = 0; i < 5; i++)
            Strand(d, c, u, 46 + i * 7, 76, 42 + i * 7.4f, 104, -1.6f, NesPal.HairHi, 1.3f);
        for (int i = 0; i < 5; i++)
            Strand(d, c, u, 50 + i * 7, 76, 48 + i * 7.4f, 104, 1.8f, NesPal.HairHi, 1f);
        // 须尖
        E(d, c, u, 60, 104, 13, 11, NesPal.Ink);
        E(d, c, u, 60, 103, 11, 9, NesPal.HairBase);
        Strand(d, c, u, 54, 100, 55, 110, -1.2f, NesPal.HairHi, 1f);
        Strand(d, c, u, 60, 100, 60, 111, 0f, NesPal.HairHi, 1f);
        Strand(d, c, u, 66, 100, 65, 110, 1.2f, NesPal.HairHi, 1f);

        // ===== 口（须下半掩）=====
        L(d, c, u, 55, 80, 65, 80, NesPal.Ink, 1.8f);
    }
    // ===== 张飞：乱发 · 环眼 · 吼口 · 虬髯 ===== 
    static void ZhangFei(Node2D d, Vector2 c, float u)
    {
        // 地影
        E(d, c, u, 60, 116, 40, 5, new Color(0f, 0f, 0f, 0.45f));

        // ===== 身甲（深色 + 金铆钉）=====
        R(d, c, u, 24, 92, 72, 28, NesPal.Ink);
        R(d, c, u, 26, 94, 68, 24, NesPal.SteelShd);
        R(d, c, u, 80, 94, 14, 24, NesPal.Ink);
        R(d, c, u, 26, 94, 10, 24, new Color(1f, 1f, 1f, 0.10f));
        // 暗黑袍领
        R(d, c, u, 42, 88, 36, 14, NesPal.Ink);
        R(d, c, u, 44, 89, 32, 11, NesPal.HairBase);
        R(d, c, u, 44, 89, 32, 3, NesPal.HairLit);
        // 金铆钉一排
        for (int i = 0; i < 5; i++)
        {
            float xx = 34 + i * 13;
            C(d, c, u, xx, 108, 2.4f, NesPal.GoldShd);
            C(d, c, u, xx, 107.4f, 1.4f, NesPal.GoldLit);
        }
        // 腰带
        R(d, c, u, 36, 114, 48, 6, NesPal.Leather);
        R(d, c, u, 36, 114, 48, 2, new Color(1f, 1f, 1f, 0.10f));
        C(d, c, u, 60, 117, 3.4f, NesPal.GoldShd);
        C(d, c, u, 60, 116.4f, 2.2f, NesPal.GoldLit);

        // ===== 乱发（后飞束）=====
        E(d, c, u, 60, 26, 29, 16, NesPal.Ink);
        E(d, c, u, 60, 26, 27, 14, NesPal.HairBase);
        E(d, c, u, 54, 22, 15, 5, NesPal.HairLit);
        // 上飞发束（左→右）
        L(d, c, u, 38, 18, 26, 2, NesPal.Ink, 4.6f);
        L(d, c, u, 38.6f, 18.4f, 27f, 3.2f, NesPal.HairLit, 2.2f);
        L(d, c, u, 47, 14, 40, -3, NesPal.Ink, 4.2f);
        L(d, c, u, 47.6f, 14.4f, 41f, -1.8f, NesPal.HairLit, 2f);
        L(d, c, u, 58, 12, 56, -6, NesPal.Ink, 4f);
        L(d, c, u, 58.6f, 12.4f, 56.8f, -4.8f, NesPal.HairLit, 1.8f);
        L(d, c, u, 69, 13, 76, -3, NesPal.Ink, 4.2f);
        L(d, c, u, 68.4f, 13.4f, 75f, -1.8f, NesPal.HairLit, 2f);
        L(d, c, u, 80, 17, 92, 2, NesPal.Ink, 4.6f);
        L(d, c, u, 79.4f, 17.4f, 91f, 3.2f, NesPal.HairLit, 2.2f);
        // 鬓角
        R(d, c, u, 32, 32, 7, 20, NesPal.Ink);
        R(d, c, u, 33, 33, 5, 17, NesPal.HairBase);
        R(d, c, u, 81, 32, 7, 20, NesPal.Ink);
        R(d, c, u, 82, 33, 5, 17, NesPal.HairBase);

        // ===== 豹子脸 ===== 
        E(d, c, u, 60, 54, 26, 30, NesPal.Ink);
        E(d, c, u, 60, 54, 24, 28, NesPal.FaceBrown);
        E(d, c, u, 55, 50, 17, 19, NesPal.FaceBrLit);
        E(d, c, u, 73, 58, 11, 17, NesPal.FaceBrShd);
        E(d, c, u, 60, 70, 14, 9, NesPal.FaceBrShd);
        // 耳（大）
        E(d, c, u, 36, 57, 5.4f, 8, NesPal.FaceBrShd);
        E(d, c, u, 36, 57, 2.8f, 4.4f, NesPal.RedDeep);
        E(d, c, u, 84, 57, 5.4f, 8, NesPal.FaceBrShd);
        E(d, c, u, 84, 57, 2.8f, 4.4f, NesPal.RedDeep);

        // ===== 环眼（暴目圆睁）=====
        C(d, c, u, 46, 52, 8f, NesPal.Ink);
        C(d, c, u, 46, 52, 7f, NesPal.FaceWhite);
        C(d, c, u, 46.4f, 52.4f, 3.6f, NesPal.Ink);
        C(d, c, u, 48.2f, 50.4f, 1.2f, NesPal.FaceWhite);
        A(d, c, u, 46, 52, 8.4f, 8.4f, 3.5f, 5.9f, NesPal.FaceBrShd, 1.4f);
        C(d, c, u, 74, 52, 8f, NesPal.Ink);
        C(d, c, u, 74, 52, 7f, NesPal.FaceWhite);
        C(d, c, u, 73.6f, 52.4f, 3.6f, NesPal.Ink);
        C(d, c, u, 71.8f, 50.4f, 1.2f, NesPal.FaceWhite);
        A(d, c, u, 74, 52, 8.4f, 8.4f, 3.5f, 5.9f, NesPal.FaceBrShd, 1.4f);
        // 怒眉（内压下压）
        L(d, c, u, 34, 40, 52, 45, NesPal.Ink, 4.2f);
        L(d, c, u, 34.6f, 38.6f, 51.4f, 43.6f, NesPal.HairLit, 1.4f);
        L(d, c, u, 86, 40, 68, 45, NesPal.Ink, 4.2f);
        L(d, c, u, 85.4f, 38.6f, 68.6f, 43.6f, NesPal.HairLit, 1.4f);

        // ===== 狮鼻 ===== 
        L(d, c, u, 60, 56, 58, 66, NesPal.FaceBrShd, 2.6f);
        E(d, c, u, 58, 66, 4, 3.4f, NesPal.FaceBrShd);
        C(d, c, u, 55.6f, 66, 1.2f, NesPal.Ink);
        C(d, c, u, 61, 66, 1.2f, NesPal.Ink);

        // ===== 吼口（怒吼大张）=====
        E(d, c, u, 60, 79, 14, 10, NesPal.Ink);
        E(d, c, u, 60, 80, 12, 8.4f, NesPal.MouthDeep);
        R(d, c, u, 48, 71.4f, 24, 4.6f, NesPal.FaceWhite);      // 齿列
        for (int i = 0; i < 4; i++)
            L(d, c, u, 53 + i * 5, 71.6f, 53 + i * 5, 75.8f, NesPal.Ink, 0.8f);
        E(d, c, u, 60, 84.4f, 7, 4, NesPal.TongueCol);           // 舌
        E(d, c, u, 60, 83.6f, 4, 2f, NesPal.RedShd);
        L(d, c, u, 47, 88, 73, 88, NesPal.Ink, 1.4f);            // 下唇线

        // ===== 虬髯（点刺）=====
        for (int gy = 0; gy < 6; gy++)
        {
            for (int gx = 0; gx < 12; gx++)
            {
                if ((gx * 7 + gy * 5) % 4 == 0) continue;
                float xx = 44 + gx * 3 + (gy % 2) * 1.5f;
                float yy = 88 + gy * 3;
                if (Mathf.Abs(xx - 60) > 17) continue;
                C(d, c, u, xx, yy, 1.15f, NesPal.Ink);
            }
        }
        // 连腮虬须向上钩
        L(d, c, u, 40, 76, 36, 82, NesPal.Ink, 3f);
        L(d, c, u, 80, 76, 84, 82, NesPal.Ink, 3f);
    }
}

