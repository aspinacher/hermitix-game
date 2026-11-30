using System;
using Godot;
using Wanxiang.Core;
using Wanxiang.Ui;
using Input = Wanxiang.Core.Input;

namespace Wanxiang.Scenes;

/// <summary>
/// 标题画面：黑底 + Q 版主题字 +「按 Z 开始」呼吸提示 → 主菜单（新的冒险/读取存档/结束游戏）。
/// 布局基准 1440×900。
/// </summary>
public partial class TitleScene : Node2D
{
    private float _t;
    private bool _menuOpen;

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, 1440, 900), Pal.Black, true);
        var font = FontService.Resolve();
        // 主题字（Q 版大字号 + 金色描边）
        string title = T2.T("app.title");
        var size = font.GetStringSize(title, HorizontalAlignment.Left, -1, 96);
        var cx = (1440 - size.X) / 2f;
        foreach (var off in new[] { new Vector2(-3, 0), new Vector2(3, 0), new Vector2(0, -3), new Vector2(0, 3) })
            DrawString(font, new Vector2(cx, 300) + off, title, HorizontalAlignment.Left, -1, 96, Nes(0x27));
        DrawString(font, new Vector2(cx, 300), title, HorizontalAlignment.Left, -1, 96, Pal.TextMain);
        DrawString(font, new Vector2(cx, 380), T2.T("app.subtitle"), HorizontalAlignment.Left, -1, 30, Pal.TextDim);

        if (!_menuOpen && Mathf.FloorToInt(_t * 2) % 2 == 0)
            DrawString(font, new Vector2(0, 640), T2.T("app.pressStart"), HorizontalAlignment.Center, 1440, 32, Pal.Accent);
    }

    private static Color Nes(int code) => Pal.Nes(code);

    public override void _Process(double delta)
    {
        _t += (float)delta;
        QueueRedraw();
        if (Main.I.Ui.IsBlocked) return;
        if (Input.JustPressed(GAct.Confirm))
        {
            _menuOpen = true;
            Main.I.Ui.ShowMenu(T2.T("title.menu"),
                new System.Collections.Generic.List<string> { T2.T("title.newGame"), T2.T("title.load"), T2.T("title.quit") },
                i =>
                {
                    if (i == 0) Main.I.NewGame();
                    else if (i == 1)
                    {
                        if (Godot.FileAccess.FileExists("user://save.json")) Main.I.LoadSaved();
                        else Main.I.Ui.ShowMessages(new System.Collections.Generic.List<string> { T2.T("save.none") }, () => Main.I.ShowTitle());
                    }
                    else Main.I.GetTree().Quit();
                },
                () => _menuOpen = false,
                pos: new Vector2(560, 460), size: new Vector2(320, 254));
        }
    }
}