using System;
using System.Collections.Generic;
using Godot;
using System.Linq;
using Tstd.Core;
using Tstd.Ui;

namespace Tstd.Scenes;

/// 瓦片地图引擎（2.5D 伪立体）：场景风格调色 + 立体墙面 + 角色画风立绘 + Y 排序；
/// 行走/碰撞/出口/触发器(含固定战)/NPC/遇敌/兵粮。
public partial class MapScene : Node2D
{
    private const int Tile = 24;

    private MapDef _map = null!;
    private int _px, _py;
    private Vector2 _drawPos;
    private bool _moving;
    private float _moveT;
    private Vector2 _from, _to;
    private int _faceX = 1, _faceY = 0;
    private bool _exitLock;
    private readonly Dictionary<string, NpcDef> _npcs = new();

    // ===== 按需重绘脏区跟踪（P0-1）=====
    // 旧行为：_Process 每帧 QueueRedraw() → 世界图 40×28=1120 格×多 Draw 调用每帧全量重绘，
    // 而构图要素实际变化率极低（水波帧 400ms/行走 bob 130ms/其余由游戏状态驱动）。
    // 新行为：只在下列 dirty 源变化的帧重绘——移动插值中（每帧）、水波帧切换（仅含水格图）、
    // 玩家格/世界坐标、旗标数（触发器感叹号显隐）、金/队伍数（HUD）、
    // 输入绑定版本、文本表版本、全局字体引用（设置内改动后 HUD 提示即时刷新）。
    private bool _hasWater;
    private int _lastWaterFrame = -1;
    private int _lastPx = int.MinValue, _lastPy = int.MinValue;
    private int _lastStX = int.MinValue, _lastStY = int.MinValue;
    private int _lastFlagCount = -1;
    private int _lastGold = int.MinValue;
    private int _lastPartyCount = -1;
    private int _trainingUses;   // 训练所付费练兵次数（B1 拆壳：原 Ach.Stats["trained"] 计数随成就系统移除，递价改会话内计数）
    private int _lastBindVersion = -1;
    private int _lastTextVersion = -1;
    private Font? _lastFont;
    private int _lastFaceX, _lastFaceY;   // 朝向 dirty 源：撞墙/NPC 前 _Process 已改 _faceX/_faceY 但早退——漏记则画面面朝旧方向直到下次无关 dirty（P1）

    public void Setup(MapDef map, int x, int y)
    {
        _map = map;
        // NPC 占位表先行填充（P2-20）：Blocked/NearestWalkable 都要读 _npcs——旧顺序「先校正后填表」有两方向缺陷：
        // ① 新图 NPC 格落点进字典前不挡 → 玩家与 NPC 叠层出生（EnterMap 每次新建场景，此路径生产可达）；
        // ② 同一实例再次 Setup 他图时旧图 NPC 字典残留 → 落点恰为旧图 NPC 格被误判阻挡 → 静默挪到别的格。
        _npcs.Clear();
        foreach (var n in map.Npcs) _npcs[n.X + "," + n.Y] = n;
        // 落点安全网：越界/被阻挡的进图坐标自动就近校正（神行符旧坐标口径、越界存档、脏 Warp 的落点不再全封锁卡死，P0）
        if (!InBounds(x, y) || Blocked(x, y)) (x, y) = NearestWalkable(x, y);
        // 校正值回写 State（P2-6）：Origin() 相机读 st.X/Y——旧实现只改局部 _px/_py，
        // 未校正值仍留在 State 里 → 首帧相机对准错误格，玩家首步移动后相机跳动一格。
        var stW = Main.I.State;
        stW.X = x; stW.Y = y;
        _px = x; _py = y;
        _drawPos = TileTopLeft(x, y);
        _exitLock = IsExitTile(x, y);
        // P0-1 按需重绘：水格扫描（决定是否轮询水波帧）+ dirty 基线快照
        _hasWater = false;
        foreach (var row in _map.Tiles)
            if (!string.IsNullOrEmpty(row) && row.Contains('w')) { _hasWater = true; break; }
        SnapshotBaseline();
    }

    /// 基线快照：Setup 时定格当前全部 dirty 源值——进树首帧由引擎自动重绘，之后仅变化触发。
    private void SnapshotBaseline()
    {
        var st = Main.I.State;
        _lastPx = _px; _lastPy = _py;
        _lastStX = st.X; _lastStY = st.Y;
        _lastFlagCount = st.Flags.Count;
        _lastGold = st.Gold;
        _lastPartyCount = st.Party.Count;
        _lastWaterFrame = (int)(Time.GetTicksMsec() / 400) % 2;   // 与 _Draw 水波帧公式一致
        _lastBindVersion = GameInput.BindVersion;
        _lastTextVersion = L.Version;
        _lastFont = Main.I.CnFont;
        _lastFaceX = _faceX; _lastFaceY = _faceY;
    }

    private const float WorldTile = 36f;   // 星露谷比例（16px 源 ×2.25 视觉）
    private const float TownTile = 64f;    // 城内近景（16px 源 ×4）：建筑/人物细节放大，摄像机跟随 [城内呈现方案 v1.0]

