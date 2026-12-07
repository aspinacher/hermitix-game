using System;
using System.Collections.Generic;
using Godot;
using Wanxiang.Core;
using Wanxiang.Scenes;
using Wanxiang.Ui;
using FileAccess = Godot.FileAccess;

namespace Wanxiang;

/// <summary>
/// 根节点：装配全局服务 + 场景状态机（标题/地图/战斗）。
/// 一周目复刻唯一目标：Q 版风格忠实还原 FC《吞食天地2 诸葛孔明传》核心内容/流程/表现。
/// </summary>
public partial class Main : Node
{
    public static Main I = null!;

    /// <summary>
    /// CL-126：批量截图（单次启动，禁每视点重启从 title 重走——用户 4 次批评的根因修复）。
    /// 语法：--shots=name:map:x,y;name:map:x,y;...
    /// 复用 ShotFlowInner 全分支（title/record*/introseq*/地图），batch=true 时各视点完成不退出。
    /// </summary>
    private async void ShotBatch(string spec)
    {
        try
        {
            foreach (var item in spec.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var f = item.Split(':');
                if (f.Length < 2) continue;
                var name = f[0];
                var mapId = f[1];
                int x = f.Length >= 3 && int.TryParse(f[2], out var xi) ? xi : -1;
                float y = f.Length >= 4 && float.TryParse(f[3], out var yf) ? yf : -1f;
                var png = "user://shot_" + name + ".png";
                // 复用单视点全流程（title/record*/introseq*/地图全覆盖），batch=true 使各视点结束不退出进程
                await ShotFlowInner(png, mapId, x, y, 0, batch: true);
                GD.Print("SHOTBATCH_OK " + name);
            }
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr("SHOTBATCH_EXCEPTION " + ex.GetType().Name + ": " + ex.Message);
            GetTree().Quit(1);
        }
    }

/// <summary>shot 验收模式（--shot 入口置 true）：冻结记录码 ▶ 闪烁相位，保证含 blink 的视点跨运行确定
    /// （CL-45：record_slot 曾因场景切换时序抖动使 _t 跨越 blink 半周期 → --ref/--check 两次相位翻转 FAIL 9%）。</summary>
    public bool ShotMode { get; set; }

    /// <summary>标题版式方案覆盖（CL-47：--title-scheme=1..3 用户参数，截图对比用；null=走 rules.json title.layout.scheme）。</summary>
    public int? TitleScheme { get; set; }
    public Data Db = null!;
    public GameState State = null!;
    public UiStack Ui = null!;
    private Node? _scene;

    /// <summary>文字速度倍率（记录码界面「快/中/慢」：0.5 / 1 / 1.8）。</summary>
    public float TextSpeedScale { get; set; } = 1f;

