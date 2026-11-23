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
        AddChild(new FcTitle());
        AddChild(UiKit.Label(L.T("app.footnote"), 13, new Vector2(286, 668), UiKit.TextDim));

        Main.I.Ui.ShowMenu(L.T("title.menu"),
            new List<string> { L.T("title.newGame"), L.T("title.load"), "万相工坊（素材生成）", L.T("title.help"), L.T("title.settings"), L.T("title.quit") },
            i =>
            {
                if (i == 0) Main.I.NewGame();
                else if (i == 1) Overlays.OpenLoad(Main.I, backToField: false);
                else if (i == 2) WorkshopToolUi.Open(Main.I, () => Main.I.ShowTitle());   // 素材生成工具（不进剧情）
                else if (i == 3) Overlays.OpenHelp(Main.I, backToTitle: true);
                else if (i == 4) SettingsUi.OpenSettingsMenu(Main.I, onBack: () => Main.I.ShowTitle());
                else Main.I.GetTree().Quit();
            },
            pos: new Vector2(396, 340), size: new Vector2(180, 52 + 34 * 6));
    }
}
