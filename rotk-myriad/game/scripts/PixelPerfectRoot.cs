using Godot;

namespace RotkMyriad;

/// <summary>
/// 像素完美根节点：SubViewport 以 NES 原生 256×240 渲染，
/// 再用整数 4x 最近邻放大到 1024×960 窗口。
/// 这是严格 1:1 像素复刻的正确管线（避免 Camera2D 变换的亚像素问题）。
/// </summary>
public partial class PixelPerfectRoot : Node2D
{
    public const int NesW = 256, NesH = 240, BaseScale = 4;
    private SubViewport? _logic;
    private TextureRect? _screen;
    private TitleScreen? _title;
    private bool _gameStarted;

    public override void _Ready()
    {
        _logic = GetNode<SubViewport>("LogicViewport");

        // 先显示 ROM 原版标题屏，按 Start 后再进入第一章
        _title = new TitleScreen();
        _title.GameStart += StartGame;
        _logic.AddChild(_title);

        // 显示层：把 256×240 的 viewport 纹理整数 4x 放大
        _screen = new TextureRect
        {
            Texture = _logic.GetTexture(),
            Position = Vector2.Zero,
            Size = new Vector2(NesW * BaseScale, NesH * BaseScale),
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, // 关键：整数放大不插值
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddChild(_screen);

        // 关闭平滑插值（全局）
        RenderingServer.SetDefaultClearColor(new Color(0, 0, 0));
    }

    private void StartGame()
    {
        if (_gameStarted) return;
        _gameStarted = true;
        _title?.QueueFree();
        _title = null;
        var chapterScene = GD.Load<PackedScene>("res://scenes/Chapter1.tscn");
        _logic!.AddChild(chapterScene.Instantiate());
    }

    public override void _Process(double delta)
    {
        if (_screen is null) return;
        // 窗口缩放时保持整数倍居中（可选：保持 4x）
        var win = DisplayServer.WindowGetSize();
        int s = Mathf.Max(1, Mathf.Min(win.X / NesW, win.Y / NesH));
        float w = NesW * s, h = NesH * s;
        _screen.Size = new Vector2(w, h);
        _screen.Position = new Vector2((win.X - w) / 2f, (win.Y - h) / 2f);
    }
}