    /// 当前格像素：世界图 36px 摄像机跟随；城内图 64px 近景 + 摄像机跟随（小于视口自动居中，不再整城一屏）
    private float CurTile()
    {
        if (_map == null) return WorldTile;
        return _map.IsWorld ? WorldTile : TownTile;
    }

    /// 绘制原点：地图小于视口→居中；大于视口→摄像机跟随玩家（夹紧到地图边界）。
    /// 世界图视口 960×720；城内图绘制区受顶部 HUD(40px) 与底部状态带(36px) 挤压为 960×644、y 基准 40。
    /// [城内呈现方案 v1.0：docs/05-方案/城内呈现与人物落点方案.md]
    private Vector2 Origin()
    {
        float t = CurTile();
        bool world = _map.IsWorld;
        float vw = 960f, vh = world ? 720f : 644f, yBase = world ? 0f : 40f;
        float mw = _map.W * t, mh = _map.H * t;
        var st = Main.I.State;
        float px = (st.X + 0.5f) * t, py = (st.Y + 0.5f) * t;
        float ox = mw <= vw ? (vw - mw) / 2f : -System.Math.Clamp(px - vw / 2f, 0f, mw - vw);
        float oy = yBase + (mh <= vh ? (vh - mh) / 2f : -System.Math.Clamp(py - vh / 2f, 0f, mh - vh));
        return new Vector2(ox, oy);
    }

    /// 玩家插值用「格局部像素」（不含 origin）：绘制时统一 origin + _drawPos。
    /// 此前 TileTopLeft 内嵌 origin 再被外层二次相加——城内居中小偏移难以察觉，
    /// 摄像机跟随（origin 为负且随 st.X/Y 变化）下会放大成整屏错位/到站回跳，故改为局部坐标。
    private Vector2 TileTopLeft(int x, int y) => new(x * CurTile(), y * CurTile());

    private bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < _map.W && y < _map.H;

    private bool Blocked(int x, int y)
    {
        if (!InBounds(x, y)) return true;
        char c = _map.Tiles[y][x];
        if (_map.IsWorld ? (c == 'm' || c == 'w') : (c == '#' || c == 'W' || "TCKBXZGYLSsPpVvHhRr".IndexOf(c) >= 0)) return true;
        if (_npcs.ContainsKey(x + "," + y)) return true;
        return false;
    }

    private bool IsExitTile(int x, int y) => _map.Exits.Exists(e => e.X == x && e.Y == y);

    /// <summary>就近可走格（BFS 全图扫描）：进图落点校正用——越界/阻挡/占位坐标不再导致全封锁软锁。</summary>
    private (int X, int Y) NearestWalkable(int x, int y)
    {
        int cx = System.Math.Clamp(x, 0, _map.W - 1), cy = System.Math.Clamp(y, 0, _map.H - 1);
        if (!Blocked(cx, cy)) return (cx, cy);
        var seen = new HashSet<string> { cx + "," + cy };
        var q = new Queue<(int X, int Y)>();
        q.Enqueue((cx, cy));
        int[] dx = { 0, 0, 1, -1 }, dy = { 1, -1, 0, 0 };
        while (q.Count > 0)
        {
            var (qx, qy) = q.Dequeue();
            for (int i = 0; i < 4; i++)
            {
                int nx = qx + dx[i], ny = qy + dy[i];
                if (!InBounds(nx, ny)) continue;
                if (!seen.Add(nx + "," + ny)) continue;
                if (!Blocked(nx, ny)) return (nx, ny);
                q.Enqueue((nx, ny));
            }
        }
        return (cx, cy);   // 全图不可走（理论上不可达）：保持夹紧坐标
    }

    private ExitDef? _pendingWarp;   // 触发器结算后的待执行传送（TriggerDef.Warp，#63 走查修复）

    public override void _Ready()
    {
        QueueRedraw();   // P0-1：进树首帧必定绘制一次（按需重绘模式下不等状态变化）
    }

    public override void _Process(double delta)
    {
        RequestRedrawIfDirty();   // P0-1：按需重绘，替代无条件每帧全图重绘
        if (Main.I.Ui.IsBlocked) return;

        if (_pendingWarp != null)   // 触发器结算完成（消息队列清空）后执行跨图传送
        {
            var w = _pendingWarp; _pendingWarp = null;
            Main.I.EnterMap(w.ToMap, w.ToX, w.ToY);
            return;
        }

        if (_moving)
        {
            _moveT += (float)delta / 0.13f;
            if (_moveT >= 1f)
            {
                _moving = false;
                _drawPos = _to;
                OnArrive();
            }
            else _drawPos = _from.Lerp(_to, _moveT);
            return;
        }

        if (GameInput.JustPressed(GAct.Menu)) { Main.I.OpenFieldMenu(); return; }
        if (GameInput.JustPressed(GAct.QuickSave)) { Main.I.QuickSave(); return; }
        if (GameInput.JustPressed(GAct.QuickLoad)) { Main.I.QuickLoad(); return; }
        if (GameInput.JustPressed(GAct.Confirm)) { Interact(); return; }

        var (dx, dy) = GameInput.DirHeld();
        if (dx == 0 && dy == 0) return;
        _faceX = dx; _faceY = dy;
        int nx = _px + dx, ny = _py + dy;
        if (Blocked(nx, ny)) return;
        _moving = true;
        _moveT = 0f;
        _from = TileTopLeft(_px, _py);
        _px = nx; _py = ny;
        _to = TileTopLeft(nx, ny);
    }

