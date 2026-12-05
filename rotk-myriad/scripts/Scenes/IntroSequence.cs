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
/// CL-42-R6：版式几何外置 rules.text.intro——插图等比居中于顶部插图带、与文字框恒不重叠
///（修复用户报障「文字框与插图重合」）；文本块按字体度量垂直居中 + 首行缩进一格（修复「换行别扭」）。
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
    // CL-62-C2：每个对话框都配插图（用户指令）。按剧情内容分组：
    //   1-4 乱世/黄巾→张飞战斗图；5-10 三英雄+桃园结义→三兄弟图；11-13 讨伐黄巾→张飞战斗图；14+ 董卓线→董卓吕布图
    private static int IllusFor(int page) => page switch
    {
        >= 5 and <= 10 => 1,
        >= 11 and <= 13 => 2,
        >= 14 => 3,
        >= 1 => 2,   // 1-4：乱世混沌=战斗场面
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

    /// <summary>精准跳转到第 page 页（1 基，CL-62-C 调试提速：跳过的页不走打字机，截图成本 ~21s→~0.5s）。</summary>
    public void JumpTo(int page)
    {
        _idx = Mathf.Clamp(page, 1, _pages.Count) - 1;
        _chars = 99999f;      // 整页文字瞬间显示完成
        _holdT = 0f;
        QueueRedraw();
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

        // ===== 底部横幅对话框（CL-42-R6：几何外置 rules.text.intro；FC 实证 768×720 屏 x153-614/y441-662 等比）=====
        var intro = Rules.Intro;
        var box = new Rect2(new Vector2(intro.Box.X, intro.Box.Y), new Vector2(intro.Box.W, intro.Box.H));
        DrawRect(box, Pal.Black, true);
        DrawRect(box, Pal.White, false, 4f);

        // 多行文本块按字体度量垂直居中（CL-42-R6；公式同 RecordCodeScene.BoxListBaseline：
        // DrawString 的 position.y 是 baseline 而非字形顶部，拍脑袋常量必然漂移）
        int size = (int)intro.FontSize;
        int rows = page.Lines.Count;
        float blockH = (rows - 1) * intro.LinePitch + font.GetHeight(size);
        float firstBaseline = box.Position.Y + (box.Size.Y - blockH) / 2f + font.GetAscent(size);
        // 首行缩进一格（ROM 实证「每页至三行，首行缩进一格」；槽宽按字体实测，不硬编码）
        float indent = font.GetStringSize("　", HorizontalAlignment.Left, -1, size).X;
        for (int li = 0; li < rows; li++)
        {
            float y = firstBaseline + li * intro.LinePitch;
            float x = box.Position.X + intro.PadX + (li == 0 ? indent : 0f);
            DrawString(font, new Vector2(x, y), page.Lines[li], HorizontalAlignment.Left, -1, size, Pal.White);
        }
        // ▼ 续页标记（闪烁；位置=框内右下，偏移随 box 外置联动）
        var mk = intro.Marker;
        // CL-62-C：shot 验收模式冻结 ▼ 闪烁相位（墙钟依赖→截图不确定，同 CL-45 纪律）
        float flashT = Main.I.ShotMode ? 0f : (float)Time.GetTicksMsec();
        if (page.Wait && Mathf.FloorToInt(flashT / mk.FlashMs) % 2 == 0)
            DrawString(font, new Vector2(box.Position.X + box.Size.X + mk.Dx, box.Position.Y + box.Size.Y + mk.Dy), "▼", HorizontalAlignment.Left, -1, (int)mk.Size, Pal.White);
    }

    // ===== 三组 NES 风插图（CL-29：改为贴图资产，代码只加载/显示；缺失记 Assets.Missing 不代码自绘）=====

    private void DrawIllustration(int kind)
    {
        // CL-42-R6：插图等比适配顶部插图带（居中，底边恒不越过文字框顶——原 504 高与框顶 551 重合 43px），
        // 目标 rect 由本方法计算后仍走 Sprites.Key（加载/登记纪律不变）。
        string key = kind switch { 1 => "intro.trio", 2 => "intro.zhangFeiBattle", 3 => "intro.dongZhuoLuBu", _ => string.Empty };
        if (key.Length == 0) return;
        var tex = Assets.Texture(Assets.Path(key));
        if (tex == null) return;
        var intro = Rules.Intro;
        float bandH = intro.IllusBottom - intro.IllusTop;
        float scale = Mathf.Min(intro.IllusMaxW / tex.GetWidth(), bandH / tex.GetHeight());
        float w = tex.GetWidth() * scale;
        float h = tex.GetHeight() * scale;
        float x = (Rules.ViewportW - w) / 2f;
        float y = intro.IllusBottom - h;
        Sprites.Key(this, new Rect2(new Vector2(x, y), new Vector2(w, h)), key);
    }
}