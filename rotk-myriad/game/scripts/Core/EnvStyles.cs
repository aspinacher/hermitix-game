using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Tstd.Core;

/// 场景/建筑风格定义（占位阶段=瓦片调色与立面参数；P6 映射 assets/tilesets/{Id}/）。
public class EnvStyleDef
{
    public string Id = "";
    public string Name = "";
    public string Desc = "";
    public Color Grass = new(0.24f, 0.44f, 0.26f);
    public Color Road = new(0.72f, 0.62f, 0.44f);
    public Color Forest = new(0.13f, 0.33f, 0.17f);
    public Color Mountain = new(0.42f, 0.40f, 0.45f);
    public Color Water = new(0.20f, 0.40f, 0.64f);
    public Color Bridge = new(0.63f, 0.45f, 0.28f);
    public Color Town = new(0.66f, 0.27f, 0.22f);
    public Color Castle = new(0.52f, 0.54f, 0.58f);
    public Color Wall = new(0.30f, 0.32f, 0.38f);      // 墙顶
    public Color WallFace = new(0.20f, 0.21f, 0.26f);  // 墙立面（2.5D）
    public Color Floor = new(0.70f, 0.62f, 0.48f);
    public Color Door = new(0.80f, 0.62f, 0.30f);
    public Color Well = new(0.34f, 0.36f, 0.40f);
    public float WallHeight = 11f;                     // 2.5D 立面高（像素）
}

/// 内置场景风格注册表（可切换；P6 起映射 assets/tilesets/{Id}/）。
public static class EnvStyles
{
    public static readonly List<EnvStyleDef> All = new()
    {
        new EnvStyleDef { Id = "classic", Name = "青砖灰瓦（基准）",
            Desc = "灰调青砖与原木，素雅写实的华夏村镇", WallHeight = 11f },
        new EnvStyleDef { Id = "golden", Name = "盛唐金彩",
            Desc = "暖金与朱红宫墙，气象万千的盛景色调",
            Wall = new Color(0.78f, 0.62f, 0.30f), WallFace = new Color(0.55f, 0.20f, 0.16f),
            Town = new Color(0.80f, 0.32f, 0.20f), Road = new Color(0.82f, 0.70f, 0.48f),
            Grass = new Color(0.34f, 0.52f, 0.26f), WallHeight = 13f },
        new EnvStyleDef { Id = "night", Name = "夜战边关",
            Desc = "暗蓝夜幕与烽火暖光，肃杀的夜战氛围",
            Grass = new Color(0.12f, 0.18f, 0.24f), Road = new Color(0.30f, 0.30f, 0.36f),
            Forest = new Color(0.06f, 0.11f, 0.15f), Mountain = new Color(0.18f, 0.19f, 0.26f),
            Water = new Color(0.10f, 0.18f, 0.36f), Bridge = new Color(0.35f, 0.28f, 0.20f),
            Town = new Color(0.55f, 0.30f, 0.14f), Wall = new Color(0.16f, 0.17f, 0.24f),
            WallFace = new Color(0.09f, 0.10f, 0.15f), Floor = new Color(0.32f, 0.30f, 0.32f),
            Door = new Color(0.95f, 0.65f, 0.25f), Well = new Color(0.18f, 0.20f, 0.24f),
            WallHeight = 12f },
        new EnvStyleDef { Id = "spring", Name = "江南春晓",
            Desc = "青绿粉樱、烟雨温润的江南春色",
            Grass = new Color(0.42f, 0.62f, 0.36f), Road = new Color(0.86f, 0.80f, 0.68f),
            Forest = new Color(0.30f, 0.52f, 0.34f), Mountain = new Color(0.55f, 0.60f, 0.58f),
            Water = new Color(0.42f, 0.62f, 0.72f), Town = new Color(0.85f, 0.60f, 0.66f),
            Wall = new Color(0.88f, 0.86f, 0.82f), WallFace = new Color(0.62f, 0.62f, 0.60f),
            Floor = new Color(0.88f, 0.82f, 0.70f), WallHeight = 11f },
        new EnvStyleDef { Id = "desert", Name = "大漠孤烟",
            Desc = "沙黄赭石、长河落日的西陲地貌",
            Grass = new Color(0.72f, 0.62f, 0.38f), Road = new Color(0.82f, 0.72f, 0.50f),
            Forest = new Color(0.50f, 0.44f, 0.26f), Mountain = new Color(0.62f, 0.48f, 0.34f),
            Water = new Color(0.30f, 0.48f, 0.55f), Town = new Color(0.72f, 0.42f, 0.24f),
            Wall = new Color(0.68f, 0.52f, 0.34f), WallFace = new Color(0.48f, 0.36f, 0.22f),
            Floor = new Color(0.80f, 0.70f, 0.52f), WallHeight = 12f },
        new EnvStyleDef { Id = "snow", Name = "北国风雪",
            Desc = "雪覆青灰、寒意凛冽的北地战场景观",
            Grass = new Color(0.82f, 0.85f, 0.88f), Road = new Color(0.72f, 0.74f, 0.78f),
            Forest = new Color(0.45f, 0.55f, 0.55f), Mountain = new Color(0.60f, 0.65f, 0.72f),
            Water = new Color(0.48f, 0.62f, 0.78f), Town = new Color(0.50f, 0.42f, 0.44f),
            Wall = new Color(0.78f, 0.80f, 0.85f), WallFace = new Color(0.45f, 0.48f, 0.55f),
            Floor = new Color(0.74f, 0.72f, 0.70f), WallHeight = 11f },
        new EnvStyleDef { Id = "toon", Name = "赛璐璐动画",
            Desc = "高饱和动画场景，明快利落的赛璐璐色块",
            Grass = new Color(0.36f, 0.68f, 0.34f), Road = new Color(0.90f, 0.78f, 0.52f),
            Forest = new Color(0.16f, 0.46f, 0.24f), Mountain = new Color(0.52f, 0.50f, 0.62f),
            Water = new Color(0.24f, 0.56f, 0.92f), Town = new Color(0.95f, 0.42f, 0.30f),
            Wall = new Color(0.98f, 0.95f, 0.88f), WallFace = new Color(0.68f, 0.55f, 0.45f),
            Floor = new Color(0.92f, 0.82f, 0.62f), WallHeight = 13f },
        new EnvStyleDef { Id = "retro", Name = "FC 原色",
            Desc = "8-bit 有限调色，主机原点的复古味",
            Grass = new Color(0.00f, 0.60f, 0.20f), Road = new Color(0.98f, 0.78f, 0.30f),
            Forest = new Color(0.00f, 0.40f, 0.15f), Mountain = new Color(0.55f, 0.35f, 0.60f),
            Water = new Color(0.15f, 0.35f, 0.95f), Town = new Color(0.95f, 0.30f, 0.25f),
            Wall = new Color(0.75f, 0.75f, 0.75f), WallFace = new Color(0.45f, 0.45f, 0.45f),
            Floor = new Color(0.90f, 0.70f, 0.40f), WallHeight = 10f }
    };

    public static EnvStyleDef Current()
    {
        var s = Settings.EnvStyle;
        return All.FirstOrDefault(a => a.Id == s) ?? All[0];
    }

    public static EnvStyleDef? Find(string id) => All.FirstOrDefault(a => a.Id == id);
}
