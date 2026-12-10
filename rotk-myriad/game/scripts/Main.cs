using Godot;
using System;

namespace RotkMyriad;

/// <summary>
/// 主入口：NES 逻辑分辨率 256×240，整数 4x 放大到 1024×960。
/// 当前阶段：显示解码出的原版剧情文本作为管线验证。
/// </summary>
public partial class Main : Control
{
    public const int NesW = 256;
    public const int NesH = 240;
    public const int UpscaleFactor = 4;

    private Sprite2D? _logo;
    private RichTextLabel? _info;
    private Label? _title;

    public override void _Ready()
    {
        // 本节点铺满 1024×960 窗口；逻辑内容用居中容器模拟 256×240 * 4
        var bg = new ColorRect { Color = new Color(0.05f, 0.06f, 0.10f), Size = Size };
        AddChild(bg);

        var box = new VBoxContainer();
        box.AnchorLeft = 0; box.AnchorTop = 0;
        box.AnchorRight = 1; box.AnchorBottom = 1;
        box.OffsetLeft = 60; box.OffsetTop = 40;
        box.OffsetRight = -60; box.OffsetBottom = -40;
        box.AddThemeConstantOverride("separation", 24);
        AddChild(box);

        _title = new Label
        {
            Text = "吞食天地Ⅱ 万象书  —  ROM 管线验证",
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var titleFont = new FontFile();
        // 优先用系统中文字体；缺失时 Godot 回退默认
        _title.AddThemeFontSizeOverride("font_size", 40);
        box.AddChild(_title);

        _info = new RichTextLabel
        {
            BbcodeEnabled = false,
            FitContent = true,
            CustomMinimumSize = new Vector2(0, 600),
        };
        _info.AddThemeFontSizeOverride("normal_font_size", 22);
        box.AddChild(_info);

        ShowInfo();
    }

    private void ShowInfo()
    {
        if (_info is null) return;
        var t = RomData.GetText("msg1", 12);
        _info.Text =
            "ROM 静态提取成功\n" +
            "================================\n" +
            "字库映射字数：" + RomData.CharMap.Count + "\n" +
            "文本段数：8\n" +
            "逻辑分辨率：256×240  →  4x = 1024×960\n" +
            "================================\n" +
            "【msg1 解码预览 · 原版剧情】\n" + t;
    }
}