    public override void _Ready()
    {
        I = this;
        var args = OS.GetCmdlineUserArgs();
        bool debug = args != null && Array.IndexOf(args, "--debug") >= 0;
        // CL-47：--title-scheme=N（1..3）用户参数覆盖标题版式（三方案截图对比）；非法值忽略走 rules 缺省
        foreach (var a in args ?? Array.Empty<string>())
            if (a.StartsWith("--title-scheme=") && int.TryParse(a.Substring(15), out var ts) && ts is >= 1 and <= 3)
                TitleScheme = ts;
        Settings.Load();
        Assets.Load();      // CL-24/29：素材注册表先行（manifest + characters/npc_roles/tiles/palette），启动即校验
        Assets.ReportMissing();   // CL-29：贴图缺失清单打印（不静默、不以代码自绘替代）
        Rules.Load();       // CL-30：规则表（data/rules.json：价格/节奏/上限/公式除数/开局设置）
        T2.Init();
        RecordCodeGrid.Init();   // CL-42：记录码阶梯网格字表（千字文前 86 字，错误进 RecordCodeGrid.Errors 门禁可见）
        Db = Data.Load();
        // CL-53：--smoke 发版链冒烟（用户参数，`--` 后）。启动链跑完后自检全部错误清单并退出，
        // 导出 exe 亦可执行（`exe --headless -- --smoke`），rc=0=数据/素材链在 .pck 内完整可用。
        if (args != null && Array.IndexOf(args, "--smoke") >= 0)
        {
            var errs = new List<string>();
            foreach (var e in Assets.Errors) errs.Add("assets:" + e);
            foreach (var e in Rules.Errors) errs.Add("rules:" + e);
            foreach (var e in RecordCodeGrid.Errors) errs.Add("record_code:" + e);
            foreach (var e in Db.Errors) errs.Add("data:" + e);
            if (T2.MissingCount > 0) errs.Add($"text:缺失键 {T2.MissingCount}");
            GD.Print($"SMOKE_SUMMARY maps={Db.Maps.Count} generals={Db.Generals.Count} items={Db.Items.Count} "
                     + $"tactics={Db.Tactics.Count} formations={Db.Formations.Count} monsters={Db.Monsters.Count} "
                     + $"chapters={Db.Chapters.Count} recordChars={RecordCodeGrid.Chars.Count} "
                     + $"textKeys={T2.Keys.Count} artReport={Assets.Missing.Count}");
            if (errs.Count > 0)
            {
                foreach (var e in errs) GD.PrintErr("SMOKE_FAIL " + e);
                GetTree().Quit(1);
                return;
            }
            GD.Print("SMOKE_OK");
            GetTree().Quit(0);
            return;
        }
        Ui = new UiStack();
        AddChild(Ui);
        State = new GameState();
        if (args != null && Array.IndexOf(args, "--selftest") >= 0)
        {
            try { SelfTest.Run(this); }
            catch (Exception ex)
            {
                GD.PrintErr("SELFTEST_EXCEPTION " + ex.GetType().Name + ": " + ex.Message);
                GetTree().Quit(1);
            }
            return;
        }
        foreach (var a in args ?? Array.Empty<string>())
        {
            if (a.StartsWith("--shots="))
            {
                ShotMode = true;
                ShotBatch(a.Substring(8));
                return;
            }
            if (a.StartsWith("--shot="))
            {
                ShotMode = true;                                  // CL-45：shot 验收模式冻结 blink 相位
                var p = a.Substring(7).Split(',');
                ShotFlow(p.Length > 0 ? p[0] : "user://shot.png",
                         p.Length > 1 ? p[1] : null,
                         p.Length > 2 && int.TryParse(p[2], out var sx) ? sx : -1,
                         // CL-42-R4：第 4 参改浮点（宝剑滚转相位秒，edge-on 在半秒处）
                         p.Length > 3 && float.TryParse(p[3], System.Globalization.NumberStyles.Float,
                             System.Globalization.CultureInfo.InvariantCulture, out var sy) ? sy : -1f,
                         p.Length > 4 && int.TryParse(p[4], out var sh) ? sh : 0);
                return;
            }
        }
        DebugServer.Start();
        ShowTitle();
    }

    public override void _Process(double delta) => DebugServer.Apply();

    // ===== 场景状态机 =====

    public void ShowTitle() => SwitchScene(new TitleScene());

    /// <summary>标题按 START → 登记记录/记录码（原作无主菜单，记录码即进度载体）。</summary>
    public void ShowRecordCode() => SwitchScene(new RecordCodeScene());

    /// <summary>记录码录毕 → 序章剧情 → 徐州城宫殿开局（原作实证链路）。</summary>
    public void NewGame()
    {
        State.NewGame(Db);
        SwitchScene(new IntroSequence(() => EnterMap(State.Map, State.X, State.Y)));
    }

