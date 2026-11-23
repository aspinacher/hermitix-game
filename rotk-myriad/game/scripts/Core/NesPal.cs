using Godot;

namespace Tstd.Core;

/// FC 原版 NES 16 色调色板（2026-11-21 从用户本地 ROM 实测提取，docs/03-美术/FC原版视觉基准校准.md）。
/// 全游戏视觉硬约束：一切绘制色必须取自本表（RunCode 审查项），杜绝 Godot 全彩漂移。
public static class NesPal
{
    // ===== NES 官方 16 基色（$3F 调色板 RAM 值域） =====
    public static readonly Color C00 = C(0x66, 0x66, 0x66); // 灰
    public static readonly Color C01 = C(0x00, 0x2A, 0x88); // 深蓝
    public static readonly Color C02 = C(0x14, 0x12, 0xA7);
    public static readonly Color C03 = C(0x3B, 0x00, 0xA4);
    public static readonly Color C10 = C(0xAD, 0xAD, 0xAD); // 亮灰
    public static readonly Color C11 = C(0x15, 0x5F, 0xD9);
    public static readonly Color C12 = C(0x42, 0x40, 0xFF);
    public static readonly Color C16 = C(0xB5, 0x31, 0x20); // 砖红
    public static readonly Color C17 = C(0x99, 0x47, 0x00); // 棕橙
    public static readonly Color C18 = C(0x6B, 0x6D, 0x00); // 橄榄
    public static readonly Color C19 = C(0x38, 0x87, 0x00); // 深绿
    public static readonly Color C1A = C(0x0C, 0x93, 0x00); // 绿
    public static readonly Color C20 = C(0xFF, 0xFF, 0xFF); // 白
    public static readonly Color C21 = C(0x64, 0xB0, 0xFF); // 天蓝
    public static readonly Color C24 = C(0xF3, 0x6A, 0xFF);
    public static readonly Color C26 = C(0xFE, 0x81, 0x70); // 肉粉
    public static readonly Color C27 = C(0xEA, 0x9E, 0x22); // 橙金
    public static readonly Color C28 = C(0xBC, 0xBE, 0x00);
    public static readonly Color C29 = C(0x88, 0xD8, 0x00); // 亮绿
    public static readonly Color C2A = C(0x5C, 0xE4, 0x30);
    public static readonly Color C2D = C(0x8F, 0x8F, 0x8F); // 中灰
    public static readonly Color C30 = C(0xFF, 0xFF, 0xFF); // 白（第三组）
    public static readonly Color Black = C(0x00, 0x00, 0x00);

    // ===== 原版场景高频组合（实测自 ROM 渲染样本，docs/ROM解析 §1） =====
    /// 原版菜单/窗口：纯黑底+白框+白字
    public static readonly Color MenuBg = Black;
    public static readonly Color MenuBorder = C20;
    public static readonly Color MenuText = C20;
    /// 原版战斗血条蓝
    public static readonly Color HpBar = C12;
    public static readonly Color HpBarDim = C01;
    /// 原版通用 UI 高亮（选中行白字）
    public static readonly Color MenuCursor = C20;
    /// 原版战斗地面/城墙高频色
    public static readonly Color GroundGreen = C1A;
    public static readonly Color WallGray = C00;
    public static readonly Color WoodBrown = C17;
    /// 原版皮肤色/敌军红
    public static readonly Color Skin = C26;
    public static readonly Color EnemyRed = C16;

    // ===== 原版开场头像 4 色组（2026-11-22 实测自原版开场截图，全图仅此 4 色，screenshots/orig_intro_3brothers.png） =====
    public static readonly Color FaceBg = C(0x10, 0x10, 0x10);    // 底/描边黑（fceumm 输出黑）
    public static readonly Color FaceWhite = C(0xF8, 0xFC, 0xF8); // 白（高光）
    public static readonly Color FaceSkin = C(0xF8, 0xD4, 0xA8);  // 肤色
    public static readonly Color FaceRed = C(0xF8, 0x78, 0x78);   // 红（冠缨/袍）

    // ===== 演义原著形貌追加色（v2·2026-11-22）=====
    public static readonly Color RedJujube = C(0xC0, 0x40, 0x30);  // 关羽重枣脸基准
    public static readonly Color BrowDeep   = C(0x3A, 0x14, 0x10);  // 卧蚕眉/怒眉深褐
    public static readonly Color IrisBrown  = C(0x7A, 0x40, 0x28);  // 张飞环眼虹膜棕

