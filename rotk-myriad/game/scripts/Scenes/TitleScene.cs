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
            new List<string> { L.T("title.newGame"), L.T("title.load"), "万相工坊（素材生成）", "捏颜台（角色配方）", L.T("title.help"), L.T("title.settings"), L.T("title.quit") },
            i =>
            {
                if (i == 0) Main.I.NewGame();
                else if (i == 1) Overlays.OpenLoad(Main.I, backToField: false);
                else if (i == 2) WorkshopToolUi.Open(Main.I, () => Main.I.ShowTitle());   // 素材生成工具（不进剧情）
                else if (i == 3) OpenFaceCreator();                                          // 捏颜台（F3·角色配方生成/管理）
                else if (i == 4) Overlays.OpenHelp(Main.I, backToTitle: true);
                else if (i == 5) SettingsUi.OpenSettingsMenu(Main.I, onBack: () => Main.I.ShowTitle());
                else Main.I.GetTree().Quit();
            },
            pos: new Vector2(396, 320), size: new Vector2(180, 52 + 34 * 7));
    }

    /// 捏颜台（F3）：以随机配方起步（时间毫秒种子），返回=回标题。
    private void OpenFaceCreator()
    {
        int seed = (int)(Time.GetUnixTimeFromSystem() * 1000.0 % int.MaxValue) & 0x7fffffff;
        var p = Tstd.Core.FaceParam.Random(seed, "new_face", "新配方");
        Main.I.Ui.Push(new FcFaceCreator(Main.I.Ui, p, () => Main.I.ShowTitle()));
    }
}
