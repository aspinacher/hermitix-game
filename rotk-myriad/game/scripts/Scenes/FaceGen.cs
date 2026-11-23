using Godot;
using Tstd.Core;

namespace Tstd.Scenes;

/// <summary>
/// 捏脸渲染器（F2·参数化角色生成）：FaceParam → 分层像素绘制。
/// 层序（LPC 纸娃娃模式）：武器剪影→地影→袍甲→耳→脸(脸型三参)→明暗→眉→眼→鼻→口→须→发/冠→甲饰。
/// 同参数同像素（确定性）；绘制色全部出自 NesPal。设计基准：docs/05-方案/捏脸系统设计方案.md v1.0。
/// </summary>
public static class FaceGen
{
    public const int Grid = 120;

    /// <summary>可渲染性校验（selftest 用·镜像 FaceParam.Clamp 域）：返回错误说明，无错返回空串。
    /// 渲染视觉验证走截图目验（R-DRAW-1）；此处只查参数域可渲染。</summary>
    public static string Validate(FaceParam p)
    {
        if (p == null) return "param null";
        foreach (int v in new[] { p.FaceW, p.FaceLen, p.Chin, p.EyeSize, p.BeardDensity })
            if (v < 0 || v > 100) return "连续参越界 " + v;
        var enums = new (int val, int max, string name)[]
        {
            (p.Skin, 3, "Skin"), (p.Eye, 4, "Eye"), (p.Brow, 4, "Brow"), (p.Nose, 2, "Nose"), (p.Mouth, 3, "Mouth"),
            (p.Beard, 6, "Beard"), (p.Hair, 4, "Hair"), (p.Helm, 7, "Helm"), (p.Armor, 6, "Armor"), (p.Trim, 3, "Trim"), (p.Weapon, 7, "Weapon"),
        };
        foreach (var (val, max, name) in enums)
            if (val < 0 || val > max) return name + " 越界 " + val;
        return "";
    }

    public static void Draw(Node2D d, Vector2 cell, float u, FaceParam p)
    {
        p = p.Clamp();
        var (skin, skinLit, skinShd, skinDeep) = SkinRamp(p.Skin);
        var (ar, arLit, arShd) = ArmorRamp(p.Armor);
        var (tr, trLit) = TrimRamp(p.Trim);

        Weapon(d, cell, u, p.Weapon);
        E(d, cell, u, 60, 116, 40, 5, new Color(0f, 0f, 0f, 0.45f));                       // 地影
        ArmorBody(d, cell, u, p, ar, arLit, arShd, tr, trLit);
        Ear(d, cell, u, 36, p, skin, skinLit);
        Ear(d, cell, u, 84, p, skin, skinLit);
        Face(d, cell, u, p, skin, skinLit, skinShd, skinDeep);
        Brow(d, cell, u, p);
        Eye(d, cell, u, p);
        Nose(d, cell, u, p, skinShd, skinDeep);
        Mouth(d, cell, u, p, skinDeep);
        Beard(d, cell, u, p);
        Head(d, cell, u, p, skin, hairOf(p));
    }

    // ===== 色阶（全部 NesPal）=====
    static (Color, Color, Color, Color) SkinRamp(int s) => s switch
    {
        1 => (NesPal.RedJujube, NesPal.RedLit, NesPal.RedShd, NesPal.RedDeep),
        2 => (NesPal.FaceBrown, NesPal.FaceBrLit, NesPal.FaceBrShd, NesPal.BrowDeep),
        _ => (NesPal.FaceSkin, NesPal.SkinLit, NesPal.SkinShd, NesPal.SkinDeep),
    };

    static (Color, Color, Color) ArmorRamp(int a) => a switch
    {
        0 => (NesPal.RobeWhite, NesPal.SteelLit, NesPal.SteelShd),
        1 => (NesPal.BlueArmor, NesPal.BlueLit, NesPal.BlueShd),
        2 => (NesPal.GrnArmor, NesPal.GrnLit, NesPal.GrnShd),
        4 => (NesPal.ScholarRobe, NesPal.SteelLit, NesPal.ScholarShd),
        5 => (NesPal.RobeWhite, NesPal.HairGrLit, NesPal.HairGray),
        6 => (NesPal.HairBase, NesPal.HairLit, NesPal.Ink),
        _ => (NesPal.ArmorBase, NesPal.RobeWhite, NesPal.ArmorShd),
    };