    // ===== 名册播放器甲色/面色档（roster·2026-11-22）=====
    public static readonly Color RobeWhite  = C(0xF0, 0xF0, 0xE8);  // 白袍银甲（赵云）
    public static readonly Color BlueArmor  = C(0x38, 0x48, 0xA8);  // 蓝甲基准
    public static readonly Color BlueLit    = C(0x50, 0x68, 0xC8);  // 蓝甲高光
    public static readonly Color BlueShd    = C(0x28, 0x30, 0x80);  // 蓝甲暗
    public static readonly Color GrnArmor   = C(0x2C, 0x80, 0x38);  // 绿甲基准
    public static readonly Color GrnLit     = C(0x40, 0xA0, 0x48);  // 绿甲高光
    public static readonly Color GrnShd     = C(0x1C, 0x60, 0x28);  // 绿甲暗
    public static readonly Color ScholarRobe= C(0x58, 0x78, 0xA8);  // 文官袍基准
    public static readonly Color ScholarShd = C(0x3C, 0x58, 0x88);  // 文官袍暗
    public static readonly Color HairGray   = C(0xC8, 0xC8, 0xC8);  // 苍发/白须（黄忠/严颜/司马徽）
    public static readonly Color HairGrLit  = C(0xE8, 0xE8, 0xE8);  // 苍发提亮
// ===== 高清头像色阶（FcFaceHd·2026-11-22 注册）=====
    // 口径：原版 4 色抖动原型（FaceBg/White/Skin/Red）为同一色的最亮/基准档，
    // 高清重绘在其基础上补 暗部/阴影/墨线 档，全部取自 NES 16 基色同族，禁止全彩漂移。
    public static readonly Color Ink      = C(0x18, 0x14, 0x10);  // 墨线/须发底
    public static readonly Color SkinLit  = C(0xFC, 0xE8, 0xD0);  // 肤色·高光
    public static readonly Color SkinShd  = C(0xE0, 0xA0, 0x70);  // 肤色·阴影
    public static readonly Color SkinDeep = C(0xC0, 0x78, 0x48);  // 肤色·暗部
    public static readonly Color RedLit   = C(0xFC, 0xA8, 0xA0);  // 红脸·高光
    public static readonly Color RedShd   = C(0xD0, 0x58, 0x58);  // 红脸·阴影
    public static readonly Color RedDeep  = C(0xA0, 0x38, 0x38);  // 红脸·暗部
    public static readonly Color FaceBrown= C(0xD0, 0x80, 0x58);  // 张飞脸·基准
    public static readonly Color FaceBrShd= C(0xA0, 0x50, 0x38);  // 张飞脸·阴影
    public static readonly Color FaceBrLit= C(0xE8, 0xA8, 0x88);  // 张飞脸·高光
    public static readonly Color HairBase = C(0x24, 0x1C, 0x18);  // 须发·基准
    public static readonly Color HairLit  = C(0x3A, 0x2C, 0x24);  // 须发·中调
    public static readonly Color HairHi   = C(0x6B, 0x50, 0x40);  // 须发·高光丝
    public static readonly Color GoldBase = C(0xEA, 0xB8, 0x38);  // 金饰·基准
    public static readonly Color GoldLit  = C(0xF8, 0xD8, 0x78);  // 金饰·高光
    public static readonly Color GoldShd  = C(0xB8, 0x88, 0x20);  // 金饰·阴影
    public static readonly Color GreenBase= C(0x58, 0xB8, 0x40);  // 关羽巾袍·基准（NES C29 族）
    public static readonly Color GreenLit = C(0x88, 0xD8, 0x00);  // 关羽巾袍·高光（NES C29）
    public static readonly Color GreenShd = C(0x38, 0x98, 0x38);  // 关羽巾袍·阴影（NES C1A 族）
    public static readonly Color ArmorBase= C(0xF0, 0xE8, 0xD8);  // 刘备甲·基准
    public static readonly Color ArmorShd = C(0xC0, 0xB8, 0xA8);  // 刘备甲·阴影
    public static readonly Color SteelBase= C(0x88, 0x90, 0xA8);  // 蓝灰甲·基准
    public static readonly Color SteelLit = C(0xB0, 0xB8, 0xD0);  // 蓝灰甲·高光
    public static readonly Color SteelShd = C(0x60, 0x68, 0x80);  // 蓝灰甲·阴影
    public static readonly Color MouthDeep= C(0x38, 0x08, 0x08);  // 口内
    public static readonly Color TongueCol= C(0xC0, 0x40, 0x40);  // 舌
    public static readonly Color Leather  = C(0x5A, 0x40, 0x28);  // 皮带/木

    static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);
}