    /// 按需重绘判定（P0-1）：O(1) 标量/引用比对，任一 dirty 源变化才 QueueRedraw。
    /// 每帧轮询成本 = 十余次标量比对 + 两次字典查 + 一次字体解析，远低于一次全图 _Draw。
    private void RequestRedrawIfDirty()
    {
        bool dirty = false;

        if (_moving) dirty = true;   // 插值 + 行走 bob 帧：移动中每帧连续变化

        if (_hasWater)
        {
            int wf = (int)(Time.GetTicksMsec() / 400) % 2;   // 与 _Draw 水波帧公式一致
            if (wf != _lastWaterFrame) { _lastWaterFrame = wf; dirty = true; }
        }

        var st = Main.I.State;
        if (_lastPx != _px || _lastPy != _py) { _lastPx = _px; _lastPy = _py; dirty = true; }
        if (_lastStX != st.X || _lastStY != st.Y) { _lastStX = st.X; _lastStY = st.Y; dirty = true; }
        if (_lastFlagCount != st.Flags.Count) { _lastFlagCount = st.Flags.Count; dirty = true; }
        if (_lastGold != st.Gold) { _lastGold = st.Gold; dirty = true; }
        if (_lastPartyCount != st.Party.Count) { _lastPartyCount = st.Party.Count; dirty = true; }
        if (_lastBindVersion != GameInput.BindVersion) { _lastBindVersion = GameInput.BindVersion; dirty = true; }
        if (_lastTextVersion != L.Version) { _lastTextVersion = L.Version; dirty = true; }
        var font = Main.I.CnFont;
        if (!ReferenceEquals(_lastFont, font)) { _lastFont = font; dirty = true; }
        if (_lastFaceX != _faceX || _lastFaceY != _faceY) { _lastFaceX = _faceX; _lastFaceY = _faceY; dirty = true; }   // 朝向变化（含撞墙转身）

        if (dirty) QueueRedraw();
    }

    private void OnArrive()
    {
        var st = Main.I.State;
        st.X = _px; st.Y = _py;
        char c = _map.Tiles[_py][_px];

        if (!_exitLock)
        {
            var exit = _map.Exits.Find(e => e.X == _px && e.Y == _py);
            if (exit != null) { Main.I.EnterMap(exit.ToMap, exit.ToX, exit.ToY); return; }
        }
        if (!IsExitTile(_px, _py)) _exitLock = false;

        if (_map.IsWorld)
        {
            // 吞2 已废除兵粮系统 [docs/03 §3]
        }

        var trig = _map.Triggers.Find(t => t.X == _px && t.Y == _py && !st.HasFlag(t.Flag)
            && (t.NeedFlag == null || st.HasFlag(t.NeedFlag)));
        if (trig != null) { RunTrigger(trig); return; }

        if (_map.IsWorld)
        {
            // 原版遇敌链：每步按遭遇率判定（B1 拆壳：周目遭遇宽限 encounterGraceSteps 已移除）
            foreach (var enc in _map.Encounters)
            {
                if (!enc.Chars.Contains(c.ToString())) continue;
                if (Formulas.NextDouble(0, 100) < enc.Rate)
                {
                    Main.I.Ui.ShowMessages(new List<string> { L.T("map.encounter", enc.Name) });
                    Main.I.StartBattle(new BattleInfo { Name = enc.Name, Enemies = enc.Enemies, CanFlee = true });
                    break;
                }
            }
        }
    }

