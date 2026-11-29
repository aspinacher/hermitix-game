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
    private int _encGrace;
    private int _encGraceMax = 3;   // 遇敌宽限步数基准值（周目规则 encounterGraceSteps）
    private readonly Dictionary<string, NpcDef> _npcs = new();

    // ===== 按需重绘脏区跟踪（P0-1）=====
    // 旧行为：_Process 每帧 QueueRedraw() → 世界图 40×28=1120 格×多 Draw 调用每帧全量重绘，
    // 而构图要素实际变化率极低（水波帧 400ms/行走 bob 130ms/其余由游戏状态驱动）。
    // 新行为：只在下列 dirty 源变化的帧重绘——移动插值中（每帧）、水波帧切换（仅含水格图）、
    // 玩家格/世界坐标、旗标数（触发器感叹号显隐）、金/队伍数/周目（HUD）、成就光环（玩家光环）、
    // 输入绑定版本、文本表版本、全局字体引用（设置内改动后 HUD 提示即时刷新）。
    private bool _hasWater;
    private int _lastWaterFrame = -1;
    private int _lastPx = int.MinValue, _lastPy = int.MinValue;
    private int _lastStX = int.MinValue, _lastStY = int.MinValue;
    private int _lastFlagCount = -1;
    private int _lastGold = int.MinValue;
    private int _lastPartyCount = -1;
    private int _lastPlayThrough = int.MinValue;
    private string _lastAura = "";
    private int _lastBindVersion = -1;
    private int _lastTextVersion = -1;
    private Font? _lastFont;

    public void Setup(MapDef map, int x, int y)
    {
        _map = map;
        _px = x; _py = y;
        _drawPos = TileTopLeft(x, y);
        _npcs.Clear();
        foreach (var n in map.Npcs) _npcs[n.X + "," + n.Y] = n;
        _exitLock = IsExitTile(x, y);
        SpawnWanderer(x, y);
        // 遇敌宽限步数：周目规则 encounterGraceSteps（默认 3；周目1 显式 set 3）
        _encGraceMax = (int)RuleEngine.GetNumber("encounterGraceSteps", 3, CurrentThemeModifiers());
        _encGrace = _encGraceMax;
        // P0-1 按需重绘：水格扫描（决定是否轮询水波帧）+ dirty 基线快照
        _hasWater = false;
        foreach (var row in _map.Tiles)
            if (!string.IsNullOrEmpty(row) && row.Contains('w')) { _hasWater = true; break; }
        SnapshotBaseline();
    }

    /// 当前周目的规则修正器（周目层 → 契包层 → 其他来源层的叠加入口；此处只取主题层）。
    private static List<RuleModifier> CurrentThemeModifiers()
    {
        int pt = Main.I.State?.PlayThrough ?? 0;
        return WorldTheme.CurrentForPlayThrough(pt).RuleModifiers;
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
        _lastPlayThrough = st.PlayThrough;
        st.Ach.Equipped.TryGetValue("aura", out var cid);
        _lastAura = cid ?? "";
        _lastWaterFrame = (int)(Time.GetTicksMsec() / 400) % 2;   // 与 _Draw 水波帧公式一致
        _lastBindVersion = GameInput.BindVersion;
        _lastTextVersion = L.Version;
        _lastFont = Main.I.CnFont;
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
        if (_lastPlayThrough != st.PlayThrough) { _lastPlayThrough = st.PlayThrough; dirty = true; }
        if (st.Ach.Equipped.TryGetValue("aura", out var cid))
        {
            if (_lastAura != cid) { _lastAura = cid; dirty = true; }
        }
        else if (_lastAura.Length > 0) { _lastAura = ""; dirty = true; }
        if (_lastBindVersion != GameInput.BindVersion) { _lastBindVersion = GameInput.BindVersion; dirty = true; }
        if (_lastTextVersion != L.Version) { _lastTextVersion = L.Version; dirty = true; }
        var font = Main.I.CnFont;
        if (!ReferenceEquals(_lastFont, font)) { _lastFont = font; dirty = true; }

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

        var trig = _map.Triggers.Find(t => t.X == _px && t.Y == _py && !st.Flags.Contains(t.Flag)
            && (t.NeedFlag == null || st.Flags.Contains(t.NeedFlag)));
        if (trig != null) { RunTrigger(trig); return; }

        if (_map.IsWorld)
        {
            if (_encGrace > 0) _encGrace--;
            else
            {
                foreach (var enc in _map.Encounters)
                {
                    if (!enc.Chars.Contains(c.ToString())) continue;
                    if (Formulas.NextDouble(0, 100) < enc.Rate)
                    {
                        Main.I.Ui.ShowMessages(new List<string> { L.T("map.encounter", enc.Name) });
                        Main.I.StartBattle(new BattleInfo { Name = enc.Name, Enemies = enc.Enemies, CanFlee = true });
                        _encGrace = _encGraceMax;
                        break;
                    }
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
                    ShowChoices(st, t.Choices, t.ChoiceTitle, Settle);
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
                        _pendingWarp = t.Warp;   // 战后传送（副本入口等）
                        if (!string.IsNullOrEmpty(t.PartyMode))   // 战斗分支补 PartyMode（单人线进入/restore，动态走查 B1）
                        {
                            if (t.PartyMode.StartsWith("single:")) st.EnterSoloLine(t.PartyMode.Substring(7));
                            else if (t.PartyMode == "restore") st.ExitSoloLine();
                        }
                        var msgs = new List<string>(GainMessages(t.JoinIds, t.GiveGold, t.GiveProvisions, t.GiveItems));
                        msgs.AddRange(Main.I.CheckAchievements());
                        Main.I.Ui.ShowMessages(msgs, () => Main.I.Ui.ShowMessages(t.After));
                    }
                    if (t.Choices != null && t.Choices.Count > 0)
                        ShowChoices(st, t.Choices, t.ChoiceTitle, Settle);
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

    /// 游方奇人：随机现身，接取成就任务 / 领取外观奖励 / 给出传闻。
    private void SpawnWanderer(int px, int py)
    {
        if (!_map.IsWorld) return;
        var st = Main.I.State;
        if (!AchievementService.HasWork(st, Main.I.Db)) return;
        var rnd = new System.Random();
        for (int tries = 0; tries < 200; tries++)
        {
            int wx = rnd.Next(1, _map.W - 1);
            int wy = rnd.Next(1, _map.H - 1);
            char c = _map.Tiles[wy][wx];
            if (c != ',' && c != '.') continue;
            if (System.Math.Abs(wx - px) + System.Math.Abs(wy - py) < 6) continue;
            if (_npcs.ContainsKey(wx + "," + wy)) continue;
            if (_map.Exits.Exists(e => e.X == wx && e.Y == wy)) continue;
            if (_map.Triggers.Exists(t => t.X == wx && t.Y == wy)) continue;
            _npcs[wx + "," + wy] = new NpcDef { X = wx, Y = wy, Name = "游方奇人", Role = "wanderer" };
            break;
        }
    }

    private void WandererDialog()
    {
        var st = Main.I.State;
        var db = Main.I.Db;
        var lines = new List<string> { L.T("wanderer.greet") };
        if (st.Ach.HasClaimable)
        {
            lines.Add(L.T("wanderer.claimLead"));
            Main.I.Ui.ShowMessages(lines, () =>
            {
                var claimMsgs = AchievementService.ClaimAll(st, db);
                Main.I.Ui.ShowMessages(claimMsgs, WandererQuestOrHint);
            });
            return;
        }
        WandererQuestOrHint();
    }

    private void WandererQuestOrHint()
    {
        var st = Main.I.State;
        var db = Main.I.Db;
        var sug = AchievementService.Suggest(st, db);
        if (sug == null)
        {
            Main.I.Ui.ShowMessages(new List<string> { L.T("wanderer.greet"), L.T("ach.empty") });
            return;
        }
        var lines = new List<string> { L.T("wanderer.hintLead"), sug.QuestIntro };
        Main.I.Ui.ShowMenu(L.T("wanderer.greet"), new List<string>(lines),
            i => { if (i == 0 && !st.Ach.Accepted.Contains(sug.Id)) { st.Ach.Accepted.Add(sug.Id); Main.I.Ui.ShowMessages(new List<string> { L.T("wanderer.accepted", sug.Name) }); } },
            () => { },
            pos: new Vector2(120, 260), size: new Vector2(720, 200));
    }

    private void RunNpc(NpcDef n)
    {
        if (n.Role == "wanderer") { WandererDialog(); return; }
        if (n.Role == "training") { TrainingDialog(); return; }
        if (n.Role == "shop" || n.Role == "itemShop") { Overlays.OpenShop(Main.I); return; }
        if (n.Role == "inn") { Overlays.OpenInn(Main.I); return; }
        if (n.Role == "depot") { Overlays.OpenDepot(Main.I); return; }
        if (n.Role == "workshop") { GenWorkshopUi.Open(Main.I); return; }   // 天工阁（G3）
        var st = Main.I.State;
        bool pending = n.SetFlag != null && !st.Flags.Contains(n.SetFlag);
        bool gated = n.RequiresFlag != null && !st.Flags.Contains(n.RequiresFlag);
        var lines = pending ? n.Dialog : (n.DialogAfter != null ? n.DialogAfter : n.Dialog);
        if (gated) lines = n.Dialog;
        var shown = new List<string>(lines);
        if (n.Role != "plain") shown.Add(L.T("menu.p4"));

        Main.I.Ui.ShowMessages(shown, () =>
        {
            // 剧情选项分支：条件不足的选项置灰但仍可见（「限定可错过」需让玩家看得见错过的是什么）
            if (n.Choices != null && n.Choices.Count > 0)
            {
                ShowChoices(st, n.Choices, n.ChoiceTitle, () =>
                {
                    if (!pending) return;
                    ApplyGains(st, n.JoinIds, n.GiveGold, n.GiveProvisions, n.GiveItems, n.SetFlag, n.LeaveIds);
                    var msgs = new List<string>(GainMessages(n.JoinIds, n.GiveGold, n.GiveProvisions, n.GiveItems));
                    msgs.AddRange(Main.I.CheckAchievements());
                    Main.I.Ui.ShowMessages(msgs, () =>
                    {
                        if (n.DialogAfter != null) Main.I.Ui.ShowMessages(n.DialogAfter);
                    });
                });
                return;
            }
            if (!pending) return;
            ApplyGains(st, n.JoinIds, n.GiveGold, n.GiveProvisions, n.GiveItems, n.SetFlag, n.LeaveIds);
            var msgs = new List<string>(GainMessages(n.JoinIds, n.GiveGold, n.GiveProvisions, n.GiveItems));
            msgs.AddRange(Main.I.CheckAchievements());
            Main.I.Ui.ShowMessages(msgs, () =>
            {
                if (n.DialogAfter != null) Main.I.Ui.ShowMessages(n.DialogAfter);
            });
        });
    }

    /// <summary>弹出剧情选项并处理选中。
    /// 条件不足的选项仍列出但标注「已错过」，选中时提示并重新弹出（保留可见性，不静默消失）。</summary>
    private void ShowChoices(GameState st, List<ChoiceDef> choices, string? title, Action then)
    {
        var opts = new List<string>();
        var usable = new List<bool>();
        foreach (var ch in choices)
        {
            bool ok = st.ChoiceAvailable(ch);
            usable.Add(ok);
            opts.Add(ok ? ch.Text : ch.Text + "　" + L.T("story.locked"));
        }
        Main.I.Ui.ShowMenu(title ?? L.T("story.choice"), opts, i =>
        {
            if (!usable[i])
            {
                Main.I.Ui.ShowMessages(new List<string> { L.T("story.locked") },
                    () => ShowChoices(st, choices, title, then));
                return;
            }
            ApplyChoice(st, choices[i], then);
        },
        then,   // 取消 = 不选（剧情继续，旗标不写 → 该结局本周目永久错过）
        pos: new Vector2(520, 250), size: new Vector2(380, 52 + 38 * choices.Count));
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

    /// 训练所 [吞2]：付费练兵，全军升一级；价格随次数递增。
    private void TrainingDialog()
    {
        var st = Main.I.State;
        int uses = st.Ach.Stats.TryGetValue("trained", out var t2) ? t2 : 0;
        int price = 300 + 200 * uses;
        Main.I.Ui.ShowMenu(L.T("training.offer", price),
            new List<string> { L.T("surrender.accept"), L.T("surrender.refuse") },
            j =>
            {
                if (j != 0) return;
                if (st.Gold < price) { Main.I.Ui.ShowMessages(new List<string> { L.T("training.noGold", price) }); return; }
                st.Gold -= price;
                st.Ach.Bump("trained");
                foreach (var g in st.Party.Concat(st.Reserve))
                {
                    if (g.Level >= GameState.MaxLevel) continue;
                    g.Level++;
                    g.Hp += g.Def.GrowHp;
                    if (g.Hp > g.MaxHp) g.Hp = g.MaxHp;
                }
                Main.I.State.AutoAppointStrategist();
                Main.I.State.RecomputeSp();
                Main.I.State.SpPool = Main.I.State.SpMax;
                Main.I.Ui.ShowMessages(new List<string> { L.T("training.done") });
            },
            () => { },
            pos: new Vector2(240, 300), size: new Vector2(480, 150));
    }

    private static void ApplyGains(GameState st, List<string>? joinIds, int gold, int provisions, List<string>? items, string? setFlag, List<string>? leaveIds = null)
    {
        if (joinIds != null)
            foreach (var id in joinIds)
                if (!st.HasGeneral(id)) { st.AddGeneral(Main.I.Db, id); VoiceService.SpeakBat("bat_join"); }   // M4：入队喊话
        if (gold != 0) st.Gold = Math.Max(0, st.Gold + gold);
        if (provisions > 0) st.Provisions += provisions;
        if (items != null)
            foreach (var s in items)
            {
                var p = s.Split(':');
                st.AddItem(p[0], p.Length > 1 ? int.Parse(p[1]) : 1);
            }
        if (leaveIds != null)
            foreach (var id in leaveIds)
            {
                var g = st.Party.FirstOrDefault(x => x.Id == id) ?? st.Reserve.FirstOrDefault(x => x.Id == id);
                if (g == null) continue;
                if (g.Weapon.Length > 0) st.AddItem(g.Weapon, 1);   // 装备自动转交 [吞2]
                if (g.Armor.Length > 0) st.AddItem(g.Armor, 1);
                if (g.Mount.Length > 0) st.AddItem(g.Mount, 1);   // 坐骑同回包（防稀有坐骑蒸发，#63）
                if (g.Accessory.Length > 0) st.AddItem(g.Accessory, 1);   // 饰品同回包（E5）
                st.Party.RemoveAll(x => x.Id == id);
                st.Reserve.RemoveAll(x => x.Id == id);
            }
        if (setFlag != null) st.ApplyStoryFlag(setFlag, Main.I.Db);   // 章末旗标→自动解锁下一章（章节推进链）
        // 通关弹多周目选项 [New Game+]：判据 = 本周目通关旗标 pt{cycle}_flag_ng（主判据）
        // 或终章 EndFlag（取自 Data 不硬编码；兼容未走选项链的旧档路径）
        var dbCh = Main.I.Db;
        string finalEndFlag = dbCh != null && dbCh.Chapters.Count > 0 ? dbCh.Chapters[^1].EndFlag : "";
        bool cleared = st.HasFlag("pt{cycle}_flag_ng")
                    || (!string.IsNullOrEmpty(finalEndFlag) && setFlag == finalEndFlag);
        if (cleared)
        {
            // 通关弹多周目选项 [New Game+]
            Main.I.Ui.ShowMenu(
                "多周目？等级/装备/道具/金钱清零重来（成就与外观保留），敌人变强（+" + (st.PlayThrough + 1) * 10 + "级）",
                new List<string> { "开始第 " + (st.Cycle + 1) + " 周目", "继续探索" },
                j2 =>
                {
                    if (j2 == 0)
                    {
                        st.StartNewPlayThrough();
                        Main.I.EnterMap(st.Map, st.X, st.Y);
                    }
                },
                () => { },
                pos: new Vector2(240, 280), size: new Vector2(480, 120));
            }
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
                var p = s.Split(':');
                var it = Main.I.Db.GetItem(p[0]);
                string tail = p.Length > 1 && p[1] != "1" ? L.T("gain.itemCount", p[1]) : "";
                msgs.Add(L.T("gain.item", it?.Name ?? p[0], tail));
            }
        return msgs;
    }

    // ===== 2.5D 绘制 =====

    private Color TileColor(char c, EnvStyleDef env)
    {
        if (_map.IsWorld)
        {
            return c switch
            {
                ',' => env.Grass, '.' => env.Road, 'f' => env.Forest, 'm' => env.Mountain,
                'w' => env.Water, 'b' => env.Bridge, 'T' => env.Town, 'C' => env.Castle,
                _ => new Color(0.9f, 0.2f, 0.8f)
            };
        }
        return c switch
        {
            '.' => env.Floor, '#' => env.Wall, 'D' => env.Door, 'W' => env.Well,
            _ => new Color(0.9f, 0.2f, 0.8f)
        };
    }

    /// 3D 模式下的 2D HUD（底部状态条：金/队伍/位置/按键提示）
    private void DrawHudOnly2D()
    {
        var st = Main.I.State;
        DrawRect(new Rect2(0, 640, 960, 80), new Color(0.08f, 0.09f, 0.13f, 0.92f), true);
        DrawRect(new Rect2(0, 640, 960, 2), new Color(0.55f, 0.65f, 0.9f), true);
        DrawString(Main.I.CnFont, new Vector2(24, 660), "金 " + st.Gold, HorizontalAlignment.Left, -1, 18, new Color(0.95f, 0.85f, 0.45f));
        string party = st.Party.Count > 0 ? st.Party[0].Def.Name : "";
        for (int i = 1; i < st.Party.Count; i++) party += " / " + st.Party[i].Def.Name;
        DrawString(Main.I.CnFont, new Vector2(150, 660), "队伍 " + party, HorizontalAlignment.Left, -1, 18, new Color(0.85f, 0.88f, 0.95f));
        DrawString(Main.I.CnFont, new Vector2(640, 660), _map.Name + " " + st.X + "," + st.Y, HorizontalAlignment.Left, -1, 18, new Color(0.7f, 0.75f, 0.85f));
        DrawString(Main.I.CnFont, new Vector2(24, 688), "确认键=Z / Enter / Space  取消键=X / Esc  打开菜单=按键设置", HorizontalAlignment.Left, -1, 13, new Color(0.55f, 0.6f, 0.7f));
    }

    public override void _Draw()
    {
        if (_map == null) return;
        var st = Main.I.State;
        var env = EnvStyles.Current();
        var art = ArtStyles.Current();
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
                    case 's': FcHd.Shop(this, rect, CurTile(), "店"); break;
                    case 'h': FcHd.Tree(this, rect, CurTile()); break;
                    case 'r': FcHd.Lamp(this, rect, CurTile()); break;
                    default:  FcTile.Grass(this, rect, CurTile(), x, y); break; // T/C 城郭在出口层有名称标识
                }
            }
            // 本行的 NPC（Y 排序：随行绘制）
            try { foreach (var n in _map.Npcs)
            {
                if (n.Y != y) continue;
                DrawCharacter(origin + new Vector2(n.X * CurTile(), n.Y * CurTile()), false, n.Name, env, art, n.Role);
                var wcell = origin + new Vector2(n.X * CurTile(), n.Y * CurTile());
                if (n.Role == "wanderer")
                {
                    DrawString(Main.I.CnFont, wcell + new Vector2(7, -2), "✦", HorizontalAlignment.Left, -1, 13, new Color(0.75f, 0.5f, 1f));
                    DrawArc(wcell + new Vector2(CurTile() / 2f, CurTile() / 2f), CurTile() * 0.30f, 0, 6.28318f, 20, new Color(0.75f, 0.5f, 1f, 0.6f), 1.6f, false);
                }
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
            if (st.Flags.Contains(t.Flag)) continue;
            DrawString(Main.I.CnFont, origin + new Vector2(t.X * CurTile() + 8, t.Y * CurTile() + CurTile() - 6),
                "!", HorizontalAlignment.Left, -1, 18, new Color(1f, 0.3f, 0.25f));
        }

        // 玩家（最后绘制，确保在最上层）
        DrawCharacter(origin + _drawPos, true, "", env, art);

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
            (st.PlayThrough > 0 ? "第" + (st.PlayThrough + 1) + "周目　" : "") + L.T("map.hud2", st.Gold, st.Party.Count, L.T("menu.keybind"), GameInput.Describe(GAct.Menu)),
            HorizontalAlignment.Left, -1, 14, UiKit.TextDim);
        DrawString(Main.I.CnFont, new Vector2(12, 688),
            L.T("map.hudKeys", L.T("menu.keyConfirm"), GameInput.Describe(GAct.Confirm), L.T("menu.keyCancel"), GameInput.Describe(GAct.Cancel), L.T("menu.keybind"), GameInput.Describe(GAct.Menu)),
            HorizontalAlignment.Left, -1, 12, UiKit.TextDim);
    }

    /// 角色立绘（伪 2.5D 占位）：落影 + 成就光环 + 身体/头部 + 描边，参数随角色画风切换。
    private void DrawCharacter(Vector2 cell, bool isPlayer, string name, EnvStyleDef env, ArtStyleDef art, string role = "")
    {
        var st = Main.I.State;

        // 落影
        drawShadow(cell + new Vector2(CurTile() / 2f, CurTile() - 4), art.ShadowAlpha);

        // 成就光环（玩家 + 已装备 aura 外观）
        if (isPlayer && st.Ach.Equipped.TryGetValue("aura", out var cid))
        {
            var c = Main.I.Db.GetCosmetic(cid);
            if (c != null)
            {
                var col = new Color(c.ColorHex) { A = 0.85f };
                DrawArc(cell + new Vector2(CurTile() / 2f, CurTile() * 0.82f), CurTile() * 0.26f, 0, 6.28318f, 24, col, 2.4f, false);
            }
        }

        // 精美像素小人：按身份选调色板（主公/武将/军师/百姓/敌兵），行走帧随移动
        int frame = _moving ? ((int)(Time.GetTicksMsec() / 130) % 2) : 0;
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
            FcJob.Draw(this, vcell, vt / 16f, string.IsNullOrEmpty(role) ? "common" : role, frame);   // FcJob=16 逻辑格坐标系，u=vt/16（修复：此前误传 vt 致 NPC 本体 8 倍超大画飞——核验 V5 根因）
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
