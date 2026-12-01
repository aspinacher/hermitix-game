using Godot;

namespace Wanxiang.Core;

/// <summary>
/// NES 64 色调色板（2C02 标准色值空间）。
/// 全游戏视觉硬约束：一切绘制色必须取自本表（RunCode 审查项），杜绝全彩漂移。
/// 复刻四原则之「数值原创/素材原创」：色值取 NES 标准色码空间（公开规格），
/// 具体配色组合作品自绘，不复制任何原版 ROM 提取物。
/// CL-24：64 色值表外置 data/assets/palette.json（manifest key palette.nes），本类只保留查表与命名色。
/// </summary>
public static class Pal
{
    /// <summary>NES 色码（0x00-0x3F）→ Godot 颜色。越界即抛错（启动校验拦；色表来源 palette.json）。</summary>
    public static Color Nes(int code) => Assets.Nes(code);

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