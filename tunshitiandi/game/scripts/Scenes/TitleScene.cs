using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Ui;

namespace Tstd.Scenes;

/// 标题场景：主菜单（新游戏/读档/显示设置/退出），全部文案走文本配置层。
public partial class TitleScene : Control
{
    public override void _Ready()
    {
        AddChild(UiKit.Panel(new Vector2(0, 0), new Vector2(960, 720), new Color(0.06f, 0.07f, 0.10f)));
        AddChild(UiKit.Panel(new Vector2(0, 338), new Vector2(960, 3), UiKit.PanelBorder));
        AddChild(UiKit.Label(L.T("app.title"), 52, new Vector2(318, 176), UiKit.Accent));
        AddChild(UiKit.Label(L.T("app.subtitle"), 18, new Vector2(398, 258), UiKit.TextDim));
        AddChild(UiKit.Label(L.T("app.footnote"), 13, new Vector2(286, 668), UiKit.TextDim));

        Main.I.Ui.ShowMenu(L.T("title.menu"),
            new List<string> { L.T("title.newGame"), L.T("title.load"), L.T("title.help"), L.T("title.settings"), L.T("title.quit") },
            i =>
            {
                if (i == 0) Main.I.NewGame();
                else if (i == 1) Overlays.OpenLoad(Main.I, backToField: false);
                else if (i == 2) Overlays.OpenHelp(Main.I, backToTitle: true);
                else if (i == 3) SettingsUi.OpenSettingsMenu(Main.I, onBack: () => Main.I.ShowTitle());
                else Main.I.GetTree().Quit();
            },
            pos: new Vector2(396, 360), size: new Vector2(180, 52 + 34 * 5));
    }
}
