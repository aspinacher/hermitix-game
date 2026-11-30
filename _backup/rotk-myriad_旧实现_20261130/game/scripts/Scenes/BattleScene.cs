using System.Collections.Generic;
using System.Linq;
using Godot;
using Tstd.Core;
using Tstd.Ui;

namespace Tstd.Scenes;

/// 回合制战斗场景：渲染战斗双方与日志，驱动 BattleEngine 并处理结算/招降。
public partial class BattleScene : Control
{
    private BattleEngine _engine = null!;
    private BattleSpec _spec = null!;
    private System.Action<BattleResult> _onEnd = null!;

    private readonly List<string> _pending = new();
    private float _timer;
    private string _sub = "";          // "" | targetEnemy | targetAlly
    private int _targetIdx;
    private string _tacticId = "";
    private string _itemId = "";
    private bool _finished;   // Finish() 一次性守卫（P0-1：_Process 每帧再入致结算复演/困死画面）

    private Label _logLabel = null!;
    private readonly List<Label> _enemyNames = new();
    private readonly List<Label> _enemyHps = new();
    private readonly List<Label> _playerRows = new();
    private readonly List<Label> _marks = new();
    private FcBattle _fc = null!;
    private readonly List<int> _prevEnemyHp = new();
    private readonly List<int> _prevPlayerHp = new();

    public void Setup(BattleSpec spec, System.Action<BattleResult> onEnd)
    {
        _spec = spec;
        _onEnd = onEnd;
        _engine = new BattleEngine(Main.I.Db, Main.I.State, spec);
        _pending.AddRange(_engine.TakeLog());
    }

    public override void _Ready()
    {
        var fc = new FcBattle();
        fc.Setup(_spec, _engine.Enemies, _engine.Players);
        AddChild(fc);
        _fc = fc;

        for (int i = 0; i < _engine.Enemies.Count && i < 4; i++)   // 名/HP/▶ 标签与 FcBattle 立绘同口径：同屏上限 4（P2d，超限敌人不建标签防坐标重叠）
        {
            // 敌人布局：立绘 600+(i%2)*172 / 46+(i/2)*186、尺寸 154x173（FcBattle 同参，名/HP 在立绘下方）
            float ex = 600 + (i % 2) * 172f;
            float ey = 46 + (i / 2) * 186f;
            var mark = UiKit.Label("▶", 20, new Vector2(ex - 22, ey + 72), UiKit.Accent);
            mark.Visible = false;
            AddChild(mark);
            _marks.Add(mark);
            var name = UiKit.Label("", 18, new Vector2(ex + 26, ey + 172), new Color(0.95f, 0.55f, 0.45f));
            AddChild(name);
            _enemyNames.Add(name);
            var hp = UiKit.Label("", 15, new Vector2(ex + 26, ey + 194), UiKit.TextDim);
            AddChild(hp);
            _enemyHps.Add(hp);
        }

        for (int i = 0; i < _engine.Players.Count; i++)
        {
            // 玩家状态：右侧竖排（我方小兵在左下横排，FcBattle 绘制）
            // 满编 7 人行须止于日志窗上缘 640 之前：旧 468+i*26 → 第 7 行 624+字高≈644 压窗（P3）；456+6*25=606，底≈626
            var row = UiKit.Label("", 16, new Vector2(660, 456 + i * 25), UiKit.TextDim);
            AddChild(row);
            _playerRows.Add(row);
        }

        _logLabel = UiKit.Label("", 19, new Vector2(60, 660));
        AddChild(_logLabel);
    }

    public override void _Process(double delta)
    {
        RefreshRows();
        if (Main.I.Ui.IsBlocked) return;

        if (_pending.Count > 0)
        {
            _timer += (float)delta;
            if (_timer >= 0.55f || GameInput.JustPressed(GAct.Confirm))
            {
                _timer = 0f;
                _logLabel.Text = _pending[0];
                _pending.RemoveAt(0);
                if (_pending.Count == 0) OnLogDrained();
            }
            return;
        }

        if (_engine.Ended) { Finish(); return; }

        if (_sub == "targetEnemy" || _sub == "targetAlly")
        {
            var list = _sub == "targetEnemy" ? _engine.Enemies : _engine.Players;
            if (GameInput.JustPressed(GAct.Down)) _targetIdx = NextAlive(list, _targetIdx, 1);
            else if (GameInput.JustPressed(GAct.Up)) _targetIdx = NextAlive(list, _targetIdx, -1);
            else if (GameInput.JustPressed(GAct.Confirm)) { CommitTarget(); return; }
            else if (GameInput.JustPressed(GAct.Cancel)) { _sub = ""; ShowCommandMenu(); return; }
            UpdateMarks();
        }
    }

    /// P2-2 视觉验收演示（--shot battle 用）
    public void DemoDamage(int enemyIdx, int v) => _fc?.PopupEnemyDamage(enemyIdx, v, false, false);
    public void DemoPlayerDamage(int playerIdx, int v) => _fc?.PopupPlayerDamage(playerIdx, v, false, false);
    public void DemoLunge(int playerIdx) => _fc?.Lunge(playerIdx);

        private void RefreshRows()
    {
        for (int i = 0; i < _engine.Enemies.Count && i < _enemyNames.Count; i++)
        {
            var b = _engine.Enemies[i];
            _enemyNames[i].Text = b.Alive ? b.Name : L.T("battle.defeated", b.Name);
            _enemyHps[i].Text = b.Alive ? b.Gen.Hp + " / " + b.Gen.MaxHp : "";
            // P2-2：HP 变化 → 伤害数字/治疗演出
            if (_fc != null)
            {
                if (i < _prevEnemyHp.Count && _prevEnemyHp[i] != b.Gen.Hp)
                {
                    int diff = _prevEnemyHp[i] - b.Gen.Hp;
                    _fc.PopupEnemyDamage(i, Mathf.Abs(diff), false, diff < 0);
                }
                while (_prevEnemyHp.Count <= i) _prevEnemyHp.Add(b.Gen.Hp);
                _prevEnemyHp[i] = b.Gen.Hp;
            }
        }
        for (int i = 0; i < _engine.Players.Count && i < _playerRows.Count; i++)
        {
            var b = _engine.Players[i];
            string def = b.Defending ? L.T("battle.rowDefend") : "";
            _playerRows[i].Text = (b.Alive ? ((i == _engine.CommandIndex && _engine.Phase == "Command" ? "▶" : "")
                + L.T("battle.rowPlayer", b.Name, System.Math.Max(0, b.Gen.Hp), b.Gen.MaxHp, def)) : L.T("battle.down"));
            if (_fc != null)
            {
                if (i < _prevPlayerHp.Count && _prevPlayerHp[i] != b.Gen.Hp)
                {
                    int diff = _prevPlayerHp[i] - b.Gen.Hp;
                    _fc.PopupPlayerDamage(i, Mathf.Abs(diff), false, diff < 0);
                }
                while (_prevPlayerHp.Count <= i) _prevPlayerHp.Add(b.Gen.Hp);
                _prevPlayerHp[i] = b.Gen.Hp;
            }
        }
    }


    private void UpdateMarks()
    {
        for (int i = 0; i < _marks.Count; i++)
            _marks[i].Visible = _sub == "targetEnemy" && i == _targetIdx;
        // 第 18 轮打磨：光标双向卫生——旧实现只在 targetEnemy 时 SetCursor，
        // ① 取消/提交后敌标 ▼ 残留（停在最后敌靶）；② _cursor 默认 0 致开战即敌 0 号常驻假标；
        // ③ targetAlly（治疗计策 Lv2 即达/治疗道具必入）此前无任何光标概念。
        _fc?.SetCursor(_sub == "targetEnemy" ? _targetIdx : -1);
        _fc?.SetCursorAlly(_sub == "targetAlly" ? _targetIdx : -1);
    }

    /// 首个存活单位下标；无存活（含全倒/空表）返回 -1，由调用侧守卫拒绝进入选择态。
    /// 注意不能用 NextAlive(list,0,0) 取初靶：dir=0 时循环内 j 恒等于 idx，只原地检查一次——
    /// 0 号单位倒地时落靶会停在阵亡者身上，确认被引擎静默拒绝（ST-MS8）。
    public static int FirstAlive(List<Battler> list)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i].Alive) return i;
        return -1;
    }

    private static int NextAlive(List<Battler> list, int idx, int dir)
    {
        int n = list.Count;
        if (n == 0) return -1;   // 空列表：返回 -1 由调用方拒绝进入选择态（P1c）
        for (int k = 1; k <= n; k++)
        {
            int j = ((idx + dir * k) % n + n) % n;
            if (list[j].Alive) return j;
        }
        return idx;
    }

    private void OnLogDrained()
    {
        if (_engine.Ended) { Finish(); return; }
        if (_engine.Phase == "EnemyLog")
        {
            _engine.Continue();
            _pending.AddRange(_engine.TakeLog());
            if (_pending.Count == 0) OnLogDrained();   // 敌方先手轮 Continue→OpenPlayerPhase 不产日志；空 pending 时命令菜单永不显示（P0 软锁修复：递归排空，深度≤2）
        }
        else if (_engine.Phase == "Command")
        {
            ShowCommandMenu();
        }
    }

    private void ShowCommandMenu()
    {
        // 指令菜单是每条指令流的唯一漏斗：回到此处即作废未提交的计策/道具选择，
        // 消「选计策→取消→选攻击却放计策」类来路残留（P1：_tacticId/_itemId 跨指令存活）。
        _tacticId = "";
        _itemId = "";
        UpdateMarks();
        var c = _engine.Current();
        Main.I.Ui.ShowMenu(L.T("cmd.title", c.Name),
            new List<string> { L.T("cmd.attack"), L.T("cmd.tactic"), L.T("cmd.item"), L.T("cmd.formation"), L.T("cmd.defend"), L.T("cmd.auto"), L.T("cmd.flee") },
            i =>
            {
                switch (i)
                {
                    case 0: _targetIdx = FirstAlive(_engine.Enemies); if (_targetIdx < 0) { ShowCommandMenu(); return; } _sub = "targetEnemy"; break;   // 无存活敌靶→回指令菜单（与 ShowItemMenu 兜底一致：裸 return 会留空选择态）
                    case 1: ShowTacticMenu(); break;
                    case 2: ShowItemMenu(); break;
                    case 3: ShowFormationMenu(); break;
                    case 4: Act(() => _engine.ChooseDefend()); break;
                    case 5: Act(() => _engine.ChooseAuto()); break;
                    case 6: Act(() => _engine.ChooseFlee()); break;
                }
            },
            onCancel: () => ShowCommandMenu(),   // 指令菜单取消=回指令菜单：MenuPanel 取消必出栈，_Process 无回显分支——null 时战斗冻结（P0 软锁，与 ShowTactic/Item/Formation 三菜单的兜底口径一致）
            pos: new Vector2(40, 220), size: new Vector2(200, 52 + 36 * 7));   // 行高=MenuPanel 行几何（54+36i+字高≈42+36n）：旧 34/32/30 系数小于实际 36 行距，底部行渲染到面板背景之外
    }

    /// <summary>
    /// 战斗计策菜单定序（第 6 轮打磨）：LearnedTactics 是 HashSet——习得新计策后内部重排，
    /// 旧实现直接 foreach 导致菜单条目顺序漂移（同一次战斗内稳定、跨习得不稳定，玩家肌肉记忆失效）。
    /// 按（习得等级, id）定序=设定集自然成长顺序且完全确定；Target=field（缩地/烟遁）与未知 id 一并过滤（与原循环内 continue 等价）。
    /// </summary>
    public static List<TacticDef> OrderTactics(Data db, IEnumerable<string> learned) =>
        learned.Select(id => db.GetTactic(id))
               .Where(t => t != null && t.Target != "field")
               .OrderBy(t => t!.LearnLevel).ThenBy(t => t!.Id)
               .ToList()!;

    private void ShowTacticMenu()
    {
        var st = Main.I.State;
        var c = _engine.Current();
        var opts = new List<string>();
        var ids = new List<string>();
        foreach (var t in OrderTactics(Main.I.Db, st.LearnedTactics))
        {
            opts.Add(L.T("battle.tacticRow", t.Name, t.Mp) + (_engine.CanAfford(t) ? "" : L.T("battle.tacticPoor")));
            ids.Add(t.Id);
        }
        if (opts.Count == 0)
        {
            Main.I.Ui.ShowMessages(new List<string> { L.T("battle.noMp") }, ShowCommandMenu);
            return;
        }
        Main.I.Ui.ShowMenu(L.T("cmd.pickTactic", Main.I.State.SpPool, Main.I.State.SpMax), opts,
            i =>
            {
                if (Main.I.State.SpPool < (Main.I.Db.GetTactic(ids[i])?.Mp ?? 999)) { ShowTacticMenu(); return; }
                _tacticId = ids[i];
                var t = Main.I.Db.GetTactic(_tacticId)!;
                if (t.School == "heal")
                {
                    if (t.Target == "allAlly")   // 全体恢复计策：跳过选目标直接提交（P2b）
                    {
                        string tidAll = t.Id; _tacticId = "";
                        Act(() => _engine.ChooseTactic(tidAll, -1));
                        return;
                    }
                    _targetIdx = FirstAlive(_engine.Players);
                    if (_targetIdx < 0) { ShowCommandMenu(); return; }
                    _sub = "targetAlly";
                    UpdateMarks();   // 第 18 轮：进入选靶态即绘光标（旧实现等 _Process 下一帧，且友方光标根本不存在）
                }
                else
                {
                    _targetIdx = FirstAlive(_engine.Enemies);
                    if (_targetIdx < 0) { ShowCommandMenu(); return; }
                    _sub = "targetEnemy";
                    UpdateMarks();
                }
            },
            () => ShowCommandMenu(),
            pos: new Vector2(40, 160), size: new Vector2(320, 52 + 36 * System.Math.Min(opts.Count, 14)));   // 14 行封顶=MenuPanel MaxRows 同口径：LV20+ 习得 ≥15 条计策，旧 52+36n 无封顶 → 592~988 高冲出 720 视口底缘
    }

    private void ShowFormationMenu()
    {
        var forms = new List<string> { "baima", "chongfang", "heyi", "fangyuan" };
        var opts = new List<string>();
        foreach (var f in forms) opts.Add((f == _engine.Formation ? "▶ " : "　") + L.T("f." + f));
        opts.Add(L.T("f.none"));
        Main.I.Ui.ShowMenu(L.T("cmd.formation"), opts,
            i =>
            {
                if (i >= forms.Count) { Act(() => _engine.ChooseFormation("")); return; }
                string fid = forms[i];
                Act(() => _engine.ChooseFormation(fid));
            },
            () => ShowCommandMenu(),
            pos: new Vector2(40, 200), size: new Vector2(280, 52 + 36 * opts.Count));
    }

    private void ShowItemMenu()
    {
        var st = Main.I.State;
        var opts = new List<string>();
        var ids = new List<string>();
        foreach (var kv in st.Bag)
        {
            var it = Main.I.Db.GetItem(kv.Key);
            if (it == null || it.Type != "consume") continue;
            if (it.Effect != "heal" && it.Effect != "revive" && it.Effect != "crit") continue;
            opts.Add(L.T("menu.bagLine", it.Name, kv.Value));
            ids.Add(it.Id);
        }
        if (opts.Count == 0)
        {
            Main.I.Ui.ShowMessages(new List<string> { L.T("menu.bagEmpty") }, ShowCommandMenu);
            return;
        }
        Main.I.Ui.ShowMenu(L.T("menu.bagTitle"), opts,
            i =>
            {
                _targetIdx = FirstAlive(_engine.Players);
                if (_targetIdx < 0) { ShowCommandMenu(); return; }
                _itemId = ids[i];   // 守卫之后才置 id：失败即退回指令菜单，不残留来路 id
                _sub = "targetAlly";
                UpdateMarks();   // 第 18 轮：道具选靶即时绘友方光标（与计策选靶同口径）
            },
            () => ShowCommandMenu(),
            pos: new Vector2(40, 200), size: new Vector2(320, 52 + 36 * opts.Count));
    }

    private void CommitTarget()
    {
        // 第 23 轮打磨：先清选择态再执行——Act 内 UpdateMarks 即清除光标（旧实现在 Act 之后才 _sub=""，
        // 指令提交后的日志播放期间（多条消息可播数秒）陈旧 ▶/友方光标一直挂在最后靶位上）。
        var sub = _sub;
        _sub = "";
        if (sub == "targetEnemy")
        {
            if (_tacticId.Length > 0)
            {
                string tid = _tacticId; _tacticId = "";
                Act(() => _engine.ChooseTactic(tid, _targetIdx));
            }
            else Act(() => _engine.ChooseAttack(_targetIdx));
        }
        else if (sub == "targetAlly")
        {
            if (_itemId.Length > 0)
            {
                string iid = _itemId; _itemId = "";
                Act(() => _engine.ChooseItem(iid, _targetIdx));
            }
            else
            {
                string tid = _tacticId; _tacticId = "";
                Act(() => _engine.ChooseTactic(tid, _targetIdx));
            }
        }
    }

    private void Act(System.Action a)
    {
        a();
        _pending.AddRange(_engine.TakeLog());
        UpdateMarks();
        if (_pending.Count == 0) OnLogDrained();
    }

    private void Finish()
    {
        // 一次性收尾守卫（P0-1）：消息排空后 _Process:93 每帧再入 Finish()——
        // 无守卫时重复推送结算消息、_onEnd（Settle）反复执行（金/加入/旗标复演）、
        // Before/After 无限重播，玩家永久困在战斗画面（fixed battle 无回图时尤甚）。
        if (_finished) return;
        _finished = true;
        var res = _engine.Result;
        var msgs = new List<string>(res.SettleMsgs);

        var next = new Queue<System.Action>();
        for (int i = res.Offers.Count - 1; i >= 0; i--)
        {
            var offer = res.Offers[i];
            var offerMsg = offer.Mode switch
            {
                "free" => L.T("surrender.free", offer.EnemyName),
                "gold" => L.T("surrender.gold", offer.EnemyName, offer.GoldCost),
                _ => L.T("surrender.mount", offer.EnemyName)
            };
            var captured = offer;
            var later = i == res.Offers.Count - 1 ? (System.Action)(() => _onEnd(res)) : next.Dequeue();
            next.Enqueue(() =>
            {
                Main.I.Ui.ShowMenu(L.T("surrender.title", captured.EnemyName),
                    new List<string> { offerMsg, L.T("surrender.accept"), L.T("surrender.refuse") },
                    j =>
                    {
                        if (j == 1) AcceptOffer(captured, later);
                        else later();
                    },
                () => later(),
                    pos: new Vector2(240, 300), size: new Vector2(480, 150));
            });
        }
        if (next.Count > 0) Main.I.Ui.ShowMessages(msgs, next.Dequeue());
        else Main.I.Ui.ShowMessages(msgs, () => _onEnd(res));
    }

    private void AcceptOffer(SurrenderOffer offer, System.Action later)
    {
        var st = Main.I.State;
        if (offer.Mode == "gold" && st.Gold < offer.GoldCost)
        {
            // 付不起≠静默 return：要约菜单已出栈、无消息、_finished 守卫阻断再入 → 画面冻结（P0 软锁）。
            // 与商店口径一致：提示金不足后经 onDone 继续流程（later 收尾招降链/结算）。
            Main.I.Ui.ShowMessages(new List<string> { L.T("sys.noGold", offer.GoldCost) }, later);
            return;
        }
        if (offer.Mode == "gold") st.Gold -= offer.GoldCost;
        if (offer.Mode == "mount") st.RemoveItem("mingMa", 1);
        st.AddGeneral(Main.I.Db, offer.EnemyId);
        _engine.Result.JoinedNames.Add(offer.EnemyId);
        var joinMsgs = new List<string> { L.T("surrender.joined", offer.EnemyName) };
        if (offer.Mode == "gold") joinMsgs.Add(L.T("surrender.paid", offer.GoldCost));
        // later() 压进 joinMsgs 的 onDone：同步调用会把 join 面板埋到栈底暂停（UiLayer Top!=this），招降消息需先展示完（P3c）
        Main.I.Ui.ShowMessages(joinMsgs, later);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 340, 960, 3), UiKit.PanelBorder);
    }
}