    private void RunTrigger(TriggerDef t)
    {
        var st = Main.I.State;
        void RunPlain()
        {
            Main.I.Ui.ShowMessages(t.Before, () =>
            {
                void Settle()
                {
                    // 多旗标链先写（{cycle} 占位展开），再写单旗标——
                    // 顺序保证「通关判定」读得到 pt{cycle}_flag_ng。
                    if (t.SetFlags != null)
                        foreach (var f in t.SetFlags) st.AddFlag(f);
                    ApplyGains(st, t.JoinIds, t.GiveGold, t.GiveProvisions, t.GiveItems, t.SetFlag, t.LeaveIds);
                    _pendingWarp = t.Warp;   // 结算完成后传送（Warp 支持激活）
                    if (!string.IsNullOrEmpty(t.PartyMode))
                    {
                        if (t.PartyMode.StartsWith("single:")) st.EnterSoloLine(t.PartyMode.Substring(7));
                        else if (t.PartyMode == "restore") st.ExitSoloLine();
                    }
                    Main.I.Ui.ShowMessages(GainMessages(t.JoinIds, t.GiveGold, t.GiveProvisions, t.GiveItems),
                        () => Main.I.Ui.ShowMessages(t.After));
                }
                // 剧情选项分支：选中 → 应用选项 → 再结算触发器本体
                if (t.Choices != null && t.Choices.Count > 0)
                    ShowChoices(st, t.Choices, t.ChoiceTitle, Settle, Settle);   // 触发器取消=剧情继续结算（与旧 onCancel ?? then 语义一致，防止取消卡死剧情）
                else
                    Settle();
            });
        }
        if (t.Battle != null)
        {
            Main.I.Ui.ShowMessages(t.Before, () =>
            {
                Main.I.StartBattle(t.Battle, res =>
                {
                    void Settle()
                    {
                        if (t.SetFlags != null)
                            foreach (var f in t.SetFlags) st.AddFlag(f);
                        ApplyGains(st, t.JoinIds, t.GiveGold, t.GiveProvisions, t.GiveItems, t.SetFlag, t.LeaveIds);   // 战斗分支补 LeaveIds（失散/被斩离队，#63 走查修复）
                        if (!string.IsNullOrEmpty(t.PartyMode))   // 战斗分支补 PartyMode（单人线进入/restore，动态走查 B1）
                        {
                            if (t.PartyMode.StartsWith("single:")) st.EnterSoloLine(t.PartyMode.Substring(7));
                            else if (t.PartyMode == "restore") st.ExitSoloLine();
                        }
                        var msgs = new List<string>(GainMessages(t.JoinIds, t.GiveGold, t.GiveProvisions, t.GiveItems));
                        // 战后回图（P0-1）：固定战的回图责任在本分支——Main.StartBattle 仅在无 onWinCustom 时回图，
                        // 旧实现只把 Warp 写进战斗期间已被 SwitchScene 释放的旧 MapScene._pendingWarp（静默丢失），
                        // 消息排空后 BattleScene._Process 每帧再入 Finish() 复演结算并困死画面。
                        // Warp 优先（副本入口等），否则回触发格所在图（旗标已写 → 不会立即重触发）。
                        var warp = t.Warp;
                        Main.I.Ui.ShowMessages(msgs, () => Main.I.Ui.ShowMessages(t.After, () =>
                            Main.I.EnterMap(warp != null ? warp.ToMap : st.Map,
                                            warp != null ? warp.ToX : st.X,
                                            warp != null ? warp.ToY : st.Y)));
                    }
                    if (t.Choices != null && t.Choices.Count > 0)
                        ShowChoices(st, t.Choices, t.ChoiceTitle, Settle, Settle);   // 同普通触发器分支：取消=继续结算（战后回图/奖励发放）
                    else
                        Settle();
                });
            });
        }
        else RunPlain();
    }

    private void Interact()
    {
        int tx = _px + _faceX, ty = _py + _faceY;
        if (_npcs.TryGetValue(tx + "," + ty, out var npc)) RunNpc(npc);
    }

