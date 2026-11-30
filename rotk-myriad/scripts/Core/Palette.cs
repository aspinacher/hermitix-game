using Godot;

namespace Wanxiang.Core;

/// <summary>
/// NES 64 色调色板（2C02 标准色值空间）。
/// 全游戏视觉硬约束：一切绘制色必须取自本表（RunCode 审查项），杜绝全彩漂移。
/// 复刻四原则之「数值原创/素材原创」：色值取 NES 标准色码空间（公开规格），
/// 具体配色组合作品自绘，不复制任何原版 ROM 提取物。
/// </summary>
public static class Pal
{
    // NES 2C02 标准 64 色（$3F00-$3F1F 值域 0x00-0x3F 对应的通用 RGB）
    private static readonly (int R, int G, int B)[] Raw =
    {
        ( 84, 84, 84), (  0, 30,116), (  8, 16,144), ( 48,  0,136),
        ( 68,  0,100), ( 92,  0, 48), ( 84,  4,  0), ( 60, 24,  0),
        ( 32, 42,  0), (  8, 58,  0), (  0, 64,  0), (  0, 60,  0),
        (  0, 50, 60), (  0,  0,  0), (  0,  0,  0), (  0,  0,  0),
        (152,150,152), (  8, 76,196), ( 48, 50,236), ( 92, 30,228),
        (136, 20,176), (160, 20,100), (152, 34, 32), (125, 59,  0),
        ( 88, 82,  0), ( 52, 98,  0), ( 24,108,  0), (  8,104,  0),
        (  0, 98,104), (  0,  0,  0), (  0,  0,  0), (  0,  0,  0),
        (236,238,236), ( 76,154,236), (120,124,236), (176, 98,236),
        (228, 84,236), (236, 88,180), (236,106,100), (212,137, 32),
        (160,170,  0), (116,196,  0), ( 76,208, 32), ( 56,204,108),
        ( 56,180,204), ( 60, 60, 60), (  0,  0,  0), (  0,  0,  0),
        (236,238,236), (168,204,236), (188,188,236), (212,178,236),
        (236,174,236), (236,174,212), (236,180,176), (228,196,144),
        (204,210,120), (180,222,120), (168,226,144), (152,226,180),
        (152,226,204), (152,208,204), (  0,  0,  0), (  0,  0,  0),
    };

    /// <summary>NES 色码（0x00-0x3F）→ Godot 颜色。越界即抛错（启动校验拦）。</summary>
    public static Color Nes(int code)
    {
        if (code < 0 || code > 0x3F) throw new System.ArgumentOutOfRangeException(nameof(code), $"NES 色码越界: {code}");
        var (r, g, b) = Raw[code];
        return new Color(r / 255f, g / 255f, b / 255f);
    }

    // ===== 场景配色组（自绘配色，色码取自上表）=====
    public static readonly Color Black = Nes(0x0F);      // 通用底
    public static readonly Color White = Nes(0x30);      // 白（第三组）
    public static readonly Color WinBg = Nes(0x01);      // 深蓝窗口底
    public static readonly Color WinFrame = Nes(0x12);   // 深蓝内框
    public static readonly Color WinTitle = Nes(0x02);   // 标题栏
    public static readonly Color Grass = Nes(0x29);      // 草原绿
    public static readonly Color GrassAlt = Nes(0x2A);   // 草原亮绿
    public static readonly Color Water = Nes(0x11);      // 水蓝
    public static readonly Color Road = Nes(0x17);       // 土路棕橙
    public static readonly Color Wall = Nes(0x10);       // 墙亮灰
    public static readonly Color Wood = Nes(0x16);       // 木砖红
    public static readonly Color Mountain = Nes(0x00);   // 石灰
    public static readonly Color Forest = Nes(0x19);     // 深绿
    public static readonly Color TextMain = Nes(0x30);   // 正文白
    public static readonly Color TextDim = Nes(0x2D);    // 弱化中灰
    public static readonly Color Accent = Nes(0x27);     // 强调橙金
    public static readonly Color MenuBg = Nes(0x0F);     // 菜单底
    public static readonly Color MenuCursor = Nes(0x30); // 光标白
    public static readonly Color Skin = Nes(0x26);       // Q版皮肤
    public static readonly Color EnemyRed = Nes(0x16);   // 敌军红
    public static readonly Color Hair = Nes(0x10);       // 发色
}