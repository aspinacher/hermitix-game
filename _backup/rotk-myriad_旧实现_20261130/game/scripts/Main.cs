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
    public Font CnFont => FontResolver.Resolve("global")!;   // M1-F4：属性化走 FontResolver（三套字体+字号缩放）；兜底链保证非空
    private Node? _scene;

    public override void _Ready()
    {
        I = this;
        var bootArgs = OS.GetCmdlineUserArgs();
        GameLog.Init(bootArgs != null && System.Array.IndexOf(bootArgs, "--debug") >= 0);   // 常态日志（user://game.log）；--debug 追加 verbose
        Settings.Load();
        WindowModeService.Apply(Settings.WindowMode);   // 显示模式恢复（窗口/无边框/全屏；headless 下 no-op）
        FontLibrary.Load();   // M1-F2：三套 OFL 字体加载 + ThemeDB 全局应用
        L.Load();
        Db = Data.Load();
        GameLog.Log($"数据加载完成：chapters={Db.Chapters?.Count ?? -1} errors={Db.Errors?.Count ?? -1}");
        Ui = new UiLayer();
        AddChild(Ui);
        State = new GameState();
        var userArgs = OS.GetCmdlineUserArgs();
        if (userArgs != null && System.Array.IndexOf(userArgs, "--selftest") >= 0)
        {
            // 测试体异常必须显式退出：旧行为异常仅被 Godot 记录，主循环继续空转——headless 进程永不退出，
            // 外部观察即「假挂起」（本轮 ST-SC13 曾因此空转 10 分钟才定位到 NRE@SelfTest.cs）。
            try { SelfTest.Run(this); }
            catch (System.Exception ex)
            {
                GD.PrintErr("SELFTEST_EXCEPTION " + ex.GetType().Name + ": " + ex.Message);
                GetTree().Quit(1);
            }
            return;
        }
        foreach (var a in userArgs ?? System.Array.Empty<string>())
        {
            if (a.StartsWith("--shot="))
            {
                var parts = a.Substring(7).Split(',');
                ShotFlow(parts.Length > 0 ? parts[0] : "user://shot.png",
                         parts.Length > 1 ? parts[1] : null,
                         parts.Length > 2 && int.TryParse(parts[2], out var sx2) ? sx2 : 0,
                         parts.Length > 3 && int.TryParse(parts[3], out var sy2) ? sy2 : 0);   // TryParse：非数字参数不再 FormatException 崩（调试路径，P3）
                return;
            }
        }
        if (Db is { Errors.Count: > 0 }) { GameLog.Log("数据错误 " + Db.Errors.Count + " 条，进入错误展示"); ShowDataErrors(); return; }   // is 模式空引用防护（修 G3 遗留 CS8602，语义不变）
        DebugServer.Start();   // 本地调试 API（127.0.0.1:7777：按键注入/截屏/状态导出）
        GameLog.Log("进入标题画面");
        ShowTitle();
    }

    /// F11：窗口 → 无边框窗口 → 全屏 循环切换（即改即存）。
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey k && k.Pressed && !k.Echo && k.Keycode == Key.F11)
        {
            var next = WindowModeService.CycleNext();
            GameLog.Log("显示模式切换 -> " + next);
        }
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

    /// 自动视觉验收：新游戏→进指定地图→渲染2秒→viewport截图→退出
    /// 视口截图（null 安全）：headless dummy 渲染器无视口纹理，GetTexture() 返回 null →
    /// 旧代码直接 GetImage() NRE；异常冒泡出 async void 又吞掉后续 Quit() → 主循环空转「假挂起」。
    private Godot.Image? CaptureViewport()
    {
        // headless（dummy 渲染器）无视口纹理：GetTexture() 返回的 C# 包装非 null 但 native 为空，
        // GetImage() 会推引擎级 ERROR 且返回 null——统一早退，日志干净且语义明确。
        if (DisplayServer.GetName() == "headless")
        {
            GD.Print("[SHOT] headless 模式：跳过截图（渲染路径冒烟不产图）");
            return null;
        }
        try
        {
            var tex = GetViewport().GetTexture();
            return tex?.GetImage();
        }
        catch (System.Exception ex)
        {
            GD.PrintErr("[SHOT] capture failed: " + ex.GetType().Name + ": " + ex.Message);
            return null;
        }
    }

    private async void ShotFlow(string pngPath, string? mapId, int x, int y)
    {
        // async void 异常不会终止进程：内层任何未捕获异常都会跳过收尾 Quit() → headless 进程永久空转
        // （本轮 --shot 冒烟即因此空转 9 分钟才定位到 headless 取图 NRE）。异常必显式退出。
        try { await ShotFlowInner(pngPath, mapId, x, y); }
        catch (System.Exception ex)
        {
            GD.PrintErr("SHOTFLOW_EXCEPTION " + ex.GetType().Name + ": " + ex.Message);
            GetTree().Quit(1);
        }
    }

    private async System.Threading.Tasks.Task ShotFlowInner(string pngPath, string? mapId, int x, int y)
    {
        State.NewGame(Db);
        if (Db.Chapters != null && Db.Chapters.Count > 0) State.Flags.Add(Db.Chapters[0].StartFlag);
        // 预置测试便利：全 FLAG 解锁 + 少量资源，便于截取任意章节画面
        foreach (var f2 in new[] { "t_caocao_talk", "t_guanzhang", "t_jiling", "t_yuanyin", "t_yuanshu", "t_chezhou", "t_caocao_battle", "t_map", "ch1_end", "ch2_begin", "t_lingling", "t_guiyang", "t_wuling", "t_changsha", "ch5_end", "t_luofengpo", "t_zhangren1", "t_machao_join", "ch6_end" })
            State.Flags.Add(f2);
        State.Gold = 2000;
        if (mapId == "title" || string.IsNullOrEmpty(mapId)) { ShowTitle(); await ToSignal(GetTree().CreateTimer(2.0), "timeout"); var imgT = CaptureViewport(); if (imgT != null) { imgT.SavePng(pngPath); GD.Print("[SHOT] title saved " + pngPath); } await ToSignal(GetTree().CreateTimer(0.3), "timeout"); GetTree().Quit(); return; }
        if (mapId == "introseq")
        {
            // 序章三卡串联验收：--shot=<png>,introseq,<第几秒>,0（截第 N 秒画面，验证轮播推进）
            SwitchScene(new FcIntroSequence(() => { }));
            await ToSignal(GetTree().CreateTimer(x > 0 ? x : 2), "timeout");
            var imgS = CaptureViewport();
            if (imgS != null) { imgS.SavePng(pngPath); GD.Print("[SHOT] introseq saved " + pngPath); }
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            GetTree().Quit();
            return;
        }
        if (mapId.StartsWith("face"))
        {
            // FcFace 开场头像卡验收：--shot=<png>,face[:liuBei],0,0
            var fid = mapId.Contains(':') ? mapId.Substring(mapId.IndexOf(':') + 1) : "liuBei";
            SwitchScene(new FcIntroCard(fid, FcIntroCard.LinesFor(fid), FcIntroCard.PortraitLeftFor(fid)));
            await ToSignal(GetTree().CreateTimer(1.0), "timeout");
            var imgF = CaptureViewport();
            if (imgF != null) { imgF.SavePng(pngPath); GD.Print("[SHOT] face saved " + pngPath); }
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            GetTree().Quit();
            return;
        }
        if (mapId == "battle")
        {
            // P2 战斗画面验收：构造测试战（刘备军 vs 曹操军）→ BattleScene → 截图
            State.NewGame(Db);
            State.Flags.Add("ch1_begin");
            State.AddGeneral(Db, "liuBei"); State.AddGeneral(Db, "guanYu"); State.AddGeneral(Db, "zhangFei"); State.AddGeneral(Db, "zhaoYun");
            var info = new BattleInfo { Name = "测试·曹操军", CanFlee = true, Enemies = new List<string> { "caoCao", "zhangLiao", "xuChu" } };
            var bs = BattleSpec.FromInfo(Db, info);
            var sc = new BattleScene();
            sc.Setup(bs, _ => { });
            SwitchScene(sc);
            await ToSignal(GetTree().CreateTimer(0.15), "timeout");
            if (sc is BattleScene bsc) { bsc.DemoDamage(0, 268); bsc.DemoLunge(0); }
            await ToSignal(GetTree().CreateTimer(0.10), "timeout");
            if (sc is BattleScene bsc2) { bsc2.DemoPlayerDamage(1, 96); GD.Print("[DEMO] player dmg injected"); }
            await ToSignal(GetTree().CreateTimer(0.15), "timeout");
            var imgB = CaptureViewport();
            if (imgB != null) { imgB.SavePng(pngPath); GD.Print("[SHOT] battle saved " + pngPath); }
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            GetTree().Quit();
            return;
        }
        if (mapId == "fieldmenu")
        {
            // 字段菜单目验（天工阁入口）：--shot=<png>,fieldmenu,0,0
            EnterMap("xuzhou", 9, 12);
            await ToSignal(GetTree().CreateTimer(0.5), "timeout");
            OpenFieldMenu();
            await ToSignal(GetTree().CreateTimer(0.8), "timeout");
            var imgM = CaptureViewport();
            if (imgM != null) { imgM.SavePng(pngPath); GD.Print("[SHOT] fieldmenu saved " + pngPath); }
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            GetTree().Quit();
            return;
        }
        else EnterMap(mapId, x, y);
        GD.Print("[SHOTFLOW] mapId=" + mapId + " kids=" + GetChildren().Count);
        await ToSignal(GetTree().CreateTimer(1.0), "timeout");
        GD.Print("[SHOTFLOW] after1s kids=" + GetChildren().Count + " cur=" + (GetTree().CurrentScene?.Name ?? "null"));
        await ToSignal(GetTree().CreateTimer(2.0), "timeout");
        var img = CaptureViewport();
        if (img != null)
        {
            img.SavePng(pngPath);
            // 像素采样诊断：地板区/可疑深灰区/墙区
            var pts = new[] { (480, 120), (480, 300), (480, 420), (200, 150), (700, 620) };
            foreach (var (sx, sy) in pts)
            {
                var c = img.GetPixel(sx, sy);
                GD.Print($"[PIX] ({sx},{sy}) = R{c.R8} G{c.G8} B{c.B8}");
            }
            GD.Print("[SHOT] saved " + pngPath);
        }
        await ToSignal(GetTree().CreateTimer(0.3), "timeout");
        GetTree().Quit();
    }

        public void NewGame()
    {
        State.NewGame(Db);
        GameLog.Log($"新游戏：map={State.Map}({State.X},{State.Y}) party={State.Party.Count} flags={State.Flags.Count}");
        // 序章三卡（原版开场式样）：刘备→关羽→张飞轮播，完播进章节介绍
        SwitchScene(new FcIntroSequence(ShowChapterIntro));
    }

    private void ShowChapterIntro()
    {
        var lines = new List<string>();
        if (Db.Chapters.Count > 0)
        {
            lines.Add(L.T("sys.chapterHead", Db.Chapters[0].Title));
            lines.AddRange(Db.Chapters[0].Intro ?? new List<string>());
        }
        Ui.ShowMessages(lines, () => EnterMap(State.Map, State.X, State.Y));
    }

    public void EnterMap(string mapId, int x, int y)
    {
        var map = Db.GetMap(mapId);
        GameLog.Log($"EnterMap {mapId} ({x},{y}) 存在={map != null}");
        if (map == null) { Ui.ShowMessages(new List<string> { L.T("sys.mapMissing", mapId) }); return; }
        x = System.Math.Clamp(x, 0, map.W - 1);   // 坐标夹紧：越界进图坐标不再索引越界（阻挡校正由 MapScene.Setup 安全网完成）
        y = System.Math.Clamp(y, 0, map.H - 1);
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
        // 未知地图 id 存档先拒载（P2-22）：旧实现 FromSaveData 整体改写 State 之后才在 EnterMap 发现地图缺失
        // → 当前图场景与外来状态全 desync（相机跳到别图坐标/玩家出屏/HUD 显别图名/走动把别图坐标写进 State），
        // 手改档/旧档地图改名删除即可达，且无自动恢复路径。在此边界拦截：State 不被污染，仅提示。
        if (Db.GetMap(sd.Map) == null)
        {
            Ui.ShowMessages(new List<string> { L.T("sys.mapMissing", sd.Map) });
            return;
        }
        State.FromSaveData(Db, sd);
        // 空编队降级态提示（P3-17：全部 Party 元素损坏/被跳过时静默空队进图，战斗层才暴露）
        if (State.Party.Count == 0)
        {
            Ui.ShowMessages(new List<string> { L.T("sys.loadEmptyParty") }, () => EnterMap(State.Map, State.X, State.Y));
            return;
        }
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
                else EnterMap(State.Map, State.X, State.Y);
            }
            else if (info.StoryBattle)
            {
                // 剧情战（劣势战口径）：撤退/败北均推进剧情（t_caocao_battle CanFlee=true 设计语义）
                if (onWinCustom != null) onWinCustom(res);
                else EnterMap(State.Map, State.X, State.Y);
            }
            else if (res.Fled)
            {
                // 撤退成功提示已由引擎日志单次播报（BattleEngine.ChooseFlee Say(fleeOk)），此处不二次展示（P3b）
                EnterMap(State.Map, State.X, State.Y);
            }
            else HandleDefeat();
        });
        SwitchScene(scene);
    }

    public void HandleDefeat()
    {
        State.Gold /= 2;
        State.HealAll();
        bool hasTown = State.TownReturnMap.Length > 0;
        // 兜底：无城镇返回点（尚未进城）时回世界图出生区 (2,2)——原 "louSang" 无对应地图文件（#63 走查修复）
        string map = hasTown ? State.TownReturnMap : "world1";
        int tx = hasTown ? State.TownReturnX : 2;
        int ty = hasTown ? State.TownReturnY : 2;
        Ui.ShowMessages(new List<string> { L.T("sys.defeat") },
            () => EnterMap(map, tx, ty));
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
        if (sd == null)
        {
            bool exists = SaveLoad.Has(SaveLoad.QuickPath);
            Ui.ShowMessages(new List<string> { L.T(exists ? "sys.quickCorrupt" : "sys.quickEmpty") });
            return;
        }
        LoadFromData(sd);
    }

    public override void _Process(double delta) { DebugServer.Apply(); }   // 调试 API 主线程执行器

    private void SwitchScene(Node n)
    {
        GameLog.Log($"SwitchScene → {n.GetType().Name}");
        if (_scene != null)
        {
            if (GodotObject.IsInstanceValid(_scene)) { RemoveChild(_scene); _scene.QueueFree(); }   // 序章三卡等场景可能已自毁（ObjectDisposedException 防护）
            _scene = null;
        }
        _scene = n;
        AddChild(n);
    }
}