    private void RunNpc(NpcDef n)
    {
        // 门控前置（P3-15）：RequiresFlag 未达成一律 notNow——旧实现设施 role 早退先于门控，
        // 「未解锁的设施 NPC」会被直接放开（现状数据无此组合，防御性校正）。
        var st0 = Main.I.State;
        if (n.RequiresFlag != null && !st0.HasFlag(n.RequiresFlag))
        {
            Main.I.Ui.ShowMessages(new List<string> { L.T("npc.notNow") });
            return;
        }
        if (n.Role == "training") { TrainingDialog(); return; }
        if (n.Role == "shop") { Overlays.OpenShop(Main.I, "weapon"); return; }        // 武器店：武器/防具
        if (n.Role == "itemShop") { Overlays.OpenShop(Main.I, "item"); return; }      // 道具店：消耗品/饰品
        if (n.Role == "inn") { Overlays.OpenInn(Main.I); return; }
        if (n.Role == "depot") { Overlays.OpenDepot(Main.I); return; }
        var st = Main.I.State;
        // 副本入口 NPC：结算全落定后传送（#71 数据域审计补修——NpcDef.Warp 曾未建模被 JSON 静默丢弃，
        // cave1「幽冥入口」/jingzhou「关羽英灵」两处副本永久锁死）。入口语义=传送门：首次结算与
        // 已读 DialogAfter 两条闭合路径都进图（出洞后可再进）。Data.Validate 已加落点合法性拦截。
        System.Action enterWarp = () =>
        {
            if (n.Warp == null) return;
            Main.I.EnterMap(n.Warp.ToMap, n.Warp.ToX, n.Warp.ToY);
        };
        // pending 口径统一走 HasFlag（{cycle} 展开；MapScene 旧用裸 Contains，与 AddFlag/HasFlag 三处不一致——P2-9）
        bool pending = n.SetFlag != null && !st.HasFlag(n.SetFlag);
        var lines = pending ? n.Dialog : (n.DialogAfter != null ? n.DialogAfter : n.Dialog);
        var shown = new List<string>(lines);
        // palace 等剧情 NPC 与 plain 同走对白：不再追加 menu.p4 开发占位文案（P2-11：4 个 palace NPC 对玩家曝光「P4 实装」）
        Main.I.Ui.ShowMessages(shown, () =>
        {
            // 剧情选项分支：条件不足的选项置灰但仍可见（「限定可错过」需让玩家看得见错过的是什么）
            if (n.Choices != null && n.Choices.Count > 0)
            {
                if (!pending) { enterWarp(); return; }   // 已结算的 NPC 不再重放选项：防重选刷奖励/剧透「已错过」（P1-4）；入口 NPC 仍放行
                ShowChoices(st, n.Choices, n.ChoiceTitle, () =>
                {
                    ApplyGains(st, n.JoinIds, n.GiveGold, n.GiveProvisions, n.GiveItems, n.SetFlag, n.LeaveIds);
                    var msgs = new List<string>(GainMessages(n.JoinIds, n.GiveGold, n.GiveProvisions, n.GiveItems));
                    Main.I.Ui.ShowMessages(msgs, () =>
                    {
                        if (n.DialogAfter != null) Main.I.Ui.ShowMessages(n.DialogAfter, enterWarp); else enterWarp();
                    });
                }, onCancel: null);   // NPC 选项取消=本次不选：NPC 保持 pending，下次交谈仍可抉择（旧实现取消即写 SetFlag 标记完成，与「限定可错过」耦合）
                return;
            }
            if (!pending) { enterWarp(); return; }
            ApplyGains(st, n.JoinIds, n.GiveGold, n.GiveProvisions, n.GiveItems, n.SetFlag, n.LeaveIds);
            var msgs = new List<string>(GainMessages(n.JoinIds, n.GiveGold, n.GiveProvisions, n.GiveItems));
            Main.I.Ui.ShowMessages(msgs, () =>
            {
                if (n.DialogAfter != null) Main.I.Ui.ShowMessages(n.DialogAfter, enterWarp); else enterWarp();
            });
        });
    }

/// <summary>弹出剧情选项并处理选中。
/// 条件不足的选项仍列出但标注「已错过」，选中时提示并重新弹出（保留可见性，不静默消失）。
/// onCancel：取消回调——触发器传 then（剧情继续），NPC 传 null（不选、不标记完成）。</summary>
private void ShowChoices(GameState st, List<ChoiceDef> choices, string? title, Action then, Action? onCancel = null)
{
    var opts = new List<string>();
    var usable = new List<bool>();
    foreach (var ch in choices)
    {
        bool ok = st.ChoiceAvailable(ch);
        usable.Add(ok);
        opts.Add(ok ? ch.Text : ch.Text + "　" + L.T("story.locked"));
    }
    // 面板宽度按最长选项自适应（P3-16b：15 字选项 + 已错过后缀 19 字符 ≈ 361px 超出旧固定 380-48=332px 可视区）
    int longest = 0;
    foreach (var o in opts) longest = System.Math.Max(longest, o.Length);
    float w = System.Math.Clamp(64f + longest * 19f, 380f, 920f);
    // 右缘钳制（P1-4）：jizhou 18 字选项 + 已错过后缀 = 24 字 → w=520，pos.X=520 时右缘 1040 超出 960 视口被裁；
    // 保持竖向 pos.Y 不变，宽面板向左让位（右缘始终留 8px 边）。
    float px = System.Math.Min(520f, 960f - w - 8f);
    // 面板高 = MenuPanel 行几何（行距 36）且 14 行封顶（UiLayer MaxRows 同口径）——旧 52+38n：
    // ① 行距系数 38 ≠ MenuPanel 实际 36，每行多 2px 背景冗余；
    // ② 无 14 行封顶：n>14 时滚动窗口只显示 14 行而面板仍按 n 行分配高度（底部死区），
    //    n≥12 时面板底缘 250+52+38n 冲出 720 视口（n=20 → 250+812=1062，红条实证）。
    float ph = 52 + 36 * System.Math.Min(choices.Count, 14);
    // 竖向钳制（与右缘钳制同一思路）：高面板向视口内让位、底缘留 8px（现有数据 n≤3 → ph=160 → py 仍为 250，零回归）
    float py = System.Math.Min(250f, 720f - ph - 8f);
    Main.I.Ui.ShowMenu(title ?? L.T("story.choice"), opts, i =>
    {
        if (!usable[i])
        {
            Main.I.Ui.ShowMessages(new List<string> { L.T("story.locked") },
                () => ShowChoices(st, choices, title, then, onCancel));
            return;
        }
        ApplyChoice(st, choices[i], then);
    },
    onCancel,   // null=仅关面板不结算（NPC 不选）；触发器调用点显式传 then（剧情继续）
    pos: new Vector2(px, py), size: new Vector2(w, ph));
}

    /// <summary>应用选项结果：写旗标 / 记仁善 / 给奖励 / 显示后续叙述。</summary>
    private void ApplyChoice(GameState st, ChoiceDef ch, Action then)
    {
        if (!string.IsNullOrEmpty(ch.SetFlag)) st.AddFlag(ch.SetFlag);
        if (ch.Mercy) st.AddMercyFlag();
        if (ch.GiveGold != 0) st.Gold = System.Math.Max(0, st.Gold + ch.GiveGold);   // 支持负数花费（仁善选项 -300 等，#63 走查修复）
        if (ch.GiveItems != null && ch.GiveItems.Count > 0)
            ApplyGains(st, null, 0, 0, ch.GiveItems, null, null);
        var note = ch.Note ?? new List<string>();
        Main.I.Ui.ShowMessages(note, then);
    }