    static (Color, Color) TrimRamp(int t) => t switch
    {
        1 => (NesPal.SteelLit, NesPal.SteelBase),
        2 => (NesPal.FaceRed, NesPal.RedShd),
        _ => (NesPal.GoldBase, NesPal.GoldLit),
    };

    static Color hairOf(FaceParam p) => p.Hair == 2 || p.Skin == 3 ? NesPal.HairGray : NesPal.HairBase;

    // ===== 图元 ===== 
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
        d.DrawArc(Vector2.Zero, 1f, a0, a1, 28, col, w / ((rx + ry) * 0.5f), false);
        d.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    static void L(Node2D d, Vector2 c, float u, float x1, float y1, float x2, float y2, Color col, float w)
        => d.DrawLine(c + new Vector2(x1 * u, y1 * u), c + new Vector2(x2 * u, y2 * u), col, w * u);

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
            float ax = (1 - t0) * (1 - t0) * x1 + 2 * (1 - t0) * t0 * qx + t0 * t0 * x2;
            float ay = (1 - t0) * (1 - t0) * y1 + 2 * (1 - t0) * t0 * qy + t0 * t0 * y2;
            float bx = (1 - t1) * (1 - t1) * x1 + 2 * (1 - t1) * t1 * qx + t1 * t1 * x2;
            float by = (1 - t1) * (1 - t1) * y1 + 2 * (1 - t1) * t1 * qy + t1 * t1 * y2;
            L(d, c, u, ax, ay, bx, by, col, w);
        }
    }

    // ===== 武器剪影（WeaponOn=false 不画）=====
    static void Weapon(Node2D d, Vector2 c, float u, int id)
    {
        switch (id)
        {
            case 1: // 大刀
                L(d, c, u, 90, 14, 90, 92, NesPal.Leather, 2.2f);
                A(d, c, u, 90, 14, 9f, 10f, 3.6f, 5.9f, NesPal.SteelLit, 3f);
                C(d, c, u, 90, 8, 1.8f, NesPal.GoldBase);
                break;
            case 2: // 长枪
                L(d, c, u, 90, 6, 90, 96, NesPal.Leather, 2f);
                L(d, c, u, 90, 6, 90, 26, NesPal.SteelLit, 2.6f);
                C(d, c, u, 90, 14, 2f, NesPal.RedShd);
                break;
            case 3: // 羽扇
                L(d, c, u, 90, 26, 90, 92, NesPal.Leather, 1.8f);
                for (int i = 0; i < 5; i++)
                    L(d, c, u, 90, 26 + i * 2.4f, 82 + i * 4.6f, 18 + i * 2.6f, NesPal.RobeWhite, 1.8f);
                C(d, c, u, 90, 26, 2f, NesPal.GoldBase);
                break;
            case 4: // 双股剑
                L(d, c, u, 84, 20, 92, 88, NesPal.SteelLit, 2.2f);
                L(d, c, u, 96, 20, 88, 88, NesPal.SteelLit, 2.2f);
                C(d, c, u, 90, 18, 2.2f, NesPal.GoldBase);
                break;
            case 5: // 丈八蛇矛
                L(d, c, u, 90, 10, 90, 96, NesPal.Leather, 2f);
                Strand(d, c, u, 90, 10, 86, 2, 1.4f, NesPal.SteelLit, 2.6f);
                Strand(d, c, u, 90, 10, 94, 2, -1.4f, NesPal.SteelLit, 2.6f);
                C(d, c, u, 90, 14, 2f, NesPal.RedShd);
                break;
            case 6: // 青龙刀
                L(d, c, u, 92, 12, 92, 96, NesPal.Leather, 2.4f);
                A(d, c, u, 92, 12, 10f, 11f, 3.5f, 6.1f, NesPal.GrnLit, 3.2f);
                C(d, c, u, 92, 5, 1.8f, NesPal.GoldLit);
                break;
            case 7: // 亮银枪
                L(d, c, u, 88, 4, 88, 96, NesPal.RobeWhite, 1.8f);
                L(d, c, u, 88, 4, 88, 24, NesPal.FaceWhite, 2.6f);
                C(d, c, u, 88, 12, 2f, NesPal.RedShd);
                break;
            default: break;
        }
    }

    // ===== 袍甲（ArmorOn=false=素体内衬）=====
    static void ArmorBody(Node2D d, Vector2 c, float u, FaceParam p, Color ar, Color arLit, Color arShd, Color tr, Color trLit)
    {
        if (!p.ArmorOn)
        {
            // 素体：内衬 + 束带（肤色系）
            R(d, c, u, 26, 92, 68, 26, NesPal.Ink);
            R(d, c, u, 28, 94, 64, 22, NesPal.SkinShd);
            R(d, c, u, 28, 94, 10, 22, NesPal.SkinLit);
            R(d, c, u, 80, 94, 12, 22, NesPal.SkinDeep);
            R(d, c, u, 48, 88, 24, 12, NesPal.Ink);              // 领口
            R(d, c, u, 50, 90, 20, 9, NesPal.SkinLit);
            R(d, c, u, 36, 114, 48, 6, NesPal.Leather);         // 束腰带（贴身）
            return;
        }
        R(d, c, u, 24, 90, 72, 30, NesPal.Ink);
        R(d, c, u, 26, 92, 68, 26, ar);
        R(d, c, u, 26, 92, 10, 26, arLit);
        R(d, c, u, 80, 92, 14, 26, arShd);
        // 领（深色内衬+边饰）
        R(d, c, u, 46, 88, 28, 12, NesPal.Ink);
        R(d, c, u, 48, 90, 24, 9, NesPal.HairLit);
        if (p.TrimOn)
        {
            L(d, c, u, 48, 91, 72, 91, tr, 1.4f);
            C(d, c, u, 60, 95, 2.6f, tr);
            C(d, c, u, 60, 94.4f, 1.4f, trLit);
        }
        // 甲纹/绦带
        L(d, c, u, 32, 104, 52, 104, arShd, 1.6f);
        L(d, c, u, 68, 104, 88, 104, arShd, 1.6f);
        if (p.TrimOn)
        {
            L(d, c, u, 32, 110, 52, 110, trLit, 1.2f);
            L(d, c, u, 68, 110, 88, 110, trLit, 1.2f);
            R(d, c, u, 36, 114, 48, 6, NesPal.Leather);
            R(d, c, u, 36, 114, 48, 2, new Color(1f, 1f, 1f, 0.12f));
            C(d, c, u, 60, 117, 3.2f, tr);
            C(d, c, u, 60, 116.4f, 2f, trLit);
        }
    }

    // ===== 耳（长耳垂肩·FaceLen 越长耳越长）=====
    static void Ear(Node2D d, Vector2 c, float u, float x, FaceParam p, Color skin, Color skinLit)
    {
        float ry = 8f + p.FaceLen * 0.12f;                    // 8..20
        E(d, c, u, x, 56 + (p.FaceLen - 50) * 0.05f, 5.4f, ry, NesPal.Ink);
        E(d, c, u, x, 56 + (p.FaceLen - 50) * 0.05f, 4.2f, ry - 1.2f, skin);
        E(d, c, u, x - 0.8f, 56 + (p.FaceLen - 50) * 0.05f, 2, (ry - 1.2f) * 0.66f, NesPal.RedShd);
    }

    // ===== 脸（FaceW 宽/FaceLen 长/Chin 尖）=====
    static void Face(Node2D d, Vector2 c, float u, FaceParam p, Color skin, Color skinLit, Color skinShd, Color skinDeep)
    {
        float rx = 22f + p.FaceW * 0.08f;                       // 22..30
        float ry = 26f + p.FaceLen * 0.10f;                     // 26..36
        float cy = 56f + (p.FaceLen - 50) * 0.06f;
        E(d, c, u, 60, cy, rx + 1.4f, ry + 1.4f, NesPal.Ink);   // 轮廓
        E(d, c, u, 60, cy, rx, ry, skin);
        E(d, c, u, 54, cy - 5, rx * 0.62f, ry * 0.55f, skinLit); // 左高光
        E(d, c, u, 60 + rx * 0.52f, cy + 4, rx * 0.4f, ry * 0.55f, skinShd); // 右影
        // 下颌（Chin 越大越收尖）
        float chW = rx * (0.72f - p.Chin * 0.0022f);
        E(d, c, u, 60, cy + ry * 0.86f, chW, ry * 0.34f, skin);
        E(d, c, u, 60, cy + ry * 1.06f, chW * 0.6f, ry * 0.16f, skinShd);
    }
    // ===== 眉（0 浓眉 1 怒眉 2 长眉 3 白眉 4 柳眉）=====
    static void Brow(Node2D d, Vector2 c, float u, FaceParam p)
    {
        float ry = 26f + p.FaceLen * 0.10f;
        float cy = 56f + (p.FaceLen - 50) * 0.06f;
        float rx = 22f + p.FaceW * 0.08f;
        float by = cy - ry * 0.45f;                                  // 眉脊：眶上三分之一处
        Color col = p.Brow == 3 ? NesPal.HairGray : NesPal.BrowDeep; // 白眉苍色
        float w = p.Brow switch { 0 => 2.8f, 1 => 2.4f, 2 => 2.0f, 3 => 2.0f, _ => 1.3f };
        float x0 = rx * 0.16f, x1 = rx * 0.66f;                      // 内端/外端半距（鼻侧→太阳穴）
        float tilt = p.Brow switch { 1 => 2.8f, 2 => -1.4f, 3 => -0.8f, _ => 0.4f };   // 怒眉内端下压/长眉外端上扬
        float bow = p.Brow == 4 ? -2.2f : -1.5f;                     // 弓背向上（屏坐标 y 向下→bow 取负）
        Strand(d, c, u, 60 - x1, by - tilt, 60 - x0, by + tilt, bow, col, w);         // 左眉：外端→内端
        Strand(d, c, u, 60 + x0, by + tilt, 60 + x1, by - tilt, -bow, col, w);        // 右眉：内端→外端
    }

    // ===== 眼（0 杏核 1 丹凤 2 环眼 3 细老 4 柔和）=====
    static void Eye(Node2D d, Vector2 c, float u, FaceParam p)
    {
        float ry = 26f + p.FaceLen * 0.10f;
        float cy = 56f + (p.FaceLen - 50) * 0.06f;
        float rx = 22f + p.FaceW * 0.08f;
        float es = 2.8f + p.EyeSize * 0.030f;                        // 30→3.7 70→4.9
        float ex = rx * 0.42f;                                       // 眼心半距
        float ey = cy - ry * 0.10f;
        float kw = p.Eye switch { 1 => 0.72f, 2 => 1.28f, 3 => 0.78f, _ => 1f };
        float kh = p.Eye switch { 1 => 0.62f, 2 => 1.10f, 3 => 0.66f, _ => 1f };
        float w = es * kw, h = es * kh * 0.72f;
        foreach (int s in new[] { -1, 1 })
        {
            float x = 60 + s * ex;
            E(d, c, u, x, ey, w + 0.5f, h + 0.5f, NesPal.Ink);       // 轮廓
            E(d, c, u, x, ey, w, h, NesPal.FaceWhite);               // 眼白
            float ir = p.Eye == 2 ? h * 0.78f : h * 0.60f;           // 环眼虹膜更大
            float inx = s < 0 ? 0.2f : -0.2f;                        // 虹膜向鼻侧收
            E(d, c, u, x + inx, ey, ir, ir, p.Skin == 2 ? NesPal.IrisBrown : NesPal.Ink);
            C(d, c, u, x + inx * 2f, ey, System.Math.Max(0.35f, ir * 0.34f), NesPal.Ink);            // 瞳孔
            C(d, c, u, x + inx * -3.5f, ey - 0.8f, System.Math.Max(0.3f, ir * 0.26f), NesPal.FaceWhite);   // 高光
            if (p.Eye == 1)                                          // 丹凤：上睑扬出（外眼角上挑）
                L(d, c, u, x - s * w, ey - h - 0.8f, x + s * w * 1.5f, ey - h - 1.6f, NesPal.BrowDeep, 1.1f);
            if (p.Eye == 3)                                          // 细老：外眼角+眼下皱纹
            {
                L(d, c, u, x + s * w, ey - h, x + s * (w + 1.6f), ey - h - 1.2f, NesPal.SkinShd, 0.9f);
                L(d, c, u, x + s * w * 0.7f, ey + h + 0.9f, x + s * (w + 1.3f), ey + h + 0.4f, NesPal.SkinShd, 0.9f);
            }
            if (p.Eye == 2)                                          // 环眼：眶上压影（豹头环眼）
                E(d, c, u, x, ey - h - 0.8f, w * 1.05f, 0.8f, NesPal.BrowDeep);
        }
    }

    // ===== 鼻（0 直鼻 1 宽鼻 2 掀鼻）=====
    static void Nose(Node2D d, Vector2 c, float u, FaceParam p, Color skinShd, Color skinDeep)
    {
        float ry = 26f + p.FaceLen * 0.10f;
        float cy = 56f + (p.FaceLen - 50) * 0.06f;
        float ny = cy + ry * 0.16f;                                  // 鼻底
        float half = p.Nose switch { 1 => 3.6f, 2 => 2.8f, _ => 2.6f };
        L(d, c, u, 60, cy - ry * 0.16f, 60, ny, skinShd, 1.2f);      // 鼻梁
        if (p.Nose == 2)                                             // 掀鼻：鼻头上收
        {
            E(d, c, u, 60, ny - 1.2f, half, 1.4f, skinShd);
            C(d, c, u, 60 - half * 0.7f, ny - 1.6f, 0.7f, skinDeep);
            C(d, c, u, 60 + half * 0.7f, ny - 1.6f, 0.7f, skinDeep);
        }
        else
        {
            E(d, c, u, 60, ny, half, 1.5f, skinShd);                 // 鼻头
            C(d, c, u, 60 - half * 0.55f, ny + 0.5f, 0.8f, skinDeep);// 鼻孔
            C(d, c, u, 60 + half * 0.55f, ny + 0.5f, 0.8f, skinDeep);
            E(d, c, u, 60, ny - 1.2f, half * 0.45f, 0.6f, skinDeep); // 鼻影
        }
    }

    // ===== 口（0 抿嘴 1 吼口 2 微笑 3 紧闭）=====
    static void Mouth(Node2D d, Vector2 c, float u, FaceParam p, Color skinDeep)
    {
        float ry = 26f + p.FaceLen * 0.10f;
        float cy = 56f + (p.FaceLen - 50) * 0.06f;
        float my = cy + ry * 0.46f;
        switch (p.Mouth)
        {
            case 1:                                                  // 吼口：张口露齿（声若巨雷）
                E(d, c, u, 60, my, 3.6f, 2.8f, NesPal.Ink);
                E(d, c, u, 60, my + 0.5f, 2.4f, 1.6f, NesPal.RedDeep);
                R(d, c, u, 58, my - 2.2f, 4, 1.0f, NesPal.FaceWhite);
                break;
            case 2:                                                  // 微笑（弧口角上扬）
                A(d, c, u, 60, my - 1.0f, 4.2f, 3.0f, 0f, Mathf.Pi, skinDeep, 1.4f);
                break;
            case 3:                                                  // 紧闭（一字）
                L(d, c, u, 56, my, 64, my, skinDeep, 1.3f);
                L(d, c, u, 56, my + 1.1f, 64, my + 1.1f, skinDeep, 0.8f);
                break;
            default:                                                 // 抿嘴
                A(d, c, u, 60, my - 0.8f, 3.4f, 2.2f, 0f, Mathf.Pi, skinDeep, 1.2f);
                break;
        }
    }

    // ===== 须（0 无 1 髯须 2 三缕 3 长髯五绺 4 络腮 5 苍髯 6 短髯）=====
    static void Beard(Node2D d, Vector2 c, float u, FaceParam p)
    {
        if (p.Beard == 0) return;
        float ry = 26f + p.FaceLen * 0.10f;
        float cy = 56f + (p.FaceLen - 50) * 0.06f;
        float rx = 22f + p.FaceW * 0.08f;
        Color col = p.Beard == 5 ? NesPal.HairGray : NesPal.HairBase;   // 苍髯灰白
        float dens = 0.7f + p.BeardDensity * 0.006f;                    // 20→0.82 80→1.18
        float w = 2.2f * dens;
        float chinY = cy + ry * 0.55f;
        switch (p.Beard)
        {
            case 1:                                                      // 髯须：上须+颏须
                R(d, c, u, 55, cy + ry * 0.30f, 10, 1.8f * dens, col);
                L(d, c, u, 56, cy + ry * 0.34f, 54, chinY, col, w);
                L(d, c, u, 64, cy + ry * 0.34f, 66, chinY, col, w);
                E(d, c, u, 60, chinY + 2f, 3.4f, 2.2f, col);
                break;
            case 2:                                                      // 三缕
                for (int i = -1; i <= 1; i++)
                {
                    float x = 60 + i * 4.2f;
                    Strand(d, c, u, x, cy + ry * 0.34f, x + i * 1.2f, chinY + 5f, i * 0.8f, col, w);
                }
                break;
            case 3:                                                      // 长髯五绺（铺胸长髯）
                for (int i = -2; i <= 2; i++)
                {
                    float x = 60 + i * 5.0f;
                    Strand(d, c, u, x, chinY - 2f, 60 + i * 8.0f, 110f, i * 0.6f, col, w + 0.3f);
                }
                break;
            case 4:                                                      // 络腮：连鬓兜颌
                E(d, c, u, 60 - rx * 0.62f, cy + ry * 0.30f, 4.2f, ry * 0.30f, col);
                E(d, c, u, 60 + rx * 0.62f, cy + ry * 0.30f, 4.2f, ry * 0.30f, col);
                E(d, c, u, 60, chinY + 3f, rx * 0.55f, ry * 0.16f, col);
                break;
            case 5:                                                      // 苍髯（须发斑白）
                for (int i = -2; i <= 2; i++)
                {
                    float x = 60 + i * 4.6f;
                    Strand(d, c, u, x, chinY - 2f, 60 + i * 7.0f, 102f, i * 0.6f, col, w);
                }
                break;
            default:                                                     // 6 短髯
                E(d, c, u, 60, chinY + 1.5f, 4.6f, 2.6f, col);
                break;
        }
    }

    // ===== 须发冠（Hair 0 束发 1 散发 2 苍发 3 巾帼 4 光头；Helm 0 无冠 1 金箍冠 2 黑缨盔 3 纶巾 4 银盔 5 狮盔 6 苍巾 7 绿巾）=====
    static void Head(Node2D d, Vector2 c, float u, FaceParam p, Color skin, Color hair)
    {
        float ry = 26f + p.FaceLen * 0.10f;
        float cy = 56f + (p.FaceLen - 50) * 0.06f;
        float rx = 22f + p.FaceW * 0.08f;
        float topY = cy - ry;                                       // 颅顶
        // ===== 发（冠盔之下先铺）=====
        if (p.Hair != 4)                                            // 非光头
        {
            float sideH = ry * (p.Hair == 1 ? 0.62f : 0.34f);       // 散发鬓脚更长
            E(d, c, u, 60, topY + ry * 0.22f, rx + 1.8f, ry * 0.34f, hair);                 // 发顶（覆额际）
            R(d, c, u, 60 - rx - 1.2f, topY + ry * 0.30f, 2.6f, sideH, hair);               // 左鬓
            R(d, c, u, 60 + rx - 1.4f, topY + ry * 0.30f, 2.6f, sideH, hair);               // 右鬓
            if (p.Hair == 0 || p.Hair == 2)                         // 束发/苍发：顶髻+髻带
            {
                C(d, c, u, 60, topY - 2.2f, 3.2f, hair);
                R(d, c, u, 58.4f, topY - 0.4f, 3.2f, 1.2f, NesPal.HairLit);
            }
            if (p.Hair == 1)                                        // 散发：两侧垂丝
            {
                Strand(d, c, u, 60 - rx - 0.8f, topY + ry * 0.4f, 60 - rx - 2.6f, cy + ry * 0.2f, 1.2f, hair, 1.8f);
                Strand(d, c, u, 60 + rx + 0.8f, topY + ry * 0.4f, 60 + rx + 2.6f, cy + ry * 0.2f, -1.2f, hair, 1.8f);
            }
            if (p.Hair == 3)                                        // 巾帼：双垂髻
            {
                C(d, c, u, 60 - rx - 1.2f, cy - ry * 0.05f, 3.0f, hair);
                C(d, c, u, 60 + rx + 1.2f, cy - ry * 0.05f, 3.0f, hair);
            }
        }
        // ===== 冠盔（HelmOn=false=素体不戴）=====
        if (!p.HelmOn || p.Helm == 0) return;
        switch (p.Helm)
        {
            case 1:                                                  // 金箍冠（冠金箍垂带）
                R(d, c, u, 60 - rx - 0.6f, topY + ry * 0.30f, (rx + 1.2f) * 2, 2.2f, NesPal.GoldBase);
                R(d, c, u, 60 - rx - 0.6f, topY + ry * 0.30f, (rx + 1.2f) * 2, 0.8f, NesPal.GoldLit);
                C(d, c, u, 60, topY + ry * 0.30f + 1.1f, 1.4f, NesPal.GoldLit);
                L(d, c, u, 60 - 2f, topY + ry * 0.30f + 2.2f, 60 - 3f, cy + ry * 0.1f, NesPal.GoldBase, 1.0f);
                L(d, c, u, 60 + 2f, topY + ry * 0.30f + 2.2f, 60 + 3f, cy + ry * 0.1f, NesPal.GoldBase, 1.0f);
                break;
            case 2:                                                  // 黑缨盔（黑缨盔红缨）
            {
                E(d, c, u, 60, topY + ry * 0.30f, rx + 2.4f, ry * 0.40f, NesPal.Ink);
                float brim = rx + 2.8f;
                R(d, c, u, 60 - brim, topY + ry * 0.30f + ry * 0.30f, brim * 2, 1.6f, NesPal.Ink);
                C(d, c, u, 60, topY - 2.0f, 1.8f, NesPal.FaceRed);   // 红缨
                L(d, c, u, 60, topY - 2.0f, 60, topY + 1.0f, NesPal.FaceRed, 1.2f);
                break;
            }
            case 3:                                                  // 纶巾（羽扇纶巾）
                E(d, c, u, 60, topY + ry * 0.16f, rx + 1.4f, ry * 0.26f, NesPal.RobeWhite);
                R(d, c, u, 60 - rx - 1.0f, topY + ry * 0.30f, (rx + 2.0f) * 2, 1.4f, NesPal.SteelShd);
                C(d, c, u, 60, topY - 1.2f, 2.0f, NesPal.RobeWhite);
                break;
            case 4:                                                  // 银盔（白袍银甲）
                E(d, c, u, 60, topY + ry * 0.30f, rx + 2.2f, ry * 0.38f, NesPal.SteelLit);
                E(d, c, u, 60 + rx * 0.4f, topY + ry * 0.34f, rx * 0.5f, ry * 0.22f, NesPal.SteelShd);
                R(d, c, u, 60 - rx - 2.4f, topY + ry * 0.30f + ry * 0.30f, (rx + 4.8f) * 2, 1.4f, NesPal.SteelBase);
                break;
            case 5:                                                  // 狮盔（金缨）
                E(d, c, u, 60, topY + ry * 0.30f, rx + 2.2f, ry * 0.38f, NesPal.GoldBase);
                R(d, c, u, 60 - rx - 2.6f, topY + ry * 0.30f + ry * 0.30f, (rx + 5.2f) * 2, 1.6f, NesPal.GoldShd);
                C(d, c, u, 60, topY - 2.2f, 2.2f, NesPal.FaceRed);
                break;
            case 6:                                                  // 苍巾（苍发配巾）
                E(d, c, u, 60, topY + ry * 0.16f, rx + 1.4f, ry * 0.26f, NesPal.HairGray);
                R(d, c, u, 60 - rx - 1.0f, topY + ry * 0.30f, (rx + 2.0f) * 2, 1.4f, NesPal.HairGrLit);
                break;
            default:                                                 // 7 绿巾（绿巾覆额巾结飘带）
                E(d, c, u, 60, topY + ry * 0.22f, rx + 1.6f, ry * 0.30f, NesPal.GreenBase);
                R(d, c, u, 60 - rx - 1.2f, topY + ry * 0.30f, (rx + 2.4f) * 2, 1.4f, NesPal.GreenShd);
                C(d, c, u, 60, topY - 1.4f, 2.2f, NesPal.GreenLit);  // 巾结
                L(d, c, u, 60 - 2f, topY - 1.4f, 60 - 5f, topY + ry * 0.30f, NesPal.GreenBase, 1.2f);   // 左飘带
                L(d, c, u, 60 + 2f, topY - 1.4f, 60 + 5f, topY + ry * 0.30f, NesPal.GreenBase, 1.2f);   // 右飘带
                break;
        }
    }
}
