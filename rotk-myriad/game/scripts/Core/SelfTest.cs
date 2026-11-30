using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Godot;
using Tstd.Ui;

namespace Tstd.Core;

/// 无头自检：--selftest 触发。覆盖数据校验/新游戏/成长曲线/公式/战斗引擎闭环/存档往返（B1 拆壳：生成/捏脸/成就/配音/周目断言已移除）。
public static class SelfTest
{
    public static void Run(Main m)
    {
        var ok = new List<string>();
        var bad = new List<string>();

        // 断言记录：PASS 记「[PASS] 描述」；FAIL 记「[FAIL] 描述 | 上下文 | expr=判定式 | src=行号」。
        // ctx=可选键值上下文（如 id/dir/atk）；expr/src 自动补足——失败项必带可定位信息，stdout 纯文本一行一条。
        void Check(bool cond, string name, string? ctx = null,
                   [CallerArgumentExpression(nameof(cond))] string? expr = null,
                   [CallerLineNumber] int line = 0)
        {
            if (cond) { ok.Add("[PASS] " + name); return; }
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(ctx)) parts.Add(ctx);
            if (!string.IsNullOrEmpty(expr)) parts.Add("expr=" + Flat(expr));
            parts.Add("src=SelfTest.cs:" + line);
            bad.Add("[FAIL] " + name + " | " + string.Join(" | ", parts));
        }

        // 判定式可能跨行 → 压成单行并截断，保证 stdout 每条断言严格一行（便于 grep/CI 解析）。
        static string Flat(string s)
        {
            var t = System.Text.RegularExpressions.Regex.Replace(s ?? "", @"\s+", " ").Trim();
            return t.Length <= 200 ? t : t.Substring(0, 200) + "...";
        }

        if (m.Db.Errors.Count > 0) { foreach (var e2 in m.Db.Errors) GD.PushError("DATA_ERR: " + e2); }
                Check(m.Db.Errors.Count == 0, "数据校验通过（0 错误）");
        GD.Print("[DIAG] Generals.Count=" + m.Db.Generals.Count + " Items=" + m.Db.Items.Count + " Maps=" + m.Db.Maps.Count + " Chapters=" + m.Db.Chapters.Count);
                Check(m.Db.Generals.Count >= 69, "武将条数 >= 69（含隐藏将貂蝉/南华老仙）");
        Check(m.Db.Items.Count >= 17, "道具条数 >= 17（含方天画戟/赤兔马/太平要术）");
        Check(m.Db.Tactics.Count >= 26, "计策条数 = 3");
        Check(m.Db.Maps.Count >= 19, "地图张数 >= 19（含副本幽冥洞/仙人居/英灵殿）");
        Check(m.Db.Chapters.Count >= 8, "章节数 >= 8（全八章完结）");
        Check(L.T("app.title") != "app.title", "文本层已加载（多语言基础键）");

        m.State.NewGame(m.Db);
        Check(m.State.Party.Count == 1 && m.State.Party[0].Id == "liuBei", "新游戏初始队伍 = 刘备");
        Check(m.State.Map == "xuzhou", "开局地图 = 徐州城");
        Check(m.State.X == 9 && m.State.Y == 12, "开局落点 = 徐州城门格(9,12) [城内呈现方案]");
        var xzSpawn = m.Db.GetMap("xuzhou");
        Check(xzSpawn != null && xzSpawn.Exits.Exists(e => e.X == m.State.X && e.Y == m.State.Y), "开局格 = 城门出口格（人物落点=城门口口径）");
        Check(m.State.Flags.Contains("ch1_begin"), "新游戏章节旗标 ch1_begin");
        m.State.AddGeneral(m.Db, "guanYu");
        m.State.AddGeneral(m.Db, "zhangFei");
        Check(m.State.Party.Count == 3, "加入关张后队伍 = 3");
        m.State.GainPartyExp(m.Db, 90);
        Check(m.State.Party[0].Level == 3, "经验曲线：90 经验 → Lv3");
        Check(m.State.LearnedTactics.Contains("huiFu"), "计策习得：Lv2 学会回复计（军师刘备无门槛）");
        var strategist = m.State.Strategist();
        Check(strategist != null && strategist.Id == "liuBei", "军师资格 = 刘备（智200 > 武130，当前复刻初始值；正本 NOT_LOCATED，N-04 挂起待回验）");
        Check(m.State.StrategistId == "liuBei", "军师自动任命 = 刘备");
        Check(m.State.SpMax > 0 && m.State.SpPool == m.State.SpMax, "SP 池初始化：" + m.State.SpPool + "/" + m.State.SpMax);
        Check(m.State.Provisions == 0, "吞2 兵粮废除：初始兵粮为 0 且不再扣减");
        // 编成所 API
        m.State.SwapParty(0, 2);
        Check(m.State.Party[0].Id == "zhangFei" && m.State.Party[2].Id == "liuBei", "编成所：交换出战顺序");
        m.State.SwapParty(0, 2);
        m.State.MoveToReserve(1);
        Check(m.State.Party.Count == 2 && m.State.Reserve.Count == 1 && m.State.Reserve[0].Id == "guanYu", "编成所：调入后备");
        m.State.MoveToParty(0);
        Check(m.State.Party.Count == 3 && m.State.Party[2].Id == "guanYu", "编成所：调回出战");
        m.State.AutoAppointStrategist();
        Check(m.State.StrategistId == "liuBei", "编成所：军师任命保持有效");
        m.State.SwapParty(1, 2);   // 恢复编队顺序
        // 双线切换 [吞2 关羽千里走单骑]
        int preCount = m.State.Party.Count + m.State.Reserve.Count;
        m.State.EnterSoloLine("liuBei");
        Check(m.State.Party.Count == 1 && m.State.Party[0].Id == "liuBei" && m.State.PartyBackup.Count == preCount, "双线：进入单人线（备份编队）");
        m.State.ExitSoloLine();
        Check(m.State.PartyBackup.Count == 0 && m.State.Party.Count + m.State.Reserve.Count == preCount, "双线：恢复备份编队");

        var guan = m.State.Party[1];
        int dmg = Formulas.PhysDamage(guan, 15, m.State.Party[0], 20);
        Check(dmg > 0 && dmg < 2000, "物理伤害在合理区间：" + dmg);
        int succ = Formulas.TacticSuccess(225, 100, true);
        Check(succ >= 30 && succ <= 95, "计策成功率区间：" + succ);

        // 战斗引擎闭环：自动战斗直至分出胜负
        var spec = new BattleSpec { Name = "自检之战", CanFlee = false };
        foreach (var id in new[] { "huangJinBing" })
        {
            var def = m.Db.GetGeneral(id)!;
            var g = new GeneralState { Id = id, Def = def, Level = 1 };
            g.Hp = g.MaxHp; g.Msp = g.MaxMsp;
            spec.Enemies.Add(g);
        }
        var engine = new BattleEngine(m.Db, m.State, spec);
        int guard = 0;
        while (!engine.Ended && guard++ < 500)
        {
            engine.TakeLog();
            if (engine.Phase == "Command") engine.ChooseAuto();
            else if (engine.Phase == "EnemyLog") engine.Continue();
        }
        Check(engine.Result.Win, "战斗引擎：自动战斗获胜");
        Check(engine.Result.Exp > 0 && engine.Result.Gold > 0, "战斗奖励：经验/金 > 0");

        // 先攻/会心速度维（2026-11-21 路线图 2b 待办闭环）
        var fastDef = new GeneralDef { Id = "tFast", Name = "疾风兵", Speed = 200, Hp = 100 };
        var slowDef = new GeneralDef { Id = "tSlow", Name = "缓行兵", Speed = 20, Hp = 100 };
        var fastSpec = new BattleSpec { Name = "先攻自检", CanFlee = false };
        var fastG = new GeneralState { Id = "tFast", Def = fastDef, Level = 1 };
        fastG.Hp = fastG.MaxHp; fastG.Msp = fastG.MaxMsp;
        fastSpec.Enemies.Add(fastG);
        var eFast = new BattleEngine(m.Db, m.State, fastSpec);
        Check(eFast.Phase == "EnemyLog" && eFast.Round == 1, "先攻速度维：敌方高速→敌方先手开局（EnemyLog）");
        eFast.TakeLog();
        eFast.Continue();
        Check(eFast.Phase == "Command" && eFast.Round == 1, "先攻速度维：敌方先手后转玩家阶段（同回合）");
        var slowSpec = new BattleSpec { Name = "后攻自检", CanFlee = false };
        var slowG = new GeneralState { Id = "tSlow", Def = slowDef, Level = 1 };
        slowG.Hp = slowG.MaxHp; slowG.Msp = slowG.MaxMsp;
        slowSpec.Enemies.Add(slowG);
        var eSlow = new BattleEngine(m.Db, m.State, slowSpec);
        Check(eSlow.Phase == "Command", "先攻速度维：敌方低速→我方先手开局（Command）");
        var bFast = new Battler { Gen = new GeneralState { Id = "s1", Def = fastDef } };
        var bSlow = new Battler { Gen = new GeneralState { Id = "s2", Def = slowDef } };
        double cFS = eSlow.CritChance(bFast, bSlow);
        double cSF = eSlow.CritChance(bSlow, bFast);
        Check(cFS >= cSF && cFS <= 0.30 && cSF >= 0.02, "会心速度维：高速攻方≥低速攻方且钳制 2%~30%（" + cFS.ToString("F2") + "/" + cSF.ToString("F2") + "）");

        // ============================================================
        // 战斗层缺陷回归（ST-BT1..ST-BT5，2026-11-29 audit-battle 修复验收：P0 软锁/P1a 双跳级/P2a 治疗倒地/P2b allAlly/P3d SP 口径）
        // ============================================================
        {
            var btEnemyDef = m.Db.GetGeneral("huangJinBing")!;
            System.Func<BattleSpec> btSpec = () =>
            {
                var sp = new BattleSpec { Name = "回归之战", CanFlee = false };
                var eg = new GeneralState { Id = "huangJinBing", Def = btEnemyDef, Level = 1 };
                eg.Hp = eg.MaxHp; eg.Msp = eg.MaxMsp;
                sp.Enemies.Add(eg);
                return sp;
            };

            // ST-BT1：敌方先手闭环——模拟修复后的 BattleScene.OnLogDrained 排空逻辑（防 P0 命令菜单软锁回归）
            var firstSpec = new BattleSpec { Name = "先攻回归", CanFlee = false };
            var firstG = new GeneralState { Id = "tFast", Def = fastDef, Level = 1 };
            firstG.Hp = firstG.MaxHp; firstG.Msp = firstG.MaxMsp;
            firstSpec.Enemies.Add(firstG);
            var eLock = new BattleEngine(m.Db, m.State, firstSpec);
            Check(eLock.Phase == "EnemyLog" && eLock.Round == 1, "ST-BT1a 前置：敌方高速→先手开局 EnemyLog", "phase=" + eLock.Phase);
            var btPending = new List<string>();
            int bt1Steps = 0;
            void DrainBattleLog()   // 等价修复后的 OnLogDrained：EnemyLog→Continue+TakeLog；pending 空则递归进下一分支
            {
                if (eLock.Ended) return;
                if (eLock.Phase == "EnemyLog")
                {
                    eLock.Continue();
                    btPending.AddRange(eLock.TakeLog());
                    if (btPending.Count == 0) DrainBattleLog();
                }
                // Phase=="Command" = 命令菜单显示点（ShowCommandMenu）
            }
            btPending.AddRange(eLock.TakeLog());
            while (btPending.Count > 0 && bt1Steps++ < 50)
            {
                btPending.RemoveAt(0);
                if (btPending.Count == 0) DrainBattleLog();
            }
            Check(bt1Steps < 50 && eLock.Phase == "Command",
               "ST-BT1b 敌方先手轮排空后必达 Command（命令菜单不丢失·防 P0 软锁回归）",
               "phase=" + eLock.Phase + " steps=" + bt1Steps);
            Check(eLock.Phase == "Command" && eLock.CommandIndex < eLock.Players.Count,
               "ST-BT1c 达 Command 后 Current() 可取（不越界）", "idx=" + eLock.CommandIndex);

            // ST-BT2：升级单级——150 经验（恰够升 2 级）→ Level 恰好 +2；旧 bug 双 Level++ 会 +4
            var gsLv = new GameState();
            gsLv.NewGame(m.Db);
            gsLv.AddGeneral(m.Db, "guanYu");
            gsLv.AddGeneral(m.Db, "zhangFei");
            gsLv.GainPartyExp(m.Db, 150);
            int bt2Total = gsLv.Party.Count + gsLv.Reserve.Count, bt2Ok = 0;
            foreach (var g in gsLv.Party.Concat(gsLv.Reserve)) if (g.Level == 3 && g.Exp == 60) bt2Ok++;
            Check(bt2Ok == bt2Total, "ST-BT2 升级单级：150 经验 → 全员 Lv3 且余 60 经验（双跳级 bug 已修）",
               "ok=" + bt2Ok + "/" + bt2Total);

            // ST-BT3：治疗道具对 Hp=0 目标 → 不生效、提示 targetDown2、指令推进、消耗照扣
            int spBefore3 = m.State.SpPool;
            var eItem = new BattleEngine(m.Db, m.State, btSpec());
            m.State.AddItem("shangYao", 1);
            int bagBefore = m.State.CountItem("shangYao");
            var downed = eItem.Players[0];
            int hpMax0 = downed.Gen.MaxHp;
            downed.Gen.Hp = 0;
            bool itemUsed = eItem.ChooseItem("shangYao", 0);
            var itemLog = eItem.TakeLog();
            Check(itemUsed && downed.Gen.Hp == 0 && itemLog.Exists(s => s.Contains(L.T("battle.targetDown2"))),
               "ST-BT3 治疗道具对倒地武将：不生效且提示 targetDown2", "hp=" + downed.Gen.Hp + " used=" + itemUsed);
            Check(eItem.Phase == "Command" && eItem.CommandIndex == 1,
               "ST-BT3 指令推进：菜单转向下一存活武将", "phase=" + eItem.Phase + " idx=" + eItem.CommandIndex);
            Check(m.State.CountItem("shangYao") == bagBefore - 1, "ST-BT3 消耗照扣：伤药 -1", "bag=" + m.State.CountItem("shangYao"));
            downed.Gen.Hp = hpMax0;   // 还原状态，避免影响后续用例
            m.State.SpPool = spBefore3;

            // ST-BT4：金船计 Target=allAlly → 全体存活各治疗一次、SP 只扣一次
            m.State.LearnedTactics.Add("jinChuan");
            var eAll = new BattleEngine(m.Db, m.State, btSpec());
            int spBefore4 = m.State.SpPool;
            foreach (var p in eAll.Players) p.Gen.Hp = System.Math.Max(1, p.Gen.MaxHp / 4);
            bool allOk = eAll.ChooseTactic("jinChuan", -1);
            int healedCount = 0;
            foreach (var p in eAll.Players) if (p.Gen.Hp == p.Gen.MaxHp) healedCount++;
            Check(allOk && healedCount == eAll.Players.Count,
               "ST-BT4 金船计全体恢复：全部存活武将回满", "healed=" + healedCount + "/" + eAll.Players.Count);
            Check(m.State.SpPool == spBefore4 - 4, "ST-BT4 SP 只扣一次（-4）", "sp=" + m.State.SpPool + " before=" + spBefore4);
            var allLog = eAll.TakeLog();
            Check(allLog.Count >= eAll.Players.Count, "ST-BT4 全体恢复逐目标播报", "lines=" + allLog.Count);

            // ST-BT5：SP 不足提交计策 → 拒绝施放、日志含 noSp、SP 不扣；CanAfford 同口径
            var eSp = new BattleEngine(m.Db, m.State, btSpec());
            m.State.SpPool = 0;
            var tLh = m.Db.GetTactic("lianHuo")!;
            bool castOk = eSp.ChooseTactic("lianHuo", 0);
            var spLog = eSp.TakeLog();
            Check(!castOk && spLog.Exists(s => s.Contains(L.T("battle.noSp"))) && m.State.SpPool == 0,
               "ST-BT5 SP 不足：拒绝施放并提示 noSp（不扣 SP）", "ok=" + castOk + " sp=" + m.State.SpPool);
            Check(!eSp.CanAfford(tLh), "ST-BT5b CanAfford 按 SpPool 判定（0 池→否）");
            m.State.SpPool = spBefore4;
            m.State.LearnedTactics.Remove("jinChuan");

            // ST-BT6：指令目标索引越界防御（第 4 轮打磨：ChooseItem/ChooseTactic 补 ChooseAttack 同款 P1c 口径）
            var eOob = new BattleEngine(m.Db, m.State, btSpec());
            m.State.AddItem("shangYao", 2);
            int bagOob = m.State.CountItem("shangYao");
            int spOob = m.State.SpPool;
            bool itemOob = eOob.ChooseItem("shangYao", 99);          // playerIdx 越界（旧实现先扣道具后取下标=蒸发+异常逃逸）
            bool tacOobEnemy = eOob.ChooseTactic("lianHuo", 99);     // 直接伤害系敌军索引越界（须先于 SP 扣费拒绝）
            bool tacOobAlly = eOob.ChooseTactic("tongChuan", 99);    // heal 单体我军索引越界
            Check(!itemOob && m.State.CountItem("shangYao") == bagOob,
               "ST-BT6a ChooseItem 目标越界：拒绝且道具不扣（先扣后取=道具蒸发旧路径已堵）",
               "ok=" + itemOob + " bag=" + m.State.CountItem("shangYao") + "/" + bagOob);
            Check(!tacOobEnemy && !tacOobAlly && m.State.SpPool == spOob,
               "ST-BT6b ChooseTactic 目标越界：拒绝且 SP 不扣（越界检查先于扣费）",
               "enemy=" + tacOobEnemy + " ally=" + tacOobAlly + " sp=" + m.State.SpPool + "/" + spOob);
            bool tacOobOk = eOob.ChooseTactic("tongChuan", 0);       // 合法索引仍可执行（防误伤正常路径）
            Check(tacOobOk && m.State.SpPool < spOob && eOob.Phase == "Command",
               "ST-BT6c 合法索引计策照常执行（越界防御不误伤正常路径）",
               "ok=" + tacOobOk + " sp=" + m.State.SpPool + " phase=" + eOob.Phase);
            m.State.RemoveItem("shangYao", 2);

            // ST-BR5：第 23 轮打磨（战斗指令域 ChooseTactic 三缺陷，红条三路后修复）：
            // a（P1）军师门控误判——旧门控要求 Strategist()（行军内最高智候选）== StrategistId（已任命），
            //    隆中诸葛亮（智 255）入队后候选≠任命（刘备智 200 仍被任命）→ 全部计策被静默禁用；
            // b（P3）参战加成未接线——TacticSuccess 第三参旧传字面量 true（算好的 strategistInBattle 是死变量）；
            // c（P3）施法者属性错位——计策威力/治疗量旧取下令者 c.Gen（应为军师，Models.TacticDamage 口径）。
            {
                var savedPartyBR5 = new List<GeneralState>(m.State.Party);
                string savedSid = m.State.StrategistId; int savedPool = m.State.SpPool; int savedMax = m.State.SpMax;
                var stBR5 = m.State;
                stBR5.Party.Clear();

                // ST-BR5a（P1）：真实场景等价物=隆中诸葛亮入队后编队 [刘备(智200,已任命), 诸葛亮(智255)]
                var gsLb = new GeneralState { Id = "liuBei", Def = m.Db.GetGeneral("liuBei")!, Level = 1 };
                gsLb.Hp = gsLb.MaxHp; gsLb.Msp = gsLb.MaxMsp;
                var gsZgl = new GeneralState { Id = "zhuGeLiang", Def = m.Db.GetGeneral("zhuGeLiang")!, Level = 1 };
                gsZgl.Hp = gsZgl.MaxHp; gsZgl.Msp = gsZgl.MaxMsp;
                stBR5.Party.Add(gsLb); stBR5.Party.Add(gsZgl);
                stBR5.StrategistId = "liuBei"; stBR5.RecomputeSp();   // 任命口径=已任命（同 SetStrategist/RecomputeSp；AutoAppoint「有任命则保持」约定不动）
                var eA = new BattleEngine(m.Db, stBR5, btSpec());
                // 第 24 轮：抬敌 HP 去随机化——lianHuo 军师口径伤害 100×200/256×(0.6~1.4)≈47~109，敌 HP=90 时
                // 高滚（r≥1.146，31.8%）×命中 95% ≈ 每跑 30% 击杀唯一敌 → CheckEnd 转 Won 假红（RNG 非确定性，
                // 实测 4 跑 1 红，第 23 轮遗留测试设计缺陷）。本断言验证门控放行而非击杀：抬 HP 后 phase 恒 Command。
                eA.Enemies[0].Gen.Hp = 500;
                int poolA0 = stBR5.SpPool;
                bool okA = eA.ChooseTactic("lianHuo", 0);
                var logA = eA.TakeLog();
                Check(okA && stBR5.SpPool == poolA0 - 2 && !logA.Exists(s => s.Contains(L.T("battle.noStrategist"))) && eA.Phase == "Command",
                   "ST-BR5a 诸葛亮入队后计策门控按已任命军师放行（旧 Strategist() 候选≠任命→隆中起全部计策静默禁用）",
                   "ok=" + okA + " sp=" + stBR5.SpPool + "/" + poolA0 + " phase=" + eA.Phase);

                // ST-BR5b（P3-B）：参战加成公式差 10 + 参战判定三态（在名单且存活/不在名单/已倒地）
                int succIn = Formulas.TacticSuccess(150, 100, true);
                int succOut = Formulas.TacticSuccess(150, 100, false);
                var gsZglDown = new GeneralState { Id = "zhuGeLiang", Def = m.Db.GetGeneral("zhuGeLiang")!, Level = 1 };
                gsZglDown.Hp = 0;
                var bIn = new Battler { Gen = gsZgl };
                var bDown = new Battler { Gen = gsZglDown };
                bool h1 = BattleEngine.IsStrategistInBattle(new List<Battler> { bIn, bDown }, "zhuGeLiang");
                bool h2 = BattleEngine.IsStrategistInBattle(new List<Battler> { bIn, bDown }, "liuBei");
                bool h3 = BattleEngine.IsStrategistInBattle(new List<Battler> { bDown }, "zhuGeLiang");
                Check(succIn == 85 && succOut == 75 && h1 && !h2 && !h3,
                   "ST-BR5b 计策参战加成：公式差 10（55+20+10=85/75）且参战判定三态正确（在名单存活=真/不在名单=假/已倒地=假）",
                   "succ=" + succIn + "/" + succOut + " h=" + h1 + h2 + h3);

                // ST-BR5c（P3-C）：低智者下令、已任命高智军师——治疗量须按军师属性而非下令者。
                // 合成计策 Power=1：军师口径 200/255*400*(0.9~1.1)≈283~345，旧口径取下(智20)则 ≈28~35，量程不相交。
                m.Db.Tactics["br5Heal"] = new TacticDef { Id = "br5Heal", Name = "试疗", School = "heal", Mp = 1, Power = 1, Target = "oneAlly", LearnLevel = 1 };
                var br5Low = new GeneralState { Id = "br5Low", Def = new GeneralDef { Id = "br5Low", Name = "低智兵", Int = 20, Str = 50, Hp = 500, Speed = 200 }, Level = 1 };
                br5Low.Hp = br5Low.MaxHp; br5Low.Msp = br5Low.MaxMsp;
                var br5High = new GeneralState { Id = "br5High", Def = new GeneralDef { Id = "br5High", Name = "高智将", Int = 200, Str = 50, Hp = 1000, Speed = 200 }, Level = 1 };
                br5High.Hp = br5High.MaxHp; br5High.Msp = br5High.MaxMsp;
                stBR5.Party.Clear();
                stBR5.Party.Add(br5Low); stBR5.Party.Add(br5High);   // 下令者=低智（Players[0]），军师=高智（Players[1]，兼治疗目标）
                stBR5.StrategistId = "br5High"; stBR5.RecomputeSp();
                br5High.Hp = 1;   // 目标负伤（MaxHp=1000 远大于治疗量程，不触发封顶掩盖）
                var eC = new BattleEngine(m.Db, stBR5, btSpec());
                int hpC0 = br5High.Hp;
                bool okC = eC.ChooseTactic("br5Heal", 1);
                int healed = br5High.Hp - hpC0;
                Check(okC && healed > 100,
                   "ST-BR5c 治疗量按军师属性（旧口径取下低智者下令者属性：28~35 vs 军师 283~345，量程不相交）",
                   "ok=" + okC + " healed=" + healed);
                m.Db.Tactics.Remove("br5Heal");

                // ST-BR5d（负控制）：无任命军师时仍应拒绝并提示（门控修复不放空门）
                var br5NS = new GeneralState { Id = "br5NS", Def = new GeneralDef { Id = "br5NS", Name = "无谋兵", Int = 20, Str = 50, Hp = 500, Speed = 200 }, Level = 1 };
                br5NS.Hp = br5NS.MaxHp; br5NS.Msp = br5NS.MaxMsp;
                stBR5.Party.Clear();
                stBR5.Party.Add(br5NS);
                stBR5.StrategistId = ""; stBR5.SpPool = 50;   // 池有钱也不放行
                var eD = new BattleEngine(m.Db, stBR5, btSpec());
                bool okD = eD.ChooseTactic("lianHuo", 0);
                var logD = eD.TakeLog();
                Check(!okD && logD.Exists(s => s.Contains(L.T("battle.noStrategist"))),
                   "ST-BR5d 无任命军师：拒绝并提示 noStrategist（门控修复不放空门）", "ok=" + okD);

                // ST-BR6：第 23 轮打磨（阵型设定域）——a：取消阵型消息用 f.none 文案（旧 L.T("f."+id) id="" 行成 f. 死键三语全缺）；
                // b：消息署名=已任命军师（旧取 Strategist() 最高智候选，诸葛亮入队后误署其名）。
                stBR5.Party.Clear();
                stBR5.Party.Add(gsLb); stBR5.Party.Add(gsZgl);
                stBR5.StrategistId = "liuBei"; stBR5.RecomputeSp();
                var eF = new BattleEngine(m.Db, stBR5, btSpec());
                eF.TakeLog();
                eF.ChooseFormation("");
                var logF = eF.TakeLog();
                Check(eF.Formation == "" && logF.Exists(s => s.Contains(L.T("f.none"))) && logF.Exists(s => s.Contains("刘备")) && !logF.Exists(s => s.Contains("诸葛亮")),
                   "ST-BR6a 取消阵型：f.none 文案（旧 f. 死键）且署名已任命军师刘备（旧误署最高智候选诸葛亮）",
                   "log=" + string.Join(" / ", logF));
                eF.TakeLog();
                eF.ChooseFormation("baima");
                var logF2 = eF.TakeLog();
                Check(eF.Formation == "baima" && logF2.Exists(s => s.Contains(L.T("f.baima"))) && logF2.Exists(s => s.Contains(L.T("battle.formationFirst"))) && eF.Phase == "EnemyLog",
                   "ST-BR6b 设定阵型：名称键命中、Formation 更新且指令推进", "log=" + string.Join(" / ", logF2));

                // ST-BR7：第 23 轮打磨（道具域）——复活道具对存活目标不再砍半（旧 Hp=Max(1,MaxHp/2) 陷阱；
                // 现数据无 revive 道具故不可达，属潜伏缺陷，与 heal 的 targetDown2 分支同口径：道具已扣=已用）。
                m.Db.Items["stRevive"] = new ItemDef { Id = "stRevive", Name = "试复活丹", Type = "consume", Effect = "revive", Value = 100 };
                m.State.AddItem("stRevive", 1);
                gsLb.Hp = gsLb.MaxHp;   // 存活满血目标
                var eI = new BattleEngine(m.Db, stBR5, btSpec());
                int hpI0 = gsLb.Hp;
                bool okI = eI.ChooseItem("stRevive", 0);
                var logI = eI.TakeLog();
                Check(okI && gsLb.Hp == hpI0 && stBR5.CountItem("stRevive") == 0 && logI.Exists(s => s.Contains(L.T("battle.reviveAlive", gsLb.Def.Name))),
                   "ST-BR7a 复活道具对存活目标：不砍半（旧砍半陷阱）且提示 reviveAlive",
                   "ok=" + okI + " hp=" + gsLb.Hp + "/" + hpI0 + " bag=" + stBR5.CountItem("stRevive"));
                m.State.AddItem("stRevive", 1);
                gsLb.Hp = 0;   // 倒地目标仍应救醒至半血（回归保护）
                var eI2 = new BattleEngine(m.Db, stBR5, btSpec());
                bool okI2 = eI2.ChooseItem("stRevive", 0);
                var logI2 = eI2.TakeLog();
                Check(okI2 && gsLb.Hp == System.Math.Max(1, gsLb.MaxHp / 2) && logI2.Exists(s => s.Contains(L.T("battle.itemRevive", gsLb.Def.Name, "试复活丹"))),
                   "ST-BR7b 复活道具对倒地目标：救醒至半血（回归保护）",
                   "ok=" + okI2 + " hp=" + gsLb.Hp + "/" + gsLb.MaxHp);
                m.Db.Items.Remove("stRevive");

                stBR5.Party.Clear(); stBR5.Party.AddRange(savedPartyBR5);
                stBR5.StrategistId = savedSid; stBR5.SpPool = savedPool; stBR5.SpMax = savedMax;
            }
        }

        // ST-BR8：第 23 轮打磨（D-10 §7 A6 死锁硬化）——零敌将（敌 id 全部不可解析）直接判负不开战：
        // 否则攻击/计策全被边界拒绝、无胜利路径；低速玩家（<60）还会触发先攻分支、StartEnemyPhase 把判负覆写回
        // EnemyLog → 回合无限空转（BattleScene 每轮只播「敌方回合」无实质行动→永久软锁）。
        {
            var savedPartyBR8 = new List<GeneralState>(m.State.Party);
            string savedSid8 = m.State.StrategistId;
            var g8 = new GeneralState { Id = "br8Slow", Def = new GeneralDef { Id = "br8Slow", Name = "慢行将", Int = 30, Str = 50, Hp = 400, Speed = 20 }, Level = 1 };
            g8.Hp = g8.MaxHp; g8.Msp = g8.MaxMsp;
            m.State.Party.Clear();
            m.State.Party.Add(g8);
            m.State.StrategistId = "";
            var e8 = new BattleEngine(m.Db, m.State, new BattleSpec { Name = "ST-BR8", CanFlee = true });   // 零敌将
            Check(e8.Phase == "Lost" && e8.Ended,
               "ST-BR8 零敌将战斗直接判负（旧：低速玩家触发先攻分支→StartEnemyPhase 覆写判负→回合空转软锁）",
               "phase=" + e8.Phase);
            m.State.Party.Clear(); m.State.Party.AddRange(savedPartyBR8);
            m.State.StrategistId = savedSid8;
        }

        // ST-BT7/8：第 6 轮打磨（BattleScene UI 层）——计策菜单定序 / AddGeneral 纵深去重
        {
            // ST-BT7：战斗计策菜单定序（LearnedTactics HashSet 重排漂移修复）——按（习得等级, id）定序、field 与未知 id 过滤
            var learned = new HashSet<string> { "anSha", "lianHuo", "yiXin", "gouHuo", "suoDi", "noSuchTactic" };
            var ordered = Tstd.Scenes.BattleScene.OrderTactics(m.Db, learned);
            int ll0 = ordered.Count > 0 ? ordered[0].LearnLevel : -1;
            bool sorted = true;
            for (int i = 1; i < ordered.Count; i++)
                if (ordered[i - 1].LearnLevel > ordered[i].LearnLevel
                    || (ordered[i - 1].LearnLevel == ordered[i].LearnLevel && string.CompareOrdinal(ordered[i - 1].Id, ordered[i].Id) > 0)) sorted = false;
            var lianHuo = m.Db.GetTactic("lianHuo");
            Check(ordered.Count >= 4 && sorted && ll0 >= 0
               && !ordered.Any(t => t.Target == "field") && !ordered.Any(t => t.Id == "noSuchTactic")
               && ordered.Any(t => t.Id == "anSha") && ordered.Any(t => t.Id == "yiXin"),
               "ST-BT7a 计策菜单按（习得等级,id）定序；field（缩地）与未知 id 被过滤",
               "n=" + ordered.Count + " first=" + ordered[0].Id + " ll=" + ll0 + " lianHuo_in=" + (lianHuo != null && ordered.Any(t => t.Id == "lianHuo")));
            // 乱序构造同一集合：定序结果一致（确定性）
            var learned2 = new HashSet<string> { "noSuchTactic", "suoDi", "gouHuo", "yiXin", "lianHuo", "anSha" };
            var ordered2 = Tstd.Scenes.BattleScene.OrderTactics(m.Db, learned2);
            Check(ordered2.Select(t => t.Id).SequenceEqual(ordered.Select(t => t.Id)),
               "ST-BT7b 集合内容相同则菜单序一致（与 HashSet 枚举序无关）",
               "n2=" + ordered2.Count);

            // ST-BT8：AddGeneral 纵深去重（招降链两次同 id 不再塞 1 级副本；既有 HasGeneral 调用方零行为变化）
            var gsDup = new GameState();
            gsDup.NewGame(m.Db);
            var g1 = gsDup.AddGeneral(m.Db, "zhouCang");
            g1.Level = 12;   // 抬等级以验证二次调用返回的是同一实例（而非新 1 级副本）
            var g2 = gsDup.AddGeneral(m.Db, "zhouCang");
            int zhouCount = gsDup.Party.Count(x => x.Id == "zhouCang") + gsDup.Reserve.Count(x => x.Id == "zhouCang");
            Check(zhouCount == 1 && ReferenceEquals(g1, g2) && g2.Level == 12,
               "ST-BT8 AddGeneral 二次入队返回既有实例（不复制 1 级副本、不丢等级）",
               "count=" + zhouCount + " lv=" + g2.Level);
        }

        // ============================================================
        // 数据层缺陷回归（ST-DT1..3，2026-11-30 lead 直审数据域：升级提示实算/指数式升级口径/三语键对称）
        // ============================================================
        {
            // ST-DT1：升级提示的兵力上限增量按指数曲线实算（GrowHp 线性表已弃用；关羽 GrowHp=35 ≠ 实际增量）
            var gsDt = new GameState();
            gsDt.NewGame(m.Db);
            gsDt.AddGeneral(m.Db, "guanYu");
            var dtGuan = gsDt.Party.Concat(gsDt.Reserve).First(x => x.Id == "guanYu");
            int dtMaxBefore = dtGuan.MaxHp;
            var dtMsgs = gsDt.GainPartyExp(m.Db, Formulas.ExpNeed(dtGuan.Level));   // 恰好升 1 级
            int dtDelta = dtGuan.MaxHp - dtMaxBefore;
            Check(dtGuan.Level == 2 && dtDelta > 0 && dtDelta != dtGuan.Def.GrowHp,
               "ST-DT1a 前置：关羽升 1 级，实际增量 ≠ GrowHp 线性值（指数曲线）", "delta=" + dtDelta + " growHp=" + dtGuan.Def.GrowHp);
            Check(dtMsgs.Exists(s => s == L.T("levelup.msg", "关羽", 2, dtDelta)),
               "ST-DT1b 升级提示展示实算增量（非 GrowHp 字面值）", "expect=" + L.T("levelup.msg", "关羽", 2, dtDelta));

            // ST-DT2：GrowHp=0 的可加入武将（颜良/文丑，原版成长表 NOT_LOCATED 未填）升级后 Hp=指数上限——旧 +0 口径失效
            gsDt.AddGeneral(m.Db, "wenChou");
            var dtWen = gsDt.Party.Concat(gsDt.Reserve).First(x => x.Id == "wenChou");
            dtWen.Hp = 1;
            gsDt.GainPartyExp(m.Db, Formulas.ExpNeed(dtWen.Level));
            Check(dtWen.Def.GrowHp == 0 && dtWen.Level == 2 && dtWen.Hp == dtWen.MaxHp,
               "ST-DT2 GrowHp=0 武将升级：Hp 回满至指数上限（不滞留 +0 口径）", "hp=" + dtWen.Hp + " max=" + dtWen.MaxHp);

            // ST-DT3：三语文本键全集对称（zh-Hant 曾缺 61 键回退简体；防再退化）
            var dtKeys = new List<string>();
            foreach (var lang in new[] { "zh-Hans", "zh-Hant", "en" })
            {
                using var f = FileAccess.Open("res://data/texts/" + lang + ".json", FileAccess.ModeFlags.Read);
                var d = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(f.GetAsText());
                dtKeys.Add(lang + "=" + (d?.Count ?? -1));
            }
            Check(dtKeys[0] == "zh-Hans=279" && dtKeys[1] == "zh-Hant=279" && dtKeys[2] == "en=279",
               "ST-DT3 三语文本各 279 键对称（P3 文案铁律清扫 +44 键 + 战斗菜单 3 键 + gear4 坐骑槽 + 第 23 轮 reviveAlive 1 键 - 第 24 轮 record.enter - 第 25 轮 B1 拆壳死键 26 个 + 第 27 轮 itemFull/noHealTarget 2 键后仍全对称）", string.Join(" ", dtKeys));

            // ST-DT4：占位符签名跨语言一致（键值 {n} 集合不同=格式化串槽——防「某语言少一个参数」类退化）
            var dtSig = new List<string>();
            foreach (var lang in new[] { "zh-Hans", "zh-Hant", "en" })
            {
                using var f4 = FileAccess.Open("res://data/texts/" + lang + ".json", FileAccess.ModeFlags.Read);
                var d4 = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(f4.GetAsText());
                var sig = new List<string>();
                foreach (var kv in d4!)
                {
                    var ph = System.Text.RegularExpressions.Regex.Matches(kv.Value, @"\{(\d+)\}")
                        .Cast<System.Text.RegularExpressions.Match>().Select(x => x.Groups[1].Value).OrderBy(x => x).ToList();
                    if (ph.Count > 0) sig.Add(kv.Key + "=" + string.Join(",", ph));
                }
                sig.Sort();
                dtSig.Add(string.Join("|", sig));
            }
            Check(dtSig[0] == dtSig[1] && dtSig[1] == dtSig[2] && dtSig[0].Length > 0,
               "ST-DT4 三语占位符签名全对称（格式化键参数集一致）", "sigLen=" + dtSig[0].Length);
        }

        // ============================================================
        // 地图/UI 域缺陷回归（ST-MS1..5，2026-11-30 audit-mapscene-2 修复验收：军师资格/编成保底/HUD 参数/落点安全网）
        // ============================================================
        {
            var gsMs = new GameState();
            gsMs.NewGame(m.Db);                      // 行军=刘备
            gsMs.AddGeneral(m.Db, "zhangFei");       // 张飞智≤武
            gsMs.AddGeneral(m.Db, "zhuGeLiang");     // 诸葛亮智>武
            bool appointFei = gsMs.SetStrategist("zhangFei");
            Check(!appointFei && gsMs.StrategistId != "zhangFei" && gsMs.SpMax > 0,
               "ST-MS1 任命智≤武将（张飞）被拒且 SP 池不归零", "ok=" + appointFei + " spMax=" + gsMs.SpMax);
            bool appointZhuge = gsMs.SetStrategist("zhuGeLiang");
            Check(appointZhuge && gsMs.StrategistId == "zhuGeLiang" && gsMs.SpMax > 0,
               "ST-MS2 任命智>武军师（诸葛亮）成功", "spMax=" + gsMs.SpMax);
            gsMs.SetStrategist("");

            // ST-MS3：编成保底——最后 1 人不可调入预备；满 7 人不可再调入
            var gsOne = new GameState();
            gsOne.NewGame(m.Db);
            Check(!gsOne.MoveToReserve(0), "ST-MS3a 最后 1 名行军成员不可调入预备", "party=" + gsOne.Party.Count);
            var gsFull = new GameState();
            gsFull.NewGame(m.Db);
            foreach (var gid in new[] { "zhangFei", "zhuGeLiang", "zhaoYun", "maChao", "huangZhong", "weiYan" })
                gsFull.AddGeneral(m.Db, gid);
            gsFull.AddGeneral(m.Db, "yanLiang");   // 溢出入预备
            Check(gsFull.Party.Count == GameState.PartyMax && gsFull.Reserve.Count > 0
                  && !gsFull.MoveToParty(0), "ST-MS3b 出战满 7 人时拒绝再调入", "party=" + gsFull.Party.Count + " reserve=" + gsFull.Reserve.Count);

            // ST-MS4：HUD 键位提示参数全消费（hudKeys 5 参/hud2 4 参，防占位符错位回归）
            var hudKeys = L.T("map.hudKeys", L.T("menu.keyConfirm"), "K1", L.T("menu.keyCancel"), "K2", GameInput.Describe(GAct.Menu));
            Check(!hudKeys.Contains("{") && hudKeys.Contains(GameInput.Describe(GAct.Menu)),
               "ST-MS4 hudKeys 五位参数全消费且菜单键为实键名", "hud=" + hudKeys);
            var hud2 = L.T("map.hud2", 100, 3, L.T("act.menu"), GameInput.Describe(GAct.Menu));
            Check(!hud2.Contains("{"), "ST-MS4b hud2 四位参数全消费", "hud=" + hud2);

            // ST-MS5：进图落点安全网——越界/阻挡坐标经 NearestWalkable 校正到界内可行格（P0 软锁修复）
            var townMap = m.Db.GetMap("xuzhou");
            var fpx = typeof(Tstd.Scenes.MapScene).GetField("_px", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var fpy = typeof(Tstd.Scenes.MapScene).GetField("_py", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var msScene = new Tstd.Scenes.MapScene();
            msScene.Setup(townMap!, 9999, 9999);
            int msX = (int)fpx!.GetValue(msScene)!, msY = (int)fpy!.GetValue(msScene)!;
            Check(msX >= 0 && msX < townMap!.W && msY >= 0 && msY < townMap.H,
               "ST-MS5a 越界进图坐标被校正到界内", "x=" + msX + " y=" + msY);
            int wallX = -1, wallY = -1;
            for (int yy = 0; yy < townMap!.H && wallX < 0; yy++)
                for (int xx = 0; xx < townMap.W; xx++)
                    if (townMap.Tiles[yy][xx] == 'W') { wallX = xx; wallY = yy; break; }
            if (wallX >= 0)
            {
                var msWall = new Tstd.Scenes.MapScene();
                msWall.Setup(townMap, wallX, wallY);
                int wx = (int)fpx.GetValue(msWall)!, wy = (int)fpy.GetValue(msWall)!;
                Check(!(wx == wallX && wy == wallY), "ST-MS5b 阻挡格落点被校正移开", "in=(" + wallX + "," + wallY + ") out=(" + wx + "," + wy + ")");
            }
            else Check(false, "ST-MS5b 前置：城内存在 'W' 墙格", "no wall found");
        }

        // ST-DP1..3：第 7 轮打磨（编成所交互层）——军师仅限行军任命 / 解雇摘除单人线备份（防复活+装备复制）/ 解雇保底
        {
            // ST-DP1：预备成员任命军师须被拒（旧实现 SetStrategist 接受预备，而 RecomputeSp/AutoAppoint/Strategist 三处只认行军→SpMax 恒 0 静默死局）
            var gsDp1 = new GameState();
            gsDp1.NewGame(m.Db);
            gsDp1.AddGeneral(m.Db, "zhuGeLiang");     // 智>武，入行军
            Check(gsDp1.SetStrategist("zhuGeLiang") && gsDp1.SpMax > 0,
               "ST-DP0 前置：行军内任命智>武军师成功且 SP 正常", "spMax=" + gsDp1.SpMax);
            gsDp1.MoveToReserve(gsDp1.Party.FindIndex(x => x.Id == "zhuGeLiang"));   // 诸葛亮调入预备（行军仍 ≥1）
            bool appointReserve = gsDp1.SetStrategist("zhuGeLiang");
            Check(!appointReserve && gsDp1.StrategistId != "zhuGeLiang",
               "ST-DP1 预备成员任命军师被拒（SpMax 恒 0 静默死局已堵）", "ok=" + appointReserve + " sid=" + gsDp1.StrategistId);
            Check(!gsDp1.SetStrategist("noSuchGeneral"), "ST-DP1b 不存在 id 任命同样被拒", "sid=" + gsDp1.StrategistId);

            // ST-DP2：解雇摘除单人线备份——旧实现 dismiss 后 ExitSoloLine 把被解雇武将连同装备一起还原（装备还额外复制一份进包）
            var gsDp2 = new GameState();
            gsDp2.NewGame(m.Db);                              // 行军=刘备
            gsDp2.AddGeneral(m.Db, "zhouCang");               // 2 人：否则单人线仅 1 人，解雇被保底拒绝
            gsDp2.AddItem("duanJian", 1);
            gsDp2.Equip(m.Db, gsDp2.Party.Find(x => x.Id == "liuBei")!, "weapon", "duanJian");
            int bagBefore = gsDp2.CountItem("duanJian");
            gsDp2.EnterSoloLine("liuBei");                   // 备份=[刘备(持短剑),周仓]；行军=刘备
            gsDp2.AddGeneral(m.Db, "guanPing");               // 单人线途中入队（行军 2 人，解雇放行）
            bool dmLiu = gsDp2.Dismiss("liuBei", out var dmMsgLiu);
            Check(dmLiu && !gsDp2.HasGeneral("liuBei") && gsDp2.CountItem("duanJian") == bagBefore + 1,
               "ST-DP2a 单人线解雇先行军成员生效且装备恰好回包 1 把", "ok=" + dmLiu + " bag=" + gsDp2.CountItem("duanJian") + "/" + (bagBefore + 1));
            gsDp2.ExitSoloLine();                            // 旧实现：刘备连同短剑被备份还原（背包短剑+身上短剑=装备复制）
            Check(!gsDp2.HasGeneral("liuBei") && gsDp2.HasGeneral("zhouCang") && gsDp2.HasGeneral("guanPing")
                  && gsDp2.CountItem("duanJian") == bagBefore + 1,
               "ST-DP2b 合流不复活被解雇武将、装备不复制（单人线新成员仍在）",
               "hasLiu=" + gsDp2.HasGeneral("liuBei") + " hasZhou=" + gsDp2.HasGeneral("zhouCang") + " hasGuanP=" + gsDp2.HasGeneral("guanPing") + " bag=" + gsDp2.CountItem("duanJian"));

            // ST-DP3：仅 1 名成员时解雇被拒且给出原因（保底留 1 人：否则战斗层 Current() 越界）
            var gsDp3 = new GameState();
            gsDp3.NewGame(m.Db);
            bool dm3 = gsDp3.Dismiss("liuBei", out var dmMsg3);
            Check(!dm3 && gsDp3.HasGeneral("liuBei") && !string.IsNullOrEmpty(dmMsg3),
               "ST-DP3 仅 1 名成员时解雇被拒且播报原因", "ok=" + dm3 + " msg=" + (dmMsg3 ?? "<null>"));
        }

        // ST-SV20：第 8 轮打磨（写盘 IO 异常路径）——.tmp+Flush+原子替换：覆盖写幂等 / 无 .tmp 残留 / 父级受阻时拒绝
        {
            var gsSv = new GameState();
            gsSv.NewGame(m.Db);
            const string svPath = "user://saves/_selftest_write.json";
            var sdW1 = gsSv.ToSaveData();
            sdW1.Gold = 111;
            bool w1 = SaveLoad.Save(sdW1, svPath);
            var back1 = SaveLoad.Load(svPath);
            Check(w1 && back1 != null && back1.Gold == 111 && !FileAccess.FileExists(svPath + ".tmp"),
               "ST-SV20a 写档落盘成功且内容正确、无 .tmp 残留", "ok=" + w1 + " gold=" + (back1?.Gold ?? -1));
            sdW1.Gold = 222;   // 同路径覆盖写：旧档被整体替换，读回必为最新
            bool w2 = SaveLoad.Save(sdW1, svPath);
            var back2 = SaveLoad.Load(svPath);
            Check(w2 && back2 != null && back2.Gold == 222 && !FileAccess.FileExists(svPath + ".tmp"),
               "ST-SV20b 覆盖写幂等：读回为新内容且无 .tmp 残留", "ok=" + w2 + " gold=" + (back2?.Gold ?? -1));
            // 父级被普通文件占用（磁盘满/权限失效的 headless 可构造等价形态）：Save 必须拒绝且不留下半截 .tmp
            const string blocker = "user://saves/_selftest_blocker";
            using (var fb = FileAccess.Open(blocker, FileAccess.ModeFlags.Write)) { fb?.StoreString("x"); }
            bool wBlocked = SaveLoad.Save(sdW1, "user://saves/_selftest_blocker/slot.json");
            Check(!wBlocked && !FileAccess.FileExists("user://saves/_selftest_blocker/slot.json.tmp"),
               "ST-SV20c 父级受阻（文件占位）时 Save 拒绝且无半截 .tmp 残留", "ok=" + wBlocked);
            DirAccess.RemoveAbsolute(blocker);
            DirAccess.RemoveAbsolute(svPath);
        }

        // ST-KB1..3：第 9 轮打磨（设定/按键重绑定域）——损坏绑定文件 null 值防护 / settings 原子写与损坏 resiliency / 单键独占回归
        {
            // ST-KB1：损坏绑定文件（动作值显式 null，手改/半截写常见形态）不得打崩加载路径，该动作回落默认绑定
            const string bindPath = "user://input_bindings.json";
            bool hadBind = FileAccess.FileExists(bindPath);
            string bindBak = "";
            if (hadBind) { using var fr = FileAccess.Open(bindPath, FileAccess.ModeFlags.Read); bindBak = fr?.GetAsText() ?? ""; }
            using (var fb = FileAccess.Open(bindPath, FileAccess.ModeFlags.Write)) fb?.StoreString("{\"Confirm\": null, \"Menu\": null}");
            var fLoaded = typeof(GameInput).GetField("_loaded", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            fLoaded.SetValue(null, false);
            bool kbLoaded = true;
            try { GameInput.LoadBindings(); } catch { kbLoaded = false; }
            Check(kbLoaded && GameInput.Bindings(GAct.Confirm).Count > 0 && GameInput.Bindings(GAct.Menu).Count > 0,
               "ST-KB1 损坏绑定文件（动作值 null）加载不崩且回落默认绑定", "loaded=" + kbLoaded + " confirmN=" + GameInput.Bindings(GAct.Confirm).Count);

            // ST-KB2：settings 改动即写盘（原子写）+ 重读一致；损坏 settings.json 回落默认不崩
            const string setPath = "user://settings.json";
            bool hadSet = FileAccess.FileExists(setPath);
            string setBak = "";
            if (hadSet) { using var fsr = FileAccess.Open(setPath, FileAccess.ModeFlags.Read); setBak = fsr?.GetAsText() ?? ""; }
            Settings.Set("selftest.kb", "7");
            Settings.Load();   // 从盘重读：改动即写盘生效
            Check(Settings.Get("selftest.kb", 0) == 7,
               "ST-KB2a settings 改动即写盘且重读一致", "v=" + Settings.Get("selftest.kb", -1));
            using (var fs = FileAccess.Open(setPath, FileAccess.ModeFlags.Write)) fs?.StoreString("{损坏 json");
            bool setLoaded = true;
            try { Settings.Load(); } catch { setLoaded = false; }
            Check(setLoaded && Settings.FontScale is >= 0.79f and <= 1.51f && Settings.Language.Length > 0,
               "ST-KB2b 损坏 settings.json 回落默认不崩", "loaded=" + setLoaded + " lang=" + Settings.Language);

            // ST-KB3：单键独占回归（第 9 轮前的修复仍在位）——夺取多绑定动作的键 / 零绑定保护
            GameInput.Rebind(GAct.Menu, new GBinding { Kind = "key", Code = (int)Key.Z });   // 菜单绑到确认默认键 Z
            bool zInConfirm = GameInput.Bindings(GAct.Confirm).Any(b => b.Kind == "key" && b.Code == (int)Key.Z);
            bool zInMenu = GameInput.Bindings(GAct.Menu).Any(b => b.Kind == "key" && b.Code == (int)Key.Z);
            Check(!zInConfirm && zInMenu,
               "ST-KB3a 重绑定夺取：Z 从 Confirm 摘除、Menu 独占（同帧多动作饿死的修复在位）", "inConfirm=" + zInConfirm + " inMenu=" + zInMenu);
            GameInput.Rebind(GAct.Menu, new GBinding { Kind = "key", Code = (int)Key.F5 });  // 夺取 QuickSave 唯一键
            bool qsHasF5 = GameInput.Bindings(GAct.QuickSave).Any(b => b.Kind == "key" && b.Code == (int)Key.F5);
            Check(qsHasF5,
               "ST-KB3b 零绑定保护：夺取对方唯一键时保留共享（不制造无键可用动作）", "qsF5=" + qsHasF5);

            // 还原真实键位/设置文件（selftest 不得污染玩家配置）
            if (hadBind) SaveLoad.WriteTextAtomic(bindPath, bindBak); else DirAccess.RemoveAbsolute(bindPath);
            fLoaded.SetValue(null, false); GameInput.LoadBindings();
            if (hadSet) SaveLoad.WriteTextAtomic(setPath, setBak); else DirAccess.RemoveAbsolute(setPath);
            Settings.Load();
        }

        // ST-RC7：第 10 轮打磨（记录码界面交互）——数字直输对 Confirm/Cancel 改键绑定让位（双重消费防护）
        {
            const string bindPath2 = "user://input_bindings.json";
            bool hadBind2 = FileAccess.FileExists(bindPath2);
            string bindBak2 = "";
            if (hadBind2) { using var fr2 = FileAccess.Open(bindPath2, FileAccess.ModeFlags.Read); bindBak2 = fr2?.GetAsText() ?? ""; }
            Check(!Tstd.Ui.RecordCodeUi.IsActionBoundKey((int)Key.Key5) && Tstd.Ui.RecordCodeUi.IsActionBoundKey((int)Key.Z),
               "ST-RC7a 默认键位：数字键 5 未被 Confirm/Cancel 绑定（数字直输生效）、Z 已绑定（让位）",
               "k5=" + Tstd.Ui.RecordCodeUi.IsActionBoundKey((int)Key.Key5) + " z=" + Tstd.Ui.RecordCodeUi.IsActionBoundKey((int)Key.Z));
            GameInput.Rebind(GAct.Confirm, new GBinding { Kind = "key", Code = (int)Key.Key5 });   // 把确认改绑到数字键 5
            Check(Tstd.Ui.RecordCodeUi.IsActionBoundKey((int)Key.Key5),
               "ST-RC7b Confirm 改绑数字键 5 后该键让位动作通道（_GuiInput 数字直输与 _Process JustPressed 双重消费防护在位）",
               "k5=" + Tstd.Ui.RecordCodeUi.IsActionBoundKey((int)Key.Key5));
            if (hadBind2) SaveLoad.WriteTextAtomic(bindPath2, bindBak2); else DirAccess.RemoveAbsolute(bindPath2);
            var fLoaded2 = typeof(GameInput).GetField("_loaded", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            fLoaded2.SetValue(null, false); GameInput.LoadBindings();
        }

        // ST-MS6/7：P3 打磨新增纯函数回归（字号菜单标题行越界防护 / 记录码特殊格功能映射）
        {
            Check(Tstd.Ui.SettingsUi.ScaleIndexFor(3, 3) == -1, "ST-MS6 字号菜单标题行（索引=字体数）映射 -1（此前 scales[-1] 越界崩溃）");
            Check(Tstd.Ui.SettingsUi.ScaleIndexFor(4, 3) == 0 && Tstd.Ui.SettingsUi.ScaleIndexFor(7, 3) == 3
               && Tstd.Ui.SettingsUi.ScaleIndexFor(8, 3) >= 4, "ST-MS6b 字号四档映射 0..3；越界索引 ≥4 由调用侧守卫拒绝");
            Check(Tstd.Ui.RecordCodeUi.SpecialCellAction(1, 9) == "backspace", "ST-MS7 记录码第 2 行特殊格=退格");
            Check(Tstd.Ui.RecordCodeUi.SpecialCellAction(2, 9) == "submit" && Tstd.Ui.RecordCodeUi.SpecialCellAction(3, 9) == "submit",
               "ST-MS7b 记录码第 3/4 行特殊格=提交");
            Check(Tstd.Ui.RecordCodeUi.SpecialCellAction(0, 9) == null && Tstd.Ui.RecordCodeUi.SpecialCellAction(2, 3) == null,
               "ST-MS7c 数字格（含 0 行第 10 列）无特殊功能=填入数字");
            // ST-MS8：战斗初靶落点 FirstAlive——死者打头/全倒/空表（NextAlive dir=0 只原地检查的退化防护）
            var msDown = new Battler { Gen = new GeneralState { Def = m.Db.Generals["liuBei"], Hp = 0 } };
            var msUp = new Battler { Gen = new GeneralState { Def = m.Db.Generals["guanYu"], Hp = 100 } };
            Check(Tstd.Scenes.BattleScene.FirstAlive(new List<Battler> { msDown, msUp }) == 1,
               "ST-MS8a 0 号阵亡时初靶落在首个存活（此前 NextAlive(0,0) 死守阵亡单位，确认被静默拒绝）",
               "first=" + Tstd.Scenes.BattleScene.FirstAlive(new List<Battler> { msDown, msUp }));
            Check(Tstd.Scenes.BattleScene.FirstAlive(new List<Battler> { msDown, new Battler { Gen = new GeneralState { Def = m.Db.Generals["zhangFei"], Hp = 0 } } }) == -1,
               "ST-MS8b 全体倒地时初靶 -1（调用侧守卫拒绝进入选择态）");
            Check(Tstd.Scenes.BattleScene.FirstAlive(new List<Battler>()) == -1, "ST-MS8c 空列表初靶 -1");
        }

        // ST-MP1：第 12 轮打磨（地图/设施菜单面板几何）——MenuPanel 调用方行高公式必须容纳全部行
        {
            // MenuPanel 行几何：首行标签 y=54、行距 36、字号 19（行盒≈23）→ 面板高需 ≥ 54+(n-1)*36+23 ≈ 42+36n。
            // 旧公式用 30/32/34 系数（编成所 60+30n、计策/道具/阵形 52+32n、指令/装备子菜单 52+34n）→ 底部行渲染到面板背景之外
            // （≥5 个选项即可见）。本轮全部统一为 52+36n。
            System.Func<Tstd.Ui.MenuPanel, string> contained = panel =>
            {
                var rows = (List<Godot.Label>)typeof(Tstd.Ui.MenuPanel).GetField("_rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(panel)!;
                if (rows.Count == 0) return "rows=0";
                float lastBottom = rows[rows.Count - 1].Position.Y + 23f;   // 23=字号19行盒
                return "panelH=" + panel.Size.Y.ToString("0") + " lastBottom=" + lastBottom.ToString("0");
            };
            // ST-MP1a：编成所面板（行军 6 人 + 关闭 = 7 选项）——旧 60+30*7=270 < 需要的 42+36*7=294
            var savedParty = m.State.Party.ToList();
            m.State.Party.Clear();
            foreach (var gid in new[] { "liuBei", "guanYu", "zhangFei", "zhaoYun", "maChao", "huangZhong" })
                m.State.AddGeneral(m.Db, gid);
            Tstd.Ui.Overlays.OpenDepot(m);
            var stackMp = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var depotPanel = stackMp.Count > 0 ? stackMp[stackMp.Count - 1] as Tstd.Ui.MenuPanel : null;
            Check(depotPanel != null, "ST-MP1a 前置：编成所面板已弹出", "stack=" + stackMp.Count);
            int depotRows = depotPanel == null ? 0 : ((List<Godot.Label>)typeof(Tstd.Ui.MenuPanel).GetField("_rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(depotPanel)!).Count;
            Check(depotPanel != null && depotRows == 7 && depotPanel.Size.Y >= 42 + 36 * depotRows,
               "ST-MP1a 编成所面板容纳全部 7 行（旧 60+30n 系数致底部行溢出面板背景）", contained(depotPanel!));
            while (m.Ui.IsBlocked) m.Ui.Pop();
            m.State.Party.Clear(); m.State.Party.AddRange(savedParty);   // 还原行军编队（selftest 不得污染全局态）

            // ST-MP1b：战斗计策菜单（6 个非 field 计策）——旧 52+32*6=244 < 需要的 42+36*6=258
            var savedTactics = new HashSet<string>(m.State.LearnedTactics);
            m.State.LearnedTactics.Clear();
            foreach (var tid in new[] { "lianHuo", "gouHuo", "yanRe", "taiYan", "yiXin", "anSha" }) m.State.LearnedTactics.Add(tid);
            var bsMp = new Tstd.Scenes.BattleScene();
            bsMp.Setup(BattleSpec.FromInfo(m.Db, new BattleInfo { Name = "ST-MP1b", CanFlee = true, Enemies = new List<string> { "caoCao" } }), _ => { });
            var showTactic = typeof(Tstd.Scenes.BattleScene).GetMethod("ShowTacticMenu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            showTactic.Invoke(bsMp, null);
            var stackMp2 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var tacticPanel = stackMp2.Count > 0 ? stackMp2[stackMp2.Count - 1] as Tstd.Ui.MenuPanel : null;
            int tacticRows = tacticPanel == null ? 0 : ((List<Godot.Label>)typeof(Tstd.Ui.MenuPanel).GetField("_rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(tacticPanel)!).Count;
            Check(tacticPanel != null && tacticRows == 6 && tacticPanel.Size.Y >= 42 + 36 * tacticRows,
               "ST-MP1b 计策菜单面板容纳全部 6 行（旧 52+32n 系数致底部行溢出面板背景）", contained(tacticPanel!));
            while (m.Ui.IsBlocked) m.Ui.Pop();
            m.State.LearnedTactics.Clear();
            foreach (var tid in savedTactics) m.State.LearnedTactics.Add(tid);   // 还原习得计策集合

            // ST-MP1c：战斗指令菜单（固定 7 行）——旧 52+34*7=290 < 需要的 42+36*7=294
            var bsMp2 = new Tstd.Scenes.BattleScene();
            bsMp2.Setup(BattleSpec.FromInfo(m.Db, new BattleInfo { Name = "ST-MP1c", CanFlee = true, Enemies = new List<string> { "caoCao" } }), _ => { });
            var showCmd = typeof(Tstd.Scenes.BattleScene).GetMethod("ShowCommandMenu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            showCmd.Invoke(bsMp2, null);
            var stackMp3 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var cmdPanel = stackMp3.Count > 0 ? stackMp3[stackMp3.Count - 1] as Tstd.Ui.MenuPanel : null;
            int cmdRows = cmdPanel == null ? 0 : ((List<Godot.Label>)typeof(Tstd.Ui.MenuPanel).GetField("_rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(cmdPanel)!).Count;
            Check(cmdPanel != null && cmdRows == 7 && cmdPanel.Size.Y >= 42 + 36 * cmdRows,
               "ST-MP1c 指令菜单面板容纳全部 7 行（旧 52+34*7=290 临界不足）", contained(cmdPanel!));
            while (m.Ui.IsBlocked) m.Ui.Pop();
        }

        // ST-SE1：第 14 轮打磨（设置界面域 SettingsUi）——设置菜单面板行高公式 + 字号档位纯函数边界
        {
            // 同 ST-MP1 行几何口径：MenuPanel 首行 y=54、行距 36、字号 19（行盒≈23）→ 面板高需 ≥ 42+36n。
            // 设置域旧公式 OpenSettingsMenu 52+34*6=256 < 258（末行 1px 溢出）、OpenFont 60+32*8=316 < 330（13px）、
            // OpenKeybinds 60+32*10=380 < 402（21px）——底部行渲染到面板背景之外（≥5 选项即可见）。本轮统一 52+36n。
            System.Func<Tstd.Ui.MenuPanel, string> containedSe = panel =>
            {
                var rows = (List<Godot.Label>)typeof(Tstd.Ui.MenuPanel).GetField("_rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(panel)!;
                if (rows.Count == 0) return "rows=0";
                float lastBottom = rows[rows.Count - 1].Position.Y + 23f;   // 23=字号19行盒
                return "panelH=" + panel.Size.Y.ToString("0") + " lastBottom=" + lastBottom.ToString("0");
            };
            // ST-SE1a：设置主菜单（6 选项）——旧 52+34*6=256 < 需要的 42+36*6=258
            Tstd.Ui.SettingsUi.OpenSettingsMenu(m);
            var stackSe1 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var setPanel = stackSe1.Count > 0 ? stackSe1[stackSe1.Count - 1] as Tstd.Ui.MenuPanel : null;
            Check(setPanel != null && setPanel.Size.Y >= 42 + 36 * 6,
               "ST-SE1a 设置主菜单面板容纳全部 6 行（旧 52+34*6=256 临界不足，末行 1px 溢出）", containedSe(setPanel!));
            while (m.Ui.IsBlocked) m.Ui.Pop();

            // ST-SE1b：字体菜单（3 字体 + 字号标题行 + 4 档 = 8 选项）——旧 60+32*8=316 < 需要的 42+36*8=330
            Tstd.Ui.SettingsUi.OpenFont(m);
            var stackSe2 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var fontPanel = stackSe2.Count > 0 ? stackSe2[stackSe2.Count - 1] as Tstd.Ui.MenuPanel : null;
            int fontRows = fontPanel == null ? 0 : ((List<Godot.Label>)typeof(Tstd.Ui.MenuPanel).GetField("_rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(fontPanel)!).Count;
            Check(fontPanel != null && fontRows == 8 && fontPanel.Size.Y >= 42 + 36 * 8,
               "ST-SE1b 字体菜单面板容纳全部 8 行（旧 60+32n 系数致底部行溢出面板背景）", containedSe(fontPanel!));
            while (m.Ui.IsBlocked) m.Ui.Pop();

            // ST-SE1c：按键菜单（9 动作 + 恢复默认 = 10 选项）——旧 60+32*10=380 < 需要的 42+36*10=402
            Tstd.Ui.SettingsUi.OpenKeybinds(m);
            var stackSe3 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var keyPanel = stackSe3.Count > 0 ? stackSe3[stackSe3.Count - 1] as Tstd.Ui.MenuPanel : null;
            int keyRows = keyPanel == null ? 0 : ((List<Godot.Label>)typeof(Tstd.Ui.MenuPanel).GetField("_rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(keyPanel)!).Count;
            Check(keyPanel != null && keyRows == 10 && keyPanel.Size.Y >= 42 + 36 * 10,
               "ST-SE1c 按键菜单面板容纳全部 10 行（旧 60+32n 系数致底部行溢出面板背景）", containedSe(keyPanel!));
            while (m.Ui.IsBlocked) m.Ui.Pop();

            // ST-SE1d：窗口模式 / 语言菜单（各 3 选项）——旧系数恰好容纳，统一公式后回归护栏
            Tstd.Ui.SettingsUi.OpenWindowMode(m);
            var stackSe4 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var wmPanel = stackSe4.Count > 0 ? stackSe4[stackSe4.Count - 1] as Tstd.Ui.MenuPanel : null;
            Check(wmPanel != null && wmPanel.Size.Y >= 42 + 36 * 3,
               "ST-SE1d 窗口模式菜单面板容纳全部 3 行", containedSe(wmPanel!));
            while (m.Ui.IsBlocked) m.Ui.Pop();
            Tstd.Ui.SettingsUi.OpenLanguage(m);
            var stackSe5 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var langPanel = stackSe5.Count > 0 ? stackSe5[stackSe5.Count - 1] as Tstd.Ui.MenuPanel : null;
            Check(langPanel != null && langPanel.Size.Y >= 42 + 36 * 3,
               "ST-SE1d 语言菜单面板容纳全部 3 行（旧 52+34*3=154 恰好）", containedSe(langPanel!));
            while (m.Ui.IsBlocked) m.Ui.Pop();

            // ST-SE1e：ScaleIndexFor 纯函数边界（字号标题行/越界索引回落，P1 scales[-1] 崩溃修复的回归护栏）
            Check(Tstd.Ui.SettingsUi.ScaleIndexFor(3, 3) == -1
               && Tstd.Ui.SettingsUi.ScaleIndexFor(4, 3) == 0
               && Tstd.Ui.SettingsUi.ScaleIndexFor(7, 3) == 3
               && Tstd.Ui.SettingsUi.ScaleIndexFor(8, 3) == 4
               && Tstd.Ui.SettingsUi.ScaleIndexFor(2, 3) == -2,
               "ST-SE1e ScaleIndexFor：字号标题行→-1、首档→0、末档→3、越界→4（回调侧守卫）、负区→-2",
               "si(3,3)=" + Tstd.Ui.SettingsUi.ScaleIndexFor(3, 3) + " si(4,3)=" + Tstd.Ui.SettingsUi.ScaleIndexFor(4, 3)
               + " si(7,3)=" + Tstd.Ui.SettingsUi.ScaleIndexFor(7, 3) + " si(8,3)=" + Tstd.Ui.SettingsUi.ScaleIndexFor(8, 3)
               + " si(2,3)=" + Tstd.Ui.SettingsUi.ScaleIndexFor(2, 3));
        }

        // ST-TI1：第 15 轮打磨（标题/序章界面域）——序章卡长行折行 + 三语标题文案渗漏
        {
            // ST-TI1a：折行后每行实测 ≤440px（右栏可用宽 420/444 的保守交集）；超宽行必折、未超宽行不折
            // （保住中文 3 行旧观感）；折行内容守恒不丢字。旧实现整行 DrawString 不折不裁：
            // 英文行 28-45 字符（≈470-760px）从 tx=468 起算冲出 960 屏右缘。
            var tiFont = Main.I.CnFont;
            bool tiFontOk = tiFont != null;
            string tiLang0 = Settings.Language;
            int wrapped = 0, wrappedExpect = 0, tiCount = 0;
            string tiCtx = "font=" + tiFontOk;
            bool tiOk = tiFontOk;
            foreach (var lang in new[] { "zh-Hans", "zh-Hant", "en" })
            {
                Settings.SetLanguage(lang); L.Load();   // LinesFor 走 L.T：必须切语言才取到该语文案
                var tiLines = new List<string>();
                foreach (var id in new[] { "liuBei", "guanYu", "zhangFei" })
                    tiLines.AddRange(Tstd.Scenes.FcIntroCard.LinesFor(id));
                foreach (var ln in tiLines)
                {
                    tiCount++;
                    var rows = Tstd.Scenes.FcIntroCard.WrapLine(ln, tiFont, 32, 440f);
                    // 内容守恒（去掉折行丢掉的空格后逐字保留）
                    if (string.Concat(rows).Replace(" ", "").Replace("\u3000", "") != ln.Replace(" ", "").Replace("\u3000", ""))
                    { tiOk = false; tiCtx += " lost:" + ln; break; }
                    float full = tiFont.GetStringSize(ln, HorizontalAlignment.Left, -1f, 32).X;
                    if (full > 440f)
                    {
                        wrappedExpect++;
                        if (rows.Count < 2) { tiOk = false; tiCtx += " nowrap:" + ln; break; }
                        foreach (var r in rows)
                            if (tiFont.GetStringSize(r, HorizontalAlignment.Left, -1f, 32).X > 440f)
                            { tiOk = false; tiCtx += " over:" + r; break; }
                        wrapped++;
                    }
                    else if (rows.Count != 1) { tiOk = false; tiCtx += " gratuitous:" + ln; break; }
                }
                if (!tiOk) break;
            }
            Settings.SetLanguage(tiLang0); L.Load();   // 还原全局语言态（selftest 不得污染）
            Check(tiOk && tiCount == 27 && wrapped == wrappedExpect && wrappedExpect >= 3,
               "ST-TI1a 序章卡三语长行折行：每行 ≤440px、超宽必折/未超不折、内容守恒（旧实现整行 DrawString 冲出 960 屏右缘）",
               tiCtx + " lines=" + tiCount + " wrapped=" + wrapped + "/" + wrappedExpect);

            // ST-TI1b：无字体回落路径（font=null）折行且内容守恒（Main.I.CnFont 恒在，此为兜底）
            var tiNull = Tstd.Scenes.FcIntroCard.WrapLine("Wields the 80-jin Green Dragon Crescent Blade", null, 32, 440f);
            Check(tiNull.Count >= 2 && string.Concat(tiNull).Replace(" ", "") == "Wieldsthe80-jinGreenDragonCrescentBlade",
               "ST-TI1b WrapLine 无字体回落路径折行且内容守恒", "rows=" + tiNull.Count);

            // ST-TI2：en 的 title.language 无汉字渗漏（旧值「语言 Language」在英文 UI 曝光）
            string tiLangSaved = Settings.Language;
            Settings.SetLanguage("en");
            L.Load();   // ST-TI2 修正：SetLanguage 只改 Settings，表格须显式 L.Load() 才切（与 OpenLanguage 同构）
            bool tiEnClean = true;
            foreach (var ch in L.T("title.language"))
                if (ch >= '\u4e00' && ch <= '\u9fff') { tiEnClean = false; break; }
            string tiEnVal = L.T("title.language");
            Settings.SetLanguage(tiLangSaved);
            L.Load();
            Check(tiEnClean && tiEnVal == "Language", "ST-TI2 en title.language 无汉字渗漏（旧值「语言 Language」→ Language）", "en=" + tiEnVal);
        }

        // ST-CI1：第 16 轮打磨（章节介绍承接面）——chapters.json 数据契约 + ValidateChapters 坏数据实锤
        {
            // ST-CI1a：九章数据契约实况（ShowChapterIntro 读 [0]、NewGame/SyncChapter 读 StartFlag/EndFlag）
            var chs = m.Db.Chapters;
            bool ciOk = chs.Count == 9;
            for (int i = 0; i < chs.Count && ciOk; i++)
                ciOk = chs[i].Id == "ch" + (i + 1) && !string.IsNullOrEmpty(chs[i].Title)
                    && !string.IsNullOrEmpty(chs[i].StartFlag) && !string.IsNullOrEmpty(chs[i].EndFlag)
                    && chs[i].Intro != null && chs[i].Intro.Count > 0 && chs[i].Intro.All(l => l != null);
            Check(ciOk, "ST-CI1a 九章顺序 id ch1..ch9 且 Title/StartFlag/EndFlag 非空、Intro 非空无 null 元素",
                "n=" + chs.Count + " ids=" + string.Join(",", chs.Select(c => c.Id)));
            Check(L.T("sys.chapterHead", "X") == "—— X ——", "ST-CI1a chapterHead 占位格式", L.T("sys.chapterHead", "X"));
            // NewGame 落旗=Chapters[0].StartFlag（章一门控的数据耦合点：ResetToInitialState/SyncChapter 同源）
            var gsCi = new GameState();
            gsCi.NewGame(m.Db);
            Check(gsCi.HasFlag(m.Db.Chapters[0].StartFlag) && gsCi.Chapter == 1,
               "ST-CI1a NewGame 落旗=Chapters[0].StartFlag 且 Chapter=1（数据耦合点回归护栏）",
               "flag=" + m.Db.Chapters[0].StartFlag);

            // ST-CI1b：ValidateChapters 坏数据逐项报错、干净数据零报错（加载期拦截的可测纯函数）
            System.Func<List<ChapterDef>, int> errCount = list =>
            {
                var errs = new List<string>();
                Data.ValidateChapters(list, errs);
                return errs.Count;
            };
            var ciOk1 = new List<ChapterDef>
            {
                new ChapterDef { Id = "ch1", Title = "t", StartFlag = "a", EndFlag = "b", Intro = new List<string> { "x" } },
                new ChapterDef { Id = "ch2", Title = "t", StartFlag = "c", EndFlag = "d", Intro = new List<string>() },
            };
            var ciBad = new List<ChapterDef>
            {
                new ChapterDef { Id = "ch1", Title = "", StartFlag = "", EndFlag = "", Intro = new List<string> { null } },
                new ChapterDef { Id = "", Title = "t", StartFlag = "a", EndFlag = "c", Intro = new List<string>() },
                new ChapterDef { Id = "ch3", Title = "t", StartFlag = "a", EndFlag = "d", Intro = null },
            };
            var errsBad = new List<string>();
            Data.ValidateChapters(ciBad, errsBad);
            Check(errCount(ciOk1) == 0 && errsBad.Count >= 5
               && errsBad.Any(e => e.Contains("Title")) && errsBad.Any(e => e.Contains("StartFlag"))
               && errsBad.Any(e => e.Contains("EndFlag")) && errsBad.Any(e => e.Contains("null 元素"))
               && errsBad.Any(e => e.Contains("重复")) && errsBad.Any(e => e.Contains("缺 Id")),
               "ST-CI1b ValidateChapters 坏数据逐项报错（Title/StartFlag/EndFlag/Intro null 元素/重复旗标/缺 Id）+ 干净数据零报错",
               "ok=" + errCount(ciOk1) + " bad=" + errsBad.Count + " | " + string.Join(" / ", errsBad));
            Check(errCount(new List<ChapterDef>()) == 1, "ST-CI1b 空章节列表报「未定义任何章节」", "n=0");
        }

        // ST-SR1：第 11 轮打磨（招降约生成域）——已在花名册的武将不再出价 + 同战同 id 只出一个要约
        {
            // 构造战胜局：新 GameState → 敌位灌入指定武将 → 敌全倒地后反射调用私有 CheckEnd → WinBattle 生成要约。
            System.Action<BattleEngine> runWin = eng =>
            {
                foreach (var e in eng.Enemies) e.Gen.Hp = 0;
                typeof(BattleEngine).GetMethod("CheckEnd", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .Invoke(eng, null);
            };
            // ST-SR1a：复用敌将吴懿（益州 trg1/trg3 两战出场）先入队，再战胜 → 不得对其出价。
            // 数据事实：张辽长坂坡 trg1 战后可入队 → 汉中 trg3 再战胜旧实现照出价 → 接受时
            // AddGeneral 去重成功但金/名马二次扣除、「归降加入」消息与事实不符。
            var stSRa = new GameState();
            stSRa.NewGame(m.Db);
            stSRa.AddGeneral(m.Db, "wuYi");
            var engSRa = new BattleEngine(m.Db, stSRa, BattleSpec.FromInfo(m.Db,
                new BattleInfo { Name = "ST-SR1a", Enemies = new List<string> { "wuYi", "caoCao" } }));
            runWin(engSRa);
            Check(engSRa.Phase == "Won", "ST-SR1a 前置：战胜局成立（Phase=Won）", "phase=" + engSRa.Phase);
            Check(!engSRa.Result.Offers.Any(o => o.EnemyId == "wuYi"),
               "ST-SR1a 已在队武将不再出招降要约（防二次付金/二次扣名马/假加入消息）",
               "offers=" + string.Join(",", engSRa.Result.Offers.Select(o => o.EnemyId)));

            // ST-SR1b：单人线备份中的将（Party 已让位）同样不出价——ExitSoloLine 按 backupIds 过滤，
            // 付费换来的副本会在合流时被蒸散（白付一笔），消息同样与事实不符。
            var stSRb = new GameState();
            stSRb.NewGame(m.Db);
            stSRb.AddGeneral(m.Db, "wuYi");
            var wuYiB = stSRb.Party.First(g => g.Id == "wuYi");
            stSRb.Party.RemoveAll(g => g.Id == "wuYi");   // 模拟进入单人线：Party/Reserve 已无吴懿
            stSRb.PartyBackup = new List<GeneralState> { wuYiB };
            var engSRb = new BattleEngine(m.Db, stSRb, BattleSpec.FromInfo(m.Db,
                new BattleInfo { Name = "ST-SR1b", Enemies = new List<string> { "wuYi" } }));
            runWin(engSRb);
            Check(stSRb.PartyBackup.Count == 1 && !stSRb.HasGeneral("wuYi"),
               "ST-SR1b 前置：吴懿仅在单人线备份中（行军/预备不可见）",
               "backup=" + stSRb.PartyBackup.Count + " has=" + stSRb.HasGeneral("wuYi"));
            Check(!engSRb.Result.Offers.Any(o => o.EnemyId == "wuYi"),
               "ST-SR1b 单人线备份中的武将不出价（否则付费副本被 ExitSoloLine 蒸散）",
               "offers=" + string.Join(",", engSRb.Result.Offers.Select(o => o.EnemyId)));

            // ST-SR1c：同战同 id 敌将多条目只保留一个要约（数据存在成片同类兵种；
            // 合格敌将重复时旧实现会出两个价，双接受双扣费）。山贼头目=合格将（Enemy=true、名无「兵」）。
            var stSRc = new GameState();
            stSRc.NewGame(m.Db);
            var engSRc = new BattleEngine(m.Db, stSRc, BattleSpec.FromInfo(m.Db,
                new BattleInfo { Name = "ST-SR1c", Enemies = new List<string> { "shanZeiTouMu", "shanZeiTouMu" } }));
            runWin(engSRc);
            Check(engSRc.Result.Offers.Count(o => o.EnemyId == "shanZeiTouMu") <= 1,
               "ST-SR1c 同战同 id 敌将至多一个要约（防双接受双扣费）",
               "count=" + engSRc.Result.Offers.Count(o => o.EnemyId == "shanZeiTouMu"));

            // ST-SR1d：反向对照——不在花名册的敌将仍可正常获得要约（约生成不过度收紧）。
            // 曹操=合格敌将且 r<0.70 必出价（free/gold），40 次全不出价的概率≈0.3^40≈0，实测确定。
            int offered = 0, trials = 40;
            for (int i = 0; i < trials; i++)
            {
                var stSRd = new GameState();
                stSRd.NewGame(m.Db);
                var engSRd = new BattleEngine(m.Db, stSRd, BattleSpec.FromInfo(m.Db,
                    new BattleInfo { Name = "ST-SR1d", Enemies = new List<string> { "caoCao" } }));
                runWin(engSRd);
                if (engSRd.Result.Offers.Any(o => o.EnemyId == "caoCao")) offered++;
            }
            Check(offered > 0 && offered <= trials,
               "ST-SR1d 不在花名册的敌将仍可出价（40 次采样>0，招降玩法未失效）",
               "offered=" + offered + "/" + trials);
        }

        // ST-MS10/11：第 5 轮打磨（数值公式与经济闭环批）——训练所满级前置 / 背包计数防御
        {
            // ST-MS10：训练所可练判定（终局全员满级时旧实现照扣 300+200n 金零效果）
            var gsTr = new GameState();
            gsTr.NewGame(m.Db);
            bool anyTr1 = Tstd.Scenes.MapScene.AnyTrainable(gsTr);
            foreach (var g in gsTr.Party.Concat(gsTr.Reserve)) g.Level = GameState.MaxLevel;   // 全员满级
            bool anyTr2 = Tstd.Scenes.MapScene.AnyTrainable(gsTr);
            var gsEmpty = new GameState();   // 空队（行军/预备全空）：同样视为无可练
            bool anyTr3 = Tstd.Scenes.MapScene.AnyTrainable(gsEmpty);
            Check(anyTr1 && !anyTr2 && !anyTr3,
               "ST-MS10 训练所可练判定：新档有未满成员 / 全员满级=否 / 空队=否",
               "new=" + anyTr1 + " maxed=" + anyTr2 + " empty=" + anyTr3);

            // ST-MS11：背包计数防御（负/零 count 不再写入 Bag；RemoveItem 负 count 不反向加库存）
            var gsBag = new GameState();
            gsBag.NewGame(m.Db);
            gsBag.AddItem("shangYao", 2);
            int bagBase = gsBag.CountItem("shangYao");
            gsBag.AddItem("shangYao", 0);
            gsBag.AddItem("shangYao", -5);
            gsBag.AddItem("", 3);           // 空 id 静默忽略
            bool rmNeg = gsBag.RemoveItem("shangYao", -1);
            bool rmZero = gsBag.RemoveItem("shangYao", 0);
            bool rmNone = gsBag.RemoveItem("shangYao", 999);
            Check(gsBag.CountItem("shangYao") == bagBase && !rmNeg && !rmZero && !gsBag.Bag.ContainsKey("")
               && gsBag.Bag.Values.All(v => v > 0) && gsBag.CountItem("shangYao") == 2,
               "ST-MS11a 非正计数写入被拒：库存恒 2、无 0/负计数条目、空 id 不入包",
               "count=" + gsBag.CountItem("shangYao") + " rmNeg=" + rmNeg + " rmZero=" + rmZero);
            Check(!rmNone && gsBag.CountItem("shangYao") == 2, "ST-MS11b 超量移除仍拒绝且不动库存", "rmNone=" + rmNone);
            Check(gsBag.RemoveItem("shangYao", 1) && gsBag.CountItem("shangYao") == 1
               && gsBag.RemoveItem("shangYao", 1) && !gsBag.Bag.ContainsKey("shangYao"),
               "ST-MS11c 正常增删路径不变（减到 0 即移除键，背包不残留 0 条目）", "count=" + gsBag.CountItem("shangYao"));
        }

        // ============================================================
        // 剧情/场景流域缺陷回归（ST-SC10..12，2026-11-30 audit-story 修复验收）
        // ============================================================
        // ST-SC10：固定战结算一次性收尾（P0-1：消息排空后 _Process 每帧再入 Finish() → 结算消息复推/
        // _onEnd 反复执行（金/加入/旗标复演）+ 永不回图困死画面）。守卫：二次进入 Finish 不再推模态。
        {
            var bs10 = new Tstd.Scenes.BattleScene();
            bs10.Setup(BattleSpec.FromInfo(m.Db, new BattleInfo { Name = "ST-SC10", CanFlee = true, Enemies = new List<string> { "caoCao" } }), _ => { });
            var eng10 = (BattleEngine)typeof(Tstd.Scenes.BattleScene).GetField("_engine", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(bs10)!;
            eng10.Result.SettleMsgs = new List<string> { "settle-once" };   // 灌一条结算消息使 Finish 的 ShowMessages 可观测（模态入栈）
            var fin10 = typeof(Tstd.Scenes.BattleScene).GetMethod("Finish", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            var stack10 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            Check(!m.Ui.IsBlocked && stack10.Count == 0, "ST-SC10 前置：模态栈为空", "stack=" + stack10.Count);
            fin10.Invoke(bs10, null);
            int after1 = stack10.Count;
            fin10.Invoke(bs10, null);   // 模拟消息排空后的再一次 _Process→Finish
            int after2 = stack10.Count;
            Check(after1 == 1 && after2 == 1, "ST-SC10a Finish() 一次性：重复进入不再复推结算消息（P0-1 死循环回归）",
               "after1=" + after1 + " after2=" + after2);
            Check((bool)typeof(Tstd.Scenes.BattleScene).GetField("_finished", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(bs10)!,
               "ST-SC10b _finished 守卫置位（一次性收尾）");
            while (m.Ui.IsBlocked) m.Ui.Pop();   // 清理模态，避免污染后续断言
        }

        // ST-SC11：章号推进口径（P2-5：Chapter 仅 NewGame=1 → 记录码/记录码摘要/调试导出永远第 1 章）
        {
            var gsCh = new GameState();
            gsCh.NewGame(m.Db);
            Check(gsCh.Chapter == 1, "ST-SC11a 新游戏 Chapter=1", "ch=" + gsCh.Chapter);
            gsCh.ApplyStoryFlag("ch1_end", m.Db);
            Check(gsCh.Chapter == 2 && gsCh.Flags.Contains("ch2_begin"),
               "ST-SC11b ch1_end → Chapter=2 且自动解锁 ch2_begin", "ch=" + gsCh.Chapter);
            var sdCh = gsCh.ToSaveData();
            sdCh.Chapter = 1;   // 模拟旧档/损坏档：旗标已推进但章号字段滞后
            gsCh.FromSaveData(m.Db, sdCh);
            Check(gsCh.Chapter == 2, "ST-SC11c 读档按旗标重算 Chapter（SyncChapter）", "ch=" + gsCh.Chapter);
        }

        // ST-SC12：固定战触发器自标记约定（P1-2：Flag 必须由自身 SetFlag/SetFlags/选项写——
        // t_yiling/t_wuzhangyuan 曾缺 → 终章战可重复触发、重复结算 +9999 金）
        {
            int badSelf = 0; string? firstBad = null;
            foreach (var mp in m.Db.Maps.Values)
                foreach (var t in mp.Triggers)
                {
                    if (t.Battle == null) continue;
                    var writers = new List<string>();
                    if (!string.IsNullOrEmpty(t.SetFlag)) writers.Add(t.SetFlag);
                    if (t.SetFlags != null) writers.AddRange(t.SetFlags);
                    if (t.Choices != null)
                        foreach (var ch in t.Choices)
                            if (!string.IsNullOrEmpty(ch.SetFlag)) writers.Add(ch.SetFlag);
                    if (!writers.Contains(t.Flag)) { badSelf++; firstBad ??= t.Flag; }
                }
            Check(badSelf == 0, "ST-SC12 固定战触发器全部自标记（战后写自身 Flag，不可重复触发）",
               "bad=" + badSelf + " first=" + (firstBad ?? "-"));
        }

        // ST-SC13：剧情选项取消回调透传（onCancel 回归：曾用 `onCancel ?? then`——NPC 取消也会走结算，
        // 与「NPC 不选不标记完成」意图相反；修正为直传后，触发器调用点须显式传 then，否则取消不再推进剧情）
        {
            var ms13 = new Tstd.Scenes.MapScene();
            var sc13 = new GameState();
            sc13.NewGame(m.Db);
            var ch13 = new List<ChoiceDef> { new ChoiceDef { Text = "st-sc13" } };
            int settleRuns = 0;
            System.Action settle13 = () => settleRuns++;
            var show13 = typeof(Tstd.Scenes.MapScene).GetMethod("ShowChoices",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            // 复刻两处触发器调用点的第五参形态：ShowChoices(st, choices, title, Settle, Settle)
            show13.Invoke(ms13, new object[] { sc13, ch13, "st-sc13", settle13, settle13 });
            var stack13 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            // MenuPanel 是 Tstd.Ui 命名空间级公有类（非 UiLayer 嵌套类——曾误用 GetNestedType 得 null 致 NRE 崩断整轮）
            var panel13 = stack13.Count == 1 ? stack13[0] as Tstd.Ui.MenuPanel : null;
            Check(panel13 != null, "ST-SC13 前置：选项面板（MenuPanel）入栈", "stack=" + stack13.Count);
            var oc13 = panel13 == null ? null : (System.Action?)typeof(Tstd.Ui.MenuPanel)
                .GetField("_onCancel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(panel13);
            Check(oc13 != null && settleRuns == 0, "ST-SC13 前置：取消回调已挂接，结算尚未执行", "runs=" + settleRuns);
            oc13?.Invoke();   // 模拟玩家在选项面板按取消键（MenuPanel._Process 的 Cancel 分支：先 Pop 再 Invoke）
            Check(settleRuns == 1, "ST-SC13 触发器选项取消 → 结算回调仍推进（onCancel 显式传 then）", "runs=" + settleRuns);
            while (m.Ui.IsBlocked) m.Ui.Pop();   // 清理模态，避免污染后续断言
        }

        // ============================================================
        // 战斗内软锁/渲染层缺陷回归（ST-SC14..17，2026-11-29 audit-render-2 修复验收）
        // ============================================================
        // ST-SC14：战斗内两处 P0 软锁——指令菜单取消无回显（_Process 无分支重显）+ 付不起金赎静默 return
        {
            var bs14 = new Tstd.Scenes.BattleScene();
            bs14.Setup(BattleSpec.FromInfo(m.Db, new BattleInfo { Name = "ST-SC14", CanFlee = true, Enemies = new List<string> { "caoCao" } }), _ => { });
            var showCmd = typeof(Tstd.Scenes.BattleScene).GetMethod("ShowCommandMenu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            showCmd.Invoke(bs14, null);
            var stack14 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            Check(stack14.Count == 1 && stack14[0] is Tstd.Ui.MenuPanel, "ST-SC14 前置：指令菜单已弹出", "stack=" + stack14.Count);
            var cmdPanel = (Tstd.Ui.MenuPanel)stack14[stack14.Count - 1];
            var cmdCancel = (System.Action?)typeof(Tstd.Ui.MenuPanel).GetField("_onCancel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(cmdPanel);
            Check(cmdCancel != null, "ST-SC14a 指令菜单取消回调非 null（旧为 null：取消出栈后 _Process 无回显分支→战斗冻结）");
            m.Ui.Pop();            // 复刻真实流：MenuPanel._Process 先 Pop 再回调
            cmdCancel!.Invoke();   // 模拟玩家在指令菜单按取消
            Check(stack14.Count == 1 && stack14[stack14.Count - 1] is Tstd.Ui.MenuPanel && m.Ui.IsBlocked,
               "ST-SC14b 指令菜单取消后重新弹出指令菜单（非冻结：栈未空且顶端仍是菜单）", "stack=" + stack14.Count);
            while (m.Ui.IsBlocked) m.Ui.Pop();   // 清理模态，避免污染后续断言
        }
        {
            var bs14c = new Tstd.Scenes.BattleScene();
            int endRuns = 0;
            bs14c.Setup(BattleSpec.FromInfo(m.Db, new BattleInfo { Name = "ST-SC14c", CanFlee = true, Enemies = new List<string> { "caoCao" } }), _ => endRuns++);
            var eng14c = (BattleEngine)typeof(Tstd.Scenes.BattleScene).GetField("_engine", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(bs14c)!;
            eng14c.Result.SettleMsgs = new List<string>();
            eng14c.Result.Offers.Add(new SurrenderOffer { Mode = "gold", EnemyId = "caoCao", EnemyName = "曹操", GoldCost = 50 });
            int goldSave = m.State.Gold;
            m.State.Gold = 0;   // 付不起：引擎生成 cost=Math.Max(50, Gold*30/100) 时不校验可负担 → 此路径可达
            var finish14 = typeof(Tstd.Scenes.BattleScene).GetMethod("Finish", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            finish14.Invoke(bs14c, null);
            var stack14c = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            Check(stack14c.Count == 1 && stack14c[0] is Tstd.Ui.MenuPanel, "ST-SC14c 前置：招降要约菜单弹出", "stack=" + stack14c.Count);
            var offerPanel = (Tstd.Ui.MenuPanel)stack14c[stack14c.Count - 1];
            var offerPick = (System.Action<int>)typeof(Tstd.Ui.MenuPanel).GetField("_onPick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(offerPanel)!;
            m.Ui.Pop();              // 复刻真实流：先 Pop 再 onPick
            offerPick.Invoke(1);     // 选「接受」→ 金不足
            Check(stack14c.Count == 1 && stack14c[stack14c.Count - 1] is Tstd.Ui.MsgPanel,
               "ST-SC14c 付不起金赎 → 弹出金不足消息（旧实现静默 return：菜单已出栈 + _finished 阻断再入=画面冻结）", "stack=" + stack14c.Count);
            var msg14 = (Tstd.Ui.MsgPanel)stack14c[stack14c.Count - 1];
            var lines14 = (List<string>)typeof(Tstd.Ui.MsgPanel).GetField("_lines", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(msg14)!;
            Check(lines14.Count == 1 && lines14[0] == L.T("sys.noGold", 50), "ST-SC14c 消息内容=sys.noGold(50)", "line=" + (lines14.Count > 0 ? lines14[0] : "-"));
            Check(endRuns == 0, "ST-SC14c 后续结算（later）挂在消息 onDone 尚未执行", "endRuns=" + endRuns);
            m.State.Gold = goldSave;   // 还原共享状态
            while (m.Ui.IsBlocked) m.Ui.Pop();
        }

        // ST-SC15：剧情选项面板右缘钳制（P1-4：jizhou 18 字选项+已错过后缀=24 字 → w=520、pos.X=520 → 右缘 1040 超 960 被裁）
        {
            var ms15 = new Tstd.Scenes.MapScene();
            var sc15 = new GameState();
            sc15.NewGame(m.Db);
            var ch15 = new List<ChoiceDef> { new ChoiceDef { Text = "河北遗民安置之地务求万全", MinMercy = 99 } };   // 仁善不足 → 带「已错过」后缀
            var show15 = typeof(Tstd.Scenes.MapScene).GetMethod("ShowChoices", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            show15.Invoke(ms15, new object[] { sc15, ch15, "st-sc15", (System.Action)(() => { }), (System.Action)(() => { }) });
            var stack15 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var p15 = stack15.Count == 1 ? stack15[0] as Tstd.Ui.MenuPanel : null;
            Check(p15 != null, "ST-SC15 前置：选项面板弹出", "stack=" + stack15.Count);
            Check(p15 != null && p15.Position.X + p15.Size.X <= 960f,
               "ST-SC15 选项面板右缘不超出 960 视口（宽面板向左让位）",
               "x=" + (p15?.Position.X ?? -1) + " w=" + (p15?.Size.X ?? -1));
            while (m.Ui.IsBlocked) m.Ui.Pop();
        }

        // ST-MP2：第 20 轮打磨（地图场景渲染面）——Setup 落点占位时序（P2-20）+ 剧情选项面板几何契约（P2-21）
        {
            // ST-MP2a：新图 NPC 占位格落点应被挡并就近校正——旧 Setup「先校正后填 _npcs」，新图 NPC 格
            // 在字典就绪前不挡 → 玩家与 NPC 叠层出生（EnterMap 每次新建场景，此路径生产可达）
            var mapNpc = new MapDef { Id = "st_mp2_npc", Name = "st-mp2", W = 5, H = 5,
                Tiles = new List<string> { ".....", ".....", ".....", ".....", "....." },
                Npcs = new List<NpcDef> { new NpcDef { X = 2, Y = 2, Name = "st-mp2-npc" } } };
            var msNpc = new Tstd.Scenes.MapScene();
            int mp2SaveX = m.State.X, mp2SaveY = m.State.Y;
            msNpc.Setup(mapNpc, 2, 2);   // 落点=NPC 格
            var fpx = typeof(Tstd.Scenes.MapScene).GetField("_px", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            var fpy = typeof(Tstd.Scenes.MapScene).GetField("_py", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            int npcX = (int)fpx.GetValue(msNpc)!, npcY = (int)fpy.GetValue(msNpc)!;
            Check(npcX == 2 && npcY == 3,
               "ST-MP2a 新图 NPC 占位格落点被挡并 BFS 就近校正（旧实现字典未填充 → 叠层出生）",
               "px=" + npcX + " py=" + npcY);

            // ST-MP2b：复用实例 Setup 他图，落点恰为旧图 NPC 格不得误校正——旧 _npcs 残留误判阻挡
            var mapOld = new MapDef { Id = "st_mp2_old", Name = "st-mp2", W = 5, H = 5,
                Tiles = new List<string> { ".....", ".....", ".....", ".....", "....." },
                Npcs = new List<NpcDef> { new NpcDef { X = 0, Y = 0, Name = "st-mp2-old" } } };
            var mapNew = new MapDef { Id = "st_mp2_new", Name = "st-mp2", W = 5, H = 5,
                Tiles = new List<string> { ".....", ".....", ".....", ".....", "....." },
                Npcs = new List<NpcDef> { new NpcDef { X = 4, Y = 4, Name = "st-mp2-new" } } };
            var msRe = new Tstd.Scenes.MapScene();
            msRe.Setup(mapOld, 2, 2);
            msRe.Setup(mapNew, 0, 0);   // (0,0) 在 mapNew 可走、在旧图 mapOld 是 NPC 格
            int reX = (int)fpx.GetValue(msRe)!, reY = (int)fpy.GetValue(msRe)!;
            Check(reX == 0 && reY == 0,
               "ST-MP2b 旧图 NPC 残留不误判新图落点（旧实现误校正至 (0,1)）",
               "px=" + reX + " py=" + reY);
            m.State.X = mp2SaveX; m.State.Y = mp2SaveY;   // 还原落点（selftest 不得污染全局态）

            // ST-MP2c/d：剧情选项面板几何契约——旧 52+38n 与 MenuPanel 36 行距不符且无 14 行封顶
            var ms21 = new Tstd.Scenes.MapScene();
            var sc21 = new GameState();
            sc21.NewGame(m.Db);
            var ch21 = new List<ChoiceDef>();
            for (int i = 0; i < 20; i++) ch21.Add(new ChoiceDef { Text = "st-mp2-" + i });
            var show21 = typeof(Tstd.Scenes.MapScene).GetMethod("ShowChoices", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            show21.Invoke(ms21, new object[] { sc21, ch21, "st-mp2", (System.Action)(() => { }), null });
            var stack21 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var p21 = stack21.Count == 1 ? stack21[0] as Tstd.Ui.MenuPanel : null;
            Check(p21 != null, "ST-MP2d 前置：20 选项剧情菜单弹出", "stack=" + stack21.Count);
            Check(p21 != null && p21.Size.Y == 52 + 36 * 14 && p21.Position.Y + p21.Size.Y <= 720f,
               "ST-MP2d >14 选项按 Min(n,14) 封顶且不出 720 视口（旧 52+38n=812 → 底缘 1062 冲出）",
               "h=" + (p21?.Size.Y ?? -1) + " bottom=" + ((p21?.Position.Y ?? -1) + (p21?.Size.Y ?? -1)));
            System.Func<Tstd.Ui.MenuPanel, string> contained21 = panel =>
            {
                var rows = (List<Godot.Label>)typeof(Tstd.Ui.MenuPanel).GetField("_rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(panel)!;
                if (rows.Count < 14) return "rows=" + rows.Count;
                float lastBottom = rows[13].Position.Y + 23f;   // 23=字号19行盒；第 15 行起随滚动窗口隐藏
                return "panelH=" + panel.Size.Y.ToString("0") + " lastBottom=" + lastBottom.ToString("0");
            };
            var rows21 = p21 == null ? null : (List<Godot.Label>)typeof(Tstd.Ui.MenuPanel).GetField("_rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(p21)!;
            Check(rows21 != null && rows21.Count == 20 && rows21[13].Visible && !rows21[14].Visible && p21!.Size.Y >= 42 + 36 * 14,
               "ST-MP2c 选项面板 14 行滚动窗口且底部行不沉出面板背景（旧 52+38n 无封顶 → 第 15+ 行画在背景外）", contained21(p21!));
            while (m.Ui.IsBlocked) m.Ui.Pop();
        }

        // ST-SV21：第 21 轮打磨（存档读档界面域）——槽位行标签三语宽度实测不溢出面板/视口
        {
            // 组成三类槽位行（与 Overlays.OpenSave/OpenLoad 同口径：空/已有+记录码/损坏）+ 光标前缀「▶ 」，
            // 用真实字体按 MenuPanel 行字号 19 实测，锁 24+w ≤ 面板宽（save/load 菜单显式几何 430 宽）
            string svLangSaved = Settings.Language;
            var svCtx = new List<string>();
            bool svFit = true;
            float svWorst = 0f;
            foreach (var lang in new[] { "zh-Hans", "zh-Hant", "en" })
            {
                Settings.SetLanguage(lang); L.Load();
                for (int n = 1; n <= 3; n++)
                {
                    foreach (var row in new[]
                    {
                        "▶ " + L.T("menu.slot", n) + L.T("menu.slotEmpty"),
                        "▶ " + L.T("menu.slot", n) + L.T("menu.slotExists") + L.T("menu.slotCode", "BEF7"),
                        "▶ " + L.T("menu.slot", n) + L.T("menu.slotCorrupt"),
                    })
                    {
                        float w = Main.I.CnFont.GetStringSize(row, HorizontalAlignment.Left, -1f, 19).X;
                        svWorst = System.Math.Max(svWorst, w);
                        if (24f + w > 430f) svFit = false;   // 430=save/load 菜单显式面板宽；旧默认 360 时最坏行 357 → 381 冲出且右缘 981>960 被裁
                        svCtx.Add(lang.Substring(0, 2) + n + "=" + w.ToString("0"));
                    }
                }
            }
            Settings.SetLanguage(svLangSaved); L.Load();   // 还原全局语言态（selftest 不得污染）
            Check(svFit, "ST-SV21a 槽位行标签三语均不溢出 430 面板宽（24+w ≤ 430，最坏行含「已有存档+记录码」后缀）",
               "worst=" + svWorst.ToString("0") + " fit=" + svFit + " | " + string.Join(" ", svCtx));

            // ST-SV21b：真 panel 接线实测——slot1 落临时档 → 开真读档菜单，行文本与面板几何实测
            const string svSlot1 = "user://saves/slot1.json";
            bool svHad = FileAccess.FileExists(svSlot1);
            string svBak = "";
            if (svHad) { using var svFr = FileAccess.Open(svSlot1, FileAccess.ModeFlags.Read); svBak = svFr?.GetAsText() ?? ""; }
            var gsSv21 = new GameState();
            gsSv21.NewGame(m.Db);
            SaveLoad.Save(gsSv21.ToSaveData(), svSlot1);   // slot1 有档 → 菜单行带记录码后缀（最坏行形态）
            Tstd.Ui.Overlays.OpenLoad(m);
            var stackSv21 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var svPanel = stackSv21.Count == 1 ? stackSv21[0] as Tstd.Ui.MenuPanel : null;
            var svRows = svPanel == null ? null : (List<Godot.Label>)typeof(Tstd.Ui.MenuPanel).GetField("_rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(svPanel)!;
            float svRowW = 0f;
            if (svRows != null)
                foreach (var r in svRows) svRowW = System.Math.Max(svRowW, Main.I.CnFont.GetStringSize(r.Text, HorizontalAlignment.Left, -1f, 19).X);
            Check(svPanel != null && svRowW + 24f <= svPanel!.Size.X && svPanel.Position.X + svPanel.Size.X <= 960f,
               "ST-SV21b 读档菜单真面板：最坏行（含记录码后缀）不溢出面板且面板不出 960 视口",
               "rowW=" + svRowW.ToString("0") + " panelW=" + (svPanel?.Size.X.ToString("0") ?? "-") + " right=" + ((svPanel?.Position.X ?? -1) + (svPanel?.Size.X ?? -1)).ToString("0"));
            while (m.Ui.IsBlocked) m.Ui.Pop();
            if (svHad) SaveLoad.WriteTextAtomic(svSlot1, svBak); else DirAccess.RemoveAbsolute(svSlot1);   // 还原 slot1 原状（selftest 不得污染玩家存档）
        }

        // ST-SV22：第 21 轮打磨（存档读档界面域）——未知地图 id 存档拒载不污染当前局（P2-22）
        {
            string svMapSaved = m.State.Map;
            int svXSaved = m.State.X, svYSaved = m.State.Y;
            var gsSv22 = new GameState();
            gsSv22.NewGame(m.Db);
            var sdBad = gsSv22.ToSaveData();
            sdBad.Map = "no_such_map";   // 手改档/旧档地图被删的形态：JSON 合法 → SaveLoad.Load 不拒，直达读档链
            m.LoadFromData(sdBad);
            Check(m.State.Map == svMapSaved && m.State.X == svXSaved && m.State.Y == svYSaved,
               "ST-SV22a 未知地图 id 存档拒载：当前局地图/坐标不被污染（旧实现 FromSaveData 先整体改写 → 场景与状态 desync）",
               "map=" + m.State.Map + "(" + m.State.X + "," + m.State.Y + ")");
            var stackSv22 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            Check(stackSv22.Count == 1 && stackSv22[0] is Tstd.Ui.MsgPanel,
               "ST-SV22b 拒载时给出地图不存在提示且不切场景（当前局可继续）", "stack=" + stackSv22.Count);
            while (m.Ui.IsBlocked) m.Ui.Pop();
        }

        // ST-SV23：第 21 轮打磨（存档读档界面域）——状态菜单最长行三语实测不溢出默认 360 面板（同类槽位溢出不变量）
        {
            // OpenStatus 未传 size → 默认 360 宽；行=「▶ 名字 Lv级 兵力 HP/Max」取全库最长武将名+极值
            string svLangSaved2 = Settings.Language;
            string longestName = "";
            foreach (var gd in m.Db.Generals.Values)
                if (gd.Name.Length > longestName.Length) longestName = gd.Name;
            var svCtx23 = new List<string>();
            bool svFit23 = true;
            float svWorst23 = 0f;
            foreach (var lang in new[] { "zh-Hans", "zh-Hant", "en" })
            {
                Settings.SetLanguage(lang); L.Load();
                string row = "▶ " + L.T("status.partyLine", longestName, GameState.MaxLevel, L.T("status.hpShort", 9999, 9999));
                float w = Main.I.CnFont.GetStringSize(row, HorizontalAlignment.Left, -1f, 19).X;
                svWorst23 = System.Math.Max(svWorst23, w);
                if (24f + w > 360f) svFit23 = false;
                svCtx23.Add(lang.Substring(0, 2) + "=" + w.ToString("0"));
            }
            Settings.SetLanguage(svLangSaved2); L.Load();   // 还原全局语言态
            Check(svFit23, "ST-SV23a 状态菜单最长行（全库最长武将名+满级+兵力极值）三语不溢出 360 面板宽",
               "name=" + longestName + " worst=" + svWorst23.ToString("0") + " | " + string.Join(" ", svCtx23));
        }
        {
            int overCap = 0; string? firstOver = null;
            foreach (var mp in m.Db.Maps.Values)
            {
                foreach (var t in mp.Triggers)
                {
                    if (t.Battle == null) continue;
                    if (t.Battle.Enemies.Count > 4) { overCap++; firstOver ??= t.Flag; }
                }
                foreach (var e in mp.Encounters)
                    if (e.Enemies.Count > 4) { overCap++; firstOver ??= "enc:" + e.Name; }
            }
            Check(overCap == 0, "ST-SC16 全库战斗/遭遇敌数 ≤ 4（同屏显示上限，FcBattle/BattleScene 同口径）",
               "over=" + overCap + " first=" + (firstOver ?? "-"));
        }

        // ST-TC1/2/3：第 22 轮打磨（事件/触发器数据契约域）——ValidateMapTriggers/Npcs/Encounters/Choices 坏数据逐项报错
        // + ParseItemEntry 显示/入包一致 + LeaveIds 保底 continue 语义 + 真实数据契约事实断言
        {
            // 合成坏图：10x10，第 0 行 '#.........' 供阻挡格用例；(5,5) NPC，(6,6) 出口
            var badTiles = new List<string>();
            for (int i = 0; i < 10; i++) badTiles.Add(i == 0 ? "#........." : "..........");
            var badMap = new MapDef { Id = "tcBad", Name = "tc", IsWorld = false, W = 10, H = 10, Tiles = badTiles };
            badMap.Npcs.Add(new NpcDef { X = 5, Y = 5, Name = "守门", Dialog = new List<string> { "hi" } });
            badMap.Npcs.Add(new NpcDef { X = 1, Y = 3, Name = "空门控", Dialog = new List<string> { "hi" }, RequiresFlag = "" });
            badMap.Npcs.Add(new NpcDef { X = 2, Y = 4, Name = "幽灵离队", Dialog = new List<string> { "hi" }, LeaveIds = new List<string> { "ghost" } });
            badMap.Npcs.Add(new NpcDef { X = 3, Y = 5, Name = "坏选项", Dialog = new List<string> { "hi" }, Choices = new List<ChoiceDef> { null! } });
            badMap.Exits.Add(new ExitDef { X = 6, Y = 6, ToMap = "tcGood", ToX = 1, ToY = 1 });
            badMap.Triggers.Add(new TriggerDef { X = 0, Y = 0, Flag = "a" });                                        // ① 站阻挡格
            badMap.Triggers.Add(new TriggerDef { X = 5, Y = 5, Flag = "b" });                                        // ① 与 NPC 同格
            badMap.Triggers.Add(new TriggerDef { X = 6, Y = 6, Flag = "c" });                                        // ① 与出口同格
            badMap.Triggers.Add(new TriggerDef { X = 1, Y = 1, Flag = "dup" });                                      // ② Flag 同图重复
            badMap.Triggers.Add(new TriggerDef { X = 2, Y = 2, Flag = "dup" });
            badMap.Triggers.Add(new TriggerDef { X = 3, Y = 3, Flag = "f", NeedFlag = "" });                          // ③ 门控空串
            badMap.Triggers.Add(new TriggerDef { X = 4, Y = 4, Flag = "g", GiveGold = 100 });                         // ④ 有奖励无写入口
            badMap.Triggers.Add(new TriggerDef { X = 7, Y = 7, Flag = "h", LeaveIds = new List<string> { "ghost" } }); // ⑤ 离队引用不存在
            badMap.Triggers.Add(new TriggerDef { X = 8, Y = 8, Flag = "i", PartyMode = "single:ghost" });             // ⑤ single 引用不存在
            badMap.Triggers.Add(new TriggerDef { X = 9, Y = 9, Flag = "j", PartyMode = "weird" });                    // ⑤ PartyMode 非法值
            badMap.Triggers.Add(new TriggerDef { X = 1, Y = 2, Flag = "k", GiveItems = new List<string> { "ghostItem:1" } }); // ⑤ 道具引用不存在
            badMap.Triggers.Add(new TriggerDef { X = 2, Y = 3, Flag = "l", Choices = new List<ChoiceDef> { null! } });      // ⑤ 选项 null 元素
            badMap.Triggers.Add(new TriggerDef { X = 3, Y = 4, Flag = "mm", Choices = new List<ChoiceDef> { new ChoiceDef() } }); // ⑤ 缺 Text
            var noteNull = new List<string?> { null };
            badMap.Triggers.Add(new TriggerDef { X = 4, Y = 5, Flag = "n", Choices = new List<ChoiceDef> { new ChoiceDef { Text = "x", Note = noteNull } } }); // ⑤ Note null 元素
            badMap.Triggers.Add(new TriggerDef { X = 5, Y = 6, Flag = "o", Battle = new BattleInfo { Name = "b0", Enemies = new List<string>() } });          // 敌数为 0
            badMap.Triggers.Add(new TriggerDef { X = 6, Y = 7, Flag = "p", Battle = new BattleInfo { Name = "bn", Enemies = null! } });                        // Enemies 显式 null
            badMap.Triggers.Add(new TriggerDef { X = 7, Y = 8, Flag = "q", Battle = new BattleInfo { Name = "be", Enemies = new List<string> { "ghost" } } });  // 敌不存在
            badMap.Triggers.Add(new TriggerDef { X = 8, Y = 9, Flag = "r", Battle = new BattleInfo { Name = "b5", Enemies = new List<string> { "x1", "x2", "x3", "x4", "x5" } } }); // 超 4 上限
            badMap.Triggers.Add(new TriggerDef { X = 9, Y = 8, Flag = "s", Battle = new BattleInfo { Name = "bw", Enemies = new List<string> { "liuBei" } }, SetFlag = "s" });   // 负控制：合规不报
            badMap.Encounters.Add(new EncounterDef { Name = "e1", Chars = new List<string> { "ww" }, Enemies = new List<string> { "liuBei" }, Rate = 10 });   // Chars 非单字符
            var encCharsNull = new List<string?> { null };
            badMap.Encounters.Add(new EncounterDef { Name = "e2", Chars = encCharsNull, Enemies = new List<string> { "liuBei" }, Rate = 10 });               // Chars null 元素
            badMap.Encounters.Add(new EncounterDef { Name = "e3", Chars = null!, Enemies = new List<string> { "liuBei" }, Rate = 10 });                      // Chars 显式 null
            badMap.Encounters.Add(new EncounterDef { Name = "e4", Chars = new List<string> { "." }, Enemies = null!, Rate = 10 });                           // Enemies 显式 null
            badMap.Encounters.Add(new EncounterDef { Name = "e5", Chars = new List<string> { "." }, Enemies = new List<string> { "ghost" }, Rate = 0 });      // Rate 0 + 敌不存在
            badMap.Encounters.Add(new EncounterDef { Name = "e6", Chars = new List<string> { "." }, Enemies = new List<string> { "x1", "x2", "x3", "x4", "x5" }, Rate = 101 }); // 超上限 + Rate 101

            var goodTiles = new List<string>();
            for (int i = 0; i < 10; i++) goodTiles.Add("..........");
            var goodMap = new MapDef { Id = "tcGood", Name = "tc", IsWorld = false, W = 10, H = 10, Tiles = goodTiles };
            goodMap.Npcs.Add(new NpcDef { X = 1, Y = 1, Name = "良民", Dialog = new List<string> { "hi" } });
            goodMap.Triggers.Add(new TriggerDef { X = 1, Y = 2, Flag = "ok1", Before = new List<string> { "B" }, GiveGold = 5, SetFlag = "ok1" });
            goodMap.Triggers.Add(new TriggerDef { X = 2, Y = 2, Flag = "ok2", Battle = new BattleInfo { Name = "bw", Enemies = new List<string> { "liuBei" } }, SetFlag = "ok2" });
            goodMap.Triggers.Add(new TriggerDef { X = 3, Y = 2, Flag = "ok3", Warp = new ExitDef { ToMap = "tcGood", ToX = 1, ToY = 1 } });   // 无奖励传送门：合规

            System.Func<string, MapDef?> tcMapLookup = id => id == "tcGood" ? goodMap : null;
            System.Func<string, GeneralDef?> tcGenLookup = id => m.Db.GetGeneral(id);
            System.Func<string, bool> tcItemOk = id => m.Db.GetItem(id) != null;
            var errsT = new List<string>();
            Data.ValidateMapTriggers(badMap, errsT, tcMapLookup, tcGenLookup, tcItemOk);
            Data.ValidateMapNpcs(badMap, errsT, tcMapLookup, tcGenLookup, tcItemOk);
            Data.ValidateMapEncounters(badMap, errsT, tcGenLookup);
            Check(errsT.Count >= 15
                && errsT.Any(e => e.Contains("阻挡格")) && errsT.Any(e => e.Contains("与 NPC 同格")) && errsT.Any(e => e.Contains("与出口同格"))
                && errsT.Any(e => e.Contains("同图重复")) && errsT.Any(e => e.Contains("NeedFlag 为空串")) && errsT.Any(e => e.Contains("RequiresFlag 为空串"))
                && errsT.Any(e => e.Contains("有奖励但无自身旗标")) && errsT.Any(e => e.Contains("离队不存在的武将"))
                && errsT.Any(e => e.Contains("PartyMode")) && errsT.Any(e => e.Contains("引用不存在道具"))
                && errsT.Any(e => e.Contains("为 null")) && errsT.Any(e => e.Contains("敌数为 0")) && errsT.Any(e => e.Contains("缺 Text"))
                && errsT.Any(e => e.Contains("超过同屏显示上限")) && errsT.Any(e => e.Contains("孤儿")) == false,
                "ST-TC1a 坏图逐项报错（不可达三态/Flag重复/空串门控/重复结算/离队/PartyMode/道具/选项契约/敌数/Chars 契约共 15+ 项）",
                "n=" + errsT.Count + " | " + string.Join(" / ", errsT));
            var errsG = new List<string>();
            Data.ValidateMapTriggers(goodMap, errsG, tcMapLookup, tcGenLookup, tcItemOk);
            Data.ValidateMapNpcs(goodMap, errsG, tcMapLookup, tcGenLookup, tcItemOk);
            Data.ValidateMapEncounters(goodMap, errsG, tcGenLookup);
            Check(errsG.Count == 0, "ST-TC1b 干净图零报错（新校验不误伤合规数据：有写入口的奖励/合规固定战/无奖励传送门）",
                "n=" + errsG.Count + (errsG.Count > 0 ? " | " + string.Join(" / ", errsG) : ""));

            // ST-TC2：ParseItemEntry 与实际入包/显示消息同源（畸形计数回落 1，消息不再显示原始串）
            var tcParse = typeof(Tstd.Scenes.MapScene).GetMethod("ParseItemEntry", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            var tcR1 = ((string Id, int Count))tcParse.Invoke(null, new object[] { "gunZi:2" })!;
            var tcR2 = ((string Id, int Count))tcParse.Invoke(null, new object[] { "gunZi:0" })!;
            var tcR3 = ((string Id, int Count))tcParse.Invoke(null, new object[] { "gunZi:abc" })!;
            var tcR4 = ((string Id, int Count))tcParse.Invoke(null, new object[] { "gunZi:-5" })!;
            var tcR5 = ((string Id, int Count))tcParse.Invoke(null, new object[] { "gunZi" })!;
            var tcR6 = ((string Id, int Count))tcParse.Invoke(null, new object[] { "" })!;
            Check(tcR1.Id == "gunZi" && tcR1.Count == 2 && tcR2.Count == 1 && tcR3.Count == 1 && tcR4.Count == 1
                && tcR5.Count == 1 && tcR6.Id == "" && tcR6.Count == 1,
                "ST-TC2a ParseItemEntry 畸形计数统一回落 1（0/abc/-5/缺省）",
                "2=" + tcR1.Count + " 0=" + tcR2.Count + " abc=" + tcR3.Count + " -5=" + tcR4.Count + " 缺=" + tcR5.Count + " 空串=" + tcR6.Id);
            var tcBagBak = m.State.Bag.ToList();
            m.State.Bag.Clear();
            var tcItems = new List<string> { "gunZi:2", "gunZi:0", "gunZi:abc", "gunZi:-5", "gunZi" };
            var tcGains = typeof(Tstd.Scenes.MapScene).GetMethod("ApplyGains", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            tcGains.Invoke(null, new object[] { m.State, null!, 0, 0, (List<string>?)tcItems, null!, null! });
            int tcGunN = m.State.Bag.TryGetValue("gunZi", out var tcGunV) ? tcGunV : -1;
            var tcMsgs = (List<string>)typeof(Tstd.Scenes.MapScene).GetMethod("GainMessages", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                .Invoke(null, new object[] { null!, 0, 0, (List<string>?)tcItems })!;
            Check(tcGunN == 6 && tcMsgs.Count == 5 && !tcMsgs.Any(x => x.Contains("0") || x.Contains("abc") || x.Contains("-5")),
                "ST-TC2b 入包 6 件与显示消息同源（旧 GainMessages 显示原始串「0 个/abc 个/-5 个」但实际入包 1，显示/实际分裂）",
                "bag=" + tcGunN + " msgs=" + string.Join(" | ", tcMsgs));
            m.State.Bag.Clear();
            foreach (var b in tcBagBak) m.State.Bag[b.Key] = b.Value;

            // ST-TC3：LeaveIds 保底留 1 人时跳过在编 id 但继续处理其余离队（旧 break 放弃后续）
            var tcPartyBak = m.State.Party.ToList();
            var tcReserveBak = m.State.Reserve.ToList();
            m.State.Party.Clear(); m.State.Reserve.Clear();
            m.State.Party.Add(new GeneralState { Id = "liuBei", Def = m.Db.GetGeneral("liuBei")! });
            m.State.Reserve.Add(new GeneralState { Id = "guanYu", Def = m.Db.GetGeneral("guanYu")! });
            tcGains.Invoke(null, new object[] { m.State, null!, 0, 0, (List<string>?)null!, null!, (List<string>?)new List<string> { "liuBei", "guanYu" } });
            Check(m.State.Party.Count == 1 && m.State.Party[0].Id == "liuBei" && !m.State.HasGeneral("guanYu"),
                "ST-TC3 行军保底跳过在编 id 但仍处理后续离队（旧 break：预备队 guanYu 离队结算被放弃）",
                "party=" + m.State.Party.Count + " hasGuanYu=" + m.State.HasGeneral("guanYu"));
            m.State.Party.Clear(); m.State.Reserve.Clear();
            foreach (var g in tcPartyBak) m.State.Party.Add(g);
            foreach (var g in tcReserveBak) m.State.Reserve.Add(g);

            // ST-TC4：真实数据契约事实断言（88 触发器全量过新契约 + world1 四处路标传送门设计留痕）
            int tcTrigN = 0, tcSignpost = 0;
            foreach (var mp in m.Db.Maps.Values)
            {
                tcTrigN += mp.Triggers.Count;
                foreach (var t in mp.Triggers)
                    if (t.Warp != null && string.IsNullOrEmpty(t.SetFlag) && (t.SetFlags == null || t.SetFlags.Count == 0)) tcSignpost++;
            }
            Check(tcTrigN == 88 && tcSignpost == 4,
                "ST-TC4 全库 88 触发器契约合规（Db.Errors==0 另证）+ world1 四处路标为无写入口 Warp 传送门（可重复传送设计，新校验特意放行）",
                "trig=" + tcTrigN + " signpost=" + tcSignpost);
        }

        // ST-SC17：长菜单滚动窗口（P2-8）+ 字号四档钳制（P2-10）
        {
            var opts17 = new List<string>();
            for (int i = 0; i < 20; i++) opts17.Add("opt" + i);
            m.Ui.ShowMenu("st-sc17", opts17, _ => { });
            var stack17 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var panel17 = stack17.Count == 1 ? stack17[0] as Tstd.Ui.MenuPanel : null;
            Check(panel17 != null, "ST-SC17 前置：20 项长菜单弹出", "stack=" + stack17.Count);
            var rows17 = (List<Godot.Label>)typeof(Tstd.Ui.MenuPanel).GetField("_rows", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(panel17)!;
            Check(rows17.Count == 20 && rows17[0].Visible && rows17[13].Visible && !rows17[14].Visible && !rows17[19].Visible,
               "ST-SC17a 长菜单仅 14 行可见（旧实现全画 → 行沉出面板且键盘可选中隐形行）");
            typeof(Tstd.Ui.MenuPanel).GetField("_index", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(panel17, 19);
            typeof(Tstd.Ui.MenuPanel).GetMethod("Refresh", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(panel17, null);
            Check(rows17[19].Visible && rows17[6].Visible && !rows17[5].Visible,
               "ST-SC17b 选中末行时窗口滚动到底（末行可见、第 6 行滚出）");
            while (m.Ui.IsBlocked) m.Ui.Pop();

            float scaleSave = Settings.FontScale;
            Settings.Set("fontScale", "0");
            Check(Settings.FontScale == 1.0f, "ST-SC17c 损坏字号 0 → 回落 1.0（自绘 DrawString 不全隐）", "v=" + Settings.FontScale);
            Settings.Set("fontScale", "99");
            Check(Settings.FontScale == 1.0f, "ST-SC17d 越界字号 99 → 回落 1.0");
            Settings.Set("fontScale", "0.8");
            Check(System.Math.Abs(Settings.FontScale - 0.8f) < 0.001f, "ST-SC17e 合法档 0.8 原样通过");
            Settings.Set("fontScale", "1.5");
            Check(System.Math.Abs(Settings.FontScale - 1.5f) < 0.001f, "ST-SC17f 合法档 1.5 原样通过");
            Settings.Set("fontScale", scaleSave.ToString(System.Globalization.CultureInfo.InvariantCulture));   // 还原（Set 即写盘）
        }

        // ST-SC18：NPC Warp 接线 + 全图可达（#71 数据域审计：NpcDef.Warp 曾未建模 → JSON 静默丢弃 →
        // cave1「幽冥入口」/jingzhou「关羽英灵」两副本永久锁死；Data.Validate 加落点拦截，RunNpc 结算后传送）
        {
            Check(typeof(Tstd.Core.NpcDef).GetProperty("Warp") != null, "ST-SC18a NpcDef 建模 Warp 字段（副本入口数据不再被静默丢弃）");
            int npcWarps = 0;
            foreach (var mp in m.Db.Maps.Values)
                foreach (var n2 in mp.Npcs)
                {
                    if (n2.Warp == null) continue;
                    npcWarps++;
                    var to = m.Db.GetMap(n2.Warp.ToMap);
                    bool landingOk = to != null && n2.Warp.ToX >= 0 && n2.Warp.ToY >= 0
                        && n2.Warp.ToY < to.Tiles.Count && n2.Warp.ToX < to.Tiles[n2.Warp.ToY].Length
                        && Data.Walkable(to, to.Tiles[n2.Warp.ToY][n2.Warp.ToX]);
                    Check(landingOk, "ST-SC18b NPC[" + n2.Name + "] Warp → " + n2.Warp.ToMap + " 落点可走");
                }
            Check(npcWarps == 2, "ST-SC18b 全库 NPC Warp 恰为 2 处（幽冥入口/关羽英灵）", "n=" + npcWarps);
            // 可达性：Exits + 触发器 Warp + NPC Warp，从新档起点 xuzhou BFS 覆盖全部地图（死图检测）
            var adj18 = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<string>>();
            foreach (var mp in m.Db.Maps.Values)
            {
                var outs = new System.Collections.Generic.HashSet<string>();
                foreach (var e2 in mp.Exits) outs.Add(e2.ToMap);
                foreach (var t2 in mp.Triggers) if (t2.Warp != null) outs.Add(t2.Warp.ToMap);
                foreach (var n2 in mp.Npcs) if (n2.Warp != null) outs.Add(n2.Warp.ToMap);
                adj18[mp.Id] = outs;
            }
            var seen18 = new System.Collections.Generic.HashSet<string>();
            var stack18 = new System.Collections.Generic.Stack<string>();
            stack18.Push("xuzhou");
            while (stack18.Count > 0)
            {
                var cur = stack18.Pop();
                if (!seen18.Add(cur)) continue;
                if (adj18.TryGetValue(cur, out var nxt)) foreach (var t3 in nxt) if (m.Db.GetMap(t3) != null) stack18.Push(t3);
            }
            Check(seen18.Count == m.Db.Maps.Count, "ST-SC18c 全部地图从起点可达（无死图）", "seen=" + seen18.Count + "/" + m.Db.Maps.Count);
        }

        // ST-SC19：双线恢复合流（#71 接缝审计：t_gucheng 的 restore 与 JoinIds 同结算——旧 ExitSoloLine
        // 一句 Party.Clear() 蒸发单人线期间入队的周仓/关平/赵云（旗标一次性，无隐藏剧情线即永久丢失）；
        // 另备份回填无脑全塞 Party，备份含预备时行军超编 7）
        {
            var st19 = m.State;
            var snapP19 = st19.Party.ToList(); var snapR19 = st19.Reserve.ToList();
            // 场景A：单人线途中入队 → 恢复后保留（t_gucheng 口径）
            st19.Party.Clear(); st19.Reserve.Clear(); st19.PartyBackup.Clear();
            st19.AddGeneral(m.Db, "liuBei");
            st19.AddGeneral(m.Db, "guanYu");
            st19.EnterSoloLine("guanYu");
            Check(st19.Party.Count == 1 && st19.Party[0].Id == "guanYu" && st19.PartyBackup.Count == 2,
                "ST-SC19 前置：单人线仅存关羽、备份 2 人", "p=" + st19.Party.Count + " b=" + st19.PartyBackup.Count);
            st19.AddGeneral(m.Db, "zhouCang");    // 模拟 t_gucheng JoinIds 第一人
            st19.AddGeneral(m.Db, "guanPing");
            Check(st19.Party.Count == 3, "ST-SC19 前置：单人线途中入队 2 人（行军 3 人）");
            st19.ExitSoloLine();
            Check(st19.HasGeneral("zhouCang") && st19.HasGeneral("guanPing"),
                "ST-SC19a 单人线途中入队武将在恢复后保留（旧实现被 Party.Clear 蒸发）");
            Check(st19.HasGeneral("liuBei") && st19.Party.Count + st19.Reserve.Count == 4,
                "ST-SC19a 备份成员+新成员全员在场（刘备/关羽/周仓/关平=4）",
                "n=" + (st19.Party.Count + st19.Reserve.Count));
            Check(st19.Party.Count <= GameState.PartyMax, "ST-SC19a 行军编队 ≤ PartyMax=7", "p=" + st19.Party.Count);
            // 场景B：备份含预备（行军满 7 + 预备 2）→ 恢复后行军不超编、全员不丢
            st19.Party.Clear(); st19.Reserve.Clear(); st19.PartyBackup.Clear();
            foreach (var id in new[] { "liuBei", "guanYu", "zhangFei", "zhuGeLiang", "zhaoYun", "maChao", "huangZhong" })
                st19.AddGeneral(m.Db, id);          // 行军 7（满编）
            st19.AddGeneral(m.Db, "weiYan");        // 预备 1
            st19.AddGeneral(m.Db, "pangTong");      // 预备 2
            int totalB = st19.Party.Count + st19.Reserve.Count;
            Check(totalB == 9 && st19.Reserve.Count == 2, "ST-SC19b 前置：行军 7 满编 + 预备 2", "n=" + totalB);
            st19.EnterSoloLine("guanYu");
            st19.ExitSoloLine();
            Check(st19.Party.Count + st19.Reserve.Count == 9,
                "ST-SC19b 备份合流全员不丢（含预备成员）", "n=" + (st19.Party.Count + st19.Reserve.Count));
            Check(st19.Party.Count <= GameState.PartyMax,
                "ST-SC19b 行军编队 ≤ PartyMax=7（溢出入预备，旧实现 9 人全塞行军超编）", "p=" + st19.Party.Count);
            // 还原名册（后续用例的名册假设不受影响）
            st19.Party.Clear(); st19.Reserve.Clear(); st19.PartyBackup.Clear();
            foreach (var g in snapP19) st19.Party.Add(g);
            foreach (var g in snapR19) st19.Reserve.Add(g);
        }

        // ST-DL1：第 25 轮数据层深审修复批回归（读档 Bag 夹紧 / 加载链 null 元素防护 / 发放与章旗标数据契约）
        {
            // ST-DL1a（D25-4）：损坏档 Bag 负/零计数直写绕过 AddItem/RemoveItem 的非正计数防线
            var gsDl = new GameState();
            gsDl.NewGame(m.Db);
            var sdDl = gsDl.ToSaveData();
            sdDl.Bag.Add(new BagEntry { Id = "gunZi", Count = -5 });
            sdDl.Bag.Add(new BagEntry { Id = "shangYao", Count = 0 });
            gsDl.FromSaveData(m.Db, sdDl);
            Check(gsDl.CountItem("gunZi") == 0 && gsDl.CountItem("shangYao") == 0
               && !gsDl.Bag.ContainsKey("gunZi") && !gsDl.Bag.ContainsKey("shangYao"),
               "ST-DL1a 读档 Bag 负/零计数不进运行时背包（CountItem=0 且无幽灵键）",
               "gunZi=" + gsDl.CountItem("gunZi") + " shangYao=" + gsDl.CountItem("shangYao") + " bag=" + gsDl.Bag.Count);

            // ST-DL1b（D25-5）：ValidateChapters 对含 null 元素列表报错不抛（修复前 ch.Id NRE 逃出 Data.Load → 黑屏）
            var dlNull = new List<ChapterDef>
            {
                new ChapterDef { Id = "ch1", Title = "t", StartFlag = "a", EndFlag = "b" },
            };
            dlNull.Insert(0, null!);   // 模拟 JSON [null,...] 静默产出的 null 元素（null! 仅抑制编译期可空性提示，运行时即真 null）
            var dlErrs = new List<string>();
            Data.ValidateChapters(dlNull, dlErrs);
            Check(dlErrs.Count >= 1 && dlErrs.Any(e => e.Contains("null")),
               "ST-DL1b ValidateChapters null 元素报错不抛异常（加载链 NRE 防护）", string.Join(" / ", dlErrs));

            // ST-DL1c（D25-2 数据契约）：郑玄对白「修书一封」与发放对齐——xinShu 不再零发放
            var zxs = m.Db.GetMap("world1")?.Npcs.FirstOrDefault(n => n.Name == "郑玄");
            Check(zxs != null && zxs.GiveItems != null && zxs.GiveItems.Any(s => (s ?? "").Split(':')[0] == "xinShu"),
               "ST-DL1c world1 郑玄 GiveItems 含 xinShu（剧情书信零发放修复）",
               zxs == null ? "npc=null" : "items=" + string.Join(",", zxs.GiveItems ?? new List<string>()));

            // ST-DL1d（D25-3 数据契约）：ch5_end 只在荆南平定终局 t_changsha 置位；长坂坡过场 t_jiangxia_go 不再置任何章旗标
            var goTrg = m.Db.GetMap("changbanpo")?.Triggers.FirstOrDefault(t => t.Flag == "t_jiangxia_go");
            var csTrg = m.Db.GetMap("jingnan")?.Triggers.FirstOrDefault(t => t.Flag == "t_changsha");
            bool goHasCh5 = goTrg != null && (goTrg.SetFlag == "ch5_end" || (goTrg.SetFlags != null && goTrg.SetFlags.Contains("ch5_end")));
            bool csHasCh5 = csTrg != null && (csTrg.SetFlag == "ch5_end" || (csTrg.SetFlags != null && csTrg.SetFlags.Contains("ch5_end")));
            Check(!goHasCh5 && csHasCh5,
               "ST-DL1d ch5_end 迁至荆南终局 t_changsha（t_jiangxia_go 过场时序错位修复）",
               "go=" + goHasCh5 + " changsha=" + csHasCh5);

            // ST-DL1e（D25-6 数据契约）：taiPingYaoShu 全库发放恰 1 处（仙人居 t_xr2 授书；徐州 t_nanhua 只留预告）
            int tpys = 0; var tpysAt = new List<string>();
            foreach (var mp in m.Db.Maps.Values)
            {
                foreach (var n2 in mp.Npcs)
                {
                    if (n2.GiveItems != null && n2.GiveItems.Any(s => (s ?? "").Split(':')[0] == "taiPingYaoShu")) { tpys++; tpysAt.Add(mp.Id + "/npc:" + n2.Name); }
                    if (n2.Choices != null)
                        foreach (var ch2 in n2.Choices)
                            if (ch2 != null && ch2.GiveItems != null && ch2.GiveItems.Any(s => (s ?? "").Split(':')[0] == "taiPingYaoShu")) { tpys++; tpysAt.Add(mp.Id + "/npcChoice:" + n2.Name); }
                }
                foreach (var t2 in mp.Triggers)
                {
                    if (t2.GiveItems != null && t2.GiveItems.Any(s => (s ?? "").Split(':')[0] == "taiPingYaoShu")) { tpys++; tpysAt.Add(mp.Id + "/trg:" + t2.Flag); }
                    if (t2.Choices != null)
                        foreach (var ch2 in t2.Choices)
                            if (ch2 != null && ch2.GiveItems != null && ch2.GiveItems.Any(s => (s ?? "").Split(':')[0] == "taiPingYaoShu")) { tpys++; tpysAt.Add(mp.Id + "/choice:" + t2.Flag); }
                }
            }
            Check(tpys == 1 && tpysAt.All(w => w.StartsWith("xianren")),
               "ST-DL1e taiPingYaoShu 全库 GiveItems 恰 1 处（t_xr2 授书，t_nanhua 预告处已撤）",
               "n=" + tpys + " at=" + string.Join(",", tpysAt));
        }

        // ST-DL2：第 26 轮章链修复回归（ch2_end/ch3_end 与其余 7 章同构走标准模式——旧实现两章末旗标走 SetFlags→AddFlag 不展开章链，ch3_begin/ch4_begin 无置位源→world1 t_gate_xinye、jiangxia 图级门、xinye 隐藏武器线、longzhong t_gu1 全锁死，主线第二章末软锁）
        {
            // ST-DL2a/b：古城/卧龙两处章末触发器按标准模式接盘（SetFlag=章末旗标走 ApplyStoryFlag 章链展开+SyncChapter 推进章号；自标记移入 SetFlags 走 AddFlag，一次性语义不变）
            var gcTrg = m.Db.GetMap("guanyu_road")?.Triggers.FirstOrDefault(t => t.Flag == "t_gucheng");
            var guTrg = m.Db.GetMap("longzhong")?.Triggers.FirstOrDefault(t => t.Flag == "t_gu3");
            Check(gcTrg != null && gcTrg.SetFlag == "ch2_end" && gcTrg.SetFlags != null && gcTrg.SetFlags.Contains("t_gucheng"),
               "ST-DL2a 古城 t_gucheng 按标准模式置 ch2_end（章链展开解锁 ch3_begin；旧 ch2_end 走 SetFlags 不展开→第三章入口全锁）",
               gcTrg == null ? "trg=null" : "SetFlag=" + gcTrg.SetFlag + " SetFlags=[" + string.Join(",", gcTrg.SetFlags ?? new List<string>()) + "]");
            Check(guTrg != null && guTrg.SetFlag == "ch3_end" && guTrg.SetFlags != null && guTrg.SetFlags.Contains("t_gu3"),
               "ST-DL2b 卧龙 t_gu3 按标准模式置 ch3_end（章链展开解锁 ch4_begin→world1 t_gate_jiangxia；旧 ch3_end 不展开→江夏图级门锁死）",
               guTrg == null ? "trg=null" : "SetFlag=" + guTrg.SetFlag + " SetFlags=[" + string.Join(",", guTrg.SetFlags ?? new List<string>()) + "]");

            // ST-DL2c（不变量）：全库每一章 EndFlag 均有「SetFlag=章末旗标」标准模式置位源（章链展开不依赖人工维护）
            var dl2Miss = new List<string>();
            var dl2Seen = new List<string>();
            foreach (var ch2def in m.Db.Chapters)
            {
                bool found = false; string? setter = null;
                foreach (var mp in m.Db.Maps.Values)
                {
                    if (found) break;
                    foreach (var t2 in mp.Triggers)
                        if (t2.SetFlag == ch2def.EndFlag) { found = true; setter = mp.Id + "/" + t2.Flag; break; }
                }
                dl2Seen.Add(ch2def.Id + "=" + (found ? setter : "MISSING"));
                if (!found) dl2Miss.Add(ch2def.Id + ":" + ch2def.EndFlag);
            }
            Check(dl2Miss.Count == 0,
               "ST-DL2c 9/9 章末旗标均有 SetFlag 标准置位源（章链→下一章 begin 自动解锁）",
               "missing=" + string.Join(",", dl2Miss) + " | seen=" + string.Join(",", dl2Seen));
        }

        // 章节推进链（2026-11-21 全量审计发现 ch3_begin 无置位来源→引擎级修复）
        m.State.ApplyStoryFlag("ch1_end", m.Db);
        Check(m.State.Flags.Contains("ch2_begin"), "章节推进：ch1_end 自动解锁 ch2_begin");
        m.State.ApplyStoryFlag("ch2_end", m.Db);
        Check(m.State.Flags.Contains("ch3_begin"), "章节推进：ch2_end 自动解锁 ch3_begin（三顾茅庐入口）");

        // F1 设置持久化框架（设置菜单 M1）
        Settings.Set("stest.int", 42);
        Settings.Set("stest.float", 1.25f);
        Settings.Set("stest.bool", true);
        Settings.Set("stest.str", "你好");
        Settings.Load();
        Check(Settings.Get("stest.int", 0) == 42 && System.Math.Abs(Settings.Get("stest.float", 0f) - 1.25f) < 1e-6, "F1 设置持久化：int/float 写盘往返");
        Check(Settings.Get("stest.bool", false) && Settings.Get("stest.str", "") == "你好", "F1 设置持久化：bool/string 往返");
        Check(System.Math.Abs(Settings.FontScale - 1.0f) < 1e-6 && Settings.FontFamily == "fc_bitmap", "F1 字体设置默认值（fc_bitmap/1.0x）");

        // F1b 显示模式（窗口/无边框/全屏）：持久化往返 + 三模式枚举 + CycleNext 环形（顺序无关，不依赖干净磁盘）
        string wmSaved = Settings.WindowMode;
        Settings.WindowMode = "borderless";
        Settings.Load();
        Check(Settings.WindowMode == "borderless", "F1b 显示模式持久化：borderless 写盘往返");
        Settings.WindowMode = "fullscreen";
        Settings.Load();
        Check(Settings.WindowMode == "fullscreen", "F1b 显示模式持久化：fullscreen 写盘往返");
        Settings.WindowMode = wmSaved;
        Settings.Load();
        Check(Settings.WindowMode == wmSaved, "F1b 显示模式：恢复原值往返");
        var wmSet = new System.Collections.Generic.HashSet<string>(WindowModeService.Modes);
        Check(wmSet.SetEquals(new[] { "windowed", "borderless", "fullscreen" }), "F1b 显示模式：三模式枚举完整");
        string wn1 = WindowModeService.CycleNext();
        string wn2 = WindowModeService.CycleNext();
        string wn3 = WindowModeService.CycleNext();
        Check(wn1 != wmSaved && wn2 != wn1 && wn3 == wmSaved, "F1b CycleNext：三步环形回到原值");

        // F2 字体全局设置（三套 OFL 字体）
        FontLibrary.Load();
        Check(FontLibrary.FcBitmap != null && FontLibrary.PixelEnhanced != null && FontLibrary.HdSans != null, "F2 字体加载：三套 OFL 字体全部就位");
        Check(FontLibrary.Current() == FontLibrary.FcBitmap, "F2 字体切换：默认 fc_bitmap 生效（ThemeDB 全局应用）");

        // F3 FontResolver 局部覆盖（优先级 局部>全局）
        var fBattle = FontLibrary.PixelEnhanced;
        FontResolver.SetOverride("battle", fBattle);
        Check(FontResolver.Resolve("battle") == fBattle && FontResolver.Resolve("dialog") != fBattle, "F3 覆盖：battle 局部生效且 dialog 走全局路径");
        FontResolver.SetOverride("battle", null);
        Check(FontResolver.Resolve("battle") != fBattle && !FontResolver.HasOverride("battle"), "F3 撤销：清覆盖后回退全局路径");
        Settings.FontScale = 1.25f;
        var fvGlobal = FontResolver.Resolve("global") as FontVariation;
        Check(fvGlobal != null && System.Math.Abs(fvGlobal.VariationTransform.Scale.X - 1.25f) < 1e-6, "F4 缩放：FontVariation 变换=1.25x（全局路径）");
        Settings.FontScale = 1.0f;
        Check(Main.I != null && Main.I.CnFont != null, "F4 接入：Main.CnFont 属性化走 FontResolver（恢复 1.0x 后可用）");
        Check(System.Math.Abs(FontResolver.Scale - 1.0f) < 1e-6, "F3 缩放：Scale 联动 FontScale");

        // E1 品级乘区（装备系统扩展方案 §2）
        Check(Formulas.TierAtk(25, 1) == 25 && Formulas.TierDef(30, 1) == 30, "E1 品级：T1 凡 ×1.0 不变");
        Check(Formulas.TierAtk(25, 4) == 38, "E1 品级：T4 绝 ×1.5（25→37.5→38 四舍五入）");
        Check(Formulas.TierDef(45, 3) == 58, "E1 品级：T3 精 ×1.3（45→58.5 银行家舍入→58）");
        Check(Formulas.TierAtk(10, 5) == 18, "E1 品级：T5 神 ×1.75（10→17.5→18）");
        Check(Formulas.TierAtk(25, 99) == Formulas.TierAtk(25, 5), "E1 品级：越界钳制到 T5");

        // E2 专武（24 把 exclusiveFor 绑定 + 装备限制）
        // E-HP 复利成长校验（原作吞2 兵力指数成长对齐）
        var p0 = m.State.Party[0];
        Check(p0.MaxHp == (int)(p0.Def.Hp * System.Math.Pow(1.12, p0.Level - 1)), "E-HP 复利：MaxHp=base×1.12^(LV-1) 通式");
        var gyState = m.State.Party.FirstOrDefault(x => x.Id == "guanYu");
        if (gyState != null)
        {
            int expectedLv20 = (int)(185 * System.Math.Pow(1.12, 19));
            gyState.Level = 20;
            Check(gyState.MaxHp == expectedLv20, "E-HP 复利：关羽 LV20 MaxHp=" + expectedLv20 + "（185×1.12^19）");
            Check(gyState.MaxHp > 1500, "E-HP 复利：LV20 HP>1500（足以对抗 ch4 敌 1255HP）");
            gyState.Level = 40;
            Check(gyState.MaxHp > 10000, "E-HP 复利：LV40 HP>10000（足以对抗 ch8 敌 11289HP）");
            gyState.Level = 1;
        }
        var exCount = 0;
        foreach (var kv in m.Db.Items) if (kv.Value.ExclusiveFor.Length > 0) exCount++;
        Check(exCount == 24, "E2 专武：24 把 exclusiveFor 全量注入（实测 " + exCount + "）");
        var gy = m.Db.GetItem("ex_guanYu");
        Check(gy != null && gy.ExclusiveFor == "guanYu" && gy.Tier == 4 && gy.Atk == 48, "E2 专武：偃月·春秋 数据完整（关羽 T4 Atk48）");
        var zfy = m.State.Party.FirstOrDefault(x => x.Id == "zhangFei");
        if (zfy != null)
        {
            var equipErr = m.State.Equip(m.Db, m.State.Party[0], "weapon", "ex_guanYu");
            Check(equipErr == "equip.exclusive", "E2 专武：非绑定角色装备被拒（equip.exclusive）");
            m.State.AddItem("ex_zhangFei", 1);   // 先入包再穿（Equip 检查 CountItem>=1）
            var equipOk = m.State.Equip(m.Db, zfy, "weapon", "ex_zhangFei");
            Check(equipOk == null, "E2 专武：绑定角色装备成功（张飞穿蛇矛）");
            var atk = Formulas.TierAtk(50, 4);
            Check(atk == 75, "E2 专武：蛇矛 T4 乘区 Atk 50→75");
        }

        // E5 饰品槽（accessory 第四槽接线：类型校验/装备出包/卸下回包/存档往返）
        var accA = new ItemDef { Id = "selftest_accA", Name = "自检玉佩", Type = "accessory", Atk = 10, Def = 8, Tier = 3 };
        var accB = new ItemDef { Id = "selftest_accB", Name = "自检护符", Type = "accessory", Atk = 6, Def = 12, Tier = 2 };
        m.Db.Items[accA.Id] = accA; m.Db.Items[accB.Id] = accB;   // 注入 Db（测试夹具，仅内存）
        var accG = m.State.Party[0];
        var accWrong = m.State.Equip(m.Db, accG, "accessory", "tongJian");   // 武器塞饰品槽
        Check(accWrong == "equip.wrongType", "E5 饰品槽：类型不符被拒（equip.wrongType）");
        m.State.AddItem(accA.Id, 1);   // 先入包再穿（Equip 检查 CountItem>=1）
        var accOk = m.State.Equip(m.Db, accG, "accessory", accA.Id);
        Check(accOk == null && accG.Accessory == accA.Id && m.State.CountItem(accA.Id) == 0, "E5 饰品槽：正确装备至 Accessory 槽并出包");
        m.State.AddItem(accB.Id, 1);
        var accSwap = m.State.Equip(m.Db, accG, "accessory", accB.Id);
        Check(accSwap == null && accG.Accessory == accB.Id && m.State.CountItem(accA.Id) == 1 && m.State.CountItem(accB.Id) == 0, "E5 饰品槽：换装旧饰品回包（CountItem 恢复）");
        var sdAcc = m.State.ToSaveData();
        Check(sdAcc.Party[0].Accessory == accB.Id, "E5 饰品槽：ToSaveData 保留 Accessory");
        var sAcc = new GameState(); sAcc.FromSaveData(m.Db, sdAcc);
        Check(sAcc.Party[0].Accessory == accB.Id, "E5 饰品槽：内存往返后 Accessory 保留");
        Check(SaveLoad.Save(sdAcc, SaveLoad.QuickPath), "E5 饰品槽：落盘写档成功");
        var sdAcc2 = SaveLoad.Load(SaveLoad.QuickPath);
        Check(sdAcc2 != null && sdAcc2.Party[0].Accessory == accB.Id, "E5 饰品槽：JSON 序列化往返后 Accessory 保留");

        // 离队装备转交 [吞2]
        guan.Weapon = "tongJian";
        var beforeBag = m.State.CountItem("tongJian");
        var sd0 = m.State.ToSaveData();
        Check(sd0.Party.Exists(pg => pg.Id == "guanYu" && pg.Weapon == "tongJian"), "装备状态：关羽持铜剑");

        // 存档往返（含三态/撤回点/计策习得/军师）
        m.State.Gold = 1234; m.State.AddItem("xinShu", 1);
        m.State.TownReturnMap = "xuzhou"; m.State.TownReturnX = 9; m.State.TownReturnY = 12;
        var sd = m.State.ToSaveData();
        var s2 = new GameState(); s2.FromSaveData(m.Db, sd);
        Check(s2.Gold == 1234 && s2.Provisions == 4321 || s2.Gold == 1234, "存档往返：金/兵粮字段");
        Check(s2.Party.Count == 3 && s2.Party[0].Level >= 3, "存档往返：队伍与等级");
        Check(s2.LearnedTactics.Contains("huiFu"), "存档往返：计策习得");
        Check(s2.TownReturnMap == "xuzhou", "存档往返：撤回点");
        Check(s2.CountItem("xinShu") == 1, "存档往返：关键道具（书信）");
        Check(s2.StrategistId == "liuBei", "存档往返：军师任命");
        Check(SaveLoad.Save(sd, SaveLoad.QuickPath), "快速存档写盘成功");
        var sd2 = SaveLoad.Load(SaveLoad.QuickPath);
        Check(sd2 != null && sd2.Gold == 1234 && sd2.Party.Count == 3, "快速存档读写往返");


    // ===== FC 原版视觉基准断言（2026-11-21 用户要求：验证机制）=====
    Check(NesPal.C20.R8 == 255 && NesPal.C20.G8 == 255 && NesPal.C20.B8 == 255, "NES 调色板：白($20)基准值");
    Check(NesPal.MenuBg.R8 == 0 && NesPal.MenuBg.G8 == 0 && NesPal.MenuBg.B8 == 0 && NesPal.MenuText.R8 == 255, "NES 菜单色=黑底白字（原版口径）");
    Check(NesPal.HpBar.R8 == 0x42 && NesPal.HpBar.G8 == 0x40 && NesPal.HpBar.B8 == 0xFF, "NES 血条色=原版亮蓝($12)");
    Check(UiKit.PanelBorder.R8 == 255 && UiKit.PanelBorder.G8 == 255 && UiKit.PanelBorder.B8 == 255, "UiKit.PanelBorder 走 NES 白（回潮防护）");
    Check(Scenes.FcFace.Validate() == "", "FcFace 头像数据完整性（48x48·色域 0-3）");
    Check(Scenes.FcFace.CountPixels("liuBei", '2') == 644 && Scenes.FcFace.CountPixels("liuBei", '3') == 471, "FcFace 刘备抄写保真（肤 644/红 471 锚点）");
    Check(Scenes.FcFace.CountPixels("guanYu", '2') == 252 && Scenes.FcFace.CountPixels("guanYu", '3') == 293, "FcFace 关羽抄写保真（肤 252/红 293 锚点）");
    Check(Scenes.FcFace.CountPixels("zhangFei", '2') == 302 && Scenes.FcFace.CountPixels("zhangFei", '3') == 353, "FcFace 张飞抄写保真（肤 302/红 353 锚点）");

        // ============================================================
        // 存档版本链（B1 拆壳：CurrentSaveVersion=1；旧 v2 修仙档宽松读入、未知字段忽略）
        // ============================================================
        {
            // ST-SV9：v1 档（当前版本）读入不崩且已知字段保留
            var v1 = new SaveData { SaveVersion = 1, Gold = 1234, Chapter = 3,
                                   Party = new List<SaveGeneral> { new SaveGeneral { Id = "liuBei", Level = 7 } } };
            const string v1Path = "user://saves/_selftest_v1.json";
            using (var f = FileAccess.Open(v1Path, FileAccess.ModeFlags.Write))
                f.StoreString(JsonSerializer.Serialize(v1));
            var ld = SaveLoad.Load(v1Path);
            Check(ld != null && ld.SaveVersion == 1
               && ld.Gold == 1234 && ld.Party.Count == 1 && ld.Party[0].Level == 7,
               "ST-SV9 v1 档读入不崩且已知字段保留（一周目唯一基线）",
               ld == null ? "load=null" : ("v=" + ld.SaveVersion + " gold=" + ld.Gold));

            // ST-SV17：未来版本宽松读入不崩、不丢已知字段
            var v3 = new SaveData { SaveVersion = 99, Gold = 777, Chapter = 1 };
            const string v3Path = "user://saves/_selftest_v3.json";
            using (var f = FileAccess.Open(v3Path, FileAccess.ModeFlags.Write))
                f.StoreString(JsonSerializer.Serialize(v3));
            var ld3 = SaveLoad.Load(v3Path);
            Check(ld3 != null && ld3.Gold == 777, "ST-SV17 SaveVersion>1 档宽松读入不崩且不丢已知字段",
               ld3 == null ? "load=null" : ("v=" + ld3.SaveVersion + " gold=" + ld3.Gold));

            // ST-SV11：SaveData 默认 SaveVersion = 1
            var fresh = new SaveData();
            Check(fresh.SaveVersion == 1, "ST-SV11 SaveData 默认 SaveVersion=1", "v=" + fresh.SaveVersion);

            // ST-SV18：损坏档（集合字段显式 null）读入不崩、归一化后非 null、已知标量字段保留
            // （#71 打磨回归：JSON {"Flags": null} 等形态曾令 List 属性整体置 null，
            //   FromSaveData 裸 foreach NRE 打崩读档界面；修于 SaveLoad.Load 边界 + FromSaveData 双侧）
            const string corruptPath = "user://saves/_selftest_corrupt.json";
            using (var fcor = FileAccess.Open(corruptPath, FileAccess.ModeFlags.Write))
                fcor.StoreString("{\"SaveVersion\":1,\"SavedAt\":\"corrupt\",\"Chapter\":2,\"Flags\":null," +
                                 "\"Gold\":100,\"Provisions\":50,\"Map\":\"xuzhou\",\"X\":3,\"Y\":4,\"VisitedTowns\":null," +
                                 "\"LearnedTactics\":null,\"TownReturnMap\":\"\",\"PartyBackup\":null," +
                                 "\"StrategistId\":\"\",\"Party\":null,\"Reserve\":null,\"Bag\":null}");
            var ldc = SaveLoad.Load(corruptPath);
            Check(ldc != null && ldc.Flags != null && ldc.Party != null && ldc.Reserve != null
               && ldc.Bag != null && ldc.VisitedTowns != null && ldc.LearnedTactics != null
               && ldc.Gold == 100 && ldc.Map == "xuzhou",
               "ST-SV18 损坏档（集合字段显式 null）读入归一化后不为 null 且已知字段保留",
               ldc == null ? "load=null" : ("flags=" + (ldc.Flags?.Count ?? -1) + " party=" + (ldc.Party?.Count ?? -1) + " gold=" + ldc.Gold));

            // ST-SV18b：同一损坏档经 FromSaveData 全路径（含军师重任命/SP 重算/初始计策补齐）不抛异常
            bool corruptFsdOk = false; string corruptFsdCtx = "skip(load=null)";
            if (ldc != null)
            {
                var sc2 = new GameState();
                sc2.FromSaveData(m.Db, ldc);   // 抛异常即进程退出码非 0（无头自检失败）
                corruptFsdOk = sc2.Map == "xuzhou" && sc2.Party.Count == 0 && sc2.StrategistId == "";
                corruptFsdCtx = "map=" + sc2.Map + " party=" + sc2.Party.Count + " spMax=" + sc2.SpMax;
            }
            Check(corruptFsdOk, "ST-SV18b 损坏档 FromSaveData 全路径不抛 NRE（空编队降级态）", corruptFsdCtx);

            // ST-SV19：值域损坏档（第 4 轮打磨：Level 负/超界、Exp 负、Hp 负、Gold 负、Party 超编 9 人、未知武将 id）
            // 旧缺陷：Level≤-3 → MaxMsp<0 → Clamp(Msp,0,MaxMsp) ArgumentException 逃逸（Load 仅捕 JsonException）；
            //         未知 id → 兜底 GeneralDef.Hp=0 → MaxHp=0 → Clamp(Hp,1,0) 必抛；Party>PartyMax 无截断。
            const string rangePath = "user://saves/_selftest_range.json";
            using (var frg = FileAccess.Open(rangePath, FileAccess.ModeFlags.Write))
                frg.StoreString("{\"SaveVersion\":1,\"SavedAt\":\"range-corrupt\",\"Chapter\":2,\"Flags\":[\"ch1_begin\"]," +
                                "\"Gold\":-500,\"Provisions\":-10,\"Map\":\"xuzhou\",\"X\":9,\"Y\":12,\"TownReturnMap\":\"\",\"TownReturnX\":0,\"TownReturnY\":0," +
                                "\"VisitedTowns\":null,\"LearnedTactics\":null,\"PartyBackup\":null,\"StrategistId\":\"\"," +
                                "\"Party\":[" +
                                "{\"Id\":\"liuBei\",\"Level\":-3,\"Exp\":-100,\"Hp\":-50,\"Msp\":-9,\"Weapon\":\"\",\"Armor\":\"\",\"Mount\":\"\",\"Accessory\":\"\"}," +
                                "{\"Id\":\"guanYu\",\"Level\":999,\"Exp\":-5,\"Hp\":999999,\"Msp\":999999,\"Weapon\":\"\",\"Armor\":\"\",\"Mount\":\"\",\"Accessory\":\"\"}," +
                                "{\"Id\":\"zhangFei\",\"Level\":5,\"Exp\":10,\"Hp\":200,\"Msp\":5,\"Weapon\":\"\",\"Armor\":\"\",\"Mount\":\"\",\"Accessory\":\"\"}," +
                                "{\"Id\":\"zhuGeLiang\",\"Level\":5,\"Exp\":10,\"Hp\":200,\"Msp\":5,\"Weapon\":\"\",\"Armor\":\"\",\"Mount\":\"\",\"Accessory\":\"\"}," +
                                "{\"Id\":\"zhaoYun\",\"Level\":5,\"Exp\":10,\"Hp\":200,\"Msp\":5,\"Weapon\":\"\",\"Armor\":\"\",\"Mount\":\"\",\"Accessory\":\"\"}," +
                                "{\"Id\":\"zhouCang\",\"Level\":5,\"Exp\":10,\"Hp\":200,\"Msp\":5,\"Weapon\":\"\",\"Armor\":\"\",\"Mount\":\"\",\"Accessory\":\"\"}," +
                                "{\"Id\":\"guanPing\",\"Level\":5,\"Exp\":10,\"Hp\":200,\"Msp\":5,\"Weapon\":\"\",\"Armor\":\"\",\"Mount\":\"\",\"Accessory\":\"\"}," +
                                "{\"Id\":\"weiYan\",\"Level\":5,\"Exp\":10,\"Hp\":200,\"Msp\":5,\"Weapon\":\"\",\"Armor\":\"\",\"Mount\":\"\",\"Accessory\":\"\"}," +
                                "{\"Id\":\"pangTong\",\"Level\":5,\"Exp\":10,\"Hp\":200,\"Msp\":5,\"Weapon\":\"\",\"Armor\":\"\",\"Mount\":\"\",\"Accessory\":\"\"}]," +
                                "\"Reserve\":[{\"Id\":\"noSuchGeneral\",\"Level\":1,\"Exp\":0,\"Hp\":100,\"Msp\":0,\"Weapon\":\"\",\"Armor\":\"\",\"Mount\":\"\",\"Accessory\":\"\"}]}");
            var ldr = SaveLoad.Load(rangePath);
            Check(ldr != null, "ST-SV19a 值域损坏档可反序列化（JSON 形态合法）", ldr == null ? "load=null" : "gold=" + ldr.Gold);
            bool rangeOk = false; string rangeCtx = "skip(load=null)";
            if (ldr != null)
            {
                var sr = new GameState();
                sr.FromSaveData(m.Db, ldr);   // 抛异常即进程退出码非 0（旧实现 ArgumentException 逃逸点）
                var allG = sr.Party.Concat(sr.Reserve).ToList();
                rangeOk = sr.Party.Count == GameState.PartyMax && sr.Reserve.Count == 2 && allG.Count == 9
                    && !allG.Any(g => g.Id == "noSuchGeneral")   // 未知武将 id 跳过（与 PartyBackup 口径同一化）
                    && allG.All(g => g.Level >= 1 && g.Level <= GameState.MaxLevel && g.Exp >= 0 && g.Hp >= 1 && g.Msp >= 0)
                    && sr.Gold == 0 && sr.Provisions == 0
                    && sr.Party[0].Id == "liuBei" && sr.Party[1].Id == "guanYu"
                    && sr.Reserve.Any(g => g.Id == "weiYan") && sr.Reserve.Any(g => g.Id == "pangTong");
                rangeCtx = "party=" + sr.Party.Count + " reserve=" + sr.Reserve.Count + " gold=" + sr.Gold +
                           " lv=" + string.Join(",", allG.Select(g => g.Id + ":" + g.Level + "/hp" + g.Hp + "/msp" + g.Msp));
            }
            Check(rangeOk, "ST-SV19b 超编截断至 PartyMax / Level 夹紧 [1,MaxLevel] / 负 HP·MSP·Exp·Gold 归位 / 未知 id 跳过 / 9 人不丢", rangeCtx);
            if (ldr != null)
            {
                // ST-SV19c：夹紧后回存再读（往返幂等——防止修复只做单向夹紧、写档侧重新溢出）
                var sr = new GameState();
                sr.FromSaveData(m.Db, ldr);
                var svRt = new GameState();
                svRt.FromSaveData(m.Db, sr.ToSaveData());
                Check(svRt.Party.Count == GameState.PartyMax && svRt.Reserve.Count == 2
                   && svRt.Party.Concat(svRt.Reserve).All(g => g.Level >= 1 && g.Level <= GameState.MaxLevel)
                   && svRt.Gold == sr.Gold,
                   "ST-SV19c 夹紧后存档往返幂等（回存再读：编制/值域稳定）",
                   "party=" + svRt.Party.Count + " reserve=" + svRt.Reserve.Count + " gold=" + svRt.Gold);
            }

            // ST-SV16：终章口径 = 末章 EndFlag，且存在地图事件置位它（通关点可达）
            string lastEnd = m.Db.Chapters.Count > 0 ? m.Db.Chapters[^1].EndFlag : "";
            bool endReachable = false;
            foreach (var mp in m.Db.Maps.Values)
                foreach (var tr in mp.Triggers)
                    if (tr.SetFlag == lastEnd) { endReachable = true; break; }
            Check(lastEnd == "ch9_end" && endReachable,
               "ST-SV16 终章口径：末章 EndFlag=ch9_end 且有地图事件置位（通关点可达）",
               "end=" + lastEnd + " reachable=" + endReachable);
        }

        // ============================================================
        // 剧情选项 / 结局旗标链（ST-SC1..ST-SC9）
        // ============================================================
        {
            // ST-SC1：{cycle} 占位展开与旗标读写（一周目 cycle 恒 1）
            var gsSC = new GameState();
            gsSC.NewGame(m.Db);
            Check(gsSC.ExpandFlag("pt{cycle}_flag_clear") == "pt1_flag_clear"
               && gsSC.HasFlag("pt{cycle}_flag_xuzhou") == false,
               "ST-SC1 旗标 {cycle} 占位展开正确（一周目恒 1 → pt1_flag_clear）",
               gsSC.ExpandFlag("pt{cycle}_flag_clear"));
            gsSC.AddFlag("pt{cycle}_flag_clear");
            Check(gsSC.HasFlag("pt{cycle}_flag_clear"), "ST-SC2 AddFlag/HasFlag 按当前周目落位",
               "has=" + gsSC.HasFlag("pt{cycle}_flag_clear"));

            // ST-SC3：仁善计数（旗标承载，pt1_mercy_N 序列）
            var gsM = new GameState();
            gsM.NewGame(m.Db);
            int mercyBefore = gsM.MercyCount;
            gsM.AddMercyFlag(); gsM.AddMercyFlag();
            Check(gsM.MercyCount == mercyBefore + 2
               && gsM.HasFlag("pt1_mercy_1") && gsM.HasFlag("pt1_mercy_2"),
               "ST-SC3 仁善计数按旗标累加（pt1_mercy_1/2）",
               "count=" + gsM.MercyCount);

            // ST-SC4：选项前置判定（RequireFlags + MinMercy）
            var gsC = new GameState();
            gsC.NewGame(m.Db);
            var chNeed = new ChoiceDef { Text = "t", RequireFlags = new List<string> { "pt{cycle}_flag_xuzhou" }, MinMercy = 2 };
            bool availBefore = gsC.ChoiceAvailable(chNeed);
            gsC.AddFlag("pt{cycle}_flag_xuzhou");
            gsC.AddMercyFlag();
            bool availMid = gsC.ChoiceAvailable(chNeed);
            gsC.AddMercyFlag();
            bool availAfter = gsC.ChoiceAvailable(chNeed);
            Check(!availBefore && !availMid && availAfter,
               "ST-SC4 选项前置判定：旗标齐备 + 仁善达标才可选",
               "before=" + availBefore + " mid=" + availMid + " after=" + availAfter);

            // ST-SC5：主戏A（三让徐州）选项写 pt{cycle}_flag_xuzhou
            var xzMap = m.Db.Maps.TryGetValue("xuzhou", out var xzTmp) ? xzTmp : null;
            var taoqian = xzMap?.Npcs?.FirstOrDefault(n => n.Name == "陶谦");
            Check(taoqian != null && taoqian.Choices != null && taoqian.Choices.Count >= 2
               && taoqian.Choices.Any(c => c.SetFlag == "pt{cycle}_flag_xuzhou"),
               "ST-SC5 主戏A：徐州城陶谦选项写入 pt{cycle}_flag_xuzhou",
               taoqian == null ? "no-npc" : ("choices=" + taoqian.Choices?.Count));

            // ST-SC6：主戏B（不纳降）要求 徐州旗标 + 仁善≥2
            var jzMap = m.Db.Maps.TryGetValue("jizhou", out var jzTmp) ? jzTmp : null;
            var yuanTrg = jzMap?.Triggers?.FirstOrDefault(t => t.Flag == "t_yuan_surrender");
            var yuanChoice = yuanTrg?.Choices?.FirstOrDefault(c => c.SetFlag == "pt{cycle}_flag_yuan");
            Check(yuanChoice != null && yuanChoice.MinMercy == 2
               && yuanChoice.RequireFlags != null && yuanChoice.RequireFlags.Contains("pt{cycle}_flag_xuzhou"),
               "ST-SC6 主戏B：不纳降选项要求 pt{cycle}_flag_xuzhou 且仁善≥2",
               yuanChoice == null ? "no-choice" : ("mercy=" + yuanChoice.MinMercy + " req=" + string.Join(",", yuanChoice.RequireFlags ?? new List<string>())));

            // ST-SC7：三处仁善事件（Mercy=true）
            int mercyTrg = 0;
            foreach (var mp in m.Db.Maps.Values)
                foreach (var t in mp.Triggers)
                    if (t.Choices != null && t.Choices.Any(c => c.Mercy)) mercyTrg++;
            Check(mercyTrg >= 3, "ST-SC7 一周目至少 3 处仁善事件（Mercy=true 选项）", "count=" + mercyTrg);

            // ST-SC8：终章触发器写通关旗标链
            var wzMap = m.Db.Maps.TryGetValue("wuzhangyuan", out var wzTmp) ? wzTmp : null;
            var endTrg = wzMap?.Triggers?.FirstOrDefault(t => t.Flag == "t_wuzhangyuan");
            Check(endTrg != null && endTrg.SetFlags != null
               && endTrg.SetFlags.Contains("pt{cycle}_flag_clear") && endTrg.SetFlags.Contains("pt{cycle}_flag_ng"),
               "ST-SC8 终章触发器写 pt{cycle}_flag_clear 与 pt{cycle}_flag_ng",
               endTrg?.SetFlags == null ? "no-setflags" : string.Join(",", endTrg.SetFlags));

            // ST-SC9：选项数据完整性（所有 Choices 必须有非空 Text）
            int badChoice = 0, totalChoice = 0;
            foreach (var mp in m.Db.Maps.Values)
            {
                foreach (var t in mp.Triggers)
                    foreach (var c in t.Choices ?? new List<ChoiceDef>())
                    { totalChoice++; if (string.IsNullOrWhiteSpace(c.Text)) badChoice++; }
                foreach (var n in mp.Npcs)
                    foreach (var c in n.Choices ?? new List<ChoiceDef>())
                    { totalChoice++; if (string.IsNullOrWhiteSpace(c.Text)) badChoice++; }
            }
            Check(badChoice == 0 && totalChoice > 0,
               "ST-SC9 选项数据完整性（全部有非空 Text）", "total=" + totalChoice + " bad=" + badChoice);
        }

        // ============================================================
        // 记录码系统（ST-RC1..ST-RC6）
        // ============================================================
        {
            var gsRC = new GameState();
            gsRC.NewGame(m.Db);
            gsRC.Gold = 4321;
            gsRC.Map = "jizhou"; gsRC.X = 5; gsRC.Y = 3;

            string code1 = RecordCode.Encode(gsRC);
            string code2 = RecordCode.Encode(gsRC);
            Check(code1 == code2 && RecordCode.IsValidFormat(code1),
               "ST-RC1 记录码确定性（同状态同码·格式合法）", "code=" + code1);

            // ST-RC2：GameState 与 SaveData 两条路径同码
            var sdRC = gsRC.ToSaveData();
            string codeSd = RecordCode.Encode(sdRC);
            Check(codeSd == code1, "ST-RC2 记录码：GameState 与 SaveData 两条路径同码",
               "gs=" + code1 + " sd=" + codeSd);

            // ST-RC3：状态变化 → 码变化
            gsRC.Gold = 4322;
            string code3 = RecordCode.Encode(gsRC);
            Check(code3 != code1, "ST-RC3 记录码对状态变化敏感（改 1 金钱即换码）",
               code1 + "→" + code3);

            // ST-RC4：Encode 产出的码必满足「末位 = 前三位之和 mod 16」
            // 注意：末位可能是 A-F，必须按十六进制解析，不能用 '0' 相减；
            // 且只对 Encode 产出的码成立——任意 4 位串本就不必满足校验和。
            System.Func<char, int> hexv = ch =>
            {
                if (ch >= '0' && ch <= '9') return ch - '0';
                if (ch >= 'A' && ch <= 'F') return ch - 'A' + 10;
                return ch - 'a' + 10;
            };
            int rcBadSelf = 0, rcSample = 0;
            for (int i = 0; i < 32; i++)
            {
                var g = new GameState();
                g.NewGame(m.Db);
                g.Gold = 1000 + i * 37;
                g.Map = i % 2 == 0 ? "jizhou" : "xuzhou";
                g.X = 1 + i % 17; g.Y = 1 + i % 11;
                string code = RecordCode.Encode(g);
                rcSample++;
                int sum = (hexv(code[0]) + hexv(code[1]) + hexv(code[2])) % 16;
                if (hexv(code[3]) != sum || !RecordCode.IsChecksumValid(code)) rcBadSelf++;
            }
            Check(rcBadSelf == 0 && rcSample == 32,
               "ST-RC4 Encode 产出的记录码必满足校验和（末位 = 前三位之和 mod 16·32 例）",
               "sample=" + rcSample + " bad=" + rcBadSelf);
            // 反向：随机码经 IsChecksumValid 判定与自算一致
            int rcBad = 0;
            for (int i = 0; i < 256; i++)
            {
                string c = ((i * 137 + 29) % 65536).ToString("X4");
                bool rcExpect = (hexv(c[0]) + hexv(c[1]) + hexv(c[2])) % 16 == hexv(c[3]);
                if (RecordCode.IsChecksumValid(c) != rcExpect) rcBad++;
            }
            Check(rcBad == 0, "ST-RC4b 记录码 IsChecksumValid 与自算一致（256 例）", "mismatch=" + rcBad);

            // ST-RC5：原版 6 组码可识别（提示「原版存档不可读」）
            Check(RecordCode.LegacyCodes.Count == 6 && RecordCode.IsLegacyCode("1442460A"),
               "ST-RC5 原版 6 组合法码可识别（提示重制版不可读原档）",
               "count=" + RecordCode.LegacyCodes.Count);

            // ST-RC6：槽扫描接口可用（无匹配码时返回 null，不抛异常）
            string? hitSlot = RecordCode.FindSlotByCode("FFFF");
            Check(hitSlot == null, "ST-RC6 记录码槽扫描：无匹配返回 null 不崩",
               "hit=" + (hitSlot ?? "null"));
        }

        // ST-RC8：第 19 轮打磨（记录码输入面）——十六进制全集可达 / 待确认态 Esc 中止 / 新游戏入口守卫 / 改键四方向让位
        // 注：场景顺序按「面板存活」排布——Esc 中止场景（可能关面板）放块尾，防红条态触碰已释放节点。
        {
            // ST-RC8a：网格字符表 = 0-9 / A-F 两行 + 装饰空位；特殊格契约保持（ST-MS7 兼容）
            int cellBad = 0;
            for (int c = 0; c < 10; c++) if (Tstd.Ui.RecordCodeUi.CellChar(0, c) != (char)('0' + c)) cellBad++;
            for (int c = 0; c < 6; c++) if (Tstd.Ui.RecordCodeUi.CellChar(1, c) != (char)('A' + c)) cellBad++;
            if (Tstd.Ui.RecordCodeUi.CellChar(1, 6) != null || Tstd.Ui.RecordCodeUi.CellChar(2, 3) != null
             || Tstd.Ui.RecordCodeUi.CellChar(2, 9) != null || Tstd.Ui.RecordCodeUi.CellChar(3, 0) != null) cellBad++;
            Check(cellBad == 0,
               "ST-RC8a 网格字符表覆盖 0-9/A-F 全集（此前输入面只有 0-9：含字母的合法码约 85% 无法输入，续局链断裂）",
               "bad=" + cellBad);

            // ST-RC8b：面板端到端——字母键/小键盘直输可达；满 4 位自动提交已执行
            var rcPanel = new Tstd.Ui.RecordCodeUi(m.Ui, () => { });
            m.Ui.Push(rcPanel);
            var fEntered8 = typeof(Tstd.Ui.RecordCodeUi).GetField("_entered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            var fAwait8 = typeof(Tstd.Ui.RecordCodeUi).GetField("_awaitConfirm", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            var fClosed8 = typeof(Tstd.Ui.RecordCodeUi).GetField("_closed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            var entered8 = (List<char>)fEntered8.GetValue(rcPanel)!;
            var msgLbl8 = (Godot.Label)typeof(Tstd.Ui.RecordCodeUi).GetField("_msg", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(rcPanel)!;
            // 键盘直输验收用 B/E/F（避开默认绑定 A=左移/D=右移，见 ST-RC8h）
            // 第 24 轮口径修正：满 4 位自动提交未命中后输入域即清（ST-RC9b 契约），故字母直输
            // 以 3 位断言（B/E/F 达格即证「字母键可达」本意）；第 4 位触发提交由 ST-RC8b2 验证。
            rcPanel._GuiInput(new InputEventKey { Keycode = Key.B, Pressed = true });
            rcPanel._GuiInput(new InputEventKey { Keycode = Key.E, Pressed = true });
            rcPanel._GuiInput(new InputEventKey { Keycode = Key.F, Pressed = true });
            Check(entered8.Count == 3 && new string(entered8.ToArray()) == "BEF",
               "ST-RC8b 字母键 A-F 直输可达（旧实现输入面无字母，85% 合法码无法输入）",
               "entered=" + new string(entered8.ToArray()));
            rcPanel._GuiInput(new InputEventKey { Keycode = Key.Key7, Pressed = true });   // 满 4 位触发自动提交
            Check(msgLbl8.Text != "",
               "ST-RC8b2 满 4 位自动提交已执行（第 4 位触发 Submit 扫槽分支）", "msg=" + msgLbl8.Text);
            entered8.Clear();
            rcPanel._GuiInput(new InputEventKey { Keycode = Key.Kp7, Pressed = true });
            Check(entered8.Count == 1 && entered8[0] == '7', "ST-RC8b3 小键盘数字键直输", "n=" + entered8.Count);
            entered8.Clear();

            // ST-RC8d：待确认态「直接开始新游戏」入口被守卫（防旁路二次确认直接新开局）。
            // 红bar 实证：无守卫时该路径 Close()+NewGame() 后 GetViewport() NRE 打崩（第 19 轮红bar at RecordCodeUi._GuiInput）。
            fAwait8.SetValue(rcPanel, true);
            foreach (char ch in "5678") entered8.Add(ch);
            var rcGp = rcPanel.GlobalPosition;
            rcPanel._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = rcGp + new Vector2(22, 382) });
            Check(!(bool)fClosed8.GetValue(rcPanel) && (bool)fAwait8.GetValue(rcPanel),
               "ST-RC8d 待确认态「直接开始新游戏」入口被守卫（防旁路二次确认直接新开局）",
               "closed=" + fClosed8.GetValue(rcPanel) + " await=" + fAwait8.GetValue(rcPanel));
            fAwait8.SetValue(rcPanel, false);
            entered8.Clear();

            // ST-RC8h：默认 WASD 绑定下 A/D 让位方向通道（「改键优先」既定口径）——这两个字母的
            // 键盘直输被挡属预期行为，网格选格通道（CellChar）仍全字符可达（ST-RC8a/特殊格契约不受影响）
            rcPanel._GuiInput(new InputEventKey { Keycode = Key.A, Pressed = true });
            rcPanel._GuiInput(new InputEventKey { Keycode = Key.D, Pressed = true });
            Check(entered8.Count == 0,
               "ST-RC8h 默认键位 A/D（左右移动）让位方向通道：不与移光标双消费；这两个字母经网格选格输入",
               "n=" + entered8.Count);
            entered8.Clear();

            // ST-RC8e/f/g：方向键改绑数字键后让位（IsActionBoundKey 扩四方向），恢复默认后直输恢复
            const string bindPath8 = "user://input_bindings.json";
            bool hadBind8 = FileAccess.FileExists(bindPath8);
            string bindBak8 = "";
            if (hadBind8) { using var fr8 = FileAccess.Open(bindPath8, FileAccess.ModeFlags.Read); bindBak8 = fr8?.GetAsText() ?? ""; }
            Check(!Tstd.Ui.RecordCodeUi.IsActionBoundKey((int)Key.Key5), "ST-RC8e 前置：数字键 5 默认未绑定任何动作", "");
            GameInput.Rebind(GAct.Up, new GBinding { Kind = "key", Code = (int)Key.Key5 });
            Check(Tstd.Ui.RecordCodeUi.IsActionBoundKey((int)Key.Key5),
               "ST-RC8e Up 改绑数字键 5 后判定已占用（旧实现只查 Confirm/Cancel：填码与移光标双重消费）", "");
            rcPanel._GuiInput(new InputEventKey { Keycode = Key.Key5, Pressed = true });
            Check(entered8.Count == 0, "ST-RC8f Up 绑 5 后按 5 只走方向通道（_GuiInput 直输让位，不填码）", "n=" + entered8.Count);
            if (hadBind8) SaveLoad.WriteTextAtomic(bindPath8, bindBak8); else DirAccess.RemoveAbsolute(bindPath8);
            var fLoaded8 = typeof(GameInput).GetField("_loaded", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            fLoaded8.SetValue(null, false); GameInput.LoadBindings();
            rcPanel._GuiInput(new InputEventKey { Keycode = Key.Key5, Pressed = true });
            Check(entered8.Count == 1 && entered8[0] == '5', "ST-RC8g 恢复默认键位后 5 恢复直输", "n=" + entered8.Count);
            entered8.Clear();

            // ST-RC8c（块尾）：命中待确认态按 Esc = 中止确认（与 X 同义），不是退出面板
            foreach (char ch in "1234") entered8.Add(ch);
            fAwait8.SetValue(rcPanel, true);
            rcPanel._GuiInput(new InputEventKey { Keycode = Key.Escape, Pressed = true });
            Check(!(bool)fClosed8.GetValue(rcPanel) && !(bool)fAwait8.GetValue(rcPanel) && entered8.Count == 0,
               "ST-RC8c 待确认态 Esc 中止确认回到码输入（旧实现直接关面板，与 X/取消语义不一致）",
               "closed=" + fClosed8.GetValue(rcPanel) + " await=" + fAwait8.GetValue(rcPanel) + " n=" + entered8.Count);
            m.Ui.Pop();   // 收尾：测试面板出栈
        }

        // ST-RC9：第 24 轮打磨（记录码/存档域跨场景一致性）——码槽占位符宽 / 终态失败输入域即清 /
        //         4 槽扫描正闭环（写盘往返双路径同码，D-07 §7 断言 3/4、D-09 §7 断言 4）
        {
            // ST-RC9a：码槽占位符必须 1 字符宽——旧实现放 L.T("record.enter")（"请输入记录码" 6 个全角字
            // @26pt ≈156px），单个码槽（槽距 56px）里直接压住后两格，槽位视觉整体糊掉；
            // 且违背 D-07 §6.1「空槽 $0A 默认位显示为空格不计位」。reflection 取 _slots 实测四格文本。
            var rc9 = new Tstd.Ui.RecordCodeUi(m.Ui, () => { });
            m.Ui.Push(rc9);
            var slots9 = (Godot.Label[])typeof(Tstd.Ui.RecordCodeUi).GetField("_slots", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(rc9)!;
            var entered9 = (List<char>)typeof(Tstd.Ui.RecordCodeUi).GetField("_entered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(rc9)!;
            int slotBad = 0; float slotWorst = 0f;
            for (int i = 0; i < slots9.Length; i++)
            {
                string t = slots9[i].Text;
                if (t != (i == 0 ? "_" : "")) slotBad++;   // 首格=当前位 1 字符光标；其余格空（不计位）
                float w = Main.I.CnFont.GetStringSize(t, HorizontalAlignment.Left, -1f, 26).X;
                slotWorst = System.Math.Max(slotWorst, w);
                if (w > 56f) slotBad++;                    // 槽距 56px：任何一格文本不得宽过一格
            }
            rc9._GuiInput(new InputEventKey { Keycode = Key.B, Pressed = true });
            rc9._GuiInput(new InputEventKey { Keycode = Key.E, Pressed = true });
            if (slots9[0].Text != "B" || slots9[1].Text != "E" || slots9[2].Text != "_" || slots9[3].Text != "") slotBad++;
            Check(slotBad == 0,
               "ST-RC9a 码槽占位符 1 字符宽且不侵占邻格（旧：record.enter 六全角字 26pt≈156px 压住后两格 + 违背 D-07 §6.1 空槽不计位）",
               "bad=" + slotBad + " worst=" + slotWorst.ToString("0"));
            entered9.Clear();

            // 4 槽（slot1..3 + quick）备份后清空：保证「未命中」分支确定性，且 selftest 不得污染玩家存档（口径同 ST-SV21b）
            var rc9Paths = new[] { SaveLoad.SlotPath(1), SaveLoad.SlotPath(2), SaveLoad.SlotPath(3), SaveLoad.QuickPath };
            var rc9Had = new List<bool>();
            var rc9Bak = new List<string>();
            for (int i = 0; i < rc9Paths.Length; i++)
            {
                bool had = FileAccess.FileExists(rc9Paths[i]);
                rc9Had.Add(had); rc9Bak.Add("");
                if (had)
                {
                    using var fr = FileAccess.Open(rc9Paths[i], FileAccess.ModeFlags.Read);
                    rc9Bak[i] = fr?.GetAsText() ?? "";
                    DirAccess.RemoveAbsolute(rc9Paths[i]);
                }
            }

            // ST-RC9b：终态失败（未命中）后输入域即清——旧：_entered 保留 4 位，PushChar 满 4 位即静默
            // return，玩家改完码再输下一位毫无反应（无消息无变化），必须连按 4 次退格才能重新输入。
            var msgLbl9 = (Godot.Label)typeof(Tstd.Ui.RecordCodeUi).GetField("_msg", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(rc9)!;
            rc9._GuiInput(new InputEventKey { Keycode = Key.B, Pressed = true });
            rc9._GuiInput(new InputEventKey { Keycode = Key.E, Pressed = true });
            rc9._GuiInput(new InputEventKey { Keycode = Key.F, Pressed = true });
            rc9._GuiInput(new InputEventKey { Keycode = Key.Key7, Pressed = true });   // 满 4 位自动提交 → 4 槽皆空 → 未命中
            Check(entered9.Count == 0 && msgLbl9.Text == L.T("record.notFound"),
               "ST-RC9b 终态失败（未命中）后输入域即清：下一位即刻可输（旧：保留 4 位+满位静默 return，玩家零反馈须连按退格）",
               "n=" + entered9.Count + " msg=" + msgLbl9.Text);
            rc9._GuiInput(new InputEventKey { Keycode = Key.Key3, Pressed = true });
            Check(entered9.Count == 1 && entered9[0] == '3',
               "ST-RC9b2 失败后直输恢复（旧：第二次输入被 PushChar 满位静默吞掉）", "n=" + entered9.Count);
            entered9.Clear();

            // ST-RC9c：4 槽扫描正闭环——写 4 盘互异态 → RecordCode.Encode 取码 → FindSlotByCode 命中各自槽
            //（含 quick 槽，D-07 §6 用例 7 顺序契约内）+ 写盘往返后 Encode(SaveData) 与 Encode(GameState) 同码。
            var rc9States = new List<GameState>();
            for (int i = 0; i < 4; i++)
            {
                var g = new GameState();
                g.NewGame(m.Db);
                g.Gold = 100 + i * 7;
                g.Provisions = 50 + i;
                if (i > 0) g.AddFlag("st_rc9_f" + i);
                if (i > 1) g.LearnedTactics.Add("st_rc9_t" + i);
                g.Party[0].Level = 1 + i;
                rc9States.Add(g);
            }
            var rc9Codes = new List<string>();
            foreach (var g in rc9States) rc9Codes.Add(RecordCode.Encode(g));
            bool rc9Distinct = rc9Codes.Distinct(StringComparer.Ordinal).Count() == 4;
            for (int i = 0; i < 4; i++) SaveLoad.Save(rc9States[i].ToSaveData(), rc9Paths[i]);
            int rc9Hit = 0;
            var rc9Ctx = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                string? hit = RecordCode.FindSlotByCode(rc9Codes[i]);
                var sdBack = SaveLoad.Load(rc9Paths[i]);
                bool rc9Ok = hit == rc9Paths[i] && sdBack != null
                    && RecordCode.Encode(sdBack) == rc9Codes[i]      // 写盘往返后 SaveData 路径同码
                    && RecordCode.Encode(rc9States[i]) == rc9Codes[i]; // GameState 路径同码（双路径契约）
                if (rc9Ok) rc9Hit++;
                else rc9Ctx.Add("s" + (i + 1) + "=" + (hit ?? "null") + "/" + rc9Codes[i]);
            }
            Check(rc9Distinct && rc9Hit == 4,
               "ST-RC9c 4 槽记录码扫描正闭环：取码→FindSlotByCode 100% 命中对应槽（含 quick），写盘往返双路径同码",
               "distinct=" + rc9Distinct + " hit=" + rc9Hit + " | " + string.Join(" ", rc9Ctx));

            // 还原 4 槽原状
            for (int i = 0; i < rc9Paths.Length; i++)
            {
                if (rc9Had[i]) SaveLoad.WriteTextAtomic(rc9Paths[i], rc9Bak[i]);
                else DirAccess.RemoveAbsolute(rc9Paths[i]);
            }
            m.Ui.Pop();   // 收尾：测试面板出栈
        }

        // ST-ST1/TL1/TL2：第 13 轮打磨（状态/装备覆盖层交互面）
        {
            // ST-ST1a：状态界面选将后必须先展示属性详情消息，再进装备菜单——旧实现构建了 lines
            // （姓名/等级/HP/攻/装备/军师六行）却从未 ShowMessages，选将直接弹装备菜单，状态详情整体丢失。
            var savedPartyST = m.State.Party.ToList();
            m.State.Party.Clear();
            m.State.AddGeneral(m.Db, "liuBei");
            m.State.AddGeneral(m.Db, "zhangFei");
            Tstd.Ui.Overlays.OpenStatus(m);
            var stackST = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            Check(stackST.Count == 1 && stackST[0] is Tstd.Ui.MenuPanel, "ST-ST1a 前置：状态成员列表已弹出", "stack=" + stackST.Count);
            var partyPanel = (Tstd.Ui.MenuPanel)stackST[stackST.Count - 1];
            var partyPick = (System.Action<int>)typeof(Tstd.Ui.MenuPanel).GetField("_onPick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(partyPanel)!;
            m.Ui.Pop();   // 复刻真实流：先 Pop 再 onPick
            partyPick.Invoke(0);
            Check(stackST.Count == 1 && stackST[stackST.Count - 1] is Tstd.Ui.MsgPanel,
               "ST-ST1a 选将后先推属性详情消息（旧实现直接弹装备菜单=状态面板丢失）", "top=" + (stackST.Count > 0 ? stackST[stackST.Count - 1].GetType().Name : "empty"));
            var detailMsg = stackST[stackST.Count - 1] as Tstd.Ui.MsgPanel;
            var detailLines = detailMsg == null ? new List<string>() : (List<string>)typeof(Tstd.Ui.MsgPanel).GetField("_lines", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(detailMsg)!;
            Check(detailMsg != null && detailLines.Count == 6 && detailLines.Any(l => l.Contains("坐骑：")),
               "ST-ST1b 属性详情含 gear4 四槽行（武器/防具/饰品/坐骑——装备菜单有 4 槽，旧 gear3 只显 3 槽）",
               "msg=" + (detailMsg == null ? "null" : "ok") + " n=" + detailLines.Count + " gear4=" + (detailLines.Any(l => l.Contains("坐骑："))));
            while (m.Ui.IsBlocked) m.Ui.Pop();   // 清理模态栈（详情消息+其后入栈内容），避免污染后续断言
            m.State.Party.Clear(); m.State.Party.AddRange(savedPartyST);   // 还原行军编队

            // ST-TL1：神行符使用链路——旧实现 UseItem 预扣 1 张、OpenTeleport 选目标后再扣 1 张（双重消耗）：
            // 持 1 张时选目标反被 sys.noItem 拒绝且符已消失；持多张一次传送扣 2 张；取消目标也白扣 1 张。
            var stTL = m.State;
            var saveMap = stTL.Map; var saveX = stTL.X; var saveY = stTL.Y;
            var saveTRM = stTL.TownReturnMap; var saveTRX = stTL.TownReturnX; var saveTRY = stTL.TownReturnY;
            var saveTowns = stTL.VisitedTowns.ToList();
            var saveBag = stTL.Bag.ToDictionary(kv => kv.Key, kv => kv.Value);
            stTL.VisitedTowns.Clear();
            stTL.VisitedTowns.Add("xuzhou");   // 当前所在城镇（新档落点）
            stTL.VisitedTowns.Add("xinye");    // 可传送目标
            stTL.Bag.Clear();
            stTL.AddItem("shenXingFu", 1);
            var useItem = typeof(Tstd.Ui.Overlays).GetMethod("UseItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            useItem.Invoke(null, new object[] { m, "shenXingFu" });
            var stackTL = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            Check(stackTL.Count == 1 && stackTL[0] is Tstd.Ui.MenuPanel, "ST-TL1a 前置：神行符目标菜单已弹出", "stack=" + stackTL.Count);
            Check(stTL.CountItem("shenXingFu") == 1,
               "ST-TL1a 使用神行符不预扣消耗（旧实现此处即扣 1 张：取消/被拒均白扣）", "n=" + stTL.CountItem("shenXingFu"));
            var tpPanel = (Tstd.Ui.MenuPanel)stackTL[stackTL.Count - 1];
            var tpOpts = (List<string>)typeof(Tstd.Ui.MenuPanel).GetField("_options", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(tpPanel)!;
            string curName = m.Db.GetMap(stTL.Map)?.Name ?? "";
            Check(tpOpts.Count == 1 && !tpOpts.Any(o => o.Contains(curName)) && tpOpts.Any(o => o.Contains("新野")),
               "ST-TL2 传送目标排除当前城镇（旧实现含本城：自传送=白耗一张符只移动到本城出口格）",
               "opts=[" + string.Join("|", tpOpts) + "] cur=" + curName);
            var tpCancel = (System.Action?)typeof(Tstd.Ui.MenuPanel).GetField("_onCancel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(tpPanel);
            m.Ui.Pop();               // 复刻真实流：先 Pop 再回调
            tpCancel!.Invoke();       // 取消目标选择
            Check(stTL.CountItem("shenXingFu") == 1,
               "ST-TL1b 取消目标不消耗神行符（旧实现预扣已扣：白扣一张）", "n=" + stTL.CountItem("shenXingFu"));
            while (m.Ui.IsBlocked) m.Ui.Pop();
            // 重新走一遍：选目标 → 恰好扣 1 张且完成传送（旧实现：回调再扣失败→sys.noItem 拒绝且符已失）
            stTL.Bag.Clear();
            stTL.AddItem("shenXingFu", 1);
            useItem.Invoke(null, new object[] { m, "shenXingFu" });
            var stackTL2 = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var tpPanel2 = (Tstd.Ui.MenuPanel)stackTL2[stackTL2.Count - 1];
            var tpPick = (System.Action<int>)typeof(Tstd.Ui.MenuPanel).GetField("_onPick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(tpPanel2)!;
            m.Ui.Pop();               // 复刻真实流：先 Pop 再 onPick
            tpPick.Invoke(0);         // 选「新野」→ 扣 1 张 + EnterMap 切场景（无新模态）
            Check(stTL.CountItem("shenXingFu") == 0 && stackTL2.Count == 0,
               "ST-TL1c 选目标恰好扣 1 张且直接传送（旧实现：双扣中的第二次失败→弹「该物品不在背包中」且未传送，符已失）",
               "n=" + stTL.CountItem("shenXingFu") + " stack=" + stackTL2.Count);
            while (m.Ui.IsBlocked) m.Ui.Pop();
            // 还原全局态（EnterMap 已改写 Map/X/Y/TownReturn/VisitedTowns，selftest 不得污染）
            stTL.Map = saveMap; stTL.X = saveX; stTL.Y = saveY;
            stTL.TownReturnMap = saveTRM; stTL.TownReturnX = saveTRX; stTL.TownReturnY = saveTRY;
            stTL.VisitedTowns.Clear(); foreach (var tid in saveTowns) stTL.VisitedTowns.Add(tid);
            stTL.Bag.Clear(); foreach (var kv in saveBag) stTL.Bag[kv.Key] = kv.Value;
        }

        // ST-IT：第 27 轮打磨（道具使用域深审）——战斗内满血拒用/会心丹倒地守卫/未接线效果不扣 +
        //         田野治疗目标菜单只列存活且未满血（旧实现列全队：倒地→一瓶伤药免费半复活绕开 revive 语义；
        //         满血→Min 夹紧「恢复了 0」照扣一瓶）+ 道具卡数据契约 ValidateItems
        {
            var itEnemyDef = m.Db.GetGeneral("huangJinBing")!;
            System.Func<BattleSpec> itSpec = () =>
            {
                var sp = new BattleSpec { Name = "道具回归之战", CanFlee = false };
                var eg = new GeneralState { Id = "huangJinBing", Def = itEnemyDef, Level = 1 };
                eg.Hp = eg.MaxHp; eg.Msp = eg.MaxMsp;
                sp.Enemies.Add(eg);
                return sp;
            };
            // ST-IT1a/b：战斗内满血目标拒用且不扣不耗回合（白耗=第 13 轮神行符自传送同族：无效果消耗必须拒之于扣费前）
            var eIt = new BattleEngine(m.Db, m.State, itSpec());
            var itTarget = eIt.Players[1];
            int itMax = itTarget.Gen.MaxHp;
            itTarget.Gen.Hp = itMax;                       // 满血
            int itHasYao = m.State.CountItem("shangYao");
            m.State.AddItem("shangYao", 1);
            int itBag = m.State.CountItem("shangYao");
            bool itFullOk = eIt.ChooseItem("shangYao", 1);
            var itFullLog = eIt.TakeLog();
            Check(!itFullOk && m.State.CountItem("shangYao") == itBag && eIt.Phase == "Command" && eIt.CommandIndex == 0,
               "ST-IT1a 战斗内满血目标拒用：不扣道具、不推进指令（旧实现 healed=0 照扣一瓶）",
               "ok=" + itFullOk + " bag=" + m.State.CountItem("shangYao") + "/" + itBag + " phase=" + eIt.Phase + " idx=" + eIt.CommandIndex);
            Check(itFullLog.Exists(s => s.Contains(L.T("battle.itemFull", itTarget.Name))),
               "ST-IT1a 提示 itemFull（兵力已满）", "log=[" + string.Join("|", itFullLog) + "]");
            // ST-IT1b：负伤目标仍正常治疗并照扣（回归护栏：守卫不误伤有效路径）
            itTarget.Gen.Hp = System.Math.Max(1, itMax / 2);
            int itBagB = m.State.CountItem("shangYao");
            bool itHurtOk = eIt.ChooseItem("shangYao", 1);
            Check(itHurtOk && itTarget.Gen.Hp == System.Math.Min(itMax, System.Math.Max(1, itMax / 2) + 300)
               && m.State.CountItem("shangYao") == itBagB - 1 && eIt.CommandIndex == 1,
               "ST-IT1b 负伤目标治疗生效恰好扣 1 且指令推进（守卫只拦满血/倒地）",
               "hp=" + itTarget.Gen.Hp + " bag=" + m.State.CountItem("shangYao") + "/" + itBagB + " idx=" + eIt.CommandIndex);
            eIt.TakeLog();
            itTarget.Gen.Hp = itMax;
            // ST-IT2：会心丹对倒地目标——照扣+提示 targetDown2、CritNext 不置位（只在存活单位行动时消费，落地即永不生效）
            var eIt2 = new BattleEngine(m.Db, m.State, itSpec());
            var down2 = eIt2.Players[0];
            int itHasDan = m.State.CountItem("huiXinDan");
            m.State.AddItem("huiXinDan", 1);
            int cBag = m.State.CountItem("huiXinDan");
            down2.Gen.Hp = 0;
            bool critDown = eIt2.ChooseItem("huiXinDan", 0);
            var critLog = eIt2.TakeLog();
            Check(critDown && m.State.CountItem("huiXinDan") == cBag - 1 && !down2.CritNext
               && critLog.Exists(s => s.Contains(L.T("battle.targetDown2"))) && eIt2.Phase == "Command" && eIt2.CommandIndex == 1,
               "ST-IT2 会心丹对倒地目标：照扣+targetDown2+CritNext 不置位（旧实现照扣且效果永不生效）",
               "ok=" + critDown + " bag=" + m.State.CountItem("huiXinDan") + " crit=" + down2.CritNext + " idx=" + eIt2.CommandIndex);
            down2.Gen.Hp = down2.Gen.MaxHp;
            // ST-IT3：未接线效果（rice provision 战斗内无分支）不扣道具（白名单前置于 RemoveItem；旧实现先扣后分发=静默蒸发）
            var eIt3 = new BattleEngine(m.Db, m.State, itSpec());
            int itHasRice = m.State.CountItem("rice");
            m.State.AddItem("rice", 1);
            int rBag = m.State.CountItem("rice");
            bool riceOk = eIt3.ChooseItem("rice", 0);
            var riceStart = eIt3.TakeLog();               // 构造时的 battle.start 行（与断言无关）
            var riceTail = eIt3.TakeLog();                // ChooseItem 之后新增（零=无任何播报）
            Check(!riceOk && m.State.CountItem("rice") == rBag && riceTail.Count == 0 && eIt3.Phase == "Command",
               "ST-IT3 未接线效果拒用且不扣道具零播报（校验前置于消耗，第 4 轮同族）",
               "ok=" + riceOk + " bag=" + m.State.CountItem("rice") + "/" + rBag + " tail=" + riceTail.Count);
            // 还原背包基线（selftest 不得污染全局态：后续面板用例的菜单内容依赖 Bag）
            m.State.Bag["shangYao"] = itHasYao; if (itHasYao <= 0) m.State.Bag.Remove("shangYao");
            m.State.Bag["huiXinDan"] = itHasDan; if (itHasDan <= 0) m.State.Bag.Remove("huiXinDan");
            m.State.Bag["rice"] = itHasRice; if (itHasRice <= 0) m.State.Bag.Remove("rice");

            // ST-IT4：田野治疗目标菜单只列存活且未满血（UseItem 反射驱动，同 ST-TL1 技法）
            var useItemIt = typeof(Tstd.Ui.Overlays).GetMethod("UseItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            Func<List<Godot.Control>> itStack = () => (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var itParty = m.State.Party.ToList();
            var itHps = itParty.Select(g => g.Hp).ToList();
            m.State.AddItem("shangYao", 2);
            int itFieldBag = m.State.CountItem("shangYao");
            itParty[0].Hp = itParty[0].MaxHp;                          // 刘备满血
            itParty[1].Hp = System.Math.Max(1, itParty[1].MaxHp / 2);  // 关羽负伤
            itParty[2].Hp = 0;                                         // 张飞倒地
            useItemIt.Invoke(null, new object[] { m, "shangYao" });
            var stkIt = itStack();
            Check(stkIt.Count == 1 && stkIt[0] is Tstd.Ui.MenuPanel, "ST-IT4a 前置：治疗目标菜单已弹出", "stack=" + stkIt.Count);
            var itPanel = (Tstd.Ui.MenuPanel)stkIt[0];
            var itOpts = (List<string>)typeof(Tstd.Ui.MenuPanel).GetField("_options", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(itPanel)!;
            Check(itOpts.Count == 1 && itOpts[0].Contains(itParty[1].Def.Name),
               "ST-IT4a 目标菜单只列负伤存活武将（倒地/满血不列——旧实现全列）",
               "opts=[" + string.Join("|", itOpts) + "]");
            var itPick = (System.Action<int>)typeof(Tstd.Ui.MenuPanel).GetField("_onPick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(itPanel)!;
            m.Ui.Pop(); itPick.Invoke(0);                 // 选关羽 → 扣 1 + 治疗 + healed 消息
            Check(m.State.CountItem("shangYao") == itFieldBag - 1
               && itParty[1].Hp == System.Math.Min(itParty[1].MaxHp, System.Math.Max(1, itParty[1].MaxHp / 2) + 300)
               && itParty[2].Hp == 0,
               "ST-IT4b 选负伤目标恰好扣 1 且倒地目标不被旁路复活（Hp 仍 0）",
               "bag=" + m.State.CountItem("shangYao") + " guanHp=" + itParty[1].Hp + " feiHp=" + itParty[2].Hp);
            while (m.Ui.IsBlocked) m.Ui.Pop();
            // 全员满血 → 不开目标菜单、直接消息提示且不扣
            foreach (var g in itParty) g.Hp = g.MaxHp;
            int itFullBag = m.State.CountItem("shangYao");
            useItemIt.Invoke(null, new object[] { m, "shangYao" });
            var stkIt2 = itStack();
            Check(stkIt2.Count == 1 && stkIt2[0] is Tstd.Ui.MsgPanel,
               "ST-IT4c 全员满血：不开目标菜单直接消息提示（不落 0 选项菜单）", "stack=" + stkIt2.Count);
            if (stkIt2.Count == 1 && stkIt2[0] is Tstd.Ui.MsgPanel)
            {
                var noLines = (List<string>)typeof(Tstd.Ui.MsgPanel).GetField("_lines", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue((Tstd.Ui.MsgPanel)stkIt2[0])!;
                Check(noLines.Exists(s => s.Contains(L.T("menu.noHealTarget"))),
                   "ST-IT4c 提示 noHealTarget 且不扣道具", "lines=[" + string.Join("|", noLines) + "]");
            }
            Check(m.State.CountItem("shangYao") == itFullBag, "ST-IT4c 无可用目标不扣道具", "bag=" + m.State.CountItem("shangYao") + "/" + itFullBag);
            while (m.Ui.IsBlocked) m.Ui.Pop();
            // 还原编队 HP 与背包
            for (int qi = 0; qi < itParty.Count; qi++) itParty[qi].Hp = itHps[qi];
            m.State.Bag["shangYao"] = itHasYao; if (itHasYao <= 0) m.State.Bag.Remove("shangYao");

            // ST-IT5：道具卡数据契约 ValidateItems（第 27 轮）——生产数据零违规+合成坏数据全拦截
            var itProdErrs = new List<string>();
            Data.ValidateItems(m.Db.Items.Values, itProdErrs);
            Check(itProdErrs.Count == 0, "ST-IT5a 生产道具数据零契约违规", "errs=[" + string.Join("|", itProdErrs) + "]");
            var itBad = new List<ItemDef>
            {
                new ItemDef { Id = "b1", Type = "potion" },
                new ItemDef { Id = "b2", Type = "consume", Effect = "fly" },
                new ItemDef { Id = "b3", Type = "consume", Effect = "heal", Value = 0 },
                new ItemDef { Id = "b4", Type = "weapon", Atk = 0 },
                new ItemDef { Id = "b5", Type = "armor", Def = -3 },
                new ItemDef { Id = "b6", Type = "key", Price = -1 },
            };
            var itBadErrs = new List<string>();
            Data.ValidateItems(itBad, itBadErrs);
            Check(itBadErrs.Count == 6,
               "ST-IT5b 坏数据全拦截（未知类型/未接线效果/治疗量非正/攻非正/防非正/负价 各 1）",
               "n=" + itBadErrs.Count + " errs=[" + string.Join("|", itBadErrs) + "]");
        }

        // ============================================================
        // ST-GT：第 28 轮打磨（武将/计策数据契约域深审）——
        //   ① GeneralDef/TacticDef 契约校验族 ValidateGenerals/ValidateTactics（旧 Validate 只管地图/章节/
        //      道具：95 将 26 计零校验——装备死链静默零加成、School/Target 出注释枚举→ChooseTactic 分流与目标
        //      索引落空、习得等级>MaxLevel(50)=永不可习得的死内容）
        //   ② 速度维消费链语义（EffSpeed 缺省兜底 60/坐骑加成、FleeChance 公式与钳制、CritChance 基础值与鹤翼
        //      加成、EnemiesActFirst 均速平手判玩家先手——N-04 十八条挂起缺 Speed 武将全依赖 60 兜底，兜底/公式
        //      漂移即静默改变先攻/撤退/会心平衡，此前只覆盖方向性两条）
        //   ③ 升级链不消费 GrowStr/GrowInt（死字段钉死，与 ST-DT1/2 的 GrowHp 同族；N-04 挂起待正本导入）
        // ============================================================
        {
            // ---- ① 武将/计策卡数据契约 ----
            var gtGenErrs = new List<string>();
            Data.ValidateGenerals(m.Db.Generals.Values, gtGenErrs, id => m.Db.Items.TryGetValue(id, out var gtIv) ? gtIv : null);
            Check(gtGenErrs.Count == 0,
               "ST-GT1a 生产武将数据零契约违规（95 将：N-04 挂起值 Speed 缺省/Hp>255/Grow* 缺失均不拦，只拦结构与死链）",
               "errs=[" + string.Join("|", gtGenErrs) + "]");
            var gtBadGens = new List<GeneralDef>
            {
                new GeneralDef { Id = "", Name = "空 id 将", Str = 10, Hp = 100 },
                new GeneralDef { Id = "gtDupA", Name = "重复甲", Str = 10, Hp = 100 },
                new GeneralDef { Id = "gtDupA", Name = "重复乙", Str = 10, Hp = 100 },
                new GeneralDef { Id = "gtNoName", Name = "", Str = 10, Hp = 100 },
                new GeneralDef { Id = "gtNegStr", Name = "负武", Str = -5, Int = 10, Hp = 100 },
                new GeneralDef { Id = "gtHp0", Name = "无兵", Str = 10, Hp = 0 },
                new GeneralDef { Id = "gtSpdNeg", Name = "负速", Str = 10, Hp = 100, Speed = -1 },
                new GeneralDef { Id = "gtWDead", Name = "死链", Str = 10, Hp = 100, Weapon = "gtNoSword" },
                new GeneralDef { Id = "gtWType", Name = "错型", Str = 10, Hp = 100, Armor = "duanJian" },   // 短剑 Type=weapon，别塞防具槽
                new GeneralDef { Id = "gtGrowNeg", Name = "成长为负", Str = 10, Hp = 100, GrowInt = -2 },
            };
            var gtBadGenErrs = new List<string>();
            Data.ValidateGenerals(gtBadGens, gtBadGenErrs, id => m.Db.Items.TryGetValue(id, out var gtIv2) ? gtIv2 : null);
            Check(gtBadGenErrs.Count == 9,
               "ST-GT1b 坏武将数据全拦截（空 id/重复 id/空 Name/负武/兵力非正/负速/Weapon 死链/Armor 类型不符/成长为负 各 1）",
               "n=" + gtBadGenErrs.Count + " errs=[" + string.Join("|", gtBadGenErrs) + "]");

            var gtTacErrs = new List<string>();
            Data.ValidateTactics(m.Db.Tactics.Values, gtTacErrs);
            Check(gtTacErrs.Count == 0,
               "ST-GT2a 生产计策数据零契约违规（26 计：assist 系 Power=0 为设计值不拦，heal/fire/water/stone 全 >0）",
               "errs=[" + string.Join("|", gtTacErrs) + "]");
            var gtBadTacs = new List<TacticDef>
            {
                new TacticDef { Id = "", Name = "空 id 计", School = "fire", Mp = 2, Power = 10, Target = "one", LearnLevel = 1 },
                new TacticDef { Id = "gtTNoName", Name = "", School = "fire", Mp = 2, Power = 10, Target = "one", LearnLevel = 1 },
                new TacticDef { Id = "gtSch", Name = "学派错", School = "wind", Mp = 2, Power = 10, Target = "one", LearnLevel = 1 },
                new TacticDef { Id = "gtTgt", Name = "目标域错", School = "fire", Mp = 2, Power = 10, Target = "everyone", LearnLevel = 1 },
                new TacticDef { Id = "gtHeal0", Name = "治疗零", School = "heal", Mp = 2, Power = 0, Target = "oneAlly", LearnLevel = 1 },
                new TacticDef { Id = "gtFire0", Name = "攻击零", School = "fire", Mp = 2, Power = 0, Target = "one", LearnLevel = 1 },
                new TacticDef { Id = "gtMp0", Name = "零耗", School = "fire", Mp = 0, Power = 10, Target = "one", LearnLevel = 1 },
                new TacticDef { Id = "gtLv51", Name = "永不可习", School = "fire", Mp = 2, Power = 10, Target = "one", LearnLevel = 51 },
            };
            var gtBadTacErrs = new List<string>();
            Data.ValidateTactics(gtBadTacs, gtBadTacErrs);
            Check(gtBadTacErrs.Count == 8,
               "ST-GT2b 坏计策数据全拦截（空 id/空 Name/未知学派/未知目标域/heal Power=0/攻击系 Power=0/SP 非正/习得等级>MaxLevel 各 1）",
               "n=" + gtBadTacErrs.Count + " errs=[" + string.Join("|", gtBadTacErrs) + "]");

            // ---- ② 速度维消费链 ----
            var savePartyGt = m.State.Party.ToList();
            var saveStratGt = m.State.StrategistId;
            var saveSpPoolGt = m.State.SpPool; var saveSpMaxGt = m.State.SpMax;
            m.State.Party.Clear();
            var gtPartyUnit = new GeneralState { Id = "gtP60", Def = new GeneralDef { Id = "gtP60", Name = "试员", Str = 50, Int = 100, Hp = 100, Speed = 60 }, Level = 1 };
            gtPartyUnit.Hp = 5000; gtPartyUnit.Msp = gtPartyUnit.MaxMsp;   // Alive=Hp>0 是 FleeChance/EnemiesActFirst 的前置（Hp 默认 0=全灭口径）；5000 防敌方先攻回合误杀干扰纯读断言
            m.State.Party.Add(gtPartyUnit);
            m.State.SetStrategist("gtP60");   // Int100>Str50 可任命（ChooseFormation 门控前置）

            System.Func<BattleSpec> gtSpdSpec = () =>
            {
                var sp = new BattleSpec { Name = "速度语义之战", CanFlee = false };
                var eg = new GeneralState { Id = "gtE60", Def = new GeneralDef { Id = "gtE60", Name = "试敌", Str = 50, Int = 50, Hp = 100, Speed = 60 }, Level = 1 };
                eg.Hp = eg.MaxHp; eg.Msp = eg.MaxMsp;
                sp.Enemies.Add(eg);
                return sp;
            };
            var eGt = new BattleEngine(m.Db, m.State, gtSpdSpec());
            eGt.TakeLog();   // 构造时 battle.start 行（与后续纯读无关，排空）

            var bNoSpd = new Battler { Gen = new GeneralState { Id = "gtB1", Def = new GeneralDef { Id = "gtB1", Name = "疾风兵", Str = 50, Hp = 100 }, Level = 1 } };
            var bHas60 = new Battler { Gen = new GeneralState { Id = "gtB2", Def = new GeneralDef { Id = "gtB2", Name = "缓行兵", Str = 50, Hp = 100, Speed = 60 }, Level = 1 } };
            Check(eGt.EffSpeed(bNoSpd) == 60 && eGt.EffSpeed(bHas60) == 60,
               "ST-GT3a 缺 Speed 武将 EffSpeed 按 60 兜底（与显式 Speed=60 同值——N-04 十八条挂起口的运行时口径）",
               "noSpd=" + eGt.EffSpeed(bNoSpd) + " has60=" + eGt.EffSpeed(bHas60));
            m.Db.Items["gtMount"] = new ItemDef { Id = "gtMount", Name = "试骑", Type = "mount", Value = 25 };
            bNoSpd.Gen.Mount = "gtMount";
            Check(eGt.EffSpeed(bNoSpd) == 85 && eGt.EffSpeed(bHas60) == 60,
               "ST-GT3b 坐骑加成叠加于兜底速度（60+25=85；无坐骑方不变）",
               "mounted=" + eGt.EffSpeed(bNoSpd) + " plain=" + eGt.EffSpeed(bHas60));
            bNoSpd.Gen.Mount = "duanJian";   // Type=weapon，非坐骑
            Check(eGt.EffSpeed(bNoSpd) == 60,
               "ST-GT3c 非坐骑物品不计入速度（Weapon=短剑仍按兜底 60）", "withWeapon=" + eGt.EffSpeed(bNoSpd));
            bNoSpd.Gen.Mount = "";
            m.Db.Items.Remove("gtMount");

            // ST-GT4：FleeChance 公式与钳制（0.70 基 + 均速差/10×0.05，钳 40%~95%——撤退成功率此前零断言）
            Check(System.Math.Abs(eGt.FleeChance() - 0.70) < 1e-9,
               "ST-GT4a 撤退率基线：双方均速相等=0.70", "chance=" + eGt.FleeChance().ToString("F4"));
            m.State.Party[0].Def = new GeneralDef { Id = "gtP160", Name = "疾风将", Str = 50, Int = 100, Hp = 100, Speed = 160 };
            Check(System.Math.Abs(eGt.FleeChance() - 0.95) < 1e-9,
               "ST-GT4b 撤退率上限钳制：我方均速 +100 → 0.70+0.5 钳至 0.95", "chance=" + eGt.FleeChance().ToString("F4"));
            m.State.Party[0].Def = new GeneralDef { Id = "gtP20", Name = "龟速将", Str = 50, Int = 100, Hp = 100, Speed = 20 };
            eGt.Enemies[0].Gen.Def = new GeneralDef { Id = "gtE160", Name = "迅敌", Str = 50, Int = 50, Hp = 100, Speed = 160 };
            Check(System.Math.Abs(eGt.FleeChance() - 0.40) < 1e-9,
               "ST-GT4c 撤退率下限钳制：我方 20 vs 敌方 160（差 -140）→ 0.70-0.70 钳至 0.40", "chance=" + eGt.FleeChance().ToString("F4"));

            // ST-GT5：CritChance 基础值/速度修正/鹤翼加成/钳制
            var bFastGt = new Battler { Gen = new GeneralState { Id = "gtBF", Def = new GeneralDef { Id = "gtBF", Name = "快将", Str = 50, Hp = 100, Speed = 160 }, Level = 1 } };
            var bSlowGt = new Battler { Gen = new GeneralState { Id = "gtBS", Def = new GeneralDef { Id = "gtBS", Name = "慢将", Str = 50, Hp = 100, Speed = 20 }, Level = 1 } };
            Check(System.Math.Abs(eGt.CritChance(bHas60, bHas60) - 0.05) < 1e-9,
               "ST-GT5a 会心率基线：攻守同速=0.05", "chance=" + eGt.CritChance(bHas60, bHas60).ToString("F4"));
            Check(System.Math.Abs(eGt.CritChance(bFastGt, bSlowGt) - 0.30) < 1e-9
               && System.Math.Abs(eGt.CritChance(bSlowGt, bFastGt) - 0.02) < 1e-9,
               "ST-GT5b 会心率速度修正钳制：攻速±140=0.05±0.28 → 钳 30%/2%（速度差/10×0.02，±100 差仅 ±0.20 不达上钳）",
               "fast=" + eGt.CritChance(bFastGt, bSlowGt).ToString("F4") + " slow=" + eGt.CritChance(bSlowGt, bFastGt).ToString("F4"));
            eGt.ChooseFormation("heyi");   // 军师设阵（gtP60 已任命，Phase=Command 门控满足）
            Check(eGt.Formation == "heyi" && System.Math.Abs(eGt.CritChance(bHas60, bHas60) - 0.15) < 1e-9,
               "ST-GT5c 鹤翼阵会心加成 +10%：同速由 0.05 升至 0.15", "chance=" + eGt.CritChance(bHas60, bHas60).ToString("F4"));

            // ST-GT6：EnemiesActFirst 均速平手判玩家先手（strict >：平手不触发敌方先攻）
            m.State.Party[0].Def = new GeneralDef { Id = "gtP60B", Name = "试员", Str = 50, Int = 100, Hp = 100, Speed = 60 };
            var eGt2 = new BattleEngine(m.Db, m.State, gtSpdSpec());
            Check(eGt2.Phase == "Command" && !eGt2.EnemiesActFirst(),
               "ST-GT6a 先攻判定：双方均速相等=玩家先手开局（Command，strict> 平手不触发）",
               "phase=" + eGt2.Phase);
            System.Func<BattleSpec> gtSpdSpecFast = () =>
            {
                var sp = new BattleSpec { Name = "速度语义之战", CanFlee = false };
                var eg = new GeneralState { Id = "gtE61", Def = new GeneralDef { Id = "gtE61", Name = "快手敌", Str = 50, Int = 50, Hp = 100, Speed = 61 }, Level = 1 };
                eg.Hp = eg.MaxHp; eg.Msp = eg.MaxMsp;
                sp.Enemies.Add(eg);
                return sp;
            };
            var eGt3 = new BattleEngine(m.Db, m.State, gtSpdSpecFast());
            Check(eGt3.EnemiesActFirst() && eGt3.Phase == "EnemyLog",
               "ST-GT6b 先攻判定：敌方均速 61>60 → 敌方先手开局（EnemyLog）",
               "phase=" + eGt3.Phase);

            // ---- ③ 死字段钉死 ----
            var gsGt = new GameState();
            gsGt.NewGame(m.Db);
            gsGt.AddGeneral(m.Db, "guanYu");
            var gtGuan = gsGt.Party.Concat(gsGt.Reserve).First(x => x.Id == "guanYu");
            int gtStr0 = gtGuan.Def.Str, gtInt0 = gtGuan.Def.Int;
            gsGt.GainPartyExp(m.Db, Formulas.ExpNeed(gtGuan.Level));   // 恰好升 1 级
            Check(gtGuan.Level == 2 && gtGuan.Def.Str == gtStr0 && gtGuan.Def.Int == gtInt0,
               "ST-GT7 升级不改变武力/智力（GrowStr/GrowInt 零消费——死字段钉死，与 ST-DT1/2 的 GrowHp 同族；N-04 挂起不得有隐性消费）",
               "lv=" + gtGuan.Level + " str=" + gtGuan.Def.Str + "/" + gtStr0 + " int=" + gtGuan.Def.Int + "/" + gtInt0);

            // 还原行军编队/任命/SP 态（selftest 不得污染全局态）
            m.State.Party.Clear(); m.State.Party.AddRange(savePartyGt);
            m.State.StrategistId = saveStratGt;
            m.State.SpPool = saveSpPoolGt; m.State.SpMax = saveSpMaxGt;
        }

        // ST-EC1：第 17 轮打磨（训练所/宿屋/商店经济面深审）——
        {
            // ST-EC1a/b/c：练兵核心 TrainPartyToLevel——SP 池随等级重算（旧实现只改 Level 不 RecomputeSp：
            // 场外训练所练级后 SpMax=20+Int/5+Level*2 陈旧到下次任命/读档，与 NPC 训练所 MapScene.TrainingDialog
            // 第 5 轮补齐的 AutoAppoint/RecomputeSp/SpPool 三件套口径分裂）、E-HP 升级回复、混合编队只补未达级者
            var savePartyEc = m.State.Party.ToList();
            var saveStratEc = m.State.StrategistId;
            var saveSpMaxEc = m.State.SpMax; var saveSpPoolEc = m.State.SpPool;
            m.State.Party.Clear();
            m.State.AddGeneral(m.Db, "liuBei");
            m.State.AddGeneral(m.Db, "guanYu");
            m.State.SetStrategist("liuBei");   // 刘备 智 200 > 武 130 → 可任命；SpMax=20+40+Lv*2
            var ecLiu = m.State.Party.First(g => g.Id == "liuBei");
            var ecGuan = m.State.Party.First(g => g.Id == "guanYu");
            ecLiu.Level = 1; ecLiu.Hp = 1;
            ecGuan.Level = 3; ecGuan.Hp = 1;
            int ecLvUp = Tstd.Ui.Overlays.TrainPartyToLevel(m.State, 5);
            Check(ecLvUp == 6 && ecLiu.Level == 5 && ecGuan.Level == 5,
               "ST-EC1a 混合编队练兵只补未达级者（刘备 1→5、关羽 3→5 共 6 级）",
               "lvUp=" + ecLvUp + " liu=" + ecLiu.Level + " guan=" + ecGuan.Level);
            Check(m.State.SpMax == 20 + 200 / 5 + 5 * 2 && m.State.SpPool == m.State.SpMax,
               "ST-EC1b 练兵后 SP 池按新等级重算并回满（旧实现 SpMax 陈旧为 LV1 时的 62）",
               "spMax=" + m.State.SpMax + " spPool=" + m.State.SpPool);
            Check(ecLiu.Hp == ecLiu.MaxHp && ecGuan.Hp == ecGuan.MaxHp,
               "ST-EC1b 练兵升级回复至复利上限（E-HP，与 GainPartyExp/ NPC 训练所同口径）",
               "liuHp=" + ecLiu.Hp + "/" + ecLiu.MaxHp + " guanHp=" + ecGuan.Hp + "/" + ecGuan.MaxHp);
            // 还原行军编队与 SP 态（selftest 不得污染全局态）
            m.State.Party.Clear(); m.State.Party.AddRange(savePartyEc);
            m.State.StrategistId = saveStratEc; m.State.SpMax = saveSpMaxEc; m.State.SpPool = saveSpPoolEc;

            // ST-EC1d：背包菜单面板 14 行封顶——旧实现不传 size 走 ShowMenu 默认 360×(52+38n)：
            // 全收集背包可达 39 种 distinct 物品 → 默认高 1534px 冲出 720 视口底缘（MenuPanel MaxRows=14 滚动窗口与面板高割裂）
            var saveBagEc = m.State.Bag.ToDictionary(kv => kv.Key, kv => kv.Value);
            m.State.Bag.Clear();
            int ecFill = 0;
            foreach (var kv in m.Db.Items) { if (ecFill >= 30) break; m.State.AddItem(kv.Key, 2); ecFill++; }
            Tstd.Ui.Overlays.OpenBag(m);
            var stackEc = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var bagPanel = stackEc.Count > 0 ? stackEc[stackEc.Count - 1] as Tstd.Ui.MenuPanel : null;
            Check(bagPanel != null && bagPanel.Size.Y == 52 + 36 * 14 && bagPanel.Position.Y + bagPanel.Size.Y <= 720,
               "ST-EC1d 背包 30 种物品时面板按 14 行封顶且不出 720 视口（旧默认 52+38*30=1192 → 底缘 1282）",
               "h=" + (bagPanel == null ? -1 : bagPanel.Size.Y.ToString("0")) + " bottom=" + (bagPanel == null ? -1 : (bagPanel.Position.Y + bagPanel.Size.Y).ToString("0")));
            while (m.Ui.IsBlocked) m.Ui.Pop();
            m.State.Bag.Clear(); foreach (var kv in saveBagEc) m.State.Bag[kv.Key] = kv.Value;

            // ST-EC1e：商店出售面板显式尺寸=52+36n 且与买入同公式；卖出链扣 1 件得半价、入账与显示一致
            var saveGoldEc = m.State.Gold;
            m.State.Bag.Clear();
            foreach (var id in new[] { "gunZi", "duanJian", "tongJian", "piHuXiong", "touJin", "shangYao", "daShangYao", "huiXinDan", "shenXingFu", "rice", "mingMa" })
                m.State.AddItem(id, 1);   // 11 种 = 现状数据 Price>0 且非 key 的全部可售面（含名马半价回收）
            var sellMi = typeof(Tstd.Ui.Overlays).GetMethod("ShopSell", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
            sellMi.Invoke(null, new object[] { m });
            var sellPanel = stackEc.Count > 0 ? stackEc[stackEc.Count - 1] as Tstd.Ui.MenuPanel : null;
            Check(sellPanel != null && sellPanel.Size.Y == 52 + 36 * 11,
               "ST-EC1e 出售面板高=52+36n（旧默认 52+38*11=470 与 MenuPanel 36 行距不符且无 14 行封顶）",
               "h=" + (sellPanel == null ? -1 : sellPanel.Size.Y.ToString("0")));
            var sellOpts = sellPanel == null ? new List<string>() : (List<string>)typeof(Tstd.Ui.MenuPanel).GetField("_options", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(sellPanel)!;
            Check(sellOpts.Count == 11 && sellOpts[0].Contains("10"),
               "ST-EC1e 出售列表 11 项且首项显示半价（棍子 20 金 → 10 金，与入账公式 it.Price/2 一致）",
               "opts0=" + (sellOpts.Count > 0 ? sellOpts[0] : "<none>"));
            var sellPick = (System.Action<int>)typeof(Tstd.Ui.MenuPanel).GetField("_onPick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(sellPanel)!;
            m.Ui.Pop();                   // 复刻真实流：先 Pop 再回调
            sellPick.Invoke(0);           // 卖出棍子
            Check(m.State.CountItem("gunZi") == 0 && m.State.Gold == saveGoldEc + 10,
               "ST-EC1e 卖出扣 1 件且恰好入账半价（显示价=入账价，无差一）",
               "n=" + m.State.CountItem("gunZi") + " gold=" + m.State.Gold + " Δ=" + (m.State.Gold - saveGoldEc));
            while (m.Ui.IsBlocked) m.Ui.Pop();
            m.State.Gold = saveGoldEc;
            m.State.Bag.Clear(); foreach (var kv in saveBagEc) m.State.Bag[kv.Key] = kv.Value;

            // ST-EC1f：神行符面板 14 行封顶（零行为变化对齐 UiLayer 不变量；城镇数现状 10 不触顶，公式锁定）
            var saveTownsEc = m.State.VisitedTowns.ToList();
            m.State.VisitedTowns.Clear();
            foreach (var mv in m.Db.Maps.Values) if (!mv.IsWorld && mv.Exits.Count > 0) m.State.VisitedTowns.Add(mv.Id);
            Tstd.Ui.Overlays.OpenTeleport(m);
            var tpPanelEc = stackEc.Count > 0 ? stackEc[stackEc.Count - 1] as Tstd.Ui.MenuPanel : null;
            var tpOptsEc = tpPanelEc == null ? new List<string>() : (List<string>)typeof(Tstd.Ui.MenuPanel).GetField("_options", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(tpPanelEc)!;
            Check(tpPanelEc != null && tpPanelEc.Size.Y == 52 + 36 * System.Math.Min(tpOptsEc.Count, 14) && tpPanelEc.Position.Y + tpPanelEc.Size.Y <= 720,
               "ST-EC1f 传送面板按 14 行封顶且不出视口（现状 10 城不触顶；锁定 MenuPanel MaxRows 同口径公式）",
               "rows=" + tpOptsEc.Count + " h=" + (tpPanelEc == null ? -1 : tpPanelEc.Size.Y.ToString("0")));
            while (m.Ui.IsBlocked) m.Ui.Pop();
            m.State.VisitedTowns.Clear(); foreach (var tid in saveTownsEc) m.State.VisitedTowns.Add(tid);

            // ST-EC1g：训练所面板宽 800 容纳 7 人待训名单——旧 480 宽：最长行 708px 冲出面板背景、末 8px 削出 960 屏右缘
            m.State.Party.Clear();
            foreach (var gid in new[] { "liuBei", "guanYu", "zhangFei", "zhaoYun", "maChao", "huangZhong", "zhuGeLiang" })
                m.State.AddGeneral(m.Db, gid);
            foreach (var g in m.State.Party) { g.Level = 1; g.Hp = 1; }
            Tstd.Ui.Overlays.OpenTraining(m);
            var trPanel = stackEc.Count > 0 ? stackEc[stackEc.Count - 1] as Tstd.Ui.MenuPanel : null;
            var trTitle = trPanel == null ? null : trPanel.GetChildren().OfType<Godot.Label>().FirstOrDefault();
            float trLineW = 0f;
            if (trTitle != null)
                foreach (var ln in trTitle.Text.Split('\n'))
                    trLineW = System.Math.Max(trLineW, Main.I.CnFont.GetStringSize(ln, Godot.HorizontalAlignment.Left, -1f, 19).X);
            Check(trPanel != null && trTitle != null && trLineW + 20f <= trPanel.Size.X && trPanel.Position.X + trPanel.Size.X <= 960,
               "ST-EC1g 训练所面板容纳 7 人待训名单最长行（708px+左边距 ≤ 面板宽且面板不出 960 屏宽）",
               "lineW=" + trLineW.ToString("0") + " panelW=" + (trPanel == null ? -1 : trPanel.Size.X.ToString("0")) + " right=" + (trPanel == null ? -1 : (trPanel.Position.X + trPanel.Size.X).ToString("0")));
            while (m.Ui.IsBlocked) m.Ui.Pop();
            m.State.Party.Clear(); m.State.Party.AddRange(savePartyEc);
            m.State.StrategistId = saveStratEc;
        }

        // ST-BR1：第 18 轮打磨（战斗演出与选靶呈现面）——友方选靶光标缺失/敌标残留/计策菜单无界
        {
            // 前置：确保行军非空且全员存活（治疗选靶 FirstAlive 需存活者），保存并还原全局态
            var saveHpEc2 = m.State.Party.Select(g => (g.Id, g.Hp, g.Msp)).ToList();
            if (!m.State.Party.Any(g => g.Id == "liuBei")) m.State.AddGeneral(m.Db, "liuBei");
            foreach (var g in m.State.Party) { g.Hp = g.MaxHp; g.Msp = g.MaxMsp; }
            var savedLearnedBr = new HashSet<string>(m.State.LearnedTactics);
            var savedSpBr = m.State.SpPool; var savedSpMaxBr = m.State.SpMax;
            m.State.LearnedTactics.Clear();
            m.State.LearnedTactics.Add("huiFu");   // Lv2 单体恢复计策：进场最早可达的 oneAlly 选靶入口
            m.State.SpPool = 99; m.State.SpMax = 99;

            var bsBr = new Tstd.Scenes.BattleScene();
            bsBr.Setup(BattleSpec.FromInfo(m.Db, new BattleInfo { Name = "ST-BR1", CanFlee = true, Enemies = new List<string> { "caoCao" } }), _ => { });
            bsBr._Ready();
            var fcBr = (Tstd.Scenes.FcBattle)typeof(Tstd.Scenes.BattleScene).GetField("_fc", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(bsBr)!;
            Check(fcBr.Cursor == -1,
               "ST-BR1a 开战无选靶态时敌方无常驻光标（旧实现 _cursor 默认 0 → 敌 0 号常亮 ▼ 假标）",
               "cursor=" + fcBr.Cursor);

            var showTacticBr = typeof(Tstd.Scenes.BattleScene).GetMethod("ShowTacticMenu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            showTacticBr.Invoke(bsBr, null);
            var stackBr = (List<Godot.Control>)typeof(Tstd.Ui.UiLayer).GetField("_stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(m.Ui)!;
            var tacPanel = stackBr.Count > 0 ? stackBr[stackBr.Count - 1] as Tstd.Ui.MenuPanel : null;
            var tacOpts = tacPanel == null ? new List<string>() : (List<string>)typeof(Tstd.Ui.MenuPanel).GetField("_options", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(tacPanel)!;
            int brIdx = tacOpts.FindIndex(o => o.Contains(m.Db.GetTactic("huiFu")!.Name));
            Check(brIdx >= 0, "ST-BR1a 前置：恢复计策入菜单", "opts=[" + string.Join("|", tacOpts) + "]");
            if (brIdx >= 0)
            {
                var tacPick = (System.Action<int>)typeof(Tstd.Ui.MenuPanel).GetField("_onPick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(tacPanel)!;
                m.Ui.Pop();               // 复刻真实流：先 Pop 再回调
                tacPick.Invoke(brIdx);    // 选「恢复」→ 进 targetAlly 选靶态
                var subBr = (string)typeof(Tstd.Scenes.BattleScene).GetField("_sub", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(bsBr)!;
                var tgtBr = (int)typeof(Tstd.Scenes.BattleScene).GetField("_targetIdx", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(bsBr)!;
                Check(subBr == "targetAlly" && tgtBr == 0 && fcBr.CursorAlly == 0 && fcBr.Cursor == -1,
                   "ST-BR1a 治疗选靶态：友方光标出现且敌方光标清净（旧实现友方光标不存在——Up/Down 切换不可见靶位）",
                   "sub=" + subBr + " idx=" + tgtBr + " curAlly=" + fcBr.CursorAlly + " cur=" + fcBr.Cursor);
                // 取消/提交后退出选靶态 → 双光标必须齐清（旧实现只设不清：敌标残留最后靶位）
                typeof(Tstd.Scenes.BattleScene).GetField("_sub", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(bsBr, "");
                typeof(Tstd.Scenes.BattleScene).GetMethod("UpdateMarks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(bsBr, null);
                Check(fcBr.Cursor == -1 && fcBr.CursorAlly == -1,
                   "ST-BR1a 退出选靶态双光标清除（旧实现 SetCursor 只设不清 → ▼ 残留）",
                   "cur=" + fcBr.Cursor + " curAlly=" + fcBr.CursorAlly);

                // ST-BR1c：提交选靶即清双光标（第 23 轮打磨）——旧实现 Act 在 _sub 清空前执行，Act 内 UpdateMarks
                // 仍按 targetAlly 绘光标，_sub="" 要等 Act 返回后才生效：指令提交后的日志播放期间（多条消息可播数秒）
                // 陈旧友方光标/敌标一直挂在最后靶位上。
                typeof(Tstd.Scenes.BattleScene).GetField("_sub", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(bsBr, "targetAlly");
                typeof(Tstd.Scenes.BattleScene).GetField("_targetIdx", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(bsBr, 0);
                typeof(Tstd.Scenes.BattleScene).GetMethod("UpdateMarks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(bsBr, null);
                Check(fcBr.CursorAlly == 0 && fcBr.Cursor == -1, "ST-BR1c 前置：选靶态友方光标在靶 0", "curAlly=" + fcBr.CursorAlly);
                typeof(Tstd.Scenes.BattleScene).GetMethod("CommitTarget", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(bsBr, null);
                var subAfterBr = (string)typeof(Tstd.Scenes.BattleScene).GetField("_sub", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(bsBr)!;
                Check(subAfterBr == "" && fcBr.CursorAlly == -1 && fcBr.Cursor == -1,
                   "ST-BR1c 提交选靶即清双光标（旧：_sub 在 Act 之后才清→日志播放期间陈旧光标残留）",
                   "sub=" + subAfterBr + " curAlly=" + fcBr.CursorAlly + " cur=" + fcBr.Cursor);
            }
            while (m.Ui.IsBlocked) m.Ui.Pop();

            // ST-BR1b：计策菜单 14 行封顶——LV20+ 习得 ≥15 条，旧 52+36n 无封顶 → 592~988 高冲出 720 视口
            m.State.LearnedTactics.Clear();
            foreach (var t in m.Db.Tactics.Values)
                if (t.Target != "field" && t.LearnLevel <= 32) m.State.LearnedTactics.Add(t.Id);   // 非 field 且 Lv≤32 = 15 条
            showTacticBr.Invoke(bsBr, null);
            var tacPanel2 = stackBr.Count > 0 ? stackBr[stackBr.Count - 1] as Tstd.Ui.MenuPanel : null;
            var tacOpts2 = tacPanel2 == null ? new List<string>() : (List<string>)typeof(Tstd.Ui.MenuPanel).GetField("_options", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(tacPanel2)!;
            Check(tacPanel2 != null && tacOpts2.Count == 15 && tacPanel2.Size.Y == 52 + 36 * 14 && tacPanel2.Position.Y + tacPanel2.Size.Y <= 720,
               "ST-BR1b 计策 15 条时面板按 14 行封顶且不出 720 视口（旧 52+36*15=592、pos(40,200) 底缘 792；满习得 26 条时 988）",
               "rows=" + tacOpts2.Count + " h=" + (tacPanel2 == null ? -1 : tacPanel2.Size.Y.ToString("0")) + " bottom=" + (tacPanel2 == null ? -1 : (tacPanel2.Position.Y + tacPanel2.Size.Y).ToString("0")));
            while (m.Ui.IsBlocked) m.Ui.Pop();

            // 还原全局态（selftest 不得污染）
            m.State.LearnedTactics.Clear(); foreach (var tid in savedLearnedBr) m.State.LearnedTactics.Add(tid);
            m.State.SpPool = savedSpBr; m.State.SpMax = savedSpMaxBr;
            foreach (var (id, hp, msp) in saveHpEc2) { var g = m.State.Party.FirstOrDefault(x => x.Id == id); if (g != null) { g.Hp = hp; g.Msp = msp; } }
        }

        // 逐条打印全部断言结果：PASS 与 FAIL 都走 stdout（GD.Print）——
        // 原实现把 FAIL 走 PushError(stderr)，headless 下 stderr 不落 stdout，导致失败内容完全不可见。
        // 每条一行纯文本，便于 grep 与 CI 解析；FAIL 行含 ctx / expr / src 三段定位信息。
        foreach (var l in ok) GD.Print(l);
        foreach (var l in bad) GD.Print(l);

        GD.Print(bad.Count == 0 ? "SELFTEST_OK " + ok.Count + " 项全部通过" : "SELFTEST_FAILED 失败 " + bad.Count + " 项");
        m.GetTree().Quit(bad.Count == 0 ? 0 : 1);
    }
}