    /// 是否存在可练兵成员（行军+预备有未达 MaxLevel 者）[第 5 轮打磨：训练所满级前置判定，纯函数可测]。
    public static bool AnyTrainable(GameState st) =>
        st.Party.Concat(st.Reserve).Any(g => g.Level < GameState.MaxLevel);

    /// <summary>训练所 [吞2]：付费练兵，全军升一级；价格随次数递增。</summary>
    private void TrainingDialog()
    {
        var st = Main.I.State;
        int uses = _trainingUses;
        int price = 300 + 200 * uses;
        // 第 5 轮打磨：无可练成员前置（与 Facilities.OpenTraining 的 training.full 同口径）——
        // 终局全员满级时旧实现照扣 300+200n 金却零效果（升级循环全 continue、training.done 照弹）
        if (!AnyTrainable(st))
        {
            Main.I.Ui.ShowMessages(new List<string> { L.T("training.full", GameState.MaxLevel) });
            return;
        }
        Main.I.Ui.ShowMenu(L.T("training.offer", price),
            new List<string> { L.T("surrender.accept"), L.T("surrender.refuse") },
            j =>
            {
                if (j != 0) return;
                if (st.Gold < price) { Main.I.Ui.ShowMessages(new List<string> { L.T("training.noGold", price) }); return; }
                st.Gold -= price;
                _trainingUses++;
                foreach (var g in st.Party.Concat(st.Reserve))
                {
                    if (g.Level >= GameState.MaxLevel) continue;
                    g.Level++;
                    g.Hp = g.MaxHp;   // E-HP：升级回复至复利上限（原作行为，与 GainPartyExp 同口径；GrowHp 线性表已弃用）
                }
                Main.I.State.AutoAppointStrategist();
                Main.I.State.RecomputeSp();
                Main.I.State.SpPool = Main.I.State.SpMax;
                Main.I.Ui.ShowMessages(new List<string> { L.T("training.done") });
            },
            () => { },
            pos: new Vector2(240, 300), size: new Vector2(480, 150));
    }

    /// <summary>物品条目解析（"itemId:count"）：ApplyGains 与 GainMessages 同源——
    /// 旧两处各解析一遍且口径不一：非正计数/不可解析时 ApplyGains 回落 1 入包，
    /// GainMessages 却显示原串（"x:0" 消息说 0 个、实际入包 1；"x:-5" 说 -5、实际 1），
    /// 显示与实际分裂（第 22 轮修）。</summary>
    private static (string Id, int Count) ParseItemEntry(string s)
    {
        var p = (s ?? "").Split(':');
        int n = p.Length > 1 && int.TryParse(p[1], out var v) && v > 0 ? v : 1;   // 非正/不可解析计数回落 1（AddItem 侧另有防御）
        return (p.Length > 0 ? p[0] : "", n);
    }

    private static void ApplyGains(GameState st, List<string>? joinIds, int gold, int provisions, List<string>? items, string? setFlag, List<string>? leaveIds = null)
    {
        if (joinIds != null)
            foreach (var id in joinIds)
                if (!st.HasGeneral(id)) st.AddGeneral(Main.I.Db, id);
        if (gold != 0) st.Gold = Math.Max(0, st.Gold + gold);
        if (provisions > 0) st.Provisions += provisions;
        if (items != null)
            foreach (var s in items)
            {
                if (string.IsNullOrEmpty(s)) continue;
                var (id, n) = ParseItemEntry(s);
                if (!string.IsNullOrEmpty(id)) st.AddItem(id, n);
            }
        if (leaveIds != null)
            foreach (var id in leaveIds)
            {
                var g = st.Party.FirstOrDefault(x => x.Id == id) ?? st.Reserve.FirstOrDefault(x => x.Id == id);
                if (g == null) continue;
                if (st.Party.Any(x => x.Id == id) && st.Party.Count <= 1) continue;   // 行军编队保底留 1 人：跳过该 id 继续处理其余 leaveIds（P1b，否则战斗层空 party 越界；第 22 轮 break→continue——旧 break 会放弃后续 id 的离队结算）
                if (g.Weapon.Length > 0) st.AddItem(g.Weapon, 1);   // 装备自动转交 [吞2]
                if (g.Armor.Length > 0) st.AddItem(g.Armor, 1);
                if (g.Mount.Length > 0) st.AddItem(g.Mount, 1);   // 坐骑同回包（防稀有坐骑蒸发，#63）
                if (g.Accessory.Length > 0) st.AddItem(g.Accessory, 1);   // 饰品同回包（E5）
                st.Party.RemoveAll(x => x.Id == id);
                st.Reserve.RemoveAll(x => x.Id == id);
            }
        if (leaveIds != null && !string.IsNullOrEmpty(st.StrategistId) && leaveIds.Contains(st.StrategistId))
            st.AutoAppointStrategist();   // 离队者是军师 → 重任命 + SP 重算（P2c，防 StrategistId 悬空）
        if (setFlag != null) st.ApplyStoryFlag(setFlag, Main.I.Db);   // 章末旗标→自动解锁下一章（章节推进链）
        // B1 拆壳：通关「多周目 New Game+」选项随一周目复刻裁决移除（GameState.StartNewPlayThrough 已删）
    }