    public void EnterMap(string mapId, int x, int y)
    {
        var map = Db.GetMap(mapId);
        if (map == null) { Ui.ShowMessages(new List<string> { T2.T("map.noPass", mapId) }); return; }
        // CL-30/31：落点解析（-1→本图 spawn、越界钳入）走 MapDef.ResolveLanding 唯一实现
        (x, y) = map.ResolveLanding(x, y);
        State.Map = mapId; State.X = x; State.Y = y;
        if (!map.IsWorld)
        {
            if (!State.VisitedTowns.Contains(mapId)) State.VisitedTowns.Add(mapId);
            State.TownReturnMap = mapId; State.TownReturnX = x; State.TownReturnY = y;
        }
        if (!State.ShownTownNames.Contains(mapId))
        {
            State.ShownTownNames.Add(mapId);
            Ui.ShowMessages(new List<string> { T2.T("map.enterTown", map.Name) }, () => SwitchScene(new MapScene()));
        }
        else SwitchScene(new MapScene());
    }

    public void StartBattle(BattleInfo info, Action<BattleResult>? onEnd = null)
    {
        var sc = new BattleScene();
        sc.Setup(BattleSpec.FromInfo(Db, info), res =>
        {
            if (res.Win) { if (onEnd != null) onEnd(res); else EnterMap(State.Map, State.X, State.Y); }
            else if (res.Fled) { EnterMap(State.Map, State.X, State.Y); }
            else HandleDefeat(info.StoryDefeat ? info.StoryDefeatTextKey : null);   // CL-69 剧情战
        });
        SwitchScene(sc);
    }

    public void HandleDefeat(string? storyDefeatKey = null)
    {
        if (storyDefeatKey != null)
        {
            // CL-69 剧情战撤退：战败不 game over——部队撤回上州，剧情继续（曹操大军原型）
            State.HealAll();
            string smap = State.TownReturnMap.Length > 0 ? State.TownReturnMap : Rules.DefeatFallbackMap;
            Ui.ShowMessages(new List<string> { T2.T(storyDefeatKey) }, () =>
            {
                if (State.TownReturnMap.Length > 0) EnterMap(smap, State.TownReturnX, State.TownReturnY);
                else EnterMap(smap, Db.GetMap(smap)?.Spawn?.X ?? 0, Db.GetMap(smap)?.Spawn?.Y ?? 0);
            });
            return;
        }
        State.Gold /= Rules.DefeatGoldDivisor;   // CL-30：败走金币除数 rules.defeat.goldDivisor
        State.HealAll();
        string map = State.TownReturnMap.Length > 0 ? State.TownReturnMap : Rules.DefeatFallbackMap;
        int tx, ty;
        if (State.TownReturnMap.Length > 0) { tx = State.TownReturnX; ty = State.TownReturnY; }
        else
        {
            // CL-30：从未进过镇的败走兜底 = 默认图出生点（spawn 配置驱动，替换旧写死 (2,2)）
            var sp = Db.GetMap(map)?.Spawn;
            tx = sp?.X ?? 0; ty = sp?.Y ?? 0;
        }
        Ui.ShowMessages(new List<string> { T2.T("defeat.msg") }, () => EnterMap(map, tx, ty));
    }

    /// <summary>读取存档（民居设施写入的 user://save.json）。无档/损坏返回 false。</summary>
    public bool LoadSaved()
    {
        const string path = "user://save.json";
        if (!FileAccess.FileExists(path))
        {
            Ui.ShowMessages(new List<string> { T2.T("save.none") });
            return false;
        }
        try
        {
            using var f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            var json = f?.GetAsText() ?? "";
            var st = GameState.Deserialize(Db, json);
            if (st == null || Db.GetMap(st.Map) == null)
            {
                Ui.ShowMessages(new List<string> { T2.T("save.broken") });
                return false;
            }
            State = st;
            EnterMap(st.Map, st.X, st.Y);
            return true;
        }
        catch (Exception ex)
        {
            Ui.ShowMessages(new List<string> { T2.T("save.fail", ex.Message) });
            return false;
        }
    }

    /// <summary>写入存档（原子写）。</summary>
    public void SaveGame()
    {
        Core.SaveLoad.WriteTextAtomic("user://save.json", State.Serialize());
    }

