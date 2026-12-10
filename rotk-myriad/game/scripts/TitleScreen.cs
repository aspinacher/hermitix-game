using Godot;
using System;

namespace RotkMyriad;

/// <summary>
/// 标题屏：ROM 原版标题图（img-extract-2 从 f_01_title 帧裁切，256×240）+
/// 按 Z/Enter/Space 进入第一章（等价 NES Start）。
/// </summary>
public partial class TitleScreen : Node2D
{
    private double _blink;
    private bool _blinkOn = true;
    private Node2D? _hint;
    private bool _started;

    [Signal] public delegate void GameStartEventHandler();

    public override void _Ready()
    {
        var img = new Sprite2D
        {
            Texture = GD.Load<Texture2D>("res://assets/title_screen_1x.png"),
            Centered = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        AddChild(img);

        _hint = new Node2D { Position = new Vector2(88, 216) };
        AddChild(_hint);
        DrawHint();
    }

    private void DrawHint()
    {
        if (_hint is null) return;
        foreach (var c in _hint.GetChildren()) c.QueueFree();
        if (!_blinkOn) return;
        RomFont.DrawText(_hint, "- PUSH START -", 0, 0, 1f, new Color(1, 1, 1), RomData.CharToIdx);
    }

    public override void _Process(double delta)
    {
        _blink += delta;
        if (_blink >= 0.5) { _blink = 0; _blinkOn = !_blinkOn; DrawHint(); }

        if (_started) return;
        if (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Enter) || Input.IsKeyPressed(Key.Space))
        {
            _started = true;
            EmitSignal(SignalName.GameStart);
        }
    }
}