using Godot;

namespace Tstd.Core;

/// 字体库（设置菜单 M1-F2）：三套 OFL 字体加载与全局应用。
/// fc_bitmap=缝合像素 12px（原版观感）/ pixel_enhanced=方舟像素 12px（增强）/ hd_sans=思源黑体 SC（高清）。
/// 应用路径：Control 层=ThemeDB fallback font（F2）；FC 自绘层=FontResolver（F3/F4 接入同一数据源）。
public static class FontLibrary
{
    public static FontFile? FcBitmap { get; private set; }
    public static FontFile? PixelEnhanced { get; private set; }
    public static FontFile? HdSans { get; private set; }
    public static bool Loaded { get; private set; }

    public static void Load()
    {
        FcBitmap = LoadPixel("res://assets/fonts/FcBitmap.otf", 12);
        PixelEnhanced = LoadPixel("res://assets/fonts/PixelEnhanced.otf", 12);
        HdSans = LoadOne("res://assets/fonts/HdSans.otf");
        Loaded = true;
        ApplyGlobal();
    }

    private static FontFile? LoadOne(string path)
    {
        if (!FileAccess.FileExists(path)) return null;
        return GD.Load<FontFile>(path);
    }

    private static FontFile? LoadPixel(string path, int px)
    {
        var f = LoadOne(path);
        if (f == null) return null;
        f.Antialiasing = TextServer.FontAntialiasing.None;   // 像素档关闭抗锯齿
        f.GenerateMipmaps = false;
        f.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;   // F4：不锁 FixedSize——draw_string 字号可变（像素 OTF 为矢量化位图，整数倍锐利）
        return f;
    }

    /// 当前设置对应的字体（F2 切换数据源；无文件时按 fc_bitmap→pixel_enhanced→hd_sans 兜底）。
    public static Font? Current()
    {
        FontFile? result = Settings.FontFamily switch
        {
            "pixel_enhanced" => PixelEnhanced ?? HdSans ?? FcBitmap,
            "hd_sans" => HdSans ?? FcBitmap ?? PixelEnhanced,
            _ => FcBitmap ?? HdSans ?? PixelEnhanced
        };
        return (Font?)result ?? SysFallback();   // 三套资产全缺失→系统 CJK 链兜底（绘制侧永不返回 null）
    }

    private static SystemFont? _sys;   // 兜底：资产缺失时回退系统 CJK 链（原 MakeFont 逻辑）
    private static SystemFont SysFallback()
    {
        if (_sys != null) return _sys;
        _sys = new SystemFont();
        _sys.FontNames = new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Hiragino Sans GB", "Noto Sans CJK SC", "Source Han Sans CN", "WenQuanYi Micro Hei", "SimHei" };
        return _sys;
    }


    /// F2：全局文本立即生效——Control 层 ThemeDB fallback；字号缩放由调用方按 Settings.FontScale 施加。
    public static void ApplyGlobal()
    {
        var f = Current();
        if (f == null) return;
        ThemeDB.FallbackFont = f;
    }
}
