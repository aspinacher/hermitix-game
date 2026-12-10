using Godot;
using System;
using System.Text.Json;

namespace RotkMyriad;

/// <summary>
/// 第一章剧情播放器。用 ROM 原始 11x11 字库逐句渲染对话，Z/Enter 推进。
/// 剧情文本逐字来自 ROM msg1 解码（见 chapter1_script.json）。
/// </summary>
public partial class StoryPlayer : Node2D
{
    private JsonElement _scenes;
    private int _index = -1;
    private Node2D? _sprites;
    private double _cooldown;

    [Signal] public delegate void StoryFinishedEventHandler();

    public override void _Ready()
    {
        _scenes = RomData.Chapter1Script.GetProperty("scenes");
        Next();
    }

    public override void _Process(double delta)
    {
        if (_cooldown > 0) _cooldown -= delta;
        // Z / Enter / Space 推进
        if (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Enter) || Input.IsKeyPressed(Key.Space))
        {
            if (_cooldown <= 0) { Next(); _cooldown = 0.25; }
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
        // raw = ROM 原文（繁体，含「引号与说话人，控制符已转为换行/缩进）
        string raw = scene.GetProperty("raw").GetString() ?? "";

        // 256×240 原生逻辑空间内的对话框（底部）
        _sprites = new Node2D { Position = new Vector2(8, 140) };
        AddChild(_sprites);

        // 对话框背景（NES 风格：深蓝底 + 白边框；待替换为 dialog_box_truth 原版框图）
        var border = new ColorRect { Color = new Color(0.9f, 0.9f, 0.9f), Position = Vector2.Zero, Size = new Vector2(240, 96) };
        var panel = new ColorRect { Color = new Color(0.08f, 0.08f, 0.25f), Position = new Vector2(2, 2), Size = new Vector2(236, 92) };
        _sprites.AddChild(border); _sprites.AddChild(panel);

        // ROM 原文逐字渲染（1x 原生 11px 字库，自动换行）
        RomFont.DrawText(_sprites, raw, 6, 6, 1f,
                         new Color(1, 1, 1), RomData.CharToIdx, maxWidth: 228f);
    }

    private void Clear()
    {
        if (_sprites is null) return;
        _sprites.QueueFree();
        _sprites = null;
    }
}