    private void SwitchScene(Node n)
    {
        if (_scene != null)
        {
            if (GodotObject.IsInstanceValid(_scene)) { RemoveChild(_scene); _scene.QueueFree(); }
            _scene = null;
        }
        _scene = n;
        AddChild(n);
    }

    // ===== 自动视觉验收：--shot=<png>[,<mapId>[,<x>,<y>]] =====
    private async void ShotFlow(string pngPath, string? mapId, int x, float y, int holdMs = 0)
    {
        try { await ShotFlowInner(pngPath, mapId, x, y, holdMs); }
        catch (Exception ex)
        {
            GD.PrintErr("SHOTFLOW_EXCEPTION " + ex.GetType().Name + ": " + ex.Message);
            GetTree().Quit(1);
        }
    }

    private async System.Threading.Tasks.Task ShotFlowInner(string pngPath, string? mapId, int x, float y, int holdMs = 0, bool batch = false)
    {
        State.NewGame(Db);
        if (mapId == "title" || string.IsNullOrEmpty(mapId))
        {
            ShowTitle();
            if (y > 0 && _scene is Wanxiang.Scenes.TitleScene ts) ts.ShotTime = y;   // CL-42-R4：y=宝剑动画相位秒
            await ToSignal(GetTree().CreateTimer(0.5), "timeout");
            SaveShot(pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            if (!batch) GetTree().Quit();
            return;
        }
        if (mapId == "record_entry")
        {
            // 「▶登记记录」首帧（2026-12-02 文字溢出修复的回归视点）
            ShowRecordCode();
            await ToSignal(GetTree().CreateTimer(0.6), "timeout");
            // CL-42：holdMs=截图前额外等待（闪烁态对拍用：blink 半周期≈267ms，hold 0=亮相/250=暗相）
            if (holdMs > 0) await ToSignal(GetTree().CreateTimer(holdMs / 1000f), "timeout");
            SaveShot(pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            if (!batch) GetTree().Quit();
            return;
        }
        if (mapId != null && mapId.StartsWith("battle"))
        {
            // CL-139 战斗画面验收视点：验证说明书 p19③「战斗中的武将头像会显示」
            // 语法 --shot=<png>,battle:<enemy1>,<enemy2>
            var parts = mapId.Split(new[] { ':' }, 2);
            var enemies = new List<string>();
            if (parts.Length > 1)
                foreach (var e in parts[1].Split(','))
                    if (e.Length > 0) enemies.Add(e);
            if (enemies.Count == 0) enemies.Add("jiLing");
            State.NewGame(Db);
            StartBattle(new BattleInfo { Name = "验收战", CanFlee = false, Enemies = enemies });
            await ToSignal(GetTree().CreateTimer(0.8), "timeout");
            // CL-140：推进开场消息到指令阶段，才能看到名牌/血条/指令窗（此前只截到开场消息）
            // CL-141：推进到指令窗真正弹出为止（原先固定次数，开场消息多时截不到指令阶段）
            int maxPress = mapId.EndsWith(":cmd") ? 12 : 8;
            for (int i = 0; i < maxPress; i++)
            {
                Wanxiang.Core.Input.InjectPress(GAct.Confirm);
                await ToSignal(GetTree().CreateTimer(0.25), "timeout");
                if (mapId.EndsWith(":cmd") && Main.I.Ui.IsBlocked == false && _scene is Wanxiang.Scenes.BattleScene bs && bs.IsAwaitingCommand) break;
            }
            SaveShot(pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            if (!batch) GetTree().Quit();
            return;
        }
        if (mapId == "record_slot")
        {
            // 「登记哪个记录」帧（同源缺陷的回归视点）
            ShowRecordCode();
            await ToSignal(GetTree().CreateTimer(0.6), "timeout");
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // 「▶登记记录」→「登记哪个记录」
            await ToSignal(GetTree().CreateTimer(0.4), "timeout");
            SaveShot(pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            if (!batch) GetTree().Quit();
            return;
        }
        if (mapId == "record")
        {
            ShowRecordCode();
            await ToSignal(GetTree().CreateTimer(0.6), "timeout");
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // 「▶登记记录」→「登记哪个记录」
            await ToSignal(GetTree().CreateTimer(0.4), "timeout");
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // → 记录码录入界面
            await ToSignal(GetTree().CreateTimer(1.2), "timeout");
            SaveShot(pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            if (!batch) GetTree().Quit();
            return;
        }
        if (mapId == "record_full")                                 // CL-45：满码态回归视点（字坐线下划线槽）
        {
            ShowRecordCode();
            await ToSignal(GetTree().CreateTimer(0.6), "timeout");
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // →「登记哪个记录」
            await ToSignal(GetTree().CreateTimer(0.4), "timeout");
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // → 记录码录入界面
            await ToSignal(GetTree().CreateTimer(0.8), "timeout");
            for (int k = 0; k < 4; k++)                             // 从初始格 (0,0) 起：Right→Confirm 取 row0 col0-3
            {
                if (k > 0) Wanxiang.Core.Input.InjectPress(GAct.Right);
                Wanxiang.Core.Input.InjectPress(GAct.Confirm);
                await ToSignal(GetTree().CreateTimer(0.25), "timeout");
            }
            SaveShot(pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            if (!batch) GetTree().Quit();
            return;
        }
        // CL-42-R2：introseq<N> = 翻到序章第 N 页截图（验证插图资产在引擎内的实际呈现）
        var pg = System.Text.RegularExpressions.Regex.Match(mapId ?? "", "^introseq(\\d+)$");
        if (pg.Success)
        {
            int page = int.Parse(pg.Groups[1].Value);
            var seq = new IntroSequence(() => { });
            SwitchScene(seq);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");     // CL-62-C：场景装配一帧即跳页
            seq.JumpTo(page);                                          // 精准跳页：不逐页打字机推进（21s→0.5s）
            await ToSignal(GetTree().CreateTimer(0.2), "timeout");
            SaveShot(pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            if (!batch) GetTree().Quit();
            return;
        }
        if (mapId == "introseq")
        {
            SwitchScene(new IntroSequence(() => { }));
            await ToSignal(GetTree().CreateTimer(x > 0 ? x : 2), "timeout");
            SaveShot(pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            if (!batch) GetTree().Quit();
            return;
        }
        if (mapId == "chain")
        {
            // 全链走查（第一章入口可玩性回归）：标题→登记记录→槽位→码录入 0146→START→管理菜单
            // →从哪个记录开始→速度→序章 21 页→徐州城宫殿。逐步落截图供人工核对。
            ShowTitle();
            await ToSignal(GetTree().CreateTimer(0.8), "timeout");
            SaveShot(ChainShot(pngPath, "01_title"));
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // 标题 → 登记记录
            await ToSignal(GetTree().CreateTimer(0.6), "timeout");
            SaveShot(ChainShot(pngPath, "02_register"));
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // → 登记哪个记录
            await ToSignal(GetTree().CreateTimer(0.6), "timeout");
            SaveShot(ChainShot(pngPath, "03_slot"));
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // → 记录码录入
            await ToSignal(GetTree().CreateTimer(0.5), "timeout");
            SaveShot(ChainShot(pngPath, "04_codeentry"));
            // 实录码 0146：格位 0/1/4/6（行 0 宽 10，均可直达；码位=格位数字）
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // 格位 0 → 首位 0
            await ToSignal(GetTree().CreateTimer(0.25), "timeout");
            Wanxiang.Core.Input.InjectPress(GAct.Right);
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // 格位 1 → 次位 1
            await ToSignal(GetTree().CreateTimer(0.25), "timeout");
            for (int i = 0; i < 3; i++) Wanxiang.Core.Input.InjectPress(GAct.Right);
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // 格位 4 → 第三位 4
            await ToSignal(GetTree().CreateTimer(0.25), "timeout");
            for (int i = 0; i < 2; i++) Wanxiang.Core.Input.InjectPress(GAct.Right);
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // 格位 6 → 第四位 6
            await ToSignal(GetTree().CreateTimer(0.4), "timeout");
            SaveShot(ChainShot(pngPath, "05_code_full"));
            Wanxiang.Core.Input.InjectPress(GAct.Menu);             // START → 记录管理菜单
            await ToSignal(GetTree().CreateTimer(0.6), "timeout");
            SaveShot(ChainShot(pngPath, "06_menu"));
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // 开始游戏 → 从哪个记录开始
            await ToSignal(GetTree().CreateTimer(0.6), "timeout");
            SaveShot(ChainShot(pngPath, "07_whichstart"));
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // → 速度（默认中）
            await ToSignal(GetTree().CreateTimer(0.6), "timeout");
            SaveShot(ChainShot(pngPath, "08_speed"));
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);          // → NewGame → 序章剧情
            await ToSignal(GetTree().CreateTimer(2.0), "timeout");
            SaveShot(ChainShot(pngPath, "09_intro"));
            // 序章 21 页：打字 ~42 字/秒；每 1.6s 补确认（推进 ▼ 等待页与已打完页）
            for (int i = 0; i < 36; i++)
            {
                Wanxiang.Core.Input.InjectPress(GAct.Confirm);
                await ToSignal(GetTree().CreateTimer(1.6), "timeout");
            }
            // 序章末页 → 徐州宫殿：「来到了X。」消息窗 → 确认进图
            for (int i = 0; i < 3; i++)
            {
                Wanxiang.Core.Input.InjectPress(GAct.Confirm);
                await ToSignal(GetTree().CreateTimer(0.5), "timeout");
            }
            await ToSignal(GetTree().CreateTimer(1.2), "timeout");
            SaveShot(ChainShot(pngPath, "10_palace"));
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            if (!batch) GetTree().Quit();
            return;
        }
        if (mapId == "battle")
        {
            State.NewGame(Db);
            StartBattle(new BattleInfo { Name = "遭遇战", CanFlee = true, Enemies = new List<string> { "shanZei", "huangJinZei" } });
            // 注入确认键推进战斗播报，直至玩家指令窗出现（x>0=确认次数；缺省 14=足以自然打完回图）
            for (int i = 0; i < (x > 0 ? x : 14); i++)
            {
                Wanxiang.Core.Input.InjectPress(GAct.Confirm);
                await ToSignal(GetTree().CreateTimer(0.35), "timeout");
            }
            await ToSignal(GetTree().CreateTimer(0.6), "timeout");
            SaveShot(pngPath);
            await ToSignal(GetTree().CreateTimer(0.3), "timeout");
            if (!batch) GetTree().Quit();
            return;
        }
        EnterMap(mapId!, x, (int)y);   // CL-42-R4：y 浮点相位参仅 title 用；地图坐标取整
        await ToSignal(GetTree().CreateTimer(0.6), "timeout");
        for (int i = 0; i < 3; i++)   // 注入确认键跳过「来到了X。」窗并进入地图
        {
            Wanxiang.Core.Input.InjectPress(GAct.Confirm);
            await ToSignal(GetTree().CreateTimer(0.4), "timeout");
        }
        await ToSignal(GetTree().CreateTimer(1.0), "timeout");
        SaveShot(pngPath);
        await ToSignal(GetTree().CreateTimer(0.3), "timeout");
        if (!batch) GetTree().Quit();
    }

    /// <summary>chain 走查的分步截图路径：<去扩展名>_<tag>.png。</summary>
    private static string ChainShot(string basePath, string tag)
    {
        int dot = basePath.LastIndexOf('.');
        string stem = dot > 0 ? basePath[..dot] : basePath;
        return stem + "_" + tag + ".png";
    }

    private void SaveShot(string path)
    {
        if (DisplayServer.GetName() == "headless") return;   // headless 无渲染纹理
        try
        {
            var img = GetViewport().GetTexture()?.GetImage();
            img?.SavePng(path);
            GD.Print("[SHOT] saved " + path);
        }
        catch (Exception ex) { GD.PrintErr("[SHOT] " + ex.Message); }
    }
}