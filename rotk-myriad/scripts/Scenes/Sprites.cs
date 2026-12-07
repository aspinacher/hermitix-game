using Godot;
using Wanxiang.Core;

namespace Wanxiang.Scenes;

/// <summary>
/// 贴图绘制助手（CL-29）：一切角色/场景/插图素材=独立贴图文件，本类只负责**加载与显示**。
/// 路径全部来自素材清单（characters.json / npc_roles.json / tiles.json / manifest.json key），
/// 替换素材=替换文件或改清单，零代码改动；贴图缺失返回 false（同时记入 Assets.Missing，
/// 按 docs/素材需求清单.md 落盘），**禁止以代码绘制临时替代**。
/// </summary>
public static class Sprites
{
    /// <summary>
    /// 贴图原生尺寸约定（CL-29：贴图文件按此制作；绘制时由调用方传入目标边长，本类只拉伸显示）：
    /// 角色立绘 140×140（CL-56：九将由 48×48 胸像升为全身立绘，与敌军立绘同尺寸同口径）、
    /// 瓦片/NPC 小人 60×60（=MapScene.Cell 原生格）。
    /// </summary>

    // ===== manifest key 贴图（intro.* / title.* 等 image 类登记项）=====

    /// <summary>按 manifest key 在 rect 内绘制贴图（拉伸适配）。缺失返回 false。</summary>
    public static bool Key(Node2D d, Rect2 rect, string key)
    {
        var tex = Assets.Texture(Assets.Path(key));
        if (tex == null) return false;
        d.DrawTextureRect(tex, rect, false);
        return true;
    }

    // ===== 清单贴图（characters / npc_roles / tiles 内 path）=====


    /// <summary>CL-129 ROM 原版武将头像（48×48 原生，kongming.net 全 223 将库 + ROM 偏移命名）：
    /// 战斗画面「武将の顔」与武将数据界面的正脸图。与全身立绘分离——立绘用于地图/战斗站位，
    /// 头像用于说明书 p19/p21/p13 所述的脸部展示位。缺 face_<id>.png 时不绘制（不做回落）。</summary>
    /// <summary>CL-157 头像路径：assets/faces/face_&lt;id&gt;.png（与行走图 assets/bodies/ 分目录，不得混放）。</summary>
    public static string RomFacePath(string id) => "assets/faces/face_" + id + ".png";

    public static bool RomFace(Node2D d, Vector2 topLeft, float size, string id)
    {
        var tex = Assets.Texture(Assets.Res(RomFacePath(id)));
        if (tex == null) return false;   // 无 ROM 头像即不画（不拿立绘充数）
        d.DrawTextureRect(tex, new Rect2(topLeft, new Vector2(size, size)), false);
        return true;
    }




    /// <summary>CL-147 角色行走图：assets/bodies/&lt;id&gt;_&lt;dir&gt;_&lt;frame&gt;.png（120×120 像素小人，4 向 × 3 帧）。
    /// 这是地图/宫殿里的人物实体图，与 48×48 的 ROM 头像（face_*，仅战斗/对话脸部位）分工明确。缺失返回 false。</summary>
    public static bool Body(Node2D d, Vector2 cellTopLeft, float cell, string id, int fx = 0, int fy = 1, int frame = 0)
    {
        var tex = Assets.Texture(Assets.Res(BodyPath(id, fx, fy, frame)));
        if (tex == null) return false;
        float side = Rules.FigureCells * cell;
        var topLeft = new Vector2(cellTopLeft.X + (cell - side) * 0.5f, cellTopLeft.Y + cell - side);
        d.DrawTextureRect(tex, new Rect2(topLeft, new Vector2(side, side)), false);
        return true;
    }

    /// <summary>CL-147 行走图路径：parts/bodies/&lt;id&gt;_&lt;dir&gt;_&lt;frame&gt;.png；dir 由朝向推导。</summary>
    public static string BodyPath(string id, int fx, int fy, int frame)
    {
        string dir = (fx, fy) switch
        {
            (0, -1) => "up",
            (-1, 0) => "left",
            (1, 0) => "right",
            _ => "down",
        };
        return $"assets/bodies/{id}_{dir}_{frame}.png";
    }
    /// <summary>脚底接地暗影（CL-63 色差规格规则 2：半透明黑椭圆，把人物从浅色地面压出）。</summary>
    public static void GroundShadow(Node2D d, Vector2 cellTopLeft, float cell, float alpha = 0.25f)
    {
        float cx = cellTopLeft.X + cell * 0.5f;
        float cy = cellTopLeft.Y + cell * 0.88f;
        var col = new Color(0f, 0f, 0f, alpha);
        float rw = cell * 0.34f, rh = cell * 0.12f;
        for (int i = 0; i < 12; i++)
        {
            float t = i / 11f;
            float a = Mathf.Lerp(alpha, alpha * 0.55f, t);
            d.DrawEllipse(new Vector2(cx, cy), rw * (1f - t * 0.35f), rh * (1f - t * 0.35f), new Color(0f, 0f, 0f, a));
        }
    }


    /// <summary>地图 NPC 小人：60×60 原生 → size 边长正方形，topLeft=瓦片格左上角（CL-34：size=MapScene 有效格）。缺失返回 false。</summary>
    public static bool Role(Node2D d, Vector2 topLeft, string role, float size)
    {
        var r = Assets.NpcRole(role);
        if (r == null) return false;
        var tex = Assets.Texture(Assets.Res(r.Path));
        if (tex == null) return false;
        d.DrawTextureRect(tex, new Rect2(topLeft, new Vector2(size, size)), false);
        return true;
    }

    /// <summary>瓦片：60×60 原生 → size 边长正方形，topLeft=格左上角（CL-34：size=MapScene 有效格）。
    /// 未登记字符/贴图缺失返回 false。</summary>
    public static bool Tile(Node2D d, char tile, Vector2 topLeft, float size)
    {
        var t = Assets.Tile(tile);
        if (t == null) return false;
        var tex = Assets.Texture(Assets.Res(t.Path));
        if (tex == null) return false;
        d.DrawTextureRect(tex, new Rect2(topLeft, new Vector2(size, size)), false);
        return true;
    }
}