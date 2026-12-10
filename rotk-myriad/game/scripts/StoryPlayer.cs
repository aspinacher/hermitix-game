using Godot;
using System;
using System.Text.Json;

namespace RotkMyriad;

/// <summary>
/// 第一章剧情播放器。用 ROM 原始 11x11 字库渲染对话原文（繁体），打字机逐字显示，Z/Enter 推进。
/// 剧情文本逐字来自 ROM msg1 解码原文（见 chapter1_script.json 的 raw 字段）。
/// 帧差分析证实原版对话为逐字打出（"对话打字"阶段）；打字速度暂定每 2 帧 1 字（@60fps），待 ROM 帧校准。
/// </summary>
public partial class StoryPlayer : Node2D
{
    // img-extract-2 实测：ROM 对话打字 ≈3.8 字/帧（每帧 +2~+7，5 帧/页）→ 每 4 字 1 帧 @60fps
    private const double SecondsPerChar = 1.0 / (60.0 * 4.0);

    private JsonElement _scenes;
    private int _index = -1;
    private Node2D? _sprites;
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

        // 打字机推进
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

        // Z / Enter / Space：未打完先补完，打完则推进
        if (Input.IsKeyPressed(Key.Z) || Input.IsKeyPressed(Key.Enter) || Input.IsKeyPressed(Key.Space))
        {
            if (_cooldown <= 0)
            {
                if (_revealed < _raw.Length)
                {
                    _revealed = _raw.Length;
                    Rebuild();
                    _cooldown = 0.2;
                }
                else
                {
                    Next();
                    _cooldown = 0.25;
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
        // raw = ROM 原文（繁体，含「引号与说话人，控制符已转为换行/缩进）
        _raw = scene.GetProperty("raw").GetString() ?? "";
        _revealed = 0;
        _typeAcc = 0;
        Rebuild();
    }

    private void Rebuild()
    {
        Clear();
        // 对话框真值：直接使用 img-extract-2 裁切的原版框图（白 2px 边 + 圆角缺口 + 纯黑内部）
        _sprites = new Node2D { Position = new Vector2(49, 145) };
        AddChild(_sprites);

        var box = new Sprite2D
        {
            Texture = GD.Load<Texture2D>("res://assets/dialog_box_truth.png"),
            Centered = false,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
        _sprites.AddChild(box);

        // ROM 原文逐字渲染（1x 原生 11px 字库，自动换行；打字机只显示前 _revealed 字）
        if (_revealed <= 0) return;
        string shown = _raw.Substring(0, Math.Min(_revealed, _raw.Length));
        RomFont.DrawText(_sprites, shown, 6, 6, 1f,
                         new Color(1, 1, 1), RomData.CharToIdx, maxWidth: 146f);
    }

    private void Clear()
    {
        if (_sprites is null) return;
        _sprites.QueueFree();
        _sprites = null;
    }
}
