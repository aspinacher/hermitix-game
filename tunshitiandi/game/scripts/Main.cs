using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Scenes;
using Tstd.Ui;

namespace Tstd;

/// 根节点：装配 + 场景状态机（标题/地图/战斗）+ 全局服务。
public partial class Main : Node
{
    public static Main I = null!;
    public Data Db = null!;
    public GameState State = null!;
    public UiLayer Ui = null!;
    public Font CnFont = null!;
    private Node? _scene;

    public override void _Ready()
    {
        I = this;
        CnFont = MakeFont();
        Settings.Load();
        L.Load();
        Db = Data.Load();
        Ui = new UiLayer();
        AddChild(Ui);
        State = new GameState();
        var userArgs = OS.GetCmdlineUserArgs();
        if (userArgs != null && System.Array.IndexOf(userArgs, "--selftest") >= 0) { SelfTest.Run(this); return; }
        if (Db.Errors.Count > 0) { ShowDataErrors(); return; }
        ShowTitle();
    }

    private static Font MakeFont()
    {
        var f = new SystemFont();
        // 五平台 CJK 字体回退链：Windows / macOS / Linux / Android
        f.FontNames = new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Hiragino Sans GB", "Noto Sans CJK SC", "Source Han Sans CN", "WenQuanYi Micro Hei", "SimHei" };
        return f;
    }

    private void ShowDataErrors()
    {
        var root = new Control();
        root.Size = new Vector2(960, 720);
        AddChild(root);
        root.AddChild(UiKit.Panel(new Vector2(0, 0), new Vector2(960, 720), new Color(0.10f, 0.03f, 0.03f)));
        root.AddChild(UiKit.Label(L.T("sys.dataError"), 22, new Vector2(50, 26), new Color(1f, 0.5f, 0.4f)));
        int y = 74;
        foreach (var e in Db.Errors)
        {
            if (y > 660) { root.AddChild(UiKit.Label(L.T("sys.dataErrorMore"), 16, new Vector2(50, y), UiKit.TextDim)); break; }
            root.AddChild(UiKit.Label(e, 15, new Vector2(50, y)));
            y += 26;
        }
    }

    public void ShowTitle() => SwitchScene(new TitleScene());

    public void NewGame()
    {
        State.NewGame(Db);
        var lines = new List<string>();
        if (Db.Chapters.Count > 0)
        {
            lines.Add(L.T("sys.chapterHead", Db.Chapters[0].Title));
            lines.AddRange(Db.Chapters[0].Intro);
        }
        Ui.ShowMessages(lines, () => EnterMap(State.Map, State.X, State.Y));
    }

    public void EnterMap(string mapId, int x, int y)
    {
        var map = Db.GetMap(mapId);
        if (map == null) { Ui.ShowMessages(new List<string> { L.T("sys.mapMissing", mapId) }); return; }
        State.Map = mapId;
        State.X = x; State.Y = y;
        if (!map.IsWorld)
        {
            if (!State.VisitedTowns.Contains(mapId)) State.VisitedTowns.Add(mapId);
            State.TownReturnMap = mapId; State.TownReturnX = x; State.TownReturnY = y;
        }
        var s = new MapScene();
        s.Setup(map, x, y);
        SwitchScene(s);
    }

    public void LoadFromData(SaveData sd)
    {
        State.FromSaveData(Db, sd);
        EnterMap(State.Map, State.X, State.Y);
    }

    /// 进入战斗：结算/招降后按胜负回调。
    public void StartBattle(BattleInfo info, System.Action<BattleResult>? onWinCustom = null)
    {
        var spec = BattleSpec.FromInfo(Db, info);
        var scene = new BattleScene();
        scene.Setup(spec, res =>
        {
            if (res.Win)
            {
                if (onWinCustom != null) onWinCustom(res);
                else
                {
                    var ach = CheckAchievements();
                    if (ach.Count > 0) Ui.ShowMessages(ach, () => EnterMap(State.Map, State.X, State.Y));
                    else EnterMap(State.Map, State.X, State.Y);
                }
            }
            else if (res.Fled)
            {
                Ui.ShowMessages(new List<string> { L.T("battle.fleeOk") }, () => EnterMap(State.Map, State.X, State.Y));
            }
            else if (info.StoryBattle)
            {
                if (onWinCustom != null) onWinCustom(res);   // 剧情劣势战：撤退/败北均推进
                else EnterMap(State.Map, State.X, State.Y);
            }
            else HandleDefeat();
        });
        SwitchScene(scene);
    }

    public void HandleDefeat()
    {
        State.Gold /= 2;
        State.HealAll();
        string map = State.TownReturnMap.Length > 0 ? State.TownReturnMap : "louSang";
        Ui.ShowMessages(new List<string> { L.T("sys.defeat") },
            () => EnterMap(map, State.TownReturnX, State.TownReturnY));
    }

    public List<string> CheckAchievements()
    {
        var msgs = AchievementService.Check(State, Db);
        return msgs;
    }

    public void OpenFieldMenu() => Overlays.OpenFieldMenu(this);

    public void QuickSave()
    {
        bool ok = SaveLoad.Save(State.ToSaveData(), SaveLoad.QuickPath);
        Ui.ShowMessages(new List<string> { L.T(ok ? "sys.quickSaved" : "sys.quickSaveFail") });
    }

    public void QuickLoad()
    {
        var sd = SaveLoad.Load(SaveLoad.QuickPath);
        if (sd == null) { Ui.ShowMessages(new List<string> { L.T("sys.quickEmpty") }); return; }
        LoadFromData(sd);
    }

    private void SwitchScene(Node n)
    {
        if (_scene != null) { RemoveChild(_scene); _scene.QueueFree(); }
        _scene = n;
        AddChild(n);
    }
}
