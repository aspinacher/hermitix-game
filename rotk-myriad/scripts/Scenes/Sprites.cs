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
        var tex = Assets.Texture(Assets.Res(c.Path));
        if (tex == null) return false;
        d.DrawTextureRect(tex, new Rect2(topLeft, new Vector2(size, size)), false);
        return true;
    }

    /// <summary>有名角色全身立绘（CL-56）：140×140 原生 → 以 cellTopLeft 所指瓦片格为基准，
    /// 绘制高=Rules.FigureCells×cell（默认 1.25≈身体实高 1 格，内容占高 0.78-0.81×1.25≈0.98-1.01），
    /// **底边对齐格底**（脚踩所在格）、**水平居中格心**（头探格顶 0.25 格）——FC 原作地图人物「一格高」风貌。
    /// 缺失返回 false。</summary>
    public static bool Figure(Node2D d, Vector2 cellTopLeft, float cell, string id)
    {
        var c = Assets.Character(id);
        if (c == null) return false;
        var tex = Assets.Texture(Assets.Res(c.Path));
        if (tex == null) return false;
        float side = Rules.FigureCells * cell;
        var topLeft = new Vector2(cellTopLeft.X + (cell - side) * 0.5f, cellTopLeft.Y + cell - side);
        d.DrawTextureRect(tex, new Rect2(topLeft, new Vector2(side, side)), false);
        return true;
    }

    /// <summary>敌军立绘：140×140 原生 → 以 center 为中心的正方形。缺失返回 false。</summary>
    public static bool Battler(Node2D d, Vector2 center, float size, string id)
    {
        var c = Assets.Character(id);
        if (c == null) return false;
        var tex = Assets.Texture(Assets.Res(c.Path));
        if (tex == null) return false;
        d.DrawTextureRect(tex, new Rect2(center - new Vector2(size * 0.5f, size * 0.5f), new Vector2(size, size)), false);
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