    private static List<string> GainMessages(List<string>? joinIds, int gold, int provisions, List<string>? items)
    {
        var msgs = new List<string>();
        if (joinIds != null)
            foreach (var id in joinIds)
            {
                var g = Main.I.Db.GetGeneral(id);
                if (g != null) msgs.Add(L.T("gain.join", g.Name));
            }
        if (gold > 0) msgs.Add(L.T("gain.gold", gold));
        if (provisions > 0) msgs.Add(L.T("gain.provisions", provisions));
        if (items != null)
            foreach (var s in items)
            {
                var (id, n) = ParseItemEntry(s);
                var it = Main.I.Db.GetItem(id);
                string tail = n != 1 ? L.T("gain.itemCount", n.ToString()) : "";   // 计数按实际入包数显示（第 22 轮修：旧按原始串，"x:0" 显示 0 实际入包 1）
                msgs.Add(L.T("gain.item", it?.Name ?? id, tail));
            }
        return msgs;
    }

    // ===== 地图绘制 =====

    public override void _Draw()
    {
        if (_map == null) return;
        var st = Main.I.State;
        var origin = Origin();
        int frame = (int)(Time.GetTicksMsec() / 400) % 2;   // 水/动画帧
        for (int y = 0; y < _map.H && y < _map.Tiles.Count; y++)
        {
            string row = _map.Tiles[y];
            for (int x = 0; x < _map.W && x < row.Length; x++)
            {
                char ch = row[x];
                var cell = origin + new Vector2(x * CurTile(), y * CurTile());
                var rect = new Rect2(cell, new Vector2(CurTile(), CurTile()));
                switch (ch)
                {
                    case '.': FcTile.Floor(this, rect, CurTile()); break;
                    case '#': FcTile.Wall(this, rect, CurTile()); break;
                    case 'D': FcTile.Door(this, rect, CurTile()); break;
                    case 'W': FcTile.Well(this, rect, CurTile()); break;
                    case ',': FcHd.GrassHd(this, rect, CurTile(), x, y); break;
                    case '/': FcTile.Road(this, rect, CurTile(), x, y); break;
                    case 'm': FcTile.Mountain(this, rect, CurTile()); break;
                    case 'f': FcTile.Forest(this, rect, CurTile()); break;
                    case 'w': FcHd.WaterHd(this, rect, CurTile(), frame + x + y, x, y); break;
                    case 'b': FcTile.Road(this, rect, CurTile(), x, y); break;   // 桥=石板路
                    case 'T': FcFurniture.Draw(this, rect.Position, CurTile() * 0.9f / 16f, "t"); break;
                    case 'C': FcFurniture.Draw(this, rect.Position, CurTile() * 0.9f / 16f, "c"); break;
                    case 'K': FcFurniture.Draw(this, rect.Position, CurTile() * 0.9f / 16f, "k"); break;
                    case 'B': FcFurniture.Draw(this, rect.Position, CurTile() * 0.9f / 16f, "b"); break;
                    case 'X': FcFurniture.Draw(this, rect.Position, CurTile() * 0.9f / 16f, "x"); break;
                    case 'Z': FcFurniture.Draw(this, rect.Position, CurTile() * 0.9f / 16f, "z"); break;
                    case 'G': FcFurniture.Draw(this, rect.Position, CurTile() * 0.9f / 16f, "w"); break;
                    case 'Y': FcFurniture.Draw(this, rect.Position, CurTile() * 0.9f / 16f, "y"); break;
                    case 'L': FcFurniture.Draw(this, rect.Position, CurTile() * 0.9f / 16f, "l"); break;
                    case 'S': FcHd.StoneWall(this, rect, CurTile()); break;
                    case 'p': FcHd.PalaceRoof(this, rect, CurTile()); break;
                    case 'v': FcHd.PalaceWall(this, rect, CurTile()); break;
                    case 's': FcHd.Shop(this, rect, CurTile(), L.T("map.shopSign")); break;
                    case 'h': FcHd.Tree(this, rect, CurTile()); break;
                    case 'r': FcHd.Lamp(this, rect, CurTile()); break;
                    default:  FcTile.Grass(this, rect, CurTile(), x, y); break; // T/C 城郭在出口层有名称标识
                }
            }
            // 本行的 NPC（Y 排序：随行绘制）
            try { foreach (var n in _map.Npcs)
            {
                if (n.Y != y) continue;
                DrawCharacter(origin + new Vector2(n.X * CurTile(), n.Y * CurTile()), false, n.Name, n.Role);
            } } catch (System.Exception ex) { GD.PrintErr("[DRAW_NPC_ERR] row " + y + ": " + ex.Message); }
        }

        // 城镇/关隘名称
        foreach (var e in _map.Exits)
        {
            var target = Main.I.Db.GetMap(e.ToMap);
            if (target == null) continue;
            DrawString(Main.I.CnFont, origin + new Vector2(e.X * CurTile() - 6, e.Y * CurTile() + CurTile() + 14),
                target.Name, HorizontalAlignment.Left, -1, 13, UiKit.Accent);
        }

        // 未完成触发器
        foreach (var t in _map.Triggers)
        {
            if (st.HasFlag(t.Flag)) continue;
            DrawString(Main.I.CnFont, origin + new Vector2(t.X * CurTile() + 8, t.Y * CurTile() + CurTile() - 6),
                "!", HorizontalAlignment.Left, -1, 18, new Color(1f, 0.3f, 0.25f));
        }

        // 玩家（最后绘制，确保在最上层）
        DrawCharacter(origin + _drawPos, true, "");

        // 城内遮幅带：摄像机跟随下地图会探入上下 HUD 带（世界图全屏无带、依赖窗口边缘裁剪），
        // 用与窗口底色一致的遮幅恢复干净带面，避免按键提示/标题压在地图上
        if (!_map.IsWorld)
        {
            var band = new Color(0.302f, 0.302f, 0.302f);   // #4D4D4D
            DrawRect(new Rect2(0, 0, 960, 40), band);
            DrawRect(new Rect2(0, 684, 960, 36), band);
        }

        // HUD
        DrawString(Main.I.CnFont, new Vector2(12, 24),
            _map.Name + (_map.IsWorld ? L.T("map.worldSuffix") : ""),
            HorizontalAlignment.Left, -1, 15, UiKit.Accent);
        DrawString(Main.I.CnFont, new Vector2(12, 708),
            L.T("map.hud2", st.Gold, st.Party.Count, L.T("act.menu"), GameInput.Describe(GAct.Menu)),
            HorizontalAlignment.Left, -1, 14, UiKit.TextDim);
        DrawString(Main.I.CnFont, new Vector2(12, 688),
            L.T("map.hudKeys", L.T("menu.keyConfirm"), GameInput.Describe(GAct.Confirm), L.T("menu.keyCancel"), GameInput.Describe(GAct.Cancel), GameInput.Describe(GAct.Menu)),
            HorizontalAlignment.Left, -1, 12, UiKit.TextDim);
    }

    /// 角色立绘：落影 + 身体/头部 + 描边（B1 拆壳：伪 2.5D 画风参数与成就光环随 EnvStyles/ArtStyles/外观体系移除）。
    private void DrawCharacter(Vector2 cell, bool isPlayer, string name, string role = "")
    {
        // 落影
        drawShadow(cell + new Vector2(CurTile() / 2f, CurTile() - 4), 0.35f);

        // 精美像素小人：按身份选调色板（主公/武将/军师/百姓/敌兵），行走帧随移动
        int frame = isPlayer && _moving ? ((int)(Time.GetTicksMsec() / 130) % 2) : 0;   // 行走帧只随玩家移动：旧实现 NPC 复用 _moving → 玩家走路时全场 NPC 同步踏步（P3）
        int facing = _faceY < 0 ? 1 : _faceX < 0 ? 2 : _faceX > 0 ? 3 : 0;
        if (!isPlayer) facing = 0;   // NPC 面向镜头
        // FC 原版比例：角色≈1.5 格高（16x24 sprite，2026-11-21 ROM 实测校正，撤回星露谷 1.9）
        float vt = CurTile() * 1.5f;
        var vcell = cell + new Vector2((CurTile() - vt) / 2f, CurTile() - vt);
        if (isPlayer)
        {
            FcChar.Draw(this, vcell, vt, facing, frame, FcChar.Lord());
        }
        else
        {
            // NPC 职业造型差异化（铁匠/药师/老板娘/训练师/军师/文人/百姓）
            FcJob.Draw(this, vcell, vt / 16f, FcJob.JobKey(role), frame);   // FcJob=16 逻辑格坐标系，u=vt/16（修复：此前误传 vt 致 NPC 本体 8 倍超大画飞——核验 V5 根因）
        }

        // 辨识度：NPC 头顶名牌（白字+深色偏移描边）
        if (!isPlayer && !string.IsNullOrEmpty(name))
        {
            var np = new Vector2(vcell.X + vt * 0.5f, vcell.Y - vt * 0.06f);
            int sz = Mathf.Max(11, (int)(vt * 0.10f));
            foreach (var off in new[] { new Vector2(-1.5f, -1.5f), new Vector2(1.5f, -1.5f), new Vector2(-1.5f, 1.5f), new Vector2(1.5f, 1.5f) })
                DrawString(Main.I.CnFont, np + off, name, HorizontalAlignment.Center, -1, sz, new Color(0.08f, 0.07f, 0.06f));
            DrawString(Main.I.CnFont, np, name, HorizontalAlignment.Center, -1, sz, new Color(1f, 0.98f, 0.92f));
        }
    }

    private void drawShadow(Vector2 p, float alpha)
    {
        DrawSetTransform(p, 0f, new Vector2(1f, 0.38f));
        DrawCircle(Vector2.Zero, CurTile()*0.17f, new Color(0f, 0f, 0f, alpha));
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
