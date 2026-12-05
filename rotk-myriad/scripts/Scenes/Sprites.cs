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

    /// <summary>角色立绘缩略呈像：size 边长正方形，topLeft=左上角。CL-56 前角色资产=48×48 头像；
    /// CL-56 起=140×140 全身立绘（战斗界面按 120×120 缩略，名牌/兵力条叠在腰部，沿用 cl34_battle 实证版式）。缺失返回 false。</summary>
    public static bool Face(Node2D d, Vector2 topLeft, float size, string id)
    {
        var c = Assets.Character(id);
        if (c == null) return false;
        var tex = Assets.Texture(Assets.Res(PosePath(id, 0, 1, 0)));
        if (tex == null) return false;
        d.DrawTextureRect(tex, new Rect2(topLeft, new Vector2(size, size)), false);
        // CL-65：战斗界面同样挂点兵器（面南帧）
        if (c.HasWeapon) FigureWeapon(d, topLeft, size, c.Weapon, 0, 1);
        return true;
    }

    /// <summary>有名角色全身立绘（CL-56）：140×140 原生 → 以 cellTopLeft 所指瓦片格为基准，
    /// 绘制高=Rules.FigureCells×cell（默认 1.25≈身体实高 1 格，内容占高 0.78-0.81×1.25≈0.98-1.01），
    /// **底边对齐格底**（脚踩所在格）、**水平居中格心**（头探格顶 0.25 格）——FC 原作地图人物「一格高」风貌。
    /// 缺失返回 false。</summary>
    /// <summary>角色姿势路径：<id>_<dir>_<frame>.png（CL-63 动作组规格；缺文件回落 down_0）。</summary>
    public static string PosePath(string id, int fx, int fy, int frame)
    {
        string dir = (fx, fy) switch
        {
            (0, -1) => "up",
            (-1, 0) => "left",
            (1, 0) => "right",
            _ => "down",     // (0,1) 面南=CL-11 缺省
        };
        return $"assets/characters/{id}_{dir}_{frame}.png";
    }

    /// <summary>有名角色全身立绘（CL-56）+ 姿势组选图（CL-63：按朝向 fx/fy 与走路帧 frame 选图，缺失回落 down_0）。</summary>
    public static bool Figure(Node2D d, Vector2 cellTopLeft, float cell, string id, int fx = 0, int fy = 1, int frame = 0)
    {
        var c = Assets.Character(id);
        if (c == null) return false;
        var tex = Assets.Texture(Assets.Res(PosePath(id, fx, fy, frame)))
                 ?? Assets.Texture(Assets.Res(PosePath(id, 0, 1, 0)));   // 回落：面南站立帧
        if (tex == null) return false;
        float side = Rules.FigureCells * cell;
        var topLeft = new Vector2(cellTopLeft.X + (cell - side) * 0.5f, cellTopLeft.Y + cell - side);
        d.DrawTextureRect(tex, new Rect2(topLeft, new Vector2(side, side)), false);
        // CL-65 分层：持械角色在挂点叠加独立兵器贴图（握持点=角色框内 0.5w/0.72h）
        if (c.HasWeapon)
            FigureWeapon(d, topLeft, side, c.Weapon, fx, fy);
        return true;
    }


    /// <summary>挂点兵器绘制（CL-65 R2 分层资产）：兵器竖持贴图，握持点对齐角色手部（按朝向的挂点偏移表）。</summary>
    public static void FigureWeapon(Node2D d, Vector2 topLeft, float side, string weaponId, int fx, int fy)
    {
        if (string.IsNullOrEmpty(weaponId)) return;
        var tex = Assets.Texture(Assets.Res("assets/characters/weapons/" + weaponId + ".png"));
        if (tex == null) return;
        // 挂点偏移（120² 帧上手部像素，按朝向）；兵器握持点=贴图高度 32% 处对齐挂点
        Vector2 hand = (fx, fy) switch
        {
            (0, -1) => new Vector2(60, 86),   // up（背身手垂腰后）
            (-1, 0) => new Vector2(46, 82),   // left（左手前伸持械）
            (1, 0) => new Vector2(74, 82),    // right（右手持械）
            _ => new Vector2(70, 82),         // down（右手持械垂身侧）
        };
        float cx = (topLeft.X + hand.X) * (side / 120f);
        float cy = (topLeft.Y + hand.Y) * (side / 120f);
        // 兵器高度=角色框 1.32 倍（竖持探头上部）；握持点在贴图 32% 处
        float h = side * 1.32f;
        float w = h * (tex.GetWidth() / (float)tex.GetHeight());
        var pos = new Vector2(cx - w * 0.5f, cy - h * 0.32f);
        d.DrawTextureRect(tex, new Rect2(pos, new Vector2(w, h)), false);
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

    /// <summary>敌军立绘：140×140 原生 → 以 center 为中心的正方形。缺失返回 false。</summary>
    public static bool Battler(Node2D d, Vector2 center, float size, string id)
    {
        var c = Assets.Character(id);
        if (c == null) return false;
        var tex = Assets.Texture(Assets.Res(PosePath(id, 0, 1, 0)));
        if (tex == null) return false;
        var tl = center - new Vector2(size * 0.5f, size * 0.5f);
        d.DrawTextureRect(tex, new Rect2(tl, new Vector2(size, size)), false);
        // CL-65：敌军持械角色同样挂兵器（当前 frame down_0；面向由 Battler 调用方决定，暂按面南）
        if (c.HasWeapon) FigureWeapon(d, tl, size, c.Weapon, 0, 1);
        return true;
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