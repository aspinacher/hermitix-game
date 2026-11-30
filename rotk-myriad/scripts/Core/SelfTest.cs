using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wanxiang.Core;

namespace Wanxiang;

/// <summary>
/// 自检断言（--selftest）：全绿方可提交。打印 PASS/FAIL 汇总，非零退出码。
/// </summary>
public static class SelfTest
{
    private static int _pass, _fail;

    public static void Run(Main main)
    {
        main.State.NewGame(main.Db);   // 自检即按一周目开局（桃园结义三人）验证
        Check("NES 色码全值域 0x00-0x3F", () =>
        {
            for (int i = 0; i <= 0x3F; i++) _ = Pal.Nes(i);
            try { Pal.Nes(0x40); return false; } catch (ArgumentOutOfRangeException) { return true; }
        });

        Check("数据加载零违例", () => main.Db.Errors.Count == 0);
        Check("开局三兄弟", () => main.State.Party.Count == 3
            && main.State.Party[0].Id == "liuBei" && main.State.Party[1].Id == "guanYu" && main.State.Party[2].Id == "zhangFei");
        Check("武将/道具/兵法/敌将/章节/地图非空", () => main.Db.Generals.Count >= 3 && main.Db.Items.Count >= 3
            && main.Db.Tactics.Count >= 1 && main.Db.Monsters.Count >= 3 && main.Db.Chapters.Count >= 1 && main.Db.Maps.Count >= 2);
        Check("地图网格矩形完整", () =>
        {
            foreach (var m in main.Db.Maps)
            {
                if (m.Tiles.Count != m.H) return false;
                foreach (var row in m.Tiles) if (row.Length != m.W) return false;
            }
            return true;
        });

        // 伤害公式钳制（固定种子可复现）
        GD.Seed(12345);
        Check("伤害公式下限 1 且会心不超过 1.75 倍", () =>
        {
            for (int i = 0; i < 300; i++)
            {
                var (dmg, crit) = BattleEngine.RollDamage(GD.RandRange(1, 200), GD.RandRange(50, 300));
                if (dmg < 1) return false;
                if (crit && dmg > (int)Math.Ceiling(200 * 2 * 1.75)) return false;
            }
            return true;
        });
        Check("升级经验曲线递增", () =>
        {
            for (int lv = 1; lv < 40; lv++) if (BattleEngine.ExpNeed(lv + 1) <= BattleEngine.ExpNeed(lv)) return false;
            return true;
        });

        // ===== ST-TX 文本层门禁 =====
        Check("文本表全键非空且无占位符形态", () =>
        {
            foreach (var k in T2.Keys)
            {
                var v = T2.T(k);
                if (string.IsNullOrWhiteSpace(v)) return false;
                if (v.Contains("【")) return false;
            }
            return true;
        });
        Check("序章人名卡为简体", () =>
            T2.T("intro.name.liuBei") == "刘　备"
            && T2.T("intro.name.guanYu") == "关　羽"
            && T2.T("intro.name.zhangFei") == "张　飞");
        Check("兵法消耗称「策略」不称「兵力」", () =>
            T2.T("battle.mpLack").Contains("策略")
            && !T2.T("battle.mpLack").Contains("兵力")
            && T2.T("battle.tacticCost", "火轮", 3) == "火轮（策略 3）");
        Check("占位符键均可格式化且无残留花括号", () =>
        {
            var vals = new[]
            {
                T2.T("map.noPass", "m01"), T2.T("map.enterTown", "涿郡"),
                T2.T("chapter.head", 1, "桃园结义"),
                T2.T("battle.start", "自检敌将"), T2.T("battle.hit", "刘备", "黄巾贼", 12, T2.T("battle.crit")),
                T2.T("battle.down", "黄巾贼"), T2.T("battle.downFoe", "刘备"),
                T2.T("battle.tacticHit", "刘备", "黄巾贼", "火轮", 30),
                T2.T("battle.tacticAll", "刘备", "火轮", "黄巾贼", 30),
                T2.T("battle.useItem", "草药"),
                T2.T("settle.expEach", "刘　备", 12), T2.T("settle.gold", 7),
                T2.T("field.itemUsed", "草药", 30), T2.T("field.trainUp", "刘　备", 2),
                T2.T("field.statusLine", "刘　备", 3, 90, 100, 20, 30), T2.T("field.goldLine", 100),
                T2.T("field.equipBetter", "刘　备", "兵器"), T2.T("field.bought", "桃木剑"),
                T2.T("save.fail", "io"),
            };
            return vals.All(v => v.Length > 0 && !v.Contains("【") && !v.Contains("{") && !v.Contains("}"));
        });
        Check("输入提示走文本表", () =>
            Wanxiang.Core.Input.Describe(GAct.Confirm) == T2.T("input.confirm")
            && Wanxiang.Core.Input.Describe(GAct.Cancel) == T2.T("input.cancel")
            && Wanxiang.Core.Input.Describe(GAct.Menu) == T2.T("input.menu")
            && Wanxiang.Core.Input.Describe(GAct.Up) == T2.T("input.move")
            && Wanxiang.Core.Input.Describe(GAct.Down) == T2.T("input.move"));

        // 打通一场战斗：验证引擎日志无占位符、胜利奖励不在引擎侧重复播报
        Check("战斗引擎打通至胜利且结算不重复", () =>
        {
            GD.Seed(777);
            var spec = new BattleSpec { Name = "自检敌将" };
            spec.Players.Add(new Battler
            {
                Id = "liuBei", Name = "刘　备", IsPlayer = true,
                Hp = 500, MaxHp = 500, Mp = 90, MaxMp = 90, Str = 300, Def = 10, Spd = 40,
            });
            spec.Enemies.Add(new Battler
            {
                Id = "m1", Name = "自检黄巾", Hp = 8, MaxHp = 8, Str = 1, Def = 0, Spd = 60, Exp = 12, Gold = 7,
            });
            var eng = new BattleEngine(main.Db, main.State, spec);
            var lines = new List<string>();
            int guard = 0;
            while (!eng.Ended && guard++ < 100)
            {
                lines.AddRange(eng.TakeLog());
                eng.Continue();
                lines.AddRange(eng.TakeLog());
                if (eng.Phase == "Command" && eng.Current() != null)
                {
                    eng.ChooseAttack(0);
                    lines.AddRange(eng.TakeLog());
                }
            }
            if (!eng.Result.Win) return false;
            if (lines.Any(x => x.Contains("【"))) return false;
            bool winLine = lines.Count(x => x == T2.T("battle.win")) == 1;
            // 引擎只发「战斗胜利！」；经验/金币逐人行与金币行属场景结算，引擎日志不得出现
            bool noEngineSettle = !lines.Any(x => x.Contains("获得经验值") || x.Contains("获得金币"));
            return winLine && noEngineSettle;
        });

        Check("全程无缺失键", () => T2.MissingCount == 0);

        GD.Print($"SELFTEST PASS={_pass} FAIL={_fail}");
        // 失败即非零退出码
        if (_fail > 0) main.GetTree().Quit(1); else main.GetTree().Quit(0);
    }

    private static void Check(string name, Func<bool> body)
    {
        try
        {
            if (body()) { _pass++; GD.Print($"[PASS] {name}"); }
            else { _fail++; GD.PrintErr($"[FAIL] {name}"); }
        }
        catch (Exception ex)
        {
            _fail++;
            GD.PrintErr($"[FAIL] {name} — {ex.GetType().Name}: {ex.Message}");
        }
    }
}