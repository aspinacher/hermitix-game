using System.Collections.Generic;
using Godot;
using Tstd.Core;
using Tstd.Scenes;
using Tstd.Ui;
using Tstd.Systems;

namespace Tstd;

/// 根节点：装配 + 场景状态机（标题/地图/战斗）+ 全局服务。
public partial class Main : Node
{
    public static Main I = null!;
    public Data Db = null!;
    public GenManager Gen = null!;   // 生成系统（G2：装载 res://data/gen + 合并查表 + 秘境入口）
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
        VoiceService.Load();  // M3-F6：配音清单加载 + 已装风格目录扫描（配音与文本一起切换）
        L.Load();
        Db = Data.Load();
        GameLog.Log($"数据加载完成：chapters={Db.Chapters?.Count ?? -1} errors={Db.Errors?.Count ?? -1}");
        Gen = new GenManager();   // （恢复：并发编辑中此赋值行被覆盖丢失，L32 NRE 根因）
        // 素材库装载（采纳制）：user://gen 活库已立则以它为准（万相工坊增删即持久）；
        // 首次启动把 res://data/gen 种子收编入活库。删除 user://gen 目录即可重置回种子。
        if (FileAccess.FileExists("user://gen/characters_gen.json"))
        {
            Gen.LoadAll("user://gen");
            GD.Print("[GEN] 素材库=user://gen（工坊活库）");
        }
        else
        {
            Gen.LoadAll("res://data/gen");
            Gen.SaveAll("user://gen");
            GD.Print("[GEN] 素材库=res://data/gen 种子已采纳至 user://gen");
        }
        Gen.MergeToData(Db);                      // 生成将/装备/秘境并入查表
        foreach (var lg in GenRuntime.InjectRealmEntries(Db, Gen))   // 秘境入口（运行时注入·不动原版数据文件）
            GD.Print("[GEN] " + lg);
        foreach (var lg in GenRuntime.InjectTownEntries(Db, Gen))    // 城镇入口（G4：官府路牌·不动原版数据文件）
            GD.Print("[GEN] " + lg);
        GD.Print("[GEN] " + GenRuntime.InjectWorkshopNpc(Db));   // 天工阁掌柜（G3）
        Ui = new UiLayer();
        AddChild(Ui);
        State = new GameState();
        var userArgs = OS.GetCmdlineUserArgs();
        if (userArgs != null && System.Array.IndexOf(userArgs, "--selftest") >= 0) { SelfTest.Run(this); return; }
        foreach (var a in userArgs ?? System.Array.Empty<string>())
        {
            if (a.StartsWith("--shot="))
            {
                var parts = a.Substring(7).Split(',');
                ShotFlow(parts.Length > 0 ? parts[0] : "user://shot.png",
                         parts.Length > 1 ? parts[1] : null,
                         parts.Length > 2 ? int.Parse(parts[2]) : 0,
                         parts.Length > 3 ? int.Parse(parts[3]) : 0);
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
    private async void ShotFlow(string pngPath, string? mapId, int x, int y)
    {
        State.NewGame(Db);
        if (Db.Chapters != null && Db.Chapters.Count > 0) State.Flags.Add(Db.Chapters[0].StartFlag);
        // 预置测试便利：全 FLAG 解锁 + 少量资源，便于截取任意章节画面
        foreach (var f2 in new[] { "t_caocao_talk", "t_guanzhang", "t_jiling", "t_yuanyin", "t_yuanshu", "t_chezhou", "t_caocao_battle", "t_map", "ch1_end", "ch2_begin", "t_lingling", "t_guiyang", "t_wuling", "t_changsha", "ch5_end", "t_luofengpo", "t_zhangren1", "t_machao_join", "ch6_end" })
            State.Flags.Add(f2);
        State.Gold = 2000;
        if (mapId == "title" || string.IsNullOrEmpty(mapId)) { ShowTitle(); await ToSignal(GetTree().CreateTimer(2.0), "timeout"); var imgT = GetViewport().GetTexture().GetImage(); imgT.SavePng(pngPath); GD.Print("[SHOT] title saved " + pngPath); await ToSignal(GetTree().CreateTimer(0.3), "timeout"); GetTree().Quit(); return; }
        if (mapId == "introseq")
        {
            // 序章三卡串联验收：--shot=<png>,introseq,<第几秒>,0（截第 N 秒画面，验证轮播推进）
            SwitchScene(new FcIntroSequence(() => { }));
            await ToSignal(GetTree().CreateTimer(x > 0 ? x : 2), "timeout");
            var imgS = GetViewport().GetTexture().GetImage();
            imgS.SavePng(pngPath);
            GD.Print("[SHOT] introseq saved " + pngPath);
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
            var imgF = GetViewport().GetTexture().GetImage();
            imgF.SavePng(pngPath);
            GD.Print("[SHOT] face saved " + pngPath);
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
            var imgB = GetViewport().GetTexture().GetImage();
            imgB.SavePng(pngPath);
            GD.Print("[SHOT] battle saved " + pngPath);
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
            var imgM = GetViewport().GetTexture().GetImage();
            imgM.SavePng(pngPath);
            GD.Print("[SHOT] fieldmenu saved " + pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            GetTree().Quit();
            return;
        }
        if (mapId == "portraitgrid")
        {
            // 捏脸渲染器目验（F2·参数化角色生成）：--shot=<png>,portraitgrid,<布局0=名家种子 1=随机DNA>,0
            var prev = new Tstd.Scenes.FaceGenPreview();
            if (x > 0)
            {
                for (int i = 0; i < 6; i++)
                {
                    var fp = Tstd.Core.FaceParam.Random(1717 + i, "gen_face_" + i, "随机DNA·" + (i + 1));
                    prev.Add(fp, fp.Name);
                }
            }
            else
            {
                prev.Add(Tstd.Core.FaceParam.Seed("liuBei"), "刘备");
                prev.Add(Tstd.Core.FaceParam.Seed("guanYu"), "关羽");
                prev.Add(Tstd.Core.FaceParam.Seed("zhangFei"), "张飞");
                prev.Add(Tstd.Core.FaceParam.Seed("zhaoYun"), "赵云");
                prev.Add(Tstd.Core.FaceParam.Seed("zhuGeLiang"), "诸葛亮");
                prev.Add(Tstd.Core.FaceParam.Seed("huangZhong"), "黄忠");
            }
            AddChild(prev);
            await ToSignal(GetTree().CreateTimer(0.8), "timeout");
            var imgG = GetViewport().GetTexture().GetImage();
            imgG.SavePng(pngPath);
            GD.Print("[SHOT] facegen saved " + pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            GetTree().Quit();
            return;
        }
        if (mapId == "portraitmaker")
        {
            // 捏颜台 UI 目验（F3）：--shot=<png>,portraitmaker,<0=关羽 1=随机 2=张飞 3=载入菜单>,0
            if (x == 3)
            {
                // 载入菜单目验：先存一条演示配方，再开捏颜台并直接弹载入列表
                Tstd.Core.FaceLibrary.Save(Tstd.Core.FaceParam.Seed("zhaoYun"), "演示配方·赵云", "user://faces");
                var mk3 = new Tstd.Scenes.FcFaceCreator(Ui, Tstd.Core.FaceParam.Seed("guanYu"), () => { });
                Ui.Push(mk3);
                await ToSignal(GetTree().CreateTimer(0.4), "timeout");
                mk3.OpenLoad();
                await ToSignal(GetTree().CreateTimer(0.6), "timeout");
                var imgL = GetViewport().GetTexture().GetImage();
                imgL.SavePng(pngPath);
                GD.Print("[SHOT] portraitmaker(load) saved " + pngPath);
                await ToSignal(GetTree().CreateTimer(0.3), "timeout");
                GetTree().Quit();
                return;
            }
            var seedParam = x switch
            {
                1 => Tstd.Core.FaceParam.Random(1717, "random", "随机配方"),
                2 => Tstd.Core.FaceParam.Seed("zhangFei"),
                _ => Tstd.Core.FaceParam.Seed("guanYu"),
            };
            Ui.Push(new Tstd.Scenes.FcFaceCreator(Ui, seedParam, () => { }));
            await ToSignal(GetTree().CreateTimer(0.6), "timeout");
            var imgMk = GetViewport().GetTexture().GetImage();
            imgMk.SavePng(pngPath);
            GD.Print("[SHOT] portraitmaker saved " + pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            GetTree().Quit();
            return;
        }
        if (mapId == "assetedit")
        {
            // 素材编辑台目验（用户定调：编辑游戏素材数据）：--shot=<png>,assetedit,0,0
            // 取首个装备（空则先锻造一件 T3 武器），直接开字段编辑面板
            GenWorkshopUi.OpenEditDemo(this);
            await ToSignal(GetTree().CreateTimer(0.8), "timeout");
            var imgE = GetViewport().GetTexture().GetImage();
            imgE.SavePng(pngPath);
            GD.Print("[SHOT] assetedit saved " + pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            GetTree().Quit();
            return;
        }
        if (mapId == "mapedit")
        {
            // 地图编辑器目验（G4·逐格编辑）：--shot=<png>,mapedit,<0=秘窟布景 1=POI精修 2=遭遇精修 3=原版底稿>,0
            if (x == 3)
            {
                // 底稿仿绘目验：world1 深拷贝进编辑器（保存=另存为生成图·原版零改动）
                var src = Db.GetMap("world1");
                if (src == null) { GD.Print("[SHOT] world1 缺失"); GetTree().Quit(); return; }
                var dr = Tstd.Systems.MapEditOps.CloneFrom(src, "(draft)", src.Name);
                Ui.Push(new Tstd.Ui.MapEditorUi(this, Ui, dr, () => ShowTitle()));
                await ToSignal(GetTree().CreateTimer(1.0), "timeout");
                var imgD = GetViewport().GetTexture().GetImage();
                imgD.SavePng(pngPath);
                GD.Print("[SHOT] mapedit(draft) saved " + pngPath);
                await ToSignal(GetTree().CreateTimer(0.3), "timeout");
                GetTree().Quit();
                return;
            }
            // 确定性布景：24×16 空白秘境+两间房+走廊+灯+出口，然后开编辑器面板
            var mm = Tstd.Systems.MapEditOps.NewBlank(Gen.NextFreeMapId(), "试绘秘窟", 24, 16, false);
            for (int yy = 2; yy <= 5; yy++) for (int xx = 2; xx <= 8; xx++) Tstd.Systems.MapEditOps.Set(mm, xx, yy, '.');
            for (int yy = 2; yy <= 5; yy++) for (int xx = 10; xx <= 16; xx++) Tstd.Systems.MapEditOps.Set(mm, xx, yy, '.');
            for (int yy = 2; yy <= 5; yy++) Tstd.Systems.MapEditOps.Set(mm, 9, yy, '.');
            Tstd.Systems.MapEditOps.Set(mm, 5, 3, 'r');
            Tstd.Systems.MapEditOps.Set(mm, 12, 4, 'W');
            Tstd.Systems.MapEditOps.PlaceExit(mm, Db, 2, 2);
            Tstd.Systems.MapPoiOps.Place(mm, Db, Tstd.Systems.MapPoiOps.PoiKind.Npc, 4, 4, out _);
            Tstd.Systems.MapPoiOps.Place(mm, Db, Tstd.Systems.MapPoiOps.PoiKind.Chest, 7, 3, out _);
            Tstd.Systems.MapPoiOps.Place(mm, Db, Tstd.Systems.MapPoiOps.PoiKind.Battle, 12, 3, out _);
            Tstd.Systems.MapPoiOps.Place(mm, Db, Tstd.Systems.MapPoiOps.PoiKind.Notice, 15, 5, out _);
            Gen.Maps.Add(mm);
            Gen.MergeToData(Db);
            var mked = new Tstd.Ui.MapEditorUi(this, Ui, mm, () => ShowTitle());
            Ui.Push(mked);
            if (x == 1)   // x=1：附开 NPC 精修面板（POI 检查器目验）
            {
                var det = Tstd.Systems.MapPoiDetailOps.Get(mm, Db, 4, 4);
                if (det != null) Ui.Push(new Tstd.Ui.PoiEditUi(Ui, det.Value, () => { }));
            }
            if (x == 2)   // x=2：附开遭遇区精修面板（字符 '.' 已预配）
            {
                Tstd.Systems.MapEncounterOps.Upsert(mm, '.', "窟外游兵", new List<string> { "huangJinBing", "shanYu" }, 10, 30, 20);
                Ui.Push(new Tstd.Ui.EncounterEditUi(Ui, mm, '.', () => { }));
            }
            await ToSignal(GetTree().CreateTimer(1.0), "timeout");
            var imgMp = GetViewport().GetTexture().GetImage();
            imgMp.SavePng(pngPath);
            GD.Print("[SHOT] mapedit saved " + pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            GetTree().Quit();
            return;
        }
        if (mapId == "workshop")
        {
            // 天工阁 UI 目验：--shot=<png>,workshop,0,0
            GenWorkshopUi.Open(this);
            await ToSignal(GetTree().CreateTimer(1.0), "timeout");
            var imgW = GetViewport().GetTexture().GetImage();
            imgW.SavePng(pngPath);
            GD.Print("[SHOT] workshop saved " + pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            GetTree().Quit();
            return;
        }
        else EnterMap(mapId, x, y);
        GD.Print("[SHOTFLOW] mapId=" + mapId + " kids=" + GetChildren().Count);
        await ToSignal(GetTree().CreateTimer(1.0), "timeout");
        GD.Print("[SHOTFLOW] after1s kids=" + GetChildren().Count + " cur=" + (GetTree().CurrentScene?.Name ?? "null"));
        await ToSignal(GetTree().CreateTimer(2.0), "timeout");
        var img = GetViewport().GetTexture().GetImage();
        img.SavePng(pngPath);
        // 像素采样诊断：地板区/可疑深灰区/墙区
        var pts = new[] { (480, 120), (480, 300), (480, 420), (200, 150), (700, 620) };
        foreach (var (sx, sy) in pts)
        {
            var c = img.GetPixel(sx, sy);
            GD.Print($"[PIX] ({sx},{sy}) = R{c.R8} G{c.G8} B{c.B8}");
        }
        GD.Print("[SHOT] saved " + pngPath);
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
        var spec = BattleSpec.FromInfo(Db, info, State.PlayThrough);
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
        bool hasTown = State.TownReturnMap.Length > 0;
        // 兜底：无城镇返回点（尚未进城）时回世界图出生区 (2,2)——原 "louSang" 无对应地图文件（#63 走查修复）
        string map = hasTown ? State.TownReturnMap : "world1";
        int tx = hasTown ? State.TownReturnX : 2;
        int ty = hasTown ? State.TownReturnY : 2;
        Ui.ShowMessages(new List<string> { L.T("sys.defeat") },
            () => EnterMap(map, tx, ty));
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
