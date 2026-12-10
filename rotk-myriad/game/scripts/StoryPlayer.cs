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
    private const double SecondsPerChar = 2.0 / 60.0; // TODO: 用 ROM 对话帧逐帧差分校准打字速度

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
        // 256×240 原生逻辑空间内的对话框（底部）
        _sprites = new Node2D { Position = new Vector2(8, 140) };
        AddChild(_sprites);

        // 对话框背景（NES 风格：深蓝底 + 白边框；待替换为 dialog_box_truth 原版框图）
        var border = new ColorRect { Color = new Color(0.9f, 0.9f, 0.9f), Position = Vector2.Zero, Size = new Vector2(240, 96) };
        var panel = new ColorRect { Color = new Color(0.08f, 0.08f, 0.25f), Position = new Vector2(2, 2), Size = new Vector2(236, 92) };
        _sprites.AddChild(border); _sprites.AddChild(panel);

        // ROM 原文逐字渲染（1x 原生 11px 字库，自动换行；打字机只显示前 _revealed 字）
        if (_revealed <= 0) return;
        string shown = _raw.Substring(0, Math.Min(_revealed, _raw.Length));
        RomFont.DrawText(_sprites, shown, 6, 6, 1f,
                         new Color(1, 1, 1), RomData.CharToIdx, maxWidth: 228f);
    }

    private void Clear()
    {
        if (_sprites is null) return;
        _sprites.QueueFree();
        _sprites = null;
    }
}
