using Godot;
using System;
using System.Text.Json;

namespace RotkMyriad;

/// <summary>
/// 第一章剧情播放器。ROM 原文逐字打字机渲染；框图/几何/速度全部来自配置。
/// </summary>
public partial class StoryPlayer : Node2D
{
    // img-extract-2 实测：ROM 对话打字 ≈3.8 字/帧 → 配置化（chars_per_frame @ fps）
    private double SecondsPerChar => 1.0 / (GameConfig.Num("story.fps") * GameConfig.Num("story.chars_per_frame"));

    private JsonElement _scenes;
    private int _index = -1;
    private Node2D? _sprites;
    private CanvasLayer? _dialogLayer;
    private double _cooldown;
    private string _raw = "";
    private int _revealed;
    private double _typeAcc;

    [Signal] public delegate void StoryFinishedEventHandler();

    public override void _Ready()
    {
        _scenes = RomData.Chapter1Script.GetProperty("scenes");
        Next();
    }

    public override void _Process(double delta)
    {
        if (_cooldown > 0) _cooldown -= delta;

        if (_revealed < _raw.Length)
        {
            _typeAcc += delta;
            int before = _revealed;
            while (_typeAcc >= SecondsPerChar && _revealed < _raw.Length)
            {
                _revealed++;
                _typeAcc -= SecondsPerChar;
            }
            if (_revealed != before) Rebuild();
        }

        if (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Enter) || Input.IsKeyPressed(Key.Space))
        {
            if (_cooldown <= 0)
            {
                if (_revealed < _raw.Length)
                {
                    _revealed = _raw.Length;
                    Rebuild();
                    _cooldown = GameConfig.NumF("story.cooldown_reveal_sec");
                }
                else
                {
                    Next();
                    _cooldown = GameConfig.NumF("story.cooldown_next_sec");
                }
            }
        }
    }

    private void Next()
    {
        Clear();
        _index++;
        if (_index >= _scenes.GetArrayLength())
        {
            EmitSignal(SignalName.StoryFinished);
            QueueFree();
            return;
        }

        var scene = _scenes[_index];
        _raw = scene.GetProperty("raw").GetString() ?? "";
        _revealed = 0;
        _typeAcc = 0;
        Rebuild();
    }

    private void Rebuild()
    {
        Clear();
        // 对话框真值：框图与几何来自 map_config（img-extract-2 实测）。CanvasLayer=屏幕空间，免疫相机变换。
        var box = GameConfig.M("dialog_box_story");
        float bx = box.GetProperty("x").GetSingle();
        float by = box.GetProperty("y").GetSingle();
        float inset = box.GetProperty("text_inset").GetSingle();
        float maxW = box.GetProperty("text_max_width").GetSingle();

        _dialogLayer = new CanvasLayer { Layer = 10 };
        AddChild(_dialogLayer);
        _sprites = new Node2D { Position = new Vector2(bx, by) };
        _dialogLayer.AddChild(_sprites);

        var texBox = new Sprite2D
        {
            Texture = GameConfig.Tex("dialog_box_story"),
            Centered = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        _sprites.AddChild(texBox);

        if (_revealed <= 0) return;
        string shown = _raw.Substring(0, Math.Min(_revealed, _raw.Length));
        RomFont.DrawText(_sprites, shown, inset, inset, 1f,
                         new Color(1, 1, 1), RomData.CharToIdx, maxWidth: maxW);
    }

    private void Clear()
    {
        if (_sprites is null) return;
        _sprites.QueueFree();
        _sprites = null;
    }
}