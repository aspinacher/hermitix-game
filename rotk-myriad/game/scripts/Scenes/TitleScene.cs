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
    }

    /// 标题流（2026-11-24 修用户报障）：FcTitle 提示「按确认键开始」→ UI 栈空且 Confirm → 弹主菜单；
    /// 菜单 X 取消=收起回提示态，再按 Confirm 可重进（修复原先 _Ready 一次性 push 后 X 收起即死、按键全失效）。
    public override void _Process(double delta)
    {
        if (Main.I.Ui.IsBlocked) return;   // 栈非空（菜单/工具/面板开）→ 交还输入
        if (GameInput.JustPressed(GAct.Confirm))
            Main.I.Ui.ShowMenu(L.T("title.menu"),
                new List<string> { L.T("title.newGame"), L.T("title.load"), L.T("record.title"), "万相工坊（素材生成）", "角色工坊（生成+微调同屏）", L.T("title.help"), L.T("title.settings"), L.T("title.quit") },
                i =>
                {
                    if (i == 0) Main.I.NewGame();
                    else if (i == 1) Overlays.OpenLoad(Main.I, backToField: false);
                    else if (i == 2) Main.I.Ui.Push(new RecordCodeUi(Main.I.Ui, () => { }));   // 记录码：输入 4 位码续局（或直接开新局）
                    else if (i == 3) WorkshopToolUi.Open(Main.I, () => Main.I.ShowTitle());   // 素材生成工具（不进剧情）
                    else if (i == 4) Tstd.Ui.GenWorkshopUi.OpenCharacterStudioFromTitle(Main.I);   // 角色工坊：角色生成与捏脸合并·看得见+可微调
                    else if (i == 5) Overlays.OpenHelp(Main.I, backToTitle: true);
                    else if (i == 6) SettingsUi.OpenSettingsMenu(Main.I, onBack: () => Main.I.ShowTitle());
                    else Main.I.GetTree().Quit();
                },
                null,   // 取消=收起（回提示态）·再按确认键重进
                pos: new Vector2(356, 196), size: new Vector2(248, 52 + 38 * 8));   // 居中 960×720：x=(960-248)/2 -26 视觉配平；行距 38
    }

    /// 捏颜台（F3 兼容入口·保留）：以随机配方起步，返回=回标题。角色工坊已合并生成+捏脸。
    private void OpenFaceCreator()
    {
        int seed = (int)(Time.GetUnixTimeFromSystem() * 1000.0 % int.MaxValue) & 0x7fffffff;
        var p = Tstd.Core.FaceParam.Random(seed, "new_face", "新配方");
        Main.I.Ui.Push(new FcFaceCreator(Main.I.Ui, p, () => Main.I.ShowTitle()));
    }
}
