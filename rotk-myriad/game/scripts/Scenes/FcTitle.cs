using Godot;
using Tstd.Core;

namespace Tstd.Scenes;

/// FC 原版复刻标题画面（docs/13 §7.3）：三层山水剪影 + 江面波光 + 像素描边 LOGO + 落定动画
public partial class FcTitle : Node2D
{
    private float _t;
    private readonly System.Random _rnd = new(20261120);


    public override void _Draw()
    {
        // 夜空三段渐变
        DrawRect(new Rect2(0, 0, 960, 240), new Color(0.05f, 0.06f, 0.12f), true);
        DrawRect(new Rect2(0, 240, 960, 160), new Color(0.07f, 0.08f, 0.15f), true);
        DrawRect(new Rect2(0, 400, 960, 320), new Color(0.09f, 0.11f, 0.18f), true);
        // 星点
        for (int i = 0; i < 40; i++)
        {
            float sx = (float)_rnd.NextDouble() * 960;
            float sy = (float)_rnd.NextDouble() * 260;
            float tw = 0.4f + 0.6f * Mathf.Abs(Mathf.Sin(_t * 1.5f + i));
            DrawCircle(new Vector2(sx, sy), 1.2f, new Color(1f, 1f, 1f, 0.5f * tw));
        }
        // 三层山水剪影
        DrawMountain(0, 300, 0.55f, new Color(0.16f, 0.20f, 0.30f, 0.7f));
        DrawMountain(120, 340, 0.8f, new Color(0.11f, 0.15f, 0.24f, 0.85f));
        DrawMountain(400, 380, 1.05f, new Color(0.07f, 0.10f, 0.18f));
        // 江面+波光
        DrawRect(new Rect2(0, 470, 960, 250), new Color(0.05f, 0.09f, 0.18f), true);
        for (int i = 0; i < 24; i++)
        {
            float wy = 480 + i * 10f;
            float off = Mathf.Sin(_t * 1.2f + i * 0.6f) * 60f;
            float alpha = 0.10f + 0.08f * (i % 3);
            DrawLine(new Vector2(100 + off, wy), new Vector2(860 + off, wy), new Color(0.55f, 0.72f, 0.95f, alpha), 2f);
        }
        DrawRect(new Rect2(440, 480, 80, 200), new Color(1f, 0.95f, 0.8f, 0.05f), true);
        // 装饰线（金/白）随落定动画展开
        float dropE = Mathf.Clamp(_t / 0.6f, 0f, 1f);
        float easeE = 1f - Mathf.Pow(1f - dropE, 3f);
        float lineW = easeE * 420f;
        DrawLine(new Vector2(480 - lineW / 2, 370), new Vector2(480 + lineW / 2, 370), new Color(0.92f, 0.78f, 0.32f, 0.9f), 2f);
        float lineW2 = easeE * 260f;
        DrawLine(new Vector2(480 - lineW2 / 2, 382), new Vector2(480 + lineW2 / 2, 382), new Color(1f, 1f, 1f, 0.5f), 1f);
        // PRESS START 闪烁
        if (dropE >= 1f && (Mathf.Sin(_t * 3f) > -0.2f))
            DrawString(Main.I.CnFont, new Vector2(480, 620), L.T("title.pressStart"), HorizontalAlignment.Center, -1, 20, new Color(1f, 0.92f, 0.55f));
    }

    private void DrawMountain(float x0, float baseY, float scale, Color col)
    {
        var pts = new Vector2[18];
        for (int i = 0; i < 18; i++)
        {
            float px = x0 + i * 60f;
            float h = (Mathf.Sin(i * 1.7f) * 0.5f + Mathf.Sin(i * 0.6f + 1.2f) * 0.5f + 1f) * 60f * scale;
            pts[i] = new Vector2(px, baseY - h);
        }
        for (int i = 0; i < 17; i++)
            DrawLine(pts[i], pts[i + 1], col, 2.5f);
        for (int i = 0; i < 17; i++)
        {
            var quad = new Vector2[] { pts[i], pts[i + 1], new Vector2(pts[i + 1].X, 720), new Vector2(pts[i].X, 720) };
            DrawColoredPolygon(quad, col);
        }
    }

    private Label MkLabel(string text, int size, Vector2 pos, Color col)
    {
        var l = new Label { Text = text, Position = pos, Size = new Vector2(640, size + 14) };
        l.AddThemeFontOverride("font", Main.I.CnFont);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", col);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        AddChild(l);
        return l;
    }

    private readonly Label[] _logoLabels = new Label[4];

    public override void _Ready()
    {
        // 双层 Label 做描边标题（深色底 + 金主体）
        _logoLabels[0] = MkLabel(L.T("title.logo"), 60, new Vector2(160, 164), new Color(0.18f, 0.10f, 0.05f));
        _logoLabels[1] = MkLabel(L.T("title.logo"), 60, new Vector2(156, 160), new Color(0.95f, 0.80f, 0.30f));
        _logoLabels[2] = MkLabel(L.T("title.logoSub"), 26, new Vector2(160, 250), new Color(0.18f, 0.10f, 0.05f));
        _logoLabels[3] = MkLabel(L.T("title.logoSub"), 26, new Vector2(156, 246), new Color(0.97f, 0.90f, 0.70f));
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        QueueRedraw();
        // LOGO 落定动画（Labels 位移）
        float drop = Mathf.Clamp((_t - 0.1f) / 0.6f, 0f, 1f);
        float ease = 1f - Mathf.Pow(1f - drop, 3f);
        float lyOff = (1f - ease) * -120f;   // 位移偏移：从 -120 缓出到 0
        if (_logoLabels[0] != null)
        {
            _logoLabels[0].Position = new Vector2(160, 164 + lyOff);
            _logoLabels[1].Position = new Vector2(156, 160 + lyOff);
            _logoLabels[2].Position = new Vector2(160, 250 + lyOff);
            _logoLabels[3].Position = new Vector2(156, 246 + lyOff);
        }
    }
}
