using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Tstd.Core;

/// 角色画风定义（占位阶段=绘制参数；P6 阶段对应 assets/sprites/{Id}/ 真实资源）。
public class ArtStyleDef
{
    public string Id = "";
    public string Name = "";
    public string Desc = "";
    public Color Line = new(0.06f, 0.06f, 0.08f);   // 描边
    public Color Skin = new(0.96f, 0.84f, 0.72f);   // 肤色
    public Color Cloth = new(0.75f, 0.22f, 0.18f);  // 主衣色
    public Color Cloth2 = new(0.92f, 0.90f, 0.86f); // 副衣色
    public float HeadRatio = 0.32f;                  // 头占身高比例（小=写实）
    public float Outline = 2.2f;                     // 描边宽
    public float ShadowAlpha = 0.30f;                // 落影不透明度
    public bool Silhouette = false;                  // 剪影模式（单色填充）
}

/// 内置角色画风注册表（可切换；P6 起映射 assets/sprites/{Id}/ 资源目录）。
public static class ArtStyles
{
    public static readonly List<ArtStyleDef> All = new()
    {
        // 基准：犬夜叉系战斗漫画风——粗墨线、赛璐璐上色、动态张力
        new ArtStyleDef
        {
            Id = "manga", Name = "战斗漫画（基准）",
            Desc = "粗墨线 + 赛璐璐上色 + 动态分镜感，致敬《犬夜叉》式战斗漫画（素材原创）",
            Line = new Color(0.05f, 0.05f, 0.07f), Outline = 2.6f, HeadRatio = 0.30f,
            Cloth = new Color(0.72f, 0.16f, 0.14f), Cloth2 = new Color(0.93f, 0.91f, 0.87f),
            ShadowAlpha = 0.32f
        },
        new ArtStyleDef
        {
            Id = "chibi", Name = "Q版二头身",
            Desc = "大头小身、高饱和粉彩，日常轻松向",
            Line = new Color(0.18f, 0.12f, 0.14f), Outline = 2.0f, HeadRatio = 0.50f,
            Cloth = new Color(0.95f, 0.55f, 0.55f), Cloth2 = new Color(0.65f, 0.85f, 0.98f),
            ShadowAlpha = 0.22f
        },
        new ArtStyleDef
        {
            Id = "pixel", Name = "FC 像素风",
            Desc = "8-bit 方块与有限调色，致敬主机原点",
            Line = new Color(0.10f, 0.10f, 0.12f), Outline = 1.2f, HeadRatio = 0.34f,
            Cloth = new Color(0.20f, 0.45f, 0.85f), Cloth2 = new Color(0.85f, 0.75f, 0.25f),
            ShadowAlpha = 0.35f
        },
        new ArtStyleDef
        {
            Id = "ink", Name = "水墨三国",
            Desc = "墨色留白、淡彩青灰、笔意勾勒",
            Line = new Color(0.14f, 0.14f, 0.16f), Outline = 1.8f, HeadRatio = 0.24f,
            Cloth = new Color(0.45f, 0.48f, 0.52f), Cloth2 = new Color(0.78f, 0.80f, 0.78f),
            ShadowAlpha = 0.14f
        },
        new ArtStyleDef
        {
            Id = "gufeng", Name = "工笔重彩",
            Desc = "金线勾勒、重彩填色，华贵典雅",
            Line = new Color(0.72f, 0.58f, 0.22f), Outline = 2.0f, HeadRatio = 0.22f,
            Cloth = new Color(0.55f, 0.18f, 0.35f), Cloth2 = new Color(0.86f, 0.72f, 0.35f),
            ShadowAlpha = 0.26f
        },
        new ArtStyleDef
        {
            Id = "cyber", Name = "霓虹国潮",
            Desc = "暗底霓虹描边，赛博与国风混搭",
            Line = new Color(0.30f, 0.92f, 1.00f), Outline = 2.2f, HeadRatio = 0.28f,
            Cloth = new Color(0.12f, 0.16f, 0.30f), Cloth2 = new Color(0.95f, 0.30f, 0.65f),
            ShadowAlpha = 0.40f
        },
        new ArtStyleDef
        {
            Id = "paper", Name = "剪纸皮影",
            Desc = "单色剪影、关节镂空，皮影戏韵味",
            Line = new Color(0.35f, 0.08f, 0.08f), Outline = 2.4f, HeadRatio = 0.26f,
            Cloth = new Color(0.62f, 0.12f, 0.10f), Cloth2 = new Color(0.62f, 0.12f, 0.10f),
            ShadowAlpha = 0.10f, Silhouette = true
        },
        new ArtStyleDef
        {
            Id = "clay", Name = "黏土定格",
            Desc = "圆润厚实、柔和哑光，定格动画质感",
            Line = new Color(0.25f, 0.18f, 0.14f), Outline = 3.0f, HeadRatio = 0.42f,
            Cloth = new Color(0.80f, 0.58f, 0.35f), Cloth2 = new Color(0.55f, 0.70f, 0.45f),
            ShadowAlpha = 0.30f
        }
    };

    public static ArtStyleDef Current()
    {
        var s = Settings.ArtStyle;
        return All.FirstOrDefault(a => a.Id == s) ?? All[0];
    }

    public static ArtStyleDef? Find(string id) => All.FirstOrDefault(a => a.Id == id);
}
