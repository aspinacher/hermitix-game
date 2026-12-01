using System;
using System.Collections.Generic;
using Godot;
using Wanxiang.Core;
using Input = Wanxiang.Core.Input;

namespace Wanxiang.Scenes;

/// <summary>
/// 序章剧情（FC 原作实证：story4 帧 02030-07010 + game1 互证，共 21 页逐字原文）。
/// 形态：黑底 + NES 风插图贴图（桃园三兄弟 / 张飞激战 / 董卓吕布）+ 底部横幅对话框 + 打字机逐字。
/// CL-29：三组插图=独立贴图资产（manifest intro.*，代码只加载/显示；缺失记 Assets.Missing 不代码自绘）。
/// 页末 ▼ = 等待确认续页；无 ▼ = 打完自动接下一页。完播进入徐州城宫殿开局。
/// </summary>
public partial class IntroSequence : Node2D
{
    /// <summary>页数据：行文本 + 是否有 ▼ 续页标记。插图按页号分组（实证帧号聚类）。</summary>
    private sealed class Page
    {
        public List<string> Lines = new();
        public bool Wait;
        public int Illus;   // 0=无 1=桃园三兄弟 2=张飞激战 3=董卓吕布
    }

    private readonly Action _onDone;
    private readonly List<Page> _pages = new();
    private int _idx = -1;
    private float _chars;
    private float _holdT;          // 无 ▼ 页的自动接续计时
    private bool _finished;

    // 插图分组（实证：4640 起 trio、5090 起张飞战、5780 起董卓吕布，至序章末）
    private static int IllusFor(int page) => page switch
    {
        >= 9 and <= 10 => 1,
        >= 11 and <= 13 => 2,
        >= 14 => 3,
        _ => 0,
    };

    public IntroSequence(Action onDone)
    {
        _onDone = onDone;
        for (int i = 1; i <= 21; i++)
        {
            string raw = T2.T($"story.p{i:D2}");
            bool wait = raw.EndsWith("!");
            if (wait) raw = raw[..^1];
            _pages.Add(new Page { Lines = new List<string>(raw.Split('|')), Wait = wait, Illus = IllusFor(i) });
        }
    }

    public override void _Ready() => Advance();

    private void Advance()
    {
        _idx++;
        _chars = 0f;
        _holdT = 0f;
        if (_idx >= _pages.Count)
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
        var page = _pages[_idx];
        int len = 0;
        foreach (var l in page.Lines) len += l.Length;
        if (_chars < len)
        {
            // 打字机：速度受记录码界面所选「快/中/慢」影响（CL-30：节奏走 rules.text）
            _chars += (float)delta * Rules.CharsPerSecond * Mathf.Max(0.1f, Main.I.TextSpeedScale);
            QueueRedraw();
            return;
        }
        if (page.Wait)
        {
            if (Input.JustPressed(GAct.Confirm)) Advance();
            return;
        }
        // 无 ▼ 页：短暂停顿后自动接续（原作实拍为自动清屏接下一页；CL-30：停顿走 rules.text.pageHold）
        _holdT += (float)delta;
        if (_holdT > Rules.PageHold || Input.JustPressed(GAct.Confirm)) Advance();
    }

    public override void _Draw()
    {
        if (_finished || _idx < 0 || _idx >= _pages.Count) return;
        var page = _pages[_idx];
        var font = FontService.Resolve();
        DrawRect(new Rect2(0, 0, Rules.ViewportW, Rules.ViewportH), Pal.Black, true);

        if (page.Illus > 0) DrawIllustration(page.Illus);

        // ===== 底部横幅对话框（实证：x≈153-614/768、y≈441-662/720 等比放大 → 287-1151×551-828）=====
        var box = new Rect2(new Vector2(287, 551), new Vector2(864, 277));
        DrawRect(box, Pal.Black, true);
        DrawRect(box, Pal.White, false, 4f);

        float y = 630;
        foreach (var line in page.Lines)
        {
            DrawString(font, new Vector2(327, y), line, HorizontalAlignment.Left, 784, 40, Pal.White);
            y += 64;
        }
        // ▼ 续页标记（闪烁）
        if (page.Wait && Mathf.FloorToInt((float)Time.GetTicksMsec() / 400f) % 2 == 0)
            DrawString(font, new Vector2(1091, 800), "▼", HorizontalAlignment.Left, -1, 34, Pal.White);
    }

    // ===== 三组 NES 风插图（CL-29：改为贴图资产，代码只加载/显示；缺失记 Assets.Missing 不代码自绘）=====

    private void DrawIllustration(int kind)
    {
        switch (kind)
        {
            case 1: Sprites.Key(this, new Rect2(new Vector2(300, 90), new Vector2(840, 500)), "intro.trio"); break;
            case 2: Sprites.Key(this, new Rect2(new Vector2(150, 90), new Vector2(1140, 500)), "intro.zhangFeiBattle"); break;
            case 3: Sprites.Key(this, new Rect2(new Vector2(250, 90), new Vector2(940, 500)), "intro.dongZhuoLuBu"); break;
        }
    }
}