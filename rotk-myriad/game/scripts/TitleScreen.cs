using Godot;
using System;

namespace RotkMyriad;

/// <summary>
/// 标题屏：ROM 原版标题图（asset_manifest）+ 配置文案。按 Start 进第一章。
/// </summary>
public partial class TitleScreen : Node2D
{
    private double _blink;
    private bool _blinkOn = true;
    private Node2D? _hint;
    private bool _started;
    private double _blinkInterval = 0.5;

    [Signal] public delegate void GameStartEventHandler();

    public override void _Ready()
    {
        var img = new Sprite2D
        {
            Texture = GameConfig.Tex("title_screen"),
            Centered = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        AddChild(img);

    }

    public override void _Process(double delta)
    {
        _blink += delta;
        if (_started) return;
        if (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Enter) || Input.IsKeyPressed(Key.Space))
        {
            _started = true;
            EmitSignal(SignalName.GameStart);
        }
    }
}