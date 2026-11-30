using Godot;
using Wanxiang.Core;

namespace Wanxiang.Scenes;

/// <summary>
/// Q 版敌将立绘（程序化自绘，素材原创）：圆滚滚身躯 + 大头盘 + 豆豆眼 + 黄巾/盔。
/// 色码全部取自 NES 64 色调色板（Pal.Nes）。
/// </summary>
public static class QMonster
{
    private static readonly System.Collections.Generic.Dictionary<string, int> BodyCode = new()
    {
        ["huangJinZei"] = 0x16,   // 枣红衣
        ["shanZei"] = 0x17,       // 土褐衣
        ["shuiZei"] = 0x11,       // 水蓝衣
        ["touMu"] = 0x16,         // 头目红衣
    };

    /// <summary>p=左上角像素坐标，s=整体像素边长。</summary>
    public static void Draw(Node2D d, Vector2 p, float s, string id)
    {
        var body = Pal.Nes(BodyCode.GetValueOrDefault(id, 0x16));
        var dark = Pal.Black;
        var white = Pal.White;
        var scarf = Pal.Nes(0x27);          // 黄巾金
        float cx = p.X + s * 0.5f;

        // 圆滚滚身躯
        d.DrawCircle(new Vector2(cx, p.Y + s * 0.64f), s * 0.30f, body);
        // 双臂（短胖）
        d.DrawCircle(new Vector2(cx - s * 0.33f, p.Y + s * 0.60f), s * 0.09f, body);
        d.DrawCircle(new Vector2(cx + s * 0.33f, p.Y + s * 0.60f), s * 0.09f, body);
        d.DrawCircle(new Vector2(cx - s * 0.33f, p.Y + s * 0.66f), s * 0.06f, Pal.Skin);
        d.DrawCircle(new Vector2(cx + s * 0.33f, p.Y + s * 0.66f), s * 0.06f, Pal.Skin);
        // 大头盘
        d.DrawCircle(new Vector2(cx, p.Y + s * 0.36f), s * 0.25f, body);
        // 黄巾 / 头目双角盔
        d.DrawArc(new Vector2(cx, p.Y + s * 0.36f), s * 0.25f, Mathf.Pi, Mathf.Tau, 24, scarf, s * 0.10f);
        if (id == "touMu")
        {
            d.DrawLine(new Vector2(cx - s * 0.16f, p.Y + s * 0.14f), new Vector2(cx - s * 0.22f, p.Y + s * 0.02f), scarf, s * 0.045f);
            d.DrawLine(new Vector2(cx + s * 0.16f, p.Y + s * 0.14f), new Vector2(cx + s * 0.22f, p.Y + s * 0.02f), scarf, s * 0.045f);
        }
        // 倒眉 + 豆豆眼
        d.DrawLine(new Vector2(cx - s * 0.15f, p.Y + s * 0.26f), new Vector2(cx - s * 0.05f, p.Y + s * 0.30f), dark, s * 0.035f);
        d.DrawLine(new Vector2(cx + s * 0.15f, p.Y + s * 0.26f), new Vector2(cx + s * 0.05f, p.Y + s * 0.30f), dark, s * 0.035f);
        d.DrawCircle(new Vector2(cx - s * 0.09f, p.Y + s * 0.34f), s * 0.038f, dark);
        d.DrawCircle(new Vector2(cx + s * 0.09f, p.Y + s * 0.34f), s * 0.038f, dark);
        d.DrawCircle(new Vector2(cx - s * 0.10f, p.Y + s * 0.325f), s * 0.013f, white);
        d.DrawCircle(new Vector2(cx + s * 0.08f, p.Y + s * 0.325f), s * 0.013f, white);
        // 嘴（咬牙）
        d.DrawRect(new Rect2(p.X + s * 0.40f, p.Y + s * 0.44f, s * 0.20f, s * 0.05f), dark, true);
        d.DrawRect(new Rect2(p.X + s * 0.43f, p.Y + s * 0.455f, s * 0.14f, s * 0.014f), white, true);
    }
}

/// <summary>
/// Q 版小人（地图 NPC，2 头身，程序化自绘）：大头盘 + 豆豆眼 + 圆身 + 双袖。
/// </summary>
public static class QPerson
{
    public static void Draw(Node2D d, Vector2 p, float s, Color main, Color skin)
    {
        var dark = Pal.Black;
        var white = Pal.White;
        float cx = p.X + s * 0.5f;

        // 圆身 + 广袖
        d.DrawCircle(new Vector2(cx, p.Y + s * 0.74f), s * 0.30f, main);
        d.DrawCircle(new Vector2(cx - s * 0.34f, p.Y + s * 0.70f), s * 0.10f, main);
        d.DrawCircle(new Vector2(cx + s * 0.34f, p.Y + s * 0.70f), s * 0.10f, main);
        // 双手
        d.DrawCircle(new Vector2(cx - s * 0.34f, p.Y + s * 0.79f), s * 0.065f, skin);
        d.DrawCircle(new Vector2(cx + s * 0.34f, p.Y + s * 0.79f), s * 0.065f, skin);
        // 大头盘（Q 版：头约占高 60%）
        d.DrawCircle(new Vector2(cx, p.Y + s * 0.32f), s * 0.28f, skin);
        // 发髻/巾
        d.DrawCircle(new Vector2(cx, p.Y + s * 0.13f), s * 0.12f, main);
        d.DrawCircle(new Vector2(cx, p.Y + s * 0.10f), s * 0.06f, dark);
        // 豆豆眼 + 高光
        d.DrawCircle(new Vector2(cx - s * 0.10f, p.Y + s * 0.31f), s * 0.035f, dark);
        d.DrawCircle(new Vector2(cx + s * 0.10f, p.Y + s * 0.31f), s * 0.035f, dark);
        d.DrawCircle(new Vector2(cx - s * 0.11f, p.Y + s * 0.295f), s * 0.012f, white);
        d.DrawCircle(new Vector2(cx + s * 0.09f, p.Y + s * 0.295f), s * 0.012f, white);
        // 嘴（微笑弧）
        d.DrawArc(new Vector2(cx, p.Y + s * 0.365f), s * 0.045f, 0.15f * Mathf.Pi, 0.85f * Mathf.Pi, 12, dark, s * 0.02f);
    }
}