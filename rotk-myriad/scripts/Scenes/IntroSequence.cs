using System;
using Godot;
using Wanxiang.Core;
using Input = Wanxiang.Core.Input;

namespace Wanxiang.Scenes;

/// <summary>
/// 序章人物卡（吞食天地开场式样 → Q 版重绘）：黑底 + Q 版头像 + 三行介绍，
/// 刘备→关羽→张飞轮播，各停 2.4s，确认键跳过，完播进章首。
/// </summary>
public partial class IntroSequence : Node2D
{
    private static readonly string[] Ids = { "liuBei", "guanYu", "zhangFei" };
    private const float Dwell = 2.4f;

    private readonly Action _onDone;
    private int _idx = -1;
    private double _t;
    private bool _finished;

    public IntroSequence(Action onDone) { _onDone = onDone; }

    public override void _Ready() => Advance();

    private void Advance()
    {
        _idx++;
        _t = 0;
        if (_idx >= Ids.Length)
        {
            _finished = true;
            QueueFree();
            _onDone?.Invoke();
            return;
        }
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_finished) return;
        if (Input.JustPressed(GAct.Confirm)) { Advance(); return; }
        _t += delta;
        if (_t >= Dwell) Advance();
    }

    public override void _Draw()
    {
        if (_finished || _idx < 0 || _idx >= Ids.Length) return;
        string id = Ids[_idx];
        DrawRect(new Rect2(0, 0, 1440, 900), Pal.Black, true);
        var font = FontService.Resolve();
        bool left = id != "guanYu";
        var px = left ? new Vector2(220, 190) : new Vector2(1000, 190);
        var tx = left ? new Vector2(720, 300) : new Vector2(220, 300);
        QFace.Draw(this, px, 9f, id);   // Q 版头像：48×48 逻辑格 × 9 = 432px 槽位
        float y = 300;
        foreach (var key in new[] { $"intro.{id}.1", $"intro.{id}.2", $"intro.{id}.3" })
        {
            DrawString(font, new Vector2(tx.X, y), T2.T(key), HorizontalAlignment.Left, 560, 34, Pal.TextMain);
            y += 56;
        }
        string name = T2.T($"intro.name.{id}");
        DrawString(font, new Vector2(220, 720), name, HorizontalAlignment.Left, -1, 44, Pal.Accent);
    }
}