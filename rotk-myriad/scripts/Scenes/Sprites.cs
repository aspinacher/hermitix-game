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
    /// <summary>原生尺寸约定（贴图文件按此制作；绘制时等比拉伸至目标格）。</summary>
    public const float PortraitSize = 48f;   // 角色头像（我军/有名 NPC）
    public const float BattlerSize = 140f;   // 敌军立绘
    public const float NpcSize = 60f;        // 地图 NPC 小人 = 瓦片同格
    public const float TileSize = 60f;       // 瓦片 = MapScene.Cell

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

    /// <summary>角色头像：48×48 原生 → size 边长正方形，topLeft=左上角。缺失返回 false。</summary>
    public static bool Face(Node2D d, Vector2 topLeft, float size, string id)
    {
        var c = Assets.Character(id);
        if (c == null) return false;
        var tex = Assets.Texture(Assets.Res(c.Path));
        if (tex == null) return false;
        d.DrawTextureRect(tex, new Rect2(topLeft, new Vector2(size, size)), false);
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

    /// <summary>地图 NPC 小人：60×60 原生，topLeft=瓦片格左上角。缺失返回 false。</summary>
    public static bool Role(Node2D d, Vector2 topLeft, string role)
    {
        var r = Assets.NpcRole(role);
        if (r == null) return false;
        var tex = Assets.Texture(Assets.Res(r.Path));
        if (tex == null) return false;
        d.DrawTextureRect(tex, new Rect2(topLeft, new Vector2(NpcSize, NpcSize)), false);
        return true;
    }

    /// <summary>瓦片：60×60 原生，topLeft=格左上角。未登记字符/贴图缺失返回 false。</summary>
    public static bool Tile(Node2D d, char tile, Vector2 topLeft)
    {
        var t = Assets.Tile(tile);
        if (t == null) return false;
        var tex = Assets.Texture(Assets.Res(t.Path));
        if (tex == null) return false;
        d.DrawTextureRect(tex, new Rect2(topLeft, new Vector2(TileSize, TileSize)), false);
        return true;
    }
}