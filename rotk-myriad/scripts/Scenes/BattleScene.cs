using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wanxiang.Core;
using Wanxiang.Ui;
using Input = Wanxiang.Core.Input;

namespace Wanxiang.Scenes;

/// <summary>
/// 战斗场景（CL-30：布局基准=Rules.ViewportW×H，默认 1440×900）：FC 原作战场分区——敌军上区、我军下区、
/// 指令窗右下、消息窗=FC 实证文本框几何（CL-62-C：288/551/864×277，文字居中）。逻辑全部在 BattleEngine，本类只做表现与输入编排。
/// </summary>
public partial class BattleScene : Node2D
{
    private BattleEngine _eng = null!;
    private Action<BattleResult>? _onEnd;
    private bool _settled;
    private float _anim;
    private int _pumpGuard;
    private bool _bWasDown;   // CL-10 总攻中断：场景自有 B 键边沿跟踪

    private enum TargetMode { None, Enemy, Ally }
    private TargetMode _tmode = TargetMode.None;
    private int _tidx;
    private string _pending = "";

    public void Setup(BattleSpec spec, Action<BattleResult> onEnd)
    {
        _eng = new BattleEngine(Main.I.Db, Main.I.State, spec);
        _onEnd = onEnd;
    }

        /// <summary>战斗消息窗：底部通栏几何（CL-62-C：地图会话框改 FC 实证居中几何，战斗保持原通栏风貌）。</summary>
    private void ShowBattleMessages(List<string> lines, Action? onDone = null)
        => Main.I.Ui.ShowMessages(lines, onDone, new Vector2(64, 722), new Vector2(1312, 150));
public override void _Ready()
    {
        Pump();
    }

    public override void _Process(double delta)
    {
        _anim += (float)delta;
        QueueRedraw();
        // CL-10 そうこうげき（M5）：总攻连击态中按 B 中断重选。注意 Input.JustPressed 为共享沿状态，
        // 与消息窗同帧轮询存在读取顺序竞争——此处用场景自有边沿跟踪（Down 原始轮询）确保中断必达，
        // 消息窗是否同时推进不影响中断语义（中断后 Pump 自然会话指令窗）。
        bool cancelDown = Input.Down(GAct.Cancel);
        if (!_settled && _eng.AllOut && cancelDown && !_bWasDown) { _eng.InterruptAllOut(); Pump(); }
        _bWasDown = cancelDown;
        if (Main.I.Ui.IsBlocked) return;
        if (_settled) return;
        if (_tmode != TargetMode.None) TargetInput();
    }

    // ===== 引擎泵：播日志 → 收指令 =====

    private void Pump()
    {
        if (Main.I.Ui.IsBlocked) return;
        _pumpGuard = 0;
        var lines = _eng.TakeLog();
        if (lines.Count > 0) { ShowBattleMessages(lines, Pump); return; }
        if (_eng.Ended) { Settle(); return; }
        _eng.Continue();
        var l2 = _eng.TakeLog();
        if (l2.Count > 0) { ShowBattleMessages(l2, Pump); return; }
        if (_eng.Phase == "Command" && _eng.Current() != null) { ShowCommand(); return; }
        if (++_pumpGuard < 200) Pump();   // 防御性重入（正常不可达）
    }

    private void ShowCommand()
    {
        var cur = _eng.Current()!;
        // 指令窗：FC 原作战场右下（消息窗正上方），双线窗样式
        var cmdPos = new Vector2(790f, 380f);
        var cmdSize = new Vector2(560f, 376f);
        // CL-10 M5：そうこうげき/たいきゃく 大将限定——非大将在菜单层不显示（引擎层另有安全网）；
        // 顺序=攻击/总攻/防御/敌情报/策略/阵形/道具/退逃（功能分组；UI 精确序无取证=E，待 U 回填）。
        bool leader = _eng.IsLeader(cur);
        var opts = new List<string>();
        var acts = new List<Action>();
        void Add(string label, Action act) { opts.Add(label); acts.Add(act); }
        Add(T2.T("battle.attack"), () => BeginTarget(false, "attack"));
        if (leader) Add(T2.T("battle.cmdAllOut"), () => { _eng.ChooseAllOut(); Pump(); });
        Add(T2.T("battle.cmdDefend"), () => { _eng.ChooseDefend(); Pump(); });
        Add(T2.T("battle.cmdInfo"), ShowEnemyInfo);
        Add(T2.T("battle.tactic"), () =>
        {
            if (!Main.I.State.CanUseTactics)   // M11：不任命军师无法用策略
            {
                ShowBattleMessages(new List<string> { T2.T("battle.noStrategist") }, ShowCommand);
                return;
            }
            var tacs = TacticsOf(cur);
            if (tacs.Count == 0)
            {
                ShowBattleMessages(new List<string> { T2.T("battle.noTactic") }, ShowCommand);
                return;
            }
            ShowTacticMenu(cur, tacs);
        });
        Add(T2.T("battle.formation"), ShowFormationMenu);
        Add(T2.T("battle.item"), () =>
        {
            var goods = BagGoods();
            if (goods.Count == 0) { ShowBattleMessages(new List<string> { T2.T("field.bagEmpty") }, ShowCommand); return; }
            Main.I.Ui.ShowMenu(T2.T("battle.item"), goods.ConvertAll(kv => $"{kv.def.Name}×{kv.count}"), i =>
            {
                BeginTarget(true, goods[i].id);
            }, ShowCommand, cmdPos, cmdSize);
        });
        if (leader) Add(T2.T("battle.flee"), () => { _eng.ChooseFlee(); Pump(); });
        Main.I.Ui.ShowMenu(T2.T("battle.cmd"), opts, pick => acts[pick](), null, cmdPos, cmdSize);
    }

    /// <summary>
    /// CL-10 ぶしょう（敌情报，M5）：敌情报窗=复用消息窗逐行渲染存活敌将状态（Name/HP/攻/防/速）；
    /// 只读——确认后回指令窗，不推进相位不消耗回合（数据源=引擎 EnemyInfoAt 只读快照）。
    /// UI 精细版式（原作用法窗样式）待界面取证回填，当前为 interim 消息窗实现。
    /// </summary>
    private void ShowEnemyInfo()
    {
        var lines = new List<string> { T2.T("battle.infoTitle") };
        for (int i = 0; i < _eng.Spec.Enemies.Count; i++)
        {
            var info = _eng.EnemyInfoAt(i);
            if (info == null) continue;
            var v = info.Value;
            lines.Add(T2.T("battle.infoRow", v.Name, v.Hp, v.MaxHp, v.Str, v.Def, v.Spd));
        }
        if (lines.Count == 1) { ShowBattleMessages(new List<string> { T2.T("battle.noEnemyInfo") }, ShowCommand); return; }
        ShowBattleMessages(lines, ShowCommand);
    }

/// <summary>CL-08 地形制约判定（E：需求表待 Q-10 完整化）：plain=非森非水；water=地形含 '~'；stone=含 '^'。</summary>
    private bool TacticTerrainOk(TacticDef t)
    {
        string need = t.TerrainNeed;
        if (need.Length == 0) return true;
        string terrain = _eng.Spec.Terrain ?? "";
        switch (need)
        {
            case "water": return terrain.IndexOf('~') >= 0;
            case "stone": return terrain.IndexOf('^') >= 0;
            case "plain": return terrain.IndexOf('T') < 0 && terrain.IndexOf('~') < 0;
            default: return true;
        }
    }

    /// <summary>
    /// CL-09：阵形指令菜单（M8 十阵）。首项=散開（可撤，SP0）；摆阵 SP 消耗走 M8 口径，
    /// interim 由执行武将个人 Mp 垫付（CL-20 SP 池落地后仅切换扣费源）；背水需水源（M8）——
    /// 地形水源判定=战斗地形串含 '~'（CL-08 落完整地形表与判定半径）。当前阵以 ◆ 标记。
    /// </summary>
    private void ShowFormationMenu()
    {
        var cur = _eng.Current();
        var st = Main.I.State;
        var formations = Main.I.Db.Formations;
        if (cur == null || st == null) return;
        var opts = new List<string>();
        var ids = new List<string>();
        foreach (var f in formations)
        {
            // CL-44：◆ 移至行尾（同 MapScene.FieldFormation——mark 行首致文本列参差）
            string mark = st.FormationId == f.Id ? "　◆" : "";
            opts.Add($"{T2.T("battle.formationCost", f.Name, f.Sp)}{mark}");
            ids.Add(f.Id);
        }
        var cmdPos = new Vector2(790f, 380f);
        var cmdSize = new Vector2(560f, 376f);
        Main.I.Ui.ShowMenu(T2.T("battle.formation"), opts, i =>
        {
            var f = Main.I.Db.GetFormation(ids[i]);
            if (f == null || cur == null) return;
            if (f.Id == "sanKai")                      // 散開=撤回（SP0，不受水源限制）
            {
                st.FormationId = "";
                _eng.Spec.PlayerFormation = "";
                ShowBattleMessages(new List<string> { T2.T("battle.formationClear") }, ShowCommand);
                return;
            }
            if (!st.CanUseFormation(f, _eng.Spec.Terrain.IndexOf('~') >= 0))
            {
                ShowBattleMessages(new List<string> { T2.T("battle.noWater") }, ShowCommand);
                return;
            }
            if (cur.Mp < f.Sp)
            {
                ShowBattleMessages(new List<string> { T2.T("battle.mpLack") }, ShowCommand);
                return;
            }
            cur.Mp -= f.Sp;
            st.FormationId = f.Id;
            _eng.Spec.PlayerFormation = f.Id;
            ShowBattleMessages(new List<string> { T2.T("battle.formationSet", f.Name) }, ShowCommand);
        }, ShowCommand, cmdPos, cmdSize);
    }

    private List<TacticDef> TacticsOf(Battler cur)
    {
        var st = Main.I.State;
        return (cur.GenDef?.Tactics ?? new List<string>())
            .Where(id => st.LearnedTactics.Contains(id))
            .Select(Main.I.Db.GetTactic)
            .Where(t => t != null)
            .Select(t => t!)
            .ToList();
    }

    /// <summary>
    /// CL-07：兵法菜单按 school 分组显示 SP（M6 口径）。组序固定 火→水→落石→回復→特殊（与 M6 清单序一致）；
    /// 组头行为标题行（MenuWindow 导航跳过、确认不执行）。消耗口径=sp（M6），当前 interim 由个人 Mp 垫付。
    /// </summary>
    private void ShowTacticMenu(Battler cur, List<TacticDef> tacs)
    {
        var cmdPos = new Vector2(790f, 380f);
        var cmdSize = new Vector2(560f, 376f);
        var order = new[] { "fire", "water", "stone", "heal", "special" };
        var options = new List<string>();
        var shown = new List<TacticDef>();     // 与 options 行并列的可选兵法（组头位占 null）
        var skip = new HashSet<int>();
        foreach (var school in order)
        {
            var group = tacs.Where(t => t.School == school).ToList();
            if (group.Count == 0) continue;
            options.Add(SchoolLabel(school));
            shown.Add(null!);
            skip.Add(options.Count - 1);
            foreach (var t in group)
            {
                // CL-08：地形制约——不可用战术标「※」（未装备语义，选中即提示不消耗回合）
                string mark = TacticTerrainOk(t) ? "" : "　※";
                options.Add(T2.T("battle.tacticCost", t.Name, t.Sp) + mark);
                shown.Add(t);
            }
        }
        Main.I.Ui.ShowMenu(T2.T("battle.tactic"), options, i =>
        {
            var tac = shown[i];
            if (tac == null) return;
            // CL-08：地形不可用=提示不释放（同 ※未装备语义）
            if (!TacticTerrainOk(tac)) { ShowBattleMessages(new List<string> { T2.T("battle.terrainBlock") }, ShowCommand); return; }
            if (cur.Mp < tac.Sp) { ShowBattleMessages(new List<string> { T2.T("battle.mpLack") }, ShowCommand); return; }
            if (tac.Target == "all") { _eng.ChooseTactic(tac.Id, 0); Pump(); }
            else BeginTarget(false, tac.Id);
        }, ShowCommand, cmdPos, cmdSize, skip);
    }

    /// <summary>school → 组头文案（字面量键，走 doc gate D4；顺序即 M6 清单序）。</summary>
    private static string SchoolLabel(string school) => school switch
    {
        "fire" => T2.T("battle.school.fire"),
        "water" => T2.T("battle.school.water"),
        "stone" => T2.T("battle.school.stone"),
        "heal" => T2.T("battle.school.heal"),
        _ => T2.T("battle.school.special"),
    };

    private List<(string id, ItemDef def, int count)> BagGoods()
    {
        var st = Main.I.State;
        return st.Bag.Keys
            .Select(id => (id, def: Main.I.Db.GetItem(id)))
            .Where(kv => kv.def != null && kv.def.Type == "consume")
            .Select(kv => (kv.id, kv.def!, st.Bag[kv.id]))
            .ToList();
    }

    // ===== 目标选择 =====

    private void BeginTarget(bool ally, string pending)
    {
        var list = ally ? _eng.Spec.Players : _eng.Spec.Enemies;
        // CL-15：招魂丹（revive）目标=倒地者，放行死者；其余仅存活者可点选
        bool allowDead = Main.I.Db.GetItem(pending)?.Effect == "revive";
        int first = list.FindIndex(b => allowDead || b.Alive);
        if (first < 0) { ShowCommand(); return; }
        _tmode = ally ? TargetMode.Ally : TargetMode.Enemy;
        _pending = pending;
        _tidx = first;
    }

    private void TargetInput()
    {
        var list = _tmode == TargetMode.Enemy ? _eng.Spec.Enemies : _eng.Spec.Players;
        // CL-15：招魂丹目标遍历含倒地者（allowDead = 该项为 revive 效果道具）
        bool allowDead = Main.I.Db.GetItem(_pending)?.Effect == "revive";
        if (Input.JustPressed(GAct.Down) || Input.JustPressed(GAct.Right))
        {
            int i = _tidx;
            for (int n = 0; n < list.Count; n++) { i = (i + 1) % list.Count; if (allowDead || list[i].Alive) { _tidx = i; break; } }
        }
        else if (Input.JustPressed(GAct.Up) || Input.JustPressed(GAct.Left))
        {
            int i = _tidx;
            for (int n = 0; n < list.Count; n++) { i = (i - 1 + list.Count) % list.Count; if (allowDead || list[i].Alive) { _tidx = i; break; } }
        }
        else if (Input.JustPressed(GAct.Confirm)) DoTarget();
        else if (Input.JustPressed(GAct.Cancel)) { _tmode = TargetMode.None; ShowCommand(); }
    }

    private void DoTarget()
    {
        var sel = _tmode == TargetMode.Enemy ? _eng.Spec.Enemies : _eng.Spec.Players;
        var t = sel.ElementAtOrDefault(_tidx);
        _tmode = TargetMode.None;
        // CL-15：revive 目标=倒地者（引擎 ChooseAttack/ChooseTactic 自带存活护栏）
        if (t == null) { ShowCommand(); return; }
        if (_pending == "attack") _eng.ChooseAttack(_tidx);
        else if (Main.I.Db.GetItem(_pending) != null) _eng.ChooseItem(_pending, _tidx);
        else _eng.ChooseTactic(_pending, _tidx);
        Pump();
    }

    // ===== 结算 =====

    private void Settle()
    {
        if (_settled) return;
        _settled = true;
        var res = _eng.Result;
        var st = Main.I.State;
        // 兵力/策略回写（战斗损伤持续生效）
        foreach (var b in _eng.Spec.Players)
            if (b.Inst != null) { b.Inst.Hp = b.Hp; b.Inst.Mp = b.Mp; }

        var msgs = new List<string>();
        if (res.Win)
        {
            // 仅参战名册（先头 5 + 军师规则）得经验；后备/未参战军师不得（CL-06）
            foreach (var b in _eng.Spec.Players)
            {
                var g = b.Inst;
                if (g == null) continue;
                g.Exp += res.ExpGained;
                int lv = g.Level;
                while (g.Exp >= BattleEngine.ExpNeed(g.Level))
                {
                    g.LevelUp();
                    if (g.Level >= 50) break;
                }
                msgs.Add(T2.T("settle.expEach", g.Name, res.ExpGained));
                if (g.Level > lv) msgs.Add(T2.T("field.trainUp", g.Name, g.Level));
            }
            st.Gold += res.GoldGained;
            msgs.Add(T2.T("settle.gold", res.GoldGained));
        }
        res.SettleMsgs.AddRange(msgs);
        if (msgs.Count > 0) ShowBattleMessages(msgs, () => _onEnd?.Invoke(res));
        else _onEnd?.Invoke(res);
    }

    // ===== 绘制 =====

    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, Rules.ViewportW, Rules.ViewportH), Pal.Black, true);
        var font = FontService.Resolve();
        var spec = _eng.Spec;

        // 敌军区（上区）
        float esp = 260f;
        float ecy = 230f;
        for (int i = 0; i < spec.Enemies.Count; i++)
        {
            var e = spec.Enemies[i];
            float cx = 420f + (i - (spec.Enemies.Count - 1) / 2f) * esp;
            DrawBattler(this, e, new Vector2(cx, ecy), i == _tidx && _tmode == TargetMode.Enemy);
        }

        // 我军区（下区）
        float psp = 230f;
        float pcy = 600f;
        for (int i = 0; i < spec.Players.Count; i++)
        {
            var p = spec.Players[i];
            float cx = 460f + (i - (spec.Players.Count - 1) / 2f) * psp;
            DrawBattler(this, p, new Vector2(cx, pcy), i == _tidx && _tmode == TargetMode.Ally);
        }

        // 行动顺序标记：当前指令者的 ▼
        var cur = _eng.Current();
        if (cur != null && _eng.Phase == "Command")
        {
            int i = cur.IsPlayer ? spec.Players.IndexOf(cur) : spec.Enemies.IndexOf(cur);
            if (i >= 0)
            {
                float cx = cur.IsPlayer
                    ? 460f + (i - (spec.Players.Count - 1) / 2f) * psp
                    : 420f + (i - (spec.Enemies.Count - 1) / 2f) * esp;
                float cy = cur.IsPlayer ? pcy : ecy;
                float bob = cur.IsPlayer ? 0 : Mathf.RoundToInt(Mathf.Sin(_anim * 6f) * 3f);
                DrawString(font, new Vector2(cx, cy + 70f + bob), "▼", HorizontalAlignment.Center, -1, 26, Pal.Accent);
            }
        }
    }

    /// <summary>单位表现：贴图立绘 + 名牌 + 兵力条（策略条仅我军）。c=脚下中心点。</summary>
    private void DrawBattler(Node2D d, Battler b, Vector2 c, bool targeted)
    {
        var font = FontService.Resolve();

        if (!b.Alive)
        {
            var sz = font.GetStringSize(b.Name, HorizontalAlignment.Left, -1, 22);
            d.DrawString(font, new Vector2(c.X - sz.X * 0.5f, c.Y), b.Name, HorizontalAlignment.Left, -1, 22, Pal.TextDim);
            d.DrawString(font, new Vector2(c.X - 10, c.Y - 10), "×", HorizontalAlignment.Left, -1, 30, Pal.Nes(0x16));
            return;
        }

        // 立绘（CL-56：贴图文件驱动——我军/敌军角色资产统一 140×140 全身立绘；我军按 120×120 缩略呈像，
// 名牌/兵力条叠在腰部（cl34_battle 实证版式延续）；敌军 140×140 全尺寸。缺失记 Assets.Missing 不代码自绘）
        if (b.IsPlayer)
        {
            Sprites.Face(d, new Vector2(c.X - 60f, c.Y - 74f), 120f, b.Id);
        }
        else
        {
            Sprites.Battler(d, new Vector2(c.X, c.Y - 70f), 140f, b.Id);
        }

        // 名牌 + 兵力条
        var nsz = font.GetStringSize(b.Name, HorizontalAlignment.Left, -1, 22);
        d.DrawString(font, new Vector2(c.X - nsz.X * 0.5f, c.Y + 4f), b.Name, HorizontalAlignment.Left, -1, 22,
            targeted ? Pal.Accent : Pal.TextMain);
        DrawBar(d, new Vector2(c.X, c.Y + 14f), 120f, (float)b.Hp / b.MaxHp, b.Hp * 2 >= b.MaxHp ? Pal.Nes(0x2A) : Pal.Nes(0x16));
        var hsz = font.GetStringSize($"{b.Hp}/{b.MaxHp}", HorizontalAlignment.Left, -1, 16);
        d.DrawString(font, new Vector2(c.X - hsz.X * 0.5f, c.Y + 44f), $"{b.Hp}/{b.MaxHp}", HorizontalAlignment.Left, -1, 16, Pal.TextDim);
        if (b.IsPlayer && b.MaxMp > 0)
            DrawBar(d, new Vector2(c.X, c.Y + 50f), 120f, (float)b.Mp / b.MaxMp, Pal.Nes(0x12));

        // 目标光标
        if (targeted)
        {
            float by = b.IsPlayer ? c.Y - 128f : c.Y - 152f;
            float bob = Mathf.RoundToInt(Mathf.Sin(_anim * 6f) * 3f);
            d.DrawString(font, new Vector2(c.X, by + bob), "▼", HorizontalAlignment.Center, -1, 26, Pal.Accent);
        }
    }

    private static void DrawBar(Node2D d, Vector2 c, float w, float ratio, Color fill)
    {
        var bg = new Rect2(c.X - w * 0.5f, c.Y, w, 8f);
        d.DrawRect(bg, Pal.Black, true);
        d.DrawRect(bg, Pal.Nes(0x2D), false, 1f);
        float r = Mathf.Clamp(ratio, 0f, 1f);
        if (r > 0f) d.DrawRect(new Rect2(bg.Position, new Vector2(w * r, 8f)), fill, true);
    }
}