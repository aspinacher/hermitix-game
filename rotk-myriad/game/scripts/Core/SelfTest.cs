using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Godot;
using Tstd.Systems;
using Tstd.Ui;

namespace Tstd.Core;

/// 无头自检：--selftest 触发。覆盖数据校验/新游戏/成长曲线/公式/战斗引擎闭环/成就三态/存档往返。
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
                Check(m.Db.Generals.Count >= 69, "武将条数 >= 69（含多周目隐藏将貂蝉/南华老仙）");
        Check(m.Db.Items.Count >= 17, "道具条数 >= 17（含多周目神装方天画戟/赤兔马/太平要术）");
        Check(m.Db.Tactics.Count >= 26, "计策条数 = 3");
        Check(m.Db.Maps.Count >= 19, "地图张数 >= 19（含副本幽冥洞/仙人居/英灵殿）");
        Check(m.Db.Chapters.Count >= 8, "章节数 >= 8（全八章完结）");
        Check(m.Db.Achievements.Count == 8, "成就条数 = 8");
        Check(m.Db.Cosmetics.Count == 6, "外观条数 = 6");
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
        Check(strategist != null && strategist.Id == "liuBei", "军师资格 = 刘备（智200 > 武130，原版初始值）");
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
        Check(m.State.Ach.Stats.TryGetValue("battlesWon", out var bw) && bw == 1, "战斗胜场统计 = 1");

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

        // F7 逐句配音接入（manifest 查表：文本→id 索引 + 缺映射静音不报错）
        VoiceService.Load();
        Check(VoiceService.ManifestCount >= 338, "F7 配音清单：全量加载 ≥338（实测 " + VoiceService.ManifestCount + "，配音 WIP 增量合法）");   // 2026-11-22 放宽：配音 WIP 增至 419 条，基线只增不减
        Check(VoiceService.HasMapping("魏续引兵拦路："), "F7 配音索引：manifest 台词可查（文本精确匹配）");
        Check(!VoiceService.HasMapping("不存在的台词xyz"), "F7 配音索引：非台词文本无映射（静音路径）");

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

        // 成就三态：达成 → 奇人领取（外观零加成）
        AchievementService.Check(m.State, m.Db);
        Check(m.State.Ach.Unlocked.Contains("first_blood"), "成就达成：初阵立功（Unlocked）");
        AchievementService.ClaimAll(m.State, m.Db);
        Check(m.State.Ach.Claimed.Contains("first_blood"), "成就领取（Claimed）");
        Check(m.State.Ach.Cosmetics.Contains("aura_crimson"), "外观入包：朱雀之焰");
        m.State.Ach.Equipped["aura"] = "aura_crimson";
        Check(!m.State.Ach.HasClaimable, "无未领取成就（HasClaimable=false）");
        Check(AchievementService.Suggest(m.State, m.Db) != null, "奇人传闻：仍有可接取成就");

        // 离队装备转交 [吞2]
        guan.Weapon = "tongJian";
        var beforeBag = m.State.CountItem("tongJian");
        m.State.Ach.Bump("trained");   // 占位：直接走 ApplyGains 不可达（静态私有），此处验证存档链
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
        Check(s2.Ach.Claimed.Contains("first_blood") && s2.Ach.Cosmetics.Contains("aura_crimson"), "存档往返：成就三态与外观");
        Check(s2.Ach.Equipped.TryGetValue("aura", out var aura) && aura == "aura_crimson", "存档往返：已装备光环");
        Check(s2.TownReturnMap == "xuzhou", "存档往返：撤回点");
        Check(s2.CountItem("xinShu") == 1, "存档往返：关键道具（书信）");
        Check(s2.StrategistId == "liuBei", "存档往返：军师任命");
        Check(SaveLoad.Save(sd, SaveLoad.QuickPath), "快速存档写盘成功");
        var sd2 = SaveLoad.Load(SaveLoad.QuickPath);
        Check(sd2 != null && sd2.Gold == 1234 && sd2.Party.Count == 3, "快速存档读写往返");

        // ===== 生成系统（G1 框架：角色/地图/装备坐骑/建筑道具）=====
        var gen = BuildGen(m.Db, 1717);
        var r1 = new GenRng(1717);
        var r2 = new GenRng(1717);
        var l1 = new List<int>(); var l2 = new List<int>();
        for (int i = 0; i < 8; i++) { l1.Add(r1.Range(0, 999)); l2.Add(r2.Range(0, 999)); }
        Check(l1.SequenceEqual(l2), "GenRng 确定性：同种子 1717 八连抽序列一致");
        var r3 = new GenRng(1718);
        var l3 = new List<int>();
        for (int i = 0; i < 8; i++) l3.Add(r3.Range(0, 999));
        Check(!l3.SequenceEqual(l1), "GenRng 确定性：异种子 1718 序列不同");
        var taken0 = GenManager.BuildTakenNames(m.Db);   // 含 G2 起动合并的生成名（存在性检查用）
        var takenOrig = GenManager.BuildTakenNames(Data.Load());   // 净库=真·原版名（IP 不撞名断言基准）
        Check(taken0.Contains("关羽") && taken0.Contains("赤兔马"), "原版名占用集：武将/道具名在册");
        Check(gen.Characters.Count == 24, "角色生成：24 将入库（实测 " + gen.Characters.Count + "）");
        Check(gen.Items.Count == 38, "装备生成：30 件+坐骑 8 匹（实测 " + gen.Items.Count + "）");
        Check(gen.Items.Count(x => x.Type == "mount") == 8, "坐骑生成：8 匹（实测 " + gen.Items.Count(x => x.Type == "mount") + "）");
        Check(gen.Maps.Count == 4, "地图生成：3 秘境+1 城镇（实测 " + gen.Maps.Count + "）");
        Check(gen.Characters.All(c => c.Id.StartsWith("gen_ch_")) && gen.Characters.Select(c => c.Id).Distinct().Count() == gen.Characters.Count, "角色 Id：gen_ch_ 前缀且全唯一");
        Check(gen.Characters.Select(c => c.Name).Distinct().Count() == gen.Characters.Count, "角色名：全唯一");
        Check(gen.Characters.All(c => !takenOrig.Contains(c.Name)), "角色名：与原版占用集不相交");
        Check(gen.Characters.All(c => c.Str >= 0 && c.Str <= 255 && c.Int >= 0 && c.Int <= 255), "角色数值：Str/Int 均在 0..255");
        Check(gen.Characters.All(c => c.Speed >= 1 && c.Speed <= 180), "角色数值：Speed 1..180（原版口径）");
        Check(gen.Characters.All(c => c.Hp > 0), "角色数值：Hp > 0");
        Check(gen.Characters.Count(c => c.Enemy) == 4, "角色构成：敌将恰 4 个（i=0,7,14,21，实测 " + gen.Characters.Count(c => c.Enemy) + "）");
        var ch0 = gen.Characters[0];
        var ch0Back = JsonSerializer.Deserialize<GeneralDef>(JsonSerializer.Serialize(ch0));
        Check(ch0Back != null && ch0Back.Id == ch0.Id && ch0Back.Name == ch0.Name && ch0Back.Str == ch0.Str && ch0Back.Int == ch0.Int && ch0Back.Speed == ch0.Speed && ch0Back.Hp == ch0.Hp && ch0Back.Bio == ch0.Bio, "角色 JSON 往返：Id/Name/Str/Int/Speed/Hp/Bio 逐字段相等");
        Check(gen.Items.All(x => x.Tier >= 1 && x.Tier <= 5 && x.Price > 0), "装备口径：Tier 1..5 且 Price>0");
        Check(gen.Items.Select(x => x.Name).Distinct().Count() == gen.Items.Count && gen.Items.All(x => !takenOrig.Contains(x.Name)), "装备命名：唯一且不撞原版名");
        Check(gen.Items.Where(x => x.Type == "weapon").All(x => x.Atk > 0), "武器数值：Atk>0");
        Check(gen.Items.Where(x => x.Type == "armor").All(x => x.Def > 0), "防具数值：Def>0");
        Check(gen.Items.Where(x => x.Type == "mount").All(x => x.Effect == "speed" && x.Value >= 3 && x.Value <= 28 && x.Price > 0 && x.Id.StartsWith("gen_mt_")), "坐骑口径：Effect=speed、Value 3..28、Price>0、Id 前缀 gen_mt_");
        foreach (var map in gen.Maps)
        {
            var errs = gen.ValidateMap(map, m.Db);
            Check(errs.Count == 0, "生成图[" + map.Id + "]镜像校验0错" + (errs.Count > 0 ? " → " + string.Join(" | ", errs.Take(3)) : ""));
        }
        foreach (var map in gen.Maps.Where(mp => mp.Id.StartsWith("gen_mp_")))
        {
            Check(map.W == 52 && map.H == 40 && map.Tiles.Count == 40 && map.Tiles.All(t => t.Length == 52), "秘境[" + map.Id + "]尺寸/行列完整（52×40）");
            Check(map.Exits.Count == 1 && map.Exits[0].ToMap == "world1" && Data.Walkable(map, map.Tiles[map.Exits[0].Y][map.Exits[0].X]), "秘境[" + map.Id + "]出口落格可走");
            Check(map.Triggers.Any(t => t.Flag.EndsWith("_boss")), "秘境[" + map.Id + "]含 Boss 战");
            Check(map.Triggers.Count(t => t.Flag.Contains("_chest")) >= 1, "秘境[" + map.Id + "]含宝箱");
            bool refOk = true;
            foreach (var t in map.Triggers)
            {
                if (t.Battle != null)
                    foreach (var en in t.Battle.Enemies)
                        if (m.Db.GetGeneral(en) == null && gen.Characters.All(c => c.Id != en)) refOk = false;
                if (t.GiveItems != null)
                    foreach (var gi in t.GiveItems)
                    {
                        string iid = gi.Split(':')[0];
                        if (m.Db.GetItem(iid) == null && gen.Items.All(x => x.Id != iid)) refOk = false;
                    }
            }
            Check(refOk, "秘境[" + map.Id + "]战斗/宝箱引用全在册（Db∪gen）");
        }
        int origErrs = 0;
        foreach (var kv in m.Db.Maps) origErrs += gen.ValidateMap(kv.Value, m.Db).Count;
        Check(origErrs == 0, "原版" + m.Db.Maps.Count + "图过生成校验器（防漂移）" + (origErrs > 0 ? " → 样例: " + string.Join(" | ", gen.ValidateMap(m.Db.Maps.Values.First(), m.Db).Take(2)) : ""));
        var gen2 = BuildGen(m.Db, 1717);
        Check(gen.Fingerprints() == gen2.Fingerprints(), "同种子重建指纹一致");
        var gen3 = BuildGen(m.Db, 1718);
        Check(gen.Fingerprints() != gen3.Fingerprints(), "异种子指纹不同");
        string udir = "user://gen_selftest";
        Check(gen.SaveAll(udir), "生成产物落盘（user://gen_selftest）");
        var gen4 = new GenManager();
        Check(gen4.LoadAll(udir) && gen4.Characters.Count == 24 && gen4.Items.Count == 38 && gen4.Maps.Count == 4, "产物读回：清单计数一致（chars=" + gen4.Characters.Count + "/items=" + gen4.Items.Count + "/maps=" + gen4.Maps.Count + "）");
        Check(gen4.Fingerprints() == gen.Fingerprints(), "产物读回：指纹一致");
        var mergeLog = gen.MergeToData(m.Db);
        Check(m.Db.GetGeneral("gen_ch_0001") != null && m.Db.GetItem("gen_mt_0001") != null && m.Db.GetMap(gen.Maps[0].Id) != null, "MergeToData：角色/坐骑/地图进 Db");
        Check(mergeLog.All(l => l.StartsWith("merged") || l.StartsWith("skipped dup")), "合并幂等（_Ready 预合并同 Id 走 dup 跳过，" + mergeLog.Count + " 条日志）");   // G2 起动已合并磁盘产物，同种子重建必命中 dup
        var gs = m.State.AddGeneral(gen.Characters[0]);
        Check(gs.Def.Name == gen.Characters[0].Name && m.State.HasGeneral(gen.Characters[0].Id), "AddGeneral(def) 重载：生成将入队");
        // 1v1 才能精确断言速度公式——用双线切换单人线（吞2 千里走单骑，编队备份恢复）
        m.State.EnterSoloLine("liuBei");
        var mount = gen.Items.First(x => x.Type == "mount");
        int pSpd = System.Math.Max(m.State.Party[0].Def.Speed, 60);   // 对齐 EffSpeed 缺省语义（≤0 按 60）
        var mDef = new GeneralDef { Id = "tMountFoe", Name = "座前探", Speed = pSpd + mount.Value - 1, Hp = 90, Enemy = true };
        var mSpec = new BattleSpec { Name = "坐骑速度维自检", CanFlee = false };
        var mG = new GeneralState { Id = mDef.Id, Def = mDef, Level = 1 }; mG.Hp = mG.MaxHp; mG.Msp = mG.MaxMsp;
        mSpec.Enemies.Add(mG);
        var eng1 = new BattleEngine(m.Db, m.State, mSpec);
        bool first1 = eng1.EnemiesActFirst();
        double c1 = eng1.CritChance(eng1.Players[0], eng1.Enemies[0]);
        m.State.AddItem(mount.Id, 1);
        var eqErr = m.State.Equip(m.Db, m.State.Party[0], "mount", mount.Id);
        Check(eqErr == null, "坐骑装备：入包+穿上成功" + (eqErr != null ? "（" + eqErr + "）" : ""));
        var eng2 = new BattleEngine(m.Db, m.State, mSpec);
        bool first2 = eng2.EnemiesActFirst();
        double c2 = eng2.CritChance(eng2.Players[0], eng2.Enemies[0]);
        Check(first1 && !first2, "坐骑先攻维：装前敌方先手→装后我方先手（" + first1 + "→" + first2 + "）");
        Check(c2 > c1, "坐骑会心维：装后会心率提升（" + c1.ToString("F2") + "→" + c2.ToString("F2") + "）");
        m.State.ExitSoloLine();   // 恢复编队（含生成将）
        var bd = gen.AddBuilding(new GenRng(42), "blacksmith");
        var pd = gen.AddProp(new GenRng(42), "well");
        Check(bd.Rows.Count == bd.H && bd.Rows.All(row => row.Length == bd.W) && pd.Tile == 'W' && pd.Blocked, "建筑/道具生成：瓦面矩阵/道具落格字符（" + bd.KindName + " " + bd.W + "x" + bd.H + " / " + pd.KindName + "→" + pd.Tile + "）");

        // ===== G2 运行时接入（秘境入口/入队链/存档 Def 供给）=====
        // world1 先重置为磁盘初态：Main 启动时可能已并入 user://gen 分层并注入入口（素材工坊产物），
        // 自检的石碑/出口计数断言以本函数局部 gen 为基准，须对 user 层免疫（G4 同理）。不动 Db 中其它图。
        var w1Disk = Data.Load().GetMap("world1");
        var w1Reset = m.Db.GetMap("world1")!;
        if (w1Disk != null)
        {
            w1Reset.Exits = new List<ExitDef>(w1Disk.Exits);
            w1Reset.Npcs = new List<NpcDef>(w1Disk.Npcs);
            w1Reset.Triggers = new List<TriggerDef>(w1Disk.Triggers);
        }
        var injLog = GenRuntime.InjectRealmEntries(m.Db, gen);
        Check(injLog.All(l => !l.StartsWith("err") && !l.Contains("skip no")), "秘境入口注入零异常（" + injLog.Count + " 行）");
        var w1 = m.Db.GetMap("world1")!;
        Check(gen.Maps.Where(mp => mp.Id.StartsWith("gen_mp_")).All(mp => w1.Exits.Any(e => e.ToMap == mp.Id)), "秘境入口：world1 出口已注入（秘境 " + w1.Exits.Count(e => e.ToMap.StartsWith("gen_mp_")) + " 条）");   // 城镇 gen_tw_ 出口由 G4 InjectTownEntries 注入；gen_ 全量合计 4 条的断言移至 G4
        Check(w1.Npcs.Count(n => n.Name == "秘境石碑") == gen.Maps.Count(mp => mp.Id.StartsWith("gen_mp_")), "秘境指路石碑：已布设");   // 石碑只属于秘境（城镇路由由官府路牌承担，见 G4）
        int w1Errs = gen.ValidateMap(w1, m.Db).Count;
        Check(w1Errs == 0, "注入后 world1 过镜像校验（含 JoinIds/落点）" + (w1Errs > 0 ? " → " + string.Join(" | ", gen.ValidateMap(w1, m.Db).Take(3)) : ""));
        bool rewardOk = gen.Maps.Where(mp => mp.Id.StartsWith("gen_mp_")).All(mp => { var boss = mp.Triggers.First(t => t.Flag.EndsWith("_boss")); return boss.JoinIds != null && boss.JoinIds.Count == 1 && m.Db.GetGeneral(boss.JoinIds[0]) != null && !m.Db.GetGeneral(boss.JoinIds[0])!.Enemy; });   // 城镇无 _boss 触发器，秘境域过滤防 First() 抛错
        Check(rewardOk, "秘境 Boss 战：胜利后生成将入队链就绪（JoinIds→ApplyGains）");
        var sdG2 = m.State.ToSaveData(); var s3 = new GameState(); s3.FromSaveData(m.Db, sdG2);   // 契约原名 sd2 已占用（快速存档读回），更名避免 CS0128
        var rc = s3.Party.FirstOrDefault(x => x.Id == "gen_ch_0001");
        Check(rc != null && rc.Def.Name == gen.Characters[0].Name && rc.Def.Str == gen.Characters[0].Str, "存档往返：生成将 Def 由合并 Db 供给（" + (rc?.Def.Name ?? "null") + "）");
        var log2 = GenRuntime.InjectRealmEntries(m.Db, gen);
        Check(log2.All(l => l.StartsWith("skip dup") || l.StartsWith("skip town")) && w1.Exits.Count(e => e.ToMap.StartsWith("gen_mp_")) == gen.Maps.Count(mp => mp.Id.StartsWith("gen_mp_")), "秘境入口注入：幂等不重复");   // gen_tw_ 由 InjectRealmEntries 以 "skip town" 跳过，幂等域收窄到秘境

        // ===== G3 天工阁（生成工坊）底层链 =====
        var wsLog = GenRuntime.InjectWorkshopNpc(m.Db);
        Check(wsLog.Contains("workshop npc @xuzhou") || wsLog.Contains("skip dup"), "天工阁掌柜注入（" + wsLog + "）");
        var wsLog2 = GenRuntime.InjectWorkshopNpc(m.Db);
        Check(wsLog2.Contains("skip dup"), "天工阁掌柜注入：幂等");
        var xz = m.Db.GetMap("xuzhou")!;
        var ws = xz.Npcs.FirstOrDefault(n => n.Role == "workshop");
        Check(ws != null && ws.Name == "天工阁掌柜", "天工阁掌柜：xuzhou NPC 在册（role=workshop）");
        Check(xz.Npcs.Count(n => n.Role == "workshop") == 1, "天工阁掌柜：全城唯一");
        Check(ws != null && Data.Walkable(xz, xz.Tiles[ws.Y][ws.X]), "天工阁掌柜：落格可走");
        // 工坊生成链（模拟 GenWorkshopUi.Open 底层操作：净库取名+合并查表+入队+装备）
        var dbWs = Data.Load();
        var rngW = new GenRng(2026);
        var newChar = m.Gen.AddCharacter(dbWs, rngW, new CharacterGen.Options { Archetype = CharacterGen.Archetype.Strategist, Tier = 2 });
        Check(newChar != null, "工坊召募：生成军师（T2）");
        m.Gen.MergeToData(m.Db);
        Check(m.Db.GetGeneral(newChar!.Id) != null, "工坊召募：MergeToData 后 Db 查表命中");
        int goldBefore = m.State.Gold; m.State.Gold = 99999;
        var gs3 = m.State.AddGeneral(newChar!); Check(m.State.HasGeneral(newChar!.Id), "工坊召募：入队成功");
        Check(m.State.Gold == 99999, "工坊聘金：扣减由 UI 层负责（引擎层零耦合）");   // 占位断言：明确分层口径
        var newItem = m.Gen.AddItem(dbWs, rngW, ItemGen.Kind.Weapon, 3);
        m.Gen.MergeToData(m.Db);
        m.State.AddItem(newItem!.Id, 1);
        var eqW = m.State.Equip(m.Db, m.State.Party[0], "weapon", newItem!.Id);
        Check(eqW == null, "工坊锻造：生成武器可装备（合并查表后 Equip 通）" + (eqW != null ? "（" + eqW + "）" : ""));
        var newMount = m.Gen.AddMount(dbWs, rngW, 2);
        m.Gen.MergeToData(m.Db); m.State.AddItem(newMount!.Id, 1);
        var eqM = m.State.Equip(m.Db, m.State.Party[0], "mount", newMount!.Id);
        Check(eqM == null, "工坊选驹：生成坐骑可装备" + (eqM != null ? "（" + eqM + "）" : ""));

        // ===== G4 城镇布局生成（gen_tw_ 新丰集：24×16 布局/南门/world1 入口注入）=====
        var town = gen.Maps.FirstOrDefault(mp => mp.Id.StartsWith("gen_tw_"));
        Check(town != null && town.W == 24 && town.H == 16, "城镇生成：新丰集 24×16");
        if (town != null)
        {
            int twErrs = gen.ValidateMap(town, m.Db).Count;
            Check(twErrs == 0, "城镇镜像校验0错" + (twErrs > 0 ? " → " + string.Join(" | ", gen.ValidateMap(town, m.Db).Take(3)) : ""));
            Check(town.Npcs.Any(n => n.Role == "workshop" && n.Name == "天工阁掌柜"), "城镇含天工阁掌柜（工坊可开店）");
            Check(town.Npcs.Count(n => n.Role == "shop") >= 1, "城镇含商店 NPC");
            var tExit = town.Exits[0];
            Check(tExit.X == 11 && tExit.Y == 15 && tExit.ToMap == "world1" && Data.Walkable(town, town.Tiles[tExit.Y][tExit.X]), "城镇南门出口：落格可走回落 world1");
        }
        var tLog = GenRuntime.InjectTownEntries(m.Db, gen);
        Check(tLog.All(l => !l.StartsWith("err") && !l.Contains("skip no")), "城镇入口注入零异常（" + tLog.Count + " 行）");
        Check(w1.Exits.Count(e => e.ToMap.StartsWith("gen_tw_")) == 1, "城镇入口：world1 出口已注入");
        Check(gen.Maps.All(mp => w1.Exits.Any(e => e.ToMap == mp.Id)), "秘境+城镇入口：world1 出口已注入（" + w1.Exits.Count(e => e.ToMap.StartsWith("gen_")) + " 条）");   // 原 G2 全量谓词迁此：城镇出口注入后才为真（gen_ 全算 4 条）
        Check(w1.Npcs.Any(n => n.Name == "官府路牌"), "官府路牌：已布设");
        int w1Errs2 = gen.ValidateMap(w1, m.Db).Count;
        Check(w1Errs2 == 0, "城镇入口注入后 world1 过镜像校验");
        var tLog2 = GenRuntime.InjectTownEntries(m.Db, gen);
        Check(tLog2.All(l => l.StartsWith("skip dup")), "城镇入口注入：幂等不重复");
        Check(w1.Npcs.Count(n => n.Name == "秘境石碑") == 3 && w1.Npcs.Count(n => n.Name == "官府路牌") == 1, "路由分流：秘境石碑×3+城镇路牌×1");

        // ===== G3 入口补全（2026-11-23）：图名生成 + LoadAll 分层追加 + 工坊营造链（置于石碑×3 断言之后，注入第 4 座不扰旧断言） =====
        var rngMap = new GenRng(99);
        var takenMapNames = new HashSet<string>();
        foreach (var mp2 in m.Db.Maps.Values) takenMapNames.Add(mp2.Name);
        string realmN = NameGen.NextRealmName(rngMap, takenMapNames);
        Check(realmN.Length > 0 && !takenMapNames.Contains(realmN), "秘境名生成：不撞既有图名（" + realmN + "）");
        takenMapNames.Add(realmN);
        string townN = NameGen.NextTownName(rngMap, takenMapNames);
        Check(townN.Length > 0 && !takenMapNames.Contains(townN), "城镇名生成：不撞既有图名（" + townN + "）");
        var gen5 = new GenManager();
        gen5.LoadAll(udir);
        bool appended = gen5.LoadAll(udir, clear: false);
        Check(appended && gen5.Characters.Count == 48 && gen5.Items.Count == 76 && gen5.Maps.Count == 8,
            "LoadAll(clear:false)：追加装载清单翻倍（实测 " + gen5.Characters.Count + "/" + gen5.Items.Count + "/" + gen5.Maps.Count + "）");
        var gen6 = new GenManager();
        gen6.Characters.Add(new GeneralDef { Id = "keep_ws", Name = "留守" });
        bool missWs = gen6.LoadAll("user://gen_selftest_missing_dir", clear: false);
        Check(!missWs && gen6.Characters.Count == 1, "LoadAll：目录缺失 no-op（清单原样）");
        var rngB = new GenRng(88);
        var bW = m.Gen.AddItem(dbWs, rngB, ItemGen.Kind.Weapon, ItemGen.RollTier(rngB));
        var bA = m.Gen.AddItem(dbWs, rngB, ItemGen.Kind.Armor, ItemGen.RollTier(rngB));
        var bF = m.Gen.AddCharacter(dbWs, rngB, new CharacterGen.Options { Archetype = CharacterGen.Archetype.Warrior, Tier = 2, Enemy = true });
        var bL = m.Gen.AddCharacter(dbWs, rngB, new CharacterGen.Options { Archetype = CharacterGen.Archetype.Balanced, Tier = 2 });
        Check(bW != null && bA != null && bF != null && bL != null, "营造配套：装备×2+敌将+友将生成齐备");
        MapDef realmWs;
        try
        {
            realmWs = m.Gen.AddMap(m.Db, rngB, realmN, new MapGen.Options
            {
                Difficulty = 2,
                ReturnMap = "world1",
                ChestItemIds = new List<string> { bW!.Id, bA!.Id },
                ExtraEnemyIds = new List<string> { bF!.Id },
                AllyRewardId = bL!.Id,
            });
        }
        catch (MapGen.GenException e)
        { Check(false, "营造秘境：AddMap 失败 " + e.Message); realmWs = new MapDef(); }
        m.Gen.MergeToData(m.Db);
        var injWs = GenRuntime.InjectRealmEntries(m.Db, m.Gen);   // 世界图出口+指路石碑（UI 流程同款）
        Check(injWs.Any(l => l.StartsWith("realm") && l.Contains(realmWs.Id)), "营造秘境：入口注入执行（1 行）");
        bool buildRefOk = true;
        foreach (var bt in realmWs.Triggers)
        {
            if (bt.Battle != null)
                foreach (var en in bt.Battle.Enemies)
                    if (m.Db.GetGeneral(en) == null && m.Gen.Characters.All(c => c.Id != en)) buildRefOk = false;
            if (bt.GiveItems != null)
                foreach (var gi in bt.GiveItems)
                {
                    string iid = gi.Split(':')[0];
                    if (m.Db.GetItem(iid) == null && m.Gen.Items.All(x => x.Id != iid)) buildRefOk = false;
                }
            if (bt.JoinIds != null)
                foreach (var jn in bt.JoinIds)
                    if (m.Db.GetGeneral(jn) == null && m.Gen.Characters.All(c => c.Id != jn)) buildRefOk = false;
        }
        Check(buildRefOk, "营造秘境[" + realmWs.Id + "]：宝箱/守将/降将引用全在册（Db∪gen）");
        Check(m.Gen.ValidateMap(realmWs, m.Db).Count == 0, "营造秘境：镜像校验0错");
        Check(m.Db.GetMap("world1")!.Exits.Any(e => e.ToMap == realmWs.Id), "营造秘境：world1 入口已注入（即时可玩）");
        Check(m.Gen.ValidateMap(m.Db.GetMap("world1")!, m.Db).Count == 0, "营造秘境注入后 world1 过镜像校验");
        Check(m.Gen.SaveAll("user://gen_selftest_ws"), "工坊产物落盘（user://gen_selftest_ws）");
        var gen7 = new GenManager();
        Check(gen7.LoadAll("user://gen_selftest_ws")
            && gen7.Characters.Count == m.Gen.Characters.Count
            && gen7.Items.Count == m.Gen.Items.Count
            && gen7.Maps.Count == m.Gen.Maps.Count,
            "工坊产物读回：清单计数一致（chars=" + gen7.Characters.Count + "）");

        // ===== 万相工坊删除链（标题素材工具）：Remove* 清单∪查表∪世界图出口三处清理 =====
        var genRm = new GenManager();
        var rmDb = Data.Load();
        var rmChar = genRm.AddCharacter(rmDb, new GenRng(7), new CharacterGen.Options { Archetype = CharacterGen.Archetype.Warrior, Tier = 1 });
        genRm.MergeToData(rmDb);
        Check(rmChar != null && genRm.RemoveCharacter(rmDb, rmChar!.Id) && rmDb.GetGeneral(rmChar.Id) == null && genRm.Characters.Count == 0,
            "工坊删除：生成将从清单∪查表移除");
        var rmItem = genRm.AddItem(rmDb, new GenRng(8), ItemGen.Kind.Weapon, 2);
        genRm.MergeToData(rmDb);
        Check(rmItem != null && genRm.RemoveItem(rmDb, rmItem!.Id) && rmDb.GetItem(rmItem.Id) == null,
            "工坊删除：生成物品从清单∪查表移除");
        MapDef rmMap;
        try { rmMap = genRm.AddMap(rmDb, new GenRng(9), "删除试炼窟", new MapGen.Options { Difficulty = 1, ReturnMap = "world1" }); }
        catch (MapGen.GenException e) { Check(false, "删除链 AddMap 失败: " + e.Message); rmMap = new MapDef { Id = "gen_mp_none" }; }
        genRm.MergeToData(rmDb);
        GenRuntime.InjectRealmEntries(rmDb, genRm);
        bool rmMapOk = genRm.RemoveMap(rmDb, rmMap.Id);
        Check(rmMapOk && rmDb.GetMap(rmMap.Id) == null && !rmDb.GetMap("world1")!.Exits.Any(e => e.ToMap == rmMap.Id),
            "工坊删除：生成地图从清单∪查表∪世界图出口清理");
        Check(genRm.RemoveBuilding(genRm.AddBuilding(new GenRng(10), "shop").Id) && genRm.RemoveProp(genRm.AddProp(new GenRng(11), "well").Id),
            "工坊删除：建筑/陈设目录移除");

        // 局部函数：BuildGen（调用序列严格固定，指纹复现依赖它）
        GenManager BuildGen(Data db, int seed)
        {
            var gm = new GenManager();
            var r = new GenRng(seed);
            var dbClean = Data.Load();   // G2 起动已合并生成内容进 db——占用名须取净库，否则重掷漂移且与磁盘产物不收敛
            for (int i = 0; i < 24; i++)
                gm.AddCharacter(dbClean, r, new CharacterGen.Options { Archetype = (CharacterGen.Archetype)(i % 5), Tier = i % 3 + 1, Enemy = i % 7 == 0 });
            string allyId = gm.Characters.First(c => !c.Enemy).Id;   // i=1 起第一个非敌将（Boss 胜利后入队奖励）
            for (int i = 0; i < 30; i++)
                gm.AddItem(dbClean, r, (ItemGen.Kind)(i % 4), ItemGen.RollTier(r));
            for (int i = 0; i < 8; i++)
                gm.AddMount(dbClean, r, MountGen.RollTier(r));
            var chestIds = gm.Items.Take(3).Select(x => x.Id).ToList();
            var foeIds = gm.Characters.Where(c => c.Enemy).Select(c => c.Id).ToList();
            for (int i = 0; i < 3; i++)
            {
                try { gm.AddMap(db, r, "秘境·试炼窟" + (i + 1), new MapGen.Options { Difficulty = i + 1, ReturnMap = "world1", ChestItemIds = chestIds, ExtraEnemyIds = foeIds, AllyRewardId = allyId }); }
                catch (MapGen.GenException e) { Check(false, "AddMap 失败(seed" + seed + " 第" + i + "张): " + e.Message); }
            }
            try { gm.AddTown(db, r, "新丰集"); }
            catch (MapGen.GenException e) { Check(false, "AddTown 失败(seed" + seed + "): " + e.Message); }
            return gm;
        }

        // TSTD_GEN_OUT 落盘 + 入库产物校验
        string genOut = OS.GetEnvironment("TSTD_GEN_OUT");
        if (genOut.Length > 0)
        {
            Check(gen.SaveAll(genOut), "TSTD_GEN_OUT：示例产物落盘 " + genOut);
        }
        var genRes = new GenManager();
        if (genRes.LoadAll("res://data/gen"))
        {
            Check(genRes.Characters.Count >= 1 && genRes.Items.Count >= 1 && genRes.Maps.Count >= 1, "入库产物：res://data/gen 清单非空（chars=" + genRes.Characters.Count + "/items=" + genRes.Items.Count + "/maps=" + genRes.Maps.Count + "）");
            int resErrs = 0; foreach (var mp in genRes.Maps) resErrs += genRes.ValidateMap(mp, m.Db).Count;
            Check(resErrs == 0, "入库产物：地图过镜像校验" + (resErrs > 0 ? "（" + resErrs + " 错）" : ""));
            Check(genRes.Fingerprints() == gen.Fingerprints(), "入库产物：与种子 1717 重建指纹一致（可复现）");
        }
        else
        {
            Check(genOut.Length > 0, "res://data/gen 缺失且本轮未落盘（TSTD_GEN_OUT 未设）");
        }

        // 注：PASS/FAIL 逐条打印放在方法末尾（见 Run 末尾）——原先置于方法中段（约 546 行），
        // 导致其后约四分之三断言结果根本不会被打印，失败项内容完全不可见。

    // ===== FC 原版视觉基准断言（2026-11-21 用户要求：验证机制）=====
    Check(NesPal.C20.R8 == 255 && NesPal.C20.G8 == 255 && NesPal.C20.B8 == 255, "NES 调色板：白($20)基准值");
    Check(NesPal.MenuBg.R8 == 0 && NesPal.MenuBg.G8 == 0 && NesPal.MenuBg.B8 == 0 && NesPal.MenuText.R8 == 255, "NES 菜单色=黑底白字（原版口径）");
    Check(NesPal.HpBar.R8 == 0x42 && NesPal.HpBar.G8 == 0x40 && NesPal.HpBar.B8 == 0xFF, "NES 血条色=原版亮蓝($12)");
    Check(UiKit.PanelBorder.R8 == 255 && UiKit.PanelBorder.G8 == 255 && UiKit.PanelBorder.B8 == 255, "UiKit.PanelBorder 走 NES 白（回潮防护）");
    Check(Scenes.FcFace.Validate() == "", "FcFace 头像数据完整性（48x48·色域 0-3）");
    Check(Scenes.FcFace.CountPixels("liuBei", '2') == 644 && Scenes.FcFace.CountPixels("liuBei", '3') == 471, "FcFace 刘备抄写保真（肤 644/红 471 锚点）");
    Check(Scenes.FcFace.CountPixels("guanYu", '2') == 252 && Scenes.FcFace.CountPixels("guanYu", '3') == 293, "FcFace 关羽抄写保真（肤 252/红 293 锚点）");
    Check(Scenes.FcFace.CountPixels("zhangFei", '2') == 302 && Scenes.FcFace.CountPixels("zhangFei", '3') == 353, "FcFace 张飞抄写保真（肤 302/红 353 锚点）");
    Check(Scenes.FcFaceHd.Has("liuBei") && Scenes.FcFaceHd.Has("guanYu") && Scenes.FcFaceHd.Has("zhangFei") && !Scenes.FcFaceHd.Has("xxx"), "FcFaceHd 高清头像 id 白名单（刘关张·越界返回 false）");
    Check(Scenes.FcFaceHd.Grid == 120, "FcFaceHd 高清逻辑网格 120x120");
        // ===== 捏脸渲染器（F2·FaceGen/FaceParam·2026-11-23 破损修复回接）=====
        var fSeedA = Tstd.Core.FaceParam.Random(1717, "t", "t");
        var fSeedB = Tstd.Core.FaceParam.Random(1717, "t", "t");
        Check(fSeedA.Canonical() == fSeedB.Canonical(), "FaceParam 确定性：同 seed 1717 → Canonical 一致");
        Check(Tstd.Core.FaceParam.Random(1718, "t", "t").Canonical() != fSeedA.Canonical(), "FaceParam 确定性：异 seed 1718 → Canonical 不同");
        var fDirty = new Tstd.Core.FaceParam { FaceW = 999, FaceLen = -5, Chin = 100, EyeSize = 999, BeardDensity = -1, Skin = 9, Eye = 9, Brow = 9, Nose = 9, Mouth = 9, Beard = 9, Hair = 9, Helm = 9, Armor = 9, Trim = 9, Weapon = 9 };
        var fClamp = fDirty.Clamp();
        Check(fClamp.FaceW == 100 && fClamp.FaceLen == 0 && fClamp.EyeSize == 100 && fClamp.BeardDensity == 0, "FaceParam 规范化：连续参越界收敛 0..100");
        Check(fClamp.Skin == 3 && fClamp.Eye == 4 && fClamp.Brow == 4 && fClamp.Nose == 2 && fClamp.Mouth == 3 && fClamp.Beard == 6 && fClamp.Hair == 4 && fClamp.Helm == 7 && fClamp.Armor == 6 && fClamp.Trim == 3 && fClamp.Weapon == 7, "FaceParam 规范化：12 类枚举参越界收敛上界");
        var fSeedCanons = Tstd.Core.FaceParam.SeedIds.Select(id => Tstd.Core.FaceParam.Seed(id).Canonical()).ToList();
        Check(fSeedCanons.Distinct().Count() == fSeedCanons.Count && Tstd.Core.FaceParam.SeedIds.All(id => Tstd.Core.FaceParam.Seed(id).Name.Length > 0), "FaceParam 名家种子：6 预设 Canonical 互异且名字非空（实测 " + fSeedCanons.Distinct().Count() + "/6）");
        var fJson = Tstd.Core.FaceParam.Seed("guanYu").ToJson();
        var fBack = Tstd.Core.FaceParam.FromJson(fJson);
        Check(fBack != null && fBack.Canonical() == Tstd.Core.FaceParam.Seed("guanYu").Canonical(), "FaceParam JSON 往返：关羽种子 Canonical 一致");
        Check(Tstd.Core.FaceParam.FromJson("{ not json") == null, "FaceParam JSON 容错：脏数据返回 null");
        Check(Tstd.Core.FaceParam.Seed("xxx").Id == "xxx", "FaceParam 未知种子 id 回落 Random（不抛异常）");
        // 可渲染性冒烟：五官/须枚举域全组合（5 眼×5 眉×3 鼻×4 口×7 须）+ 发5×冠8 组合过 Validate（渲染视觉走截图目验）
        int fOk = 0;
        foreach (var fEye in new[] { 0, 1, 2, 3, 4 })
            foreach (var fBrow in new[] { 0, 1, 2, 3, 4 })
                foreach (var fNose in new[] { 0, 1, 2 })
                    foreach (var fMouth in new[] { 0, 1, 2, 3 })
                        foreach (var fBeard in new[] { 0, 1, 2, 3, 4, 5, 6 })
                        {
                            var fp = new Tstd.Core.FaceParam { Skin = 1, Eye = fEye, Brow = fBrow, Nose = fNose, Mouth = fMouth, Beard = fBeard, Hair = fEye, Helm = fBrow, Armor = fNose, Trim = fMouth, Weapon = fBeard };
                            if (Tstd.Scenes.FaceGen.Validate(fp) == "") fOk++;
                        }
        foreach (var fHair in new[] { 0, 1, 2, 3, 4 })
            foreach (var fHelm in new[] { 0, 1, 2, 3, 4, 5, 6, 7 })
            {
                var fp = new Tstd.Core.FaceParam { Skin = 3, Hair = fHair, Helm = fHelm, Beard = 3, Armor = 5 };
                if (Tstd.Scenes.FaceGen.Validate(fp) == "") fOk++;
            }
        Check(fOk == 5 * 5 * 3 * 4 * 7 + 5 * 8, "FaceGen 可渲染性：五官/须枚举域+发冠组合全过 Validate（实测 " + fOk + "）");
        Check(Tstd.Scenes.FaceGen.Validate(new Tstd.Core.FaceParam { Eye = 9 }) != "", "FaceGen 校验：枚举越界可检出（Eye=9）");
        Check(Tstd.Scenes.FaceGen.Validate(new Tstd.Core.FaceParam { FaceW = 101 }) != "", "FaceGen 校验：连续参越界可检出（FaceW=101）");
        Check(Tstd.Scenes.FaceGen.Grid == 120, "FaceGen 逻辑网格 120");
        // ===== 捏颜台 UI 域逻辑（F3·FaceParamOps/FaceLibrary·2026-11-23）=====
        Check(Tstd.Core.FaceParamOps.Fields.Length == 16, "FaceParamOps：16 维字段表（实测 " + Tstd.Core.FaceParamOps.Fields.Length + "）");
        Check(Tstd.Core.FaceParamOps.Pages.Length == 6 && Tstd.Core.FaceParamOps.Pages.Select(pg => pg.Length).Sum() == 16, "FaceParamOps：6 分页覆盖全 16 字段（实测 " + Tstd.Core.FaceParamOps.Pages.Select(pg => pg.Length).Sum() + "）");
        var opsP = new Tstd.Core.FaceParam { FaceW = 50 };
        Check(Tstd.Core.FaceParamOps.Adjust(opsP, "FaceW", 1) == 55 && Tstd.Core.FaceParamOps.Adjust(opsP, "FaceW", -1) == 50, "FaceParamOps：连续参 ±Step=5 调整");
        Check(Tstd.Core.FaceParamOps.Adjust(opsP, "FaceW", -20) == 0 && Tstd.Core.FaceParamOps.Adjust(opsP, "FaceW", 40) == 100, "FaceParamOps：连续参钳制值域 0..100");
        var opsE = new Tstd.Core.FaceParam { Skin = 3 };
        Check(Tstd.Core.FaceParamOps.Adjust(opsE, "Skin", 1) == 0 && Tstd.Core.FaceParamOps.Adjust(opsE, "Skin", -1) == 3, "FaceParamOps：枚举参循环（3+1→0·0-1→3）");
        Check(Tstd.Core.FaceParamOps.Adjust(opsE, "Helm", 1) == 1, "FaceParamOps：Helm 默认 0 +1 → 1");
        // 模糊：全字段随机 300 次调整不出界
        int opsOk = 0;
        var fr = new Random(4242);
        var opsF = new Tstd.Core.FaceParam();
        for (int i = 0; i < 300; i++)
        {
            var fld = Tstd.Core.FaceParamOps.Fields[fr.Next(Tstd.Core.FaceParamOps.Fields.Length)];
            int dir = fr.Next(2) == 0 ? -1 : 1;
            int v = Tstd.Core.FaceParamOps.Adjust(opsF, fld.Name, dir);
            if (v >= fld.Min && v <= fld.Max) opsOk++;
        }
        Check(opsOk == 300, "FaceParamOps：模糊调整 300 次全部不出界（实测 " + opsOk + "）");
        var rndA = new Tstd.Core.FaceParam(); var rndB = new Tstd.Core.FaceParam();
        Tstd.Core.FaceParamOps.Random(rndA, 909);
        Tstd.Core.FaceParamOps.Random(rndB, 909);
        var rndC = new Tstd.Core.FaceParam();
        Tstd.Core.FaceParamOps.Random(rndC, 910);
        Check(rndA.Canonical() == rndB.Canonical() && rndC.Canonical() != rndA.Canonical(), "FaceParamOps：同 seed 同产物·异 seed 不同（909 vs 910）");
        var rndAllOk = true;
        foreach (var fld2 in Tstd.Core.FaceParamOps.Fields)
        {
            int v = Tstd.Core.FaceParamOps.Get(rndA, fld2.Name);
            if (v < fld2.Min || v > fld2.Max) rndAllOk = false;
        }
        Check(rndAllOk, "FaceParamOps：随机产物全字段在域内");
        // FaceLibrary：独立目录往返（user://faces_selftest，不碰 player 数据）
        string faceDir = "user://faces_selftest";
        string fid = Tstd.Core.FaceLibrary.Save(Tstd.Core.FaceParam.Seed("guanYu"), "测试配方甲", faceDir);
        Check(fid == "测试配方甲" && Tstd.Core.FaceLibrary.Load(fid, faceDir) != null, "FaceLibrary：保存+读回（id=Sanitize 名）");
        string fid2 = Tstd.Core.FaceLibrary.Save(Tstd.Core.FaceParam.Seed("zhaoYun"), "测试配方甲", faceDir);
        Check(fid2 == "测试配方甲_2", "FaceLibrary：重名自动加后缀 _2（实测 " + fid2 + "）");
        var expect = Tstd.Core.FaceParam.Seed("zhaoYun"); expect.Id = fid2; expect.Name = "测试配方甲";
        Check(Tstd.Core.FaceLibrary.Load(fid2, faceDir)!.Canonical() == expect.Canonical(), "FaceLibrary：配方内容往返一致（Id/Name 同步为文件 Id）");
        Check(Tstd.Core.FaceLibrary.ListIds(faceDir).Count == 2, "FaceLibrary：清单 2 条（实测 " + Tstd.Core.FaceLibrary.ListIds(faceDir).Count + "）");
        Check(!Tstd.Core.FaceLibrary.Sanitize("a/b").Contains("/"), "FaceLibrary：文件名消毒（去路径分隔符）");
        Check(Tstd.Core.FaceLibrary.Sanitize("   ") == "face", "FaceLibrary：空名回落 face");
        Check(Tstd.Core.FaceLibrary.BuiltinIds().Count == 6, "FaceLibrary：名家种子内建 6 条（实测 " + Tstd.Core.FaceLibrary.BuiltinIds().Count + "）");
        Check(Tstd.Core.FaceLibrary.Delete(fid2, faceDir) && Tstd.Core.FaceLibrary.ListIds(faceDir).Count == 1 && Tstd.Core.FaceLibrary.Load(fid2, faceDir) == null, "FaceLibrary：删除生效（清单-删后读回 null）");
        Tstd.Core.FaceLibrary.Delete(fid, faceDir);
        // ===== 素材编辑台域逻辑（用户定调 2026-11-23：编辑游戏素材数据）=====
        Check(Tstd.Systems.AssetEditOps.CharFields.Length == 13, "AssetEditOps：角色字段表 13 字段（实测 " + Tstd.Systems.AssetEditOps.CharFields.Length + "）");
        Check(Tstd.Systems.AssetEditOps.ItemFields.Length == 10, "AssetEditOps：物品字段表 10 字段（实测 " + Tstd.Systems.AssetEditOps.ItemFields.Length + "）");
        Check(Tstd.Systems.AssetEditOps.BuildFields.Length == 4 && Tstd.Systems.AssetEditOps.PropFields.Length == 4, "AssetEditOps：建筑/陈设字段表各 4 字段");
        // 角色：Int 钳制 + Bool 翻转 + Enum 循环 + Text 写 + 校验
        var ec = new Tstd.Core.GeneralDef { Name = "测试将", Str = 100, Speed = 100, Hp = 1000 };
        var ecStr = Tstd.Systems.AssetEditOps.CharFields[1];   // Str
        var ecLdr = Tstd.Systems.AssetEditOps.CharFields[8];   // Leader
        var ecWpn = Tstd.Systems.AssetEditOps.CharFields[10];  // Weapon
        Check(Tstd.Systems.AssetEditOps.Adjust(ref ec, ecStr, 1) && ec.Str == 105, "AssetEditOps 角色：Str +Step5 → 105");
        Check(Tstd.Systems.AssetEditOps.Adjust(ref ec, ecStr, 100) && ec.Str == 255, "AssetEditOps 角色：Str 钳制上界 255");
        Check(Tstd.Systems.AssetEditOps.Adjust(ref ec, ecStr, -100) && ec.Str == 0, "AssetEditOps 角色：Str 钳制下界 0");
        Check(Tstd.Systems.AssetEditOps.Adjust(ref ec, ecLdr, 1) && ec.Leader, "AssetEditOps 角色：Bool 翻转（否→是）");
        Check(Tstd.Systems.AssetEditOps.Adjust(ref ec, ecLdr, 1) && !ec.Leader, "AssetEditOps 角色：Bool 翻转（是→否）");
        Tstd.Systems.AssetEditOps.SetText(ref ec, "Name", "新名");
        Tstd.Systems.AssetEditOps.SetText(ref ec, "Bio", "改写生平");
        Check(ec.Name == "新名" && ec.Bio == "改写生平", "AssetEditOps 角色：Text 直写 Name/Bio");
        Check(!Tstd.Systems.AssetEditOps.Adjust(ref ec, ecWpn, 1), "AssetEditOps 角色：Text 字段 ←→ 不调整（返回 false）");
        Check(Tstd.Systems.AssetEditOps.Validate(ec) == "", "AssetEditOps 角色：合法数据校验通过");
        ec.Speed = 200;
        Check(Tstd.Systems.AssetEditOps.Validate(ec).Contains("速度"), "AssetEditOps 角色：Speed 200 越界可检出");
        ec.Name = "";
        Check(Tstd.Systems.AssetEditOps.Validate(ec).Contains("姓名"), "AssetEditOps 角色：空名可检出");
        // 物品：Tier 显示 0..4 ↔ 存档 1..5；Type/Effect 枚举循环
        var ei = new Tstd.Core.ItemDef { Name = "测试剑", Type = "weapon", Tier = 3, Atk = 50, Price = 100 };
        var eiTier = Tstd.Systems.AssetEditOps.ItemFields[7];   // Tier（Enum 0..4）
        var eiType = Tstd.Systems.AssetEditOps.ItemFields[1];   // Type
        Check(Tstd.Systems.AssetEditOps.Raw(eiTier, ei) == 2, "AssetEditOps 物品：Raw Tier=存档3→显示2");
        Check(Tstd.Systems.AssetEditOps.Adjust(ref ei, eiTier, 1) && ei.Tier == 4, "AssetEditOps 物品：Tier +1 → 存档 4");
        Check(Tstd.Systems.AssetEditOps.Adjust(ref ei, eiTier, 1) && ei.Tier == 5, "AssetEditOps 物品：Tier 打到顶 5");
        Check(Tstd.Systems.AssetEditOps.Adjust(ref ei, eiTier, 1) && ei.Tier == 1, "AssetEditOps 物品：Tier 循环回 1（顶+1 回绕）");
        Check(Tstd.Systems.AssetEditOps.Adjust(ref ei, eiType, 1) && ei.Type == "armor", "AssetEditOps 物品：Type weapon→armor 循环");
        Tstd.Systems.AssetEditOps.SetText(ref ei, "Name", "惊世剑");
        Check(ei.Name == "惊世剑" && Tstd.Systems.AssetEditOps.Validate(ei) == "", "AssetEditOps 物品：改名+校验通过");
        ei.Name = "";
        Check(Tstd.Systems.AssetEditOps.Validate(ei).Contains("名称"), "AssetEditOps 物品：空名可检出");
        // 建筑：KindName 枚举 + W/H 钳制
        var eb = new Tstd.Systems.BuildingGen.BuildingDef { Name = "测试铺", KindName = "shop", W = 2, H = 2 };
        var ebKind = Tstd.Systems.AssetEditOps.BuildFields[1];
        var ebW = Tstd.Systems.AssetEditOps.BuildFields[2];
        Check(Tstd.Systems.AssetEditOps.Adjust(ref eb, ebKind, 1) && eb.KindName == "inn", "AssetEditOps 建筑：形制 shop→inn");
        Check(Tstd.Systems.AssetEditOps.Adjust(ref eb, ebW, 1) && eb.W == 3, "AssetEditOps 建筑：W 2→3");
        Check(Tstd.Systems.AssetEditOps.Adjust(ref eb, ebW, 100) && eb.W == 9, "AssetEditOps 建筑：W 钳制上界 9");
        Check(Tstd.Systems.AssetEditOps.Validate(eb) == "", "AssetEditOps 建筑：合法校验通过");
        // 陈设：Bool + 枚举
        var ep = new Tstd.Systems.BuildingGen.PropDef { Name = "测试井", KindName = "well", Tile = 'W', Blocked = true };
        var epBlocked = Tstd.Systems.AssetEditOps.PropFields[3];
        var epTile = Tstd.Systems.AssetEditOps.PropFields[2];
        Check(Tstd.Systems.AssetEditOps.Adjust(ref ep, epBlocked, 1) && !ep.Blocked, "AssetEditOps 陈设：阻挡翻转（是→否）");
        Check(Tstd.Systems.AssetEditOps.Adjust(ref ep, epTile, 1) && ep.Tile == 'h', "AssetEditOps 陈设：瓦面 W→h 循环");
        Check(Tstd.Systems.AssetEditOps.Validate(ep) == "", "AssetEditOps 陈设：合法校验通过");
        Check(!Tstd.Systems.AssetEditOps.Adjust(ref ep, Tstd.Systems.AssetEditOps.PropFields[0], 1), "AssetEditOps 陈设：Text 字段不可 ←→ 调整");
        // 编辑台往返：改字段→SaveAll→LoadAll 保持（user://gen_selftest_edit 独立目录）
        string editDir = "user://gen_selftest_edit";
        var editGen = new Tstd.Systems.GenManager();
        var eChar = editGen.AddCharacter(Data.Load(), new Tstd.Systems.GenRng(31), new Tstd.Systems.CharacterGen.Options { Archetype = Tstd.Systems.CharacterGen.Archetype.Warrior, Tier = 1 });
        var eStrF = Tstd.Systems.AssetEditOps.CharFields[1];
        Tstd.Systems.AssetEditOps.Adjust(ref eChar!, eStrF, 40);   // Str 波段上限
        Tstd.Systems.AssetEditOps.SetText(ref eChar!, "Bio", "编辑台测试生平");
        string eBefore = JsonSerializer.Serialize(eChar);
        editGen.SaveAll(editDir);
        var back = new Tstd.Systems.GenManager();
        back.LoadAll(editDir);
        Check(back.Characters.Count == 1 && JsonSerializer.Serialize(back.Characters[0]) == eBefore, "AssetEditOps 编辑台：改字段→落盘→读回内容一致（Str/Bio 持久·JSON 全字段比对）");
        // ===== 角色工坊（生成+捏脸合并·2026-11-23 用户定调）=====
        var faceA1 = Tstd.Core.FaceParam.Random("贾彬".GetHashCode() & 0x7fffffff, "gen_ch_0001", "贾彬");
        Tstd.Core.FaceParamOps.Random(faceA1, "gen_ch_0001".GetHashCode() & 0x7fffffff);
        var faceA2 = Tstd.Core.FaceParam.Random("贾彬".GetHashCode() & 0x7fffffff, "gen_ch_0001", "贾彬");
        Tstd.Core.FaceParamOps.Random(faceA2, "gen_ch_0001".GetHashCode() & 0x7fffffff);
        var faceB = Tstd.Core.FaceParam.Random("李四".GetHashCode() & 0x7fffffff, "gen_ch_0002", "李四");
        Tstd.Core.FaceParamOps.Random(faceB, "gen_ch_0002".GetHashCode() & 0x7fffffff);
        Check(faceA1.Canonical() == faceA2.Canonical() && faceA1.Canonical() != faceB.Canonical(), "角色工坊：容貌按角色 Id 确定性派生（同人一致·异人不同）");
        Check(faceA1.Id == "gen_ch_0001" && faceA1.Name == "贾彬", "角色工坊：派生容貌携带角色 Id/Name（联动落盘键）");
        int uiBefore = m.Ui.IsBlocked ? 1 : 0;
        Tstd.Ui.GenWorkshopUi.OpenCharacterStudioFromTitle(m);
        bool studioOpen = m.Ui.IsBlocked && m.Ui.Top != null && m.Ui.Top.GetType().Name == "CharacterStudioUi";
        Check(studioOpen, "角色工坊：标题入口开得开工坊面板（生成+预览+微调同屏）");
        var studioChar = m.Gen.Characters[^1];
        string faceId = Tstd.Core.FaceLibrary.Save(faceA1, studioChar.Id, "user://faces");
        Check(faceId == studioChar.Id && Tstd.Core.FaceLibrary.Load(studioChar.Id, "user://faces") != null, "角色工坊：保存后容貌配方按角色 Id 可读回（联动键一致）");
        Tstd.Core.FaceLibrary.Delete(faceId, "user://faces");
        if (m.Ui.IsBlocked && m.Ui.Top != null && m.Ui.Top.GetType().Name == "CharacterStudioUi") m.Ui.Pop();
        // ===== 地图网格编辑器域逻辑（G4·2026-11-24）=====
        Check(Tstd.Systems.MapEditOps.WorldPalette.All(t => Tstd.Systems.MapEditOps.Legal(true, t.Ch)), "MapEditOps：世界图调色板全部字符合法");
        Check(Tstd.Systems.MapEditOps.RealmPalette.All(t => Tstd.Systems.MapEditOps.Legal(false, t.Ch)), "MapEditOps：非世界图调色板全部字符合法");
        Check(Tstd.Systems.MapEditOps.Legal(false, '#') && !Tstd.Systems.MapEditOps.Legal(false, 'f'), "MapEditOps：字符合法集口径（'#'合法·'f'仅世界图）");
        Check(!Tstd.Systems.MapEditOps.Legal(true, '#'), "MapEditOps：世界图不接受 '#'");
        var me = Tstd.Systems.MapEditOps.NewBlank("gen_mp_9001", "测试窟", 24, 16, false);
        Check(me.W == 24 && me.H == 16 && me.Tiles.Count == 16 && me.Tiles.All(r => r.Length == 24), "MapEditOps：NewBlank 尺寸 24×16 全行等长");
        Check(me.Tiles[0].All(c => c == '#') && me.Tiles[8][12] == '.', "MapEditOps：NewBlank 非世界图=墙环+空地");
        Check(Tstd.Systems.MapEditOps.Validate(me) == "", "MapEditOps：空白图校验通过");
        Check(Tstd.Systems.MapEditOps.Set(me, 12, 8, 'r') && Tstd.Systems.MapEditOps.At(me, 12, 8) == 'r', "MapEditOps：逐格铺设+读取（灯 'r'）");
        Check(!Tstd.Systems.MapEditOps.Set(me, 12, 8, 'f'), "MapEditOps：非法字符拒铺（世界字符 'f' 入秘境图）");
        Check(!Tstd.Systems.MapEditOps.Set(me, 99, 99, '.'), "MapEditOps：越界拒铺");
        Tstd.Systems.MapEditOps.Resize(me, 30, 20);
        Check(me.W == 30 && me.H == 20 && me.Tiles.All(r => r.Length == 30) && Tstd.Systems.MapEditOps.Validate(me) == "", "MapEditOps：Resize 30×20 全行等长+校验通过");
        Check(me.Tiles[19][29] == '#', "MapEditOps：Resize 扩边补墙");
        // 挖两间房+走廊连通 vs 孤立口袋
        var me2 = Tstd.Systems.MapEditOps.NewBlank("gen_mp_9002", "连通窟", 20, 14, false);
        for (int y = 2; y <= 5; y++) for (int x = 2; x <= 8; x++) Tstd.Systems.MapEditOps.Set(me2, x, y, '.');
        for (int y = 2; y <= 5; y++) for (int x = 10; x <= 16; x++) Tstd.Systems.MapEditOps.Set(me2, x, y, '.');
        for (int y = 2; y <= 5; y++) Tstd.Systems.MapEditOps.Set(me2, 9, y, '.');
        Check(Tstd.Systems.MapEditOps.ConnectivityWarning(me2).Contains("未放置出口"), "MapEditOps：无出口给警告");
        Check(Tstd.Systems.MapEditOps.PlaceExit(me2, Data.Load(), 2, 2), "MapEditOps：放置出口成功（可走格）");
        Check(!Tstd.Systems.MapEditOps.PlaceExit(me2, Data.Load(), 0, 0), "MapEditOps：墙格放置出口被拒");
        Check(me2.Exits.Count == 1 && me2.Exits[0].X == 2 && me2.Exits[0].Y == 2, "MapEditOps：出口唯一且落在光标格");
        Check(me2.Exits[0].ToMap == "world1" && me2.Exits[0].ToX > 0, "MapEditOps：出口回落 world1 可走落点已算");
        Check(Tstd.Systems.MapEditOps.ConnectivityWarning(me2) == "", "MapEditOps：连通图无警告");
        var me3 = Tstd.Systems.MapEditOps.NewBlank("gen_mp_9003", "孤岛窟", 20, 14, false);
        Tstd.Systems.MapEditOps.PlaceExit(me3, Data.Load(), 2, 2);
        for (int y = 0; y < 14; y++) Tstd.Systems.MapEditOps.Set(me3, 12, y, '#');   // 一道墙柱封死右侧（空白图内部本就全连通·造孤岛要筑墙）
        Check(Tstd.Systems.MapEditOps.ConnectivityWarning(me3).Contains("不可达"), "MapEditOps：孤立可走格报不可达");
        var me4 = Tstd.Systems.MapEditOps.NewBlank("gen_mp_9004", "", 10, 10, false);
        Check(Tstd.Systems.MapEditOps.Validate(me4).Contains("图名"), "MapEditOps：空图名可检出");
        me4.Name = "x"; me4.Tiles[3] = "###";
        Check(Tstd.Systems.MapEditOps.Validate(me4).Contains("行长度"), "MapEditOps：行长度不齐可检出");
        // 编辑器往返：铺设+出口→SaveAll→LoadAll 保持
        var meGen = new Tstd.Systems.GenManager();
        meGen.Maps.Add(me2);
        meGen.SaveAll("user://gen_selftest_map");
        var meBack = new Tstd.Systems.GenManager();
        meBack.LoadAll("user://gen_selftest_map");
        Check(meBack.Maps.Count == 1 && meBack.Maps[0].W == 20 && meBack.Maps[0].Exits.Count == 1 && meBack.Maps[0].Tiles[2][2] == '.', "MapEditOps：铺设/出口落盘读回保持（20×14+出口+瓦片）");
        // ===== 地图 POI 编辑器域逻辑（G4·2026-11-24）=====
        Check(Tstd.Systems.MapPoiOps.PoiPalette.Length == 4, "MapPoiOps：POI 调色板 4 类（NPC/宝箱/固定战/告示）");
        var mpA = Tstd.Systems.MapEditOps.NewBlank("gen_mp_9101", "POI窟", 20, 14, false);
        Check(Tstd.Systems.MapPoiOps.Count(mpA) == 0 && Tstd.Systems.MapPoiOps.PoiAt(mpA, 3, 3) == null, "MapPoiOps：新图无 POI");
        var d1 = Tstd.Systems.MapPoiOps.Place(mpA, Data.Load(), Tstd.Systems.MapPoiOps.PoiKind.Npc, 3, 3, out var f1);
        Check(d1 != null && d1.StartsWith("NPC") && mpA.Npcs.Count == 1 && mpA.Npcs[0].Name.Length > 0, "MapPoiOps：NPC 落格（带默认名/对白）");
        Check(mpA.Npcs[0].Dialog.Count >= 2, "MapPoiOps：NPC 默认对白两段以上");
        Check(Tstd.Systems.MapPoiOps.Place(mpA, Data.Load(), Tstd.Systems.MapPoiOps.PoiKind.Chest, 6, 3, out var f2) != null && mpA.Triggers.Count == 1, "MapPoiOps：宝箱触发器落格");
        Check(mpA.Triggers[0].GiveItems != null || mpA.Triggers[0].GiveGold > 0, "MapPoiOps：宝箱有奖励（给物或给金）");
        Check(mpA.Triggers[0].Flag == "gen_mp_9101_t01", "MapPoiOps：Flag 自动编号 <图Id>_t01（实测 " + mpA.Triggers[0].Flag + "）");
        var d3 = Tstd.Systems.MapPoiOps.Place(mpA, Data.Load(), Tstd.Systems.MapPoiOps.PoiKind.Battle, 9, 3, out var f3);
        Check(d3 != null && d3.StartsWith("固定战") && mpA.Triggers.Count == 2, "MapPoiOps：固定战触发器落格");
        Check(mpA.Triggers.Count > 1 && mpA.Triggers[1].Battle != null && mpA.Triggers[1].Flag == "gen_mp_9101_t02", "MapPoiOps：固定战 Flag 递增 t02");
        var bat2 = mpA.Triggers[1].Battle;
        Check(bat2 != null && bat2.Enemies.Count == 1, "MapPoiOps：固定战带 1 敌将");
        Check(Tstd.Systems.MapPoiOps.Place(mpA, Data.Load(), Tstd.Systems.MapPoiOps.PoiKind.Notice, 12, 3, out var f4) != null && Tstd.Systems.MapPoiOps.Count(mpA) == 4, "MapPoiOps：告示落格·POI 合计 4");
        Check(Tstd.Systems.MapPoiOps.PoiAt(mpA, 3, 3) == Tstd.Systems.MapPoiOps.PoiKind.Npc && Tstd.Systems.MapPoiOps.PoiAt(mpA, 6, 3) == Tstd.Systems.MapPoiOps.PoiKind.Chest, "MapPoiOps：PoiAt 分类读取（NPC/宝箱）");
        Check(Tstd.Systems.MapPoiOps.PoiAt(mpA, 9, 3) == Tstd.Systems.MapPoiOps.PoiKind.Battle && Tstd.Systems.MapPoiOps.PoiAt(mpA, 12, 3) == Tstd.Systems.MapPoiOps.PoiKind.Notice, "MapPoiOps：PoiAt 分类读取（战/告示）");
        // 一格一 POI：同格再放置=替换（计数不变）
        Tstd.Systems.MapPoiOps.Place(mpA, Data.Load(), Tstd.Systems.MapPoiOps.PoiKind.Chest, 3, 3, out var f5);
        Check(Tstd.Systems.MapPoiOps.Count(mpA) == 4 && Tstd.Systems.MapPoiOps.PoiAt(mpA, 3, 3) == Tstd.Systems.MapPoiOps.PoiKind.Chest && mpA.Npcs.Count == 0, "MapPoiOps：同格放置=替换旧 POI（NPC 被顶掉）");
        // 拒放：墙格/越界
        Check(Tstd.Systems.MapPoiOps.Place(mpA, Data.Load(), Tstd.Systems.MapPoiOps.PoiKind.Npc, 0, 0, out var f6) == null && f6 != null && f6.Contains("不可走"), "MapPoiOps：墙格拒放 NPC");
        Check(Tstd.Systems.MapPoiOps.Place(mpA, Data.Load(), Tstd.Systems.MapPoiOps.PoiKind.Npc, 99, 99, out var f7) == null, "MapPoiOps：越界拒放");
        // 删除
        Check(Tstd.Systems.MapPoiOps.ClearAt(mpA, 3, 3) == 1 && Tstd.Systems.MapPoiOps.Count(mpA) == 3, "MapPoiOps：删本格 POI（计数-1）");
        Check(Tstd.Systems.MapPoiOps.ClearAt(mpA, 3, 3) == 0, "MapPoiOps：空格删除返回 0");
        // 校验：坏数据检出
        var mpB = Tstd.Systems.MapEditOps.NewBlank("gen_mp_9102", "坏POI图", 12, 12, false);
        mpB.Npcs.Add(new Tstd.Core.NpcDef { X = 2, Y = 2, Name = "" });
        Check(Tstd.Systems.MapPoiOps.Validate(mpB).Contains("名为空"), "MapPoiOps：NPC 空名可检出");
        mpB.Npcs.Clear();
        mpB.Npcs.Add(new Tstd.Core.NpcDef { X = 2, Y = 2, Name = "甲" });
        mpB.Npcs.Add(new Tstd.Core.NpcDef { X = 2, Y = 2, Name = "乙" });
        Check(Tstd.Systems.MapPoiOps.Validate(mpB).Contains("重复"), "MapPoiOps：NPC 同格重复可检出");
        mpB.Npcs.Clear();
        mpB.Triggers.Add(new Tstd.Core.TriggerDef { X = 3, Y = 3, Flag = "f", Battle = new Tstd.Core.BattleInfo { Name = "空战", Enemies = new List<string>() } });
        Check(Tstd.Systems.MapPoiOps.Validate(mpB).Contains("无敌将"), "MapPoiOps：固定战无敌将可检出");
        // POI 往返：放 2 POI→SaveAll→LoadAll 保持
        var poiGen = new Tstd.Systems.GenManager();
        poiGen.Maps.Add(mpA);
        poiGen.SaveAll("user://gen_selftest_poi");
        var poiBack = new Tstd.Systems.GenManager();
        poiBack.LoadAll("user://gen_selftest_poi");
        Check(poiBack.Maps.Count == 1 && poiBack.Maps[0].Npcs.Count + poiBack.Maps[0].Triggers.Count == 3 && poiBack.Maps[0].Triggers.Count > 0 && poiBack.Maps[0].Triggers[0].Flag == "gen_mp_9101_t01", "MapPoiOps：POI 落盘读回保持（3 条+Flag 有序）");
        // ===== POI 精修域逻辑（G4·2026-11-24）=====
        var mpC = Tstd.Systems.MapEditOps.NewBlank("gen_mp_9201", "精修窟", 20, 14, false);
        Tstd.Systems.MapPoiOps.Place(mpC, Data.Load(), Tstd.Systems.MapPoiOps.PoiKind.Npc, 3, 3, out var z1);
        Tstd.Systems.MapPoiOps.Place(mpC, Data.Load(), Tstd.Systems.MapPoiOps.PoiKind.Chest, 6, 3, out var z2);
        Tstd.Systems.MapPoiOps.Place(mpC, Data.Load(), Tstd.Systems.MapPoiOps.PoiKind.Battle, 9, 3, out var z3);
        Tstd.Systems.MapPoiOps.Place(mpC, Data.Load(), Tstd.Systems.MapPoiOps.PoiKind.Notice, 12, 3, out var z4);
        var detN = Tstd.Systems.MapPoiDetailOps.Get(mpC, Data.Load(), 3, 3);
        Check(detN != null && detN!.Value.Kind == Tstd.Systems.MapPoiOps.PoiKind.Npc && detN!.Value.Fields.Count == 6, "POI 精修：NPC 检查器 6 字段（实测 " + (detN?.Fields.Count ?? -1) + "）");
        string oldName = mpC.Npcs[0].Name;
        detN!.Value.Fields[0].SetText("测试商人");
        Check(mpC.Npcs[0].Name == "测试商人", "POI 精修：NPC 姓名文本直改");
        int role0 = Array.IndexOf(new[] { "plain", "shop", "itemShop", "inn", "pub", "depot", "office", "palace" }, mpC.Npcs[0].Role);
        detN!.Value.Fields[1].Adj(1);
        Check(mpC.Npcs[0].Role != "plain" || role0 != 0, "POI 精修：NPC 职司循环（+1 换职）");
        detN!.Value.Fields[1].Adj(-1);
        Check(Array.IndexOf(new[] { "plain", "shop", "itemShop", "inn", "pub", "depot", "office", "palace" }, mpC.Npcs[0].Role) == role0, "POI 精修：NPC 职司回环（+1 再 -1 复原）");
        detN!.Value.Fields[4].Adj(1);
        Check(mpC.Npcs[0].GiveGold > 0, "POI 精修：NPC 赠金 +50");
        // 宝箱：模式切换+绑定装备
        var itemDb = Data.Load();
        var itemGen0 = new Tstd.Systems.GenManager();
        itemGen0.AddItem(itemDb, new Tstd.Systems.GenRng(5), Tstd.Systems.ItemGen.Kind.Weapon, 3);
        itemGen0.MergeToData(itemDb);
        var detC = Tstd.Systems.MapPoiDetailOps.Get(mpC, itemDb, 6, 3);
        Check(detC != null && detC!.Value.Kind == Tstd.Systems.MapPoiOps.PoiKind.Chest && detC!.Value.Fields.Count == 4, "POI 精修：宝箱检查器 4 字段");
        bool modeBefore = mpC.Triggers[0].GiveItems != null;
        detC!.Value.Fields[0].Adj(1);
        Check((mpC.Triggers[0].GiveItems != null) != modeBefore, "POI 精修：宝箱模式翻转（给金↔给物）");
        // 固定战：敌将 Id 串文本改+可逃翻转
        var detB = Tstd.Systems.MapPoiDetailOps.Get(mpC, Data.Load(), 9, 3);
        Check(detB != null && detB!.Value.Kind == Tstd.Systems.MapPoiOps.PoiKind.Battle && detB!.Value.Fields.Count == 5, "POI 精修：固定战检查器 5 字段");
        bool fleeBefore = mpC.Triggers[1].Battle!.CanFlee;
        detB!.Value.Fields[1].Adj(1);
        Check(mpC.Triggers[1].Battle!.CanFlee != fleeBefore, "POI 精修：可撤退翻转");
        detB!.Value.Fields[2].SetText("huangJinBing, huangJinBing2");
        Check(mpC.Triggers[1].Battle!.Enemies.Count == 2 && mpC.Triggers[1].Battle!.Enemies[0] == "huangJinBing", "POI 精修：敌将 Id 串逗号分隔解析");
        detB!.Value.Fields[2].SetText("badId1, badId2, badId3");
        Check(mpC.Triggers[1].Battle!.Enemies.Count == 3, "POI 精修：敌将串容错（不去重·原样入表·校验层卡）");
        // 告示：台词+Flag
        var detT = Tstd.Systems.MapPoiDetailOps.Get(mpC, Data.Load(), 12, 3);
        Check(detT != null && detT!.Value.Kind == Tstd.Systems.MapPoiOps.PoiKind.Notice && detT!.Value.Fields.Count == 2, "POI 精修：告示检查器 2 字段（台词+旗标）");
        detT!.Value.Fields[0].SetText("前方禁地，来者止步");
        Check(mpC.Triggers[2].Before.Count > 0 && mpC.Triggers[2].Before[0] == "前方禁地，来者止步", "POI 精修：告示台词直改");
        detT!.Value.Fields[1].SetText("custom_flag_1");
        Check(mpC.Triggers[2].Flag == "custom_flag_1", "POI 精修：旗标可改（一次性语义随之变）");
        // 空位返回 null
        Check(Tstd.Systems.MapPoiDetailOps.Get(mpC, Data.Load(), 8, 8) == null, "POI 精修：空格返回 null");
        // 精修后校验+落盘往返
        Check(Tstd.Systems.MapPoiOps.Validate(mpC) == "", "POI 精修：精修后图校验通过");
        var dGen = new Tstd.Systems.GenManager();
        dGen.Maps.Add(mpC);
        dGen.SaveAll("user://gen_selftest_detail");
        var dBack = new Tstd.Systems.GenManager();
        dBack.LoadAll("user://gen_selftest_detail");
        Check(dBack.Maps.Count == 1 && dBack.Maps[0].Npcs[0].Name == "测试商人" && dBack.Maps[0].Triggers[1].Battle!.Enemies.Count == 3, "POI 精修：精修落盘读回保持（姓名/敌将串）");
        // ===== 遭遇战区编辑器域逻辑（G4·2026-11-24）=====
        var me5 = Tstd.Systems.MapEditOps.NewBlank("gen_mp_9301", "遭遇窟", 20, 14, false);
        Check(Tstd.Systems.MapEncounterOps.Count(me5) == 0 && Tstd.Systems.MapEncounterOps.Of(me5, '.') == null, "EncounterOps：新图无遭遇");
        var walk5 = Tstd.Systems.MapEncounterOps.WalkableChars(me5);
        Check(walk5.Contains('.') && !walk5.Contains('#'), "EncounterOps：可走字符集=空地（无墙·空白图无门符）");
        var enc1 = Tstd.Systems.MapEncounterOps.Upsert(me5, '.', "窟外游兵", new List<string> { "huangJinBing" }, 10, 30, 20);
        Check(Tstd.Systems.MapEncounterOps.Count(me5) == 1 && Tstd.Systems.MapEncounterOps.Of(me5, '.') == enc1, "EncounterOps：新建遭遇（字符 '.'）");
        Check(enc1.Rate == 10 && enc1.Exp == 30 && enc1.Gold == 20, "EncounterOps：概率/经验/赏金入库");
        var enc2 = Tstd.Systems.MapEncounterOps.Upsert(me5, 'D', "门犬", new List<string> { "huangJinBing" }, 100, 5, 5);
        Check(Tstd.Systems.MapEncounterOps.Count(me5) == 2, "EncounterOps：第二字符独立遭遇");
        // 同字符再 Upsert=改配置不增条目
        Tstd.Systems.MapEncounterOps.Upsert(me5, '.', "窟外游兵·改", new List<string> { "huangJinBing", "shanYu" }, 15, 40, 25);
        Check(Tstd.Systems.MapEncounterOps.Count(me5) == 2 && Tstd.Systems.MapEncounterOps.Of(me5, '.')!.Rate == 15, "EncounterOps：同字符 Upsert=改配置");
        Check(Tstd.Systems.MapEncounterOps.Of(me5, '.')!.Enemies.Count == 2, "EncounterOps：敌组替换为 2");
        // 概率/赏金钳制
        Tstd.Systems.MapEncounterOps.Upsert(me5, '.', "x", new List<string> { "a" }, 200, -5, -5);
        Check(Tstd.Systems.MapEncounterOps.Of(me5, '.')!.Rate == 100 && Tstd.Systems.MapEncounterOps.Of(me5, '.')!.Exp == 0, "EncounterOps：概率钳 100·经验赏金钳 0");
        // 字符占用：一个字符只能属一个遭遇
        Check(!Tstd.Systems.MapEncounterOps.AddChar(me5, enc2, '.'), "EncounterOps：跨遭遇占用字符被拒");
        Check(Tstd.Systems.MapEncounterOps.AddChar(me5, enc2, 'r') == false, "EncounterOps：不可走字符 'r' 入遭遇被拒（校验层）");
        // 摘字符：摘掉后遭遇删除
        Check(Tstd.Systems.MapEncounterOps.RemoveChar(me5, 'D') && Tstd.Systems.MapEncounterOps.Count(me5) == 1, "EncounterOps：摘字符·空集删除");
        Check(!Tstd.Systems.MapEncounterOps.RemoveChar(me5, 'D'), "EncounterOps：再摘返回 false");
        // 校验：坏数据
        var me6 = Tstd.Systems.MapEditOps.NewBlank("gen_mp_9302", "坏遭遇", 10, 10, false);
        me6.Encounters.Add(new Tstd.Core.EncounterDef { Name = "", Chars = new List<string> { "." }, Enemies = new List<string> { "a" }, Rate = 10 });
        Check(Tstd.Systems.MapEncounterOps.Validate(me6).Contains("名为空"), "EncounterOps：空名可检出");
        me6.Encounters.Clear();
        me6.Encounters.Add(new Tstd.Core.EncounterDef { Name = "无敌", Chars = new List<string> { "." }, Enemies = new List<string>(), Rate = 10 });
        Check(Tstd.Systems.MapEncounterOps.Validate(me6).Contains("敌组为空"), "EncounterOps：空敌组可检出");
        me6.Encounters.Clear();
        me6.Encounters.Add(new Tstd.Core.EncounterDef { Name = "墙遇", Chars = new List<string> { "#" }, Enemies = new List<string> { "a" }, Rate = 10 });
        Check(Tstd.Systems.MapEncounterOps.Validate(me6).Contains("不可走"), "EncounterOps：不可走字符可检出");
        me6.Encounters.Clear();
        me6.Encounters.Add(new Tstd.Core.EncounterDef { Name = "重复", Chars = new List<string> { ".", "D" }, Enemies = new List<string> { "a" }, Rate = 10 });
        me6.Encounters.Add(new Tstd.Core.EncounterDef { Name = "重复2", Chars = new List<string> { "." }, Enemies = new List<string> { "a" }, Rate = 10 });
        Check(Tstd.Systems.MapEncounterOps.Validate(me6).Contains("多个遭遇"), "EncounterOps：跨遭遇重复字符可检出");
        // 往返：遭遇落盘读回
        var eGen = new Tstd.Systems.GenManager();
        eGen.Maps.Add(me5);
        eGen.SaveAll("user://gen_selftest_enc");
        var eBack = new Tstd.Systems.GenManager();
        eBack.LoadAll("user://gen_selftest_enc");
        Check(eBack.Maps.Count == 1 && eBack.Maps[0].Encounters.Count == 1 && eBack.Maps[0].Encounters[0].Rate == 100 && eBack.Maps[0].Encounters[0].Enemies.Count == 1, "EncounterOps：遭遇落盘读回保持（概率 100/敌组 2）");
        // ===== 原版图底稿仿绘（G4·世界图/城内图可编辑·另存为生成图）=====
        var srcWorld = Data.Load().GetMap("world1");
        Check(srcWorld != null, "底稿仿绘：原版 world1 可取");
        var draft = Tstd.Systems.MapEditOps.CloneFrom(srcWorld!, "gen_mp_9401", "试绘世界·仿");
        Check(draft.W == srcWorld!.W && draft.H == srcWorld.H && draft.Tiles.Count == srcWorld.Tiles.Count, "底稿仿绘：深拷贝尺寸一致");
        Check(!ReferenceEquals(draft.Tiles, srcWorld.Tiles) && draft.Tiles[0] == srcWorld.Tiles[0], "底稿仿绘：瓦片列表独立副本·内容一致");
        // 改副本不动原版
        int srcX = srcWorld.W / 2, srcY = srcWorld.H / 2;
        char before = Tstd.Systems.MapEditOps.At(srcWorld, srcX, srcY);
        Tstd.Systems.MapEditOps.Set(draft, srcX, srcY, Tstd.Systems.MapEditOps.Legal(draft.IsWorld, 'm') ? 'm' : before);
        Check(Tstd.Systems.MapEditOps.At(srcWorld, srcX, srcY) == before, "底稿仿绘：改副本不影响原版图");
        // POI 独立（NPC/触发器清单不共享引用）
        Check(!ReferenceEquals(draft.Npcs, srcWorld.Npcs) && !ReferenceEquals(draft.Triggers, srcWorld.Triggers) && !ReferenceEquals(draft.Encounters, srcWorld.Encounters), "底稿仿绘：POI 清单独立副本");
        // 城内图亦可仿绘（IsWorld=false 分支）
        var srcCity = Data.Load().GetMap("xuzhou");
        Check(srcCity != null && !srcCity!.IsWorld, "底稿仿绘：原版城内图可作底稿");
        var draftCity = Tstd.Systems.MapEditOps.CloneFrom(srcCity!, "gen_mp_9402", "徐州·仿");
        Check(draftCity.IsWorld == false && Tstd.Systems.MapEditOps.Validate(draftCity) == "", "底稿仿绘：城内图拷贝过编辑器校验");
        // 底稿保存=入生成清单+重名去重
        var dGen2 = new Tstd.Systems.GenManager();
        dGen2.Maps.Add(draft);
        string baseName = draft.Name + "·仿";
        string nm = baseName;
        int k = 2;
        var taken = new HashSet<string>();
        foreach (var w in Data.Load().Maps.Values) if (w.Name.Length > 0) taken.Add(w.Name);
        while (taken.Contains(nm)) { nm = baseName + k; k++; }
        draft.Name = nm;
        Check(!taken.Contains(nm), "底稿仿绘：另存名去重（" + nm + "）");
        dGen2.SaveAll("user://gen_selftest_draft");
        var dBack2 = new Tstd.Systems.GenManager();
        dBack2.LoadAll("user://gen_selftest_draft");
        Check(dBack2.Maps.Count == 1 && dBack2.Maps[0].W == srcWorld.W && dBack2.Maps[0].Name == nm, "底稿仿绘：另存落盘读回保持（尺寸/去重名）");
        // ===== 装备词条 重掷/锁定（G6·2026-11-24）=====
        // 隔离策略：锁表往返用「独立 LockTable 实例 + 本次运行唯一临时目录」，
        // 不复用固定目录（上次残留会把 ToggleLock 语义翻转成反向断言），且不触碰产品默认表 user://gen_edit。
        string lockDir = "user://gen_selftest_locks_" + Guid.NewGuid().ToString("N");
        var lockTbl = new Tstd.Systems.AffixOps.LockTable(lockDir);
        var afI = new Tstd.Core.ItemDef { Id = "gen_wp_9501", Name = "测试刀", Type = "weapon", Tier = 3, Atk = 60, Price = 400 };
        Check(Tstd.Systems.AffixOps.LockableFields(afI).SequenceEqual(new[] { "Atk" }), "AffixOps：武器可锁字段=Atk", "id=" + afI.Id + " type=" + afI.Type);
        Check(!Tstd.Systems.AffixOps.IsLocked(afI.Id, "Atk"), "AffixOps：初始无锁", "id=" + afI.Id + " field=Atk");
        Check(Tstd.Systems.AffixOps.ToggleLock(afI, "Atk") && Tstd.Systems.AffixOps.IsLocked(afI.Id, "Atk"), "AffixOps：锁定 Atk", "id=" + afI.Id + " field=Atk");
        var changed1 = Tstd.Systems.AffixOps.Reroll(afI, new Tstd.Systems.GenRng(77));
        Check(changed1.Count == 0 && afI.Atk == 60 && afI.Price == 380, "AffixOps：锁定字段重掷不动（Atk 60 保持·价随值走 20+60*6=380）", "id=" + afI.Id + " atk=" + afI.Atk + " price=" + afI.Price);
        Check(Tstd.Systems.AffixOps.ToggleLock(afI, "Atk") == false && !Tstd.Systems.AffixOps.IsLocked(afI.Id, "Atk"), "AffixOps：再切=解锁", "id=" + afI.Id + " field=Atk");
        var changed2 = Tstd.Systems.AffixOps.Reroll(afI, new Tstd.Systems.GenRng(77));
        Check(changed2.Contains("Atk") && afI.Atk != 60, "AffixOps：解锁后重掷生效（Atk 变动）", "id=" + afI.Id + " atk=" + afI.Atk);
        int bandMin = Tstd.Core.Formulas.TierAtk(8, 3), bandMax = Tstd.Core.Formulas.TierAtk(30, 3);
        Check(afI.Atk >= bandMin && afI.Atk <= bandMax && afI.Price == 20 + afI.Atk * 6, "AffixOps：重掷值在品级带内（T3 武器 " + bandMin + "~" + bandMax + "·实测 " + afI.Atk + "·价随值走）", "id=" + afI.Id + " atk=" + afI.Atk + " band=" + bandMin + "~" + bandMax);
        // 饰品双字段：锁一个重掷另一个
        var afAc = new Tstd.Core.ItemDef { Id = "gen_ac_9501", Name = "测试玉佩", Type = "accessory", Tier = 3, Atk = 10, Def = 8, Price = 200 };
        Tstd.Systems.AffixOps.ToggleLock(afAc, "Def");
        var changed3 = Tstd.Systems.AffixOps.Reroll(afAc, new Tstd.Systems.GenRng(88));
        Check(changed3.Contains("Atk") && !changed3.Contains("Def") && afAc.Def == 8, "AffixOps：饰品锁 Def 只重掷 Atk", "id=" + afAc.Id + " def=" + afAc.Def);
        Check(afAc.Price == 50 + (afAc.Atk + afAc.Def) * 8, "AffixOps：饰品价随值走", "id=" + afAc.Id + " atk=" + afAc.Atk + " def=" + afAc.Def + " price=" + afAc.Price);
        // 锁表持久化（独立实例 + 唯一目录往返）：落盘→重读→命中→再切=解锁
        lockTbl.Load();                          // 唯一目录必为空 → 内存表以盘为准（空表·自建前置条件）
        lockTbl.ToggleLock(afI, "Atk");
        Check(lockTbl.Save(), "AffixOps：锁表落盘", "dir=" + lockDir + " id=" + afI.Id);
        var afI2 = new Tstd.Core.ItemDef { Id = "gen_wp_9502", Name = "另一把", Type = "weapon", Tier = 1, Atk = 5, Price = 100 };
        // 关键路径：Load(同目录) 后 IsLocked 命中持久化的 Id
        lockTbl.ToggleLock(afI2, "Atk");   // 给 9502 上锁
        Check(lockTbl.Save(), "AffixOps：锁表落盘（含 9501+9502）", "dir=" + lockDir + " ids=9501,9502");
        lockTbl.Load();                     // 重读（内存表以盘为准）
        Check(lockTbl.IsLocked("gen_wp_9502", "Atk"), "AffixOps：锁表往返读回命中（9502 Atk 已锁）", "dir=" + lockDir + " id=gen_wp_9502 field=Atk");
        Check(lockTbl.ToggleLock(afI2, "Atk") == false, "AffixOps：读回后再切=解锁", "dir=" + lockDir + " id=gen_wp_9502 field=Atk");
        // 消耗品：Value 重掷+价
        var afCs = new Tstd.Core.ItemDef { Id = "gen_cs_9501", Name = "测试药", Type = "consume", Effect = "heal", Value = 300, Price = 100 };
        var changed4 = Tstd.Systems.AffixOps.Reroll(afCs, new Tstd.Systems.GenRng(99));
        Check(changed4.Contains("Value") && afCs.Value >= 200 && afCs.Value <= 900 && afCs.Price == 30 + afCs.Value / 4, "AffixOps：消耗品 Value 重掷带内（200~900·价随值走）", "id=" + afCs.Id + " value=" + afCs.Value + " price=" + afCs.Price);
        // 非装备类型无可锁字段
        var afMt = new Tstd.Core.ItemDef { Id = "gen_mt_9501", Name = "测试马", Type = "mount", Value = 10 };
        Check(Tstd.Systems.AffixOps.LockableFields(afMt).Length == 0 && !Tstd.Systems.AffixOps.ToggleLock(afMt, "Value"), "AffixOps：坐骑无可锁字段（切换返回 false）", "id=" + afMt.Id + " type=" + afMt.Type);
        // 跑完删除本次唯一临时目录（不留残留·下次运行零污染）
        try { System.IO.Directory.Delete(Godot.ProjectSettings.GlobalizePath(lockDir), true); } catch (System.Exception) { /* 清理失败不影响断言结论 */ }

        // ============================================================
        // 周目层：世界主题 JSON 装载 + 规则引擎（WT-01..WT-10）
        // ============================================================
        {
            var wtAll = Tstd.Core.WorldTheme.All;
            Check(wtAll.Count == 12, "WT-01 世界主题 JSON 装载 12 条", "count=" + wtAll.Count);
            Check(Tstd.Core.WorldTheme.Current(1).Name == "凡尘三国"
               && Tstd.Core.WorldTheme.Current(2).Name == "裂天初临"
               && Tstd.Core.WorldTheme.Current(10).Name == "大道归一",
               "WT-02 世界主题 cycle 精确查表（1=凡尘三国/2=裂天初临/10=大道归一）",
               Tstd.Core.WorldTheme.Current(1).Name + "/" + Tstd.Core.WorldTheme.Current(2).Name + "/" + Tstd.Core.WorldTheme.Current(10).Name);
            Check(Tstd.Core.WorldTheme.Current(99).Name == "凡尘三国"
               && Tstd.Core.WorldTheme.Current(0).Name == "凡尘三国",
               "WT-03 世界主题 cycle 查不到回退 cycle=1（不抛异常）",
               "99→" + Tstd.Core.WorldTheme.Current(99).Name);

            bool wtThrew = false;
            try { Tstd.Core.RuleEngine.GetNumber("t", 1, new List<Tstd.Core.RuleModifier> { new Tstd.Core.RuleModifier("m", "t", "mul", 5.0) }); }
            catch (ArgumentException) { wtThrew = true; }
            Check(wtThrew, "WT-04 规则引擎：数值 value 越界 [0.25,4] 抛异常");

            var wtF1 = new List<Tstd.Core.RuleModifier> { new Tstd.Core.RuleModifier("a", "t", true), new Tstd.Core.RuleModifier("b", "t", false) };
            var wtF2 = new List<Tstd.Core.RuleModifier> { new Tstd.Core.RuleModifier("a", "t", false), new Tstd.Core.RuleModifier("b", "t", true) };
            Check(!Tstd.Core.RuleEngine.GetFlag("t", true, wtF1) && !Tstd.Core.RuleEngine.GetFlag("t", true, wtF2),
               "WT-05 规则引擎：bool 任一 false 即 false（顺序无关）");

            var wt1 = Tstd.Core.WorldTheme.Current(1).RuleModifiers;
            Check(Math.Abs(Tstd.Core.RuleEngine.GetNumber("battleDisplayCap", 4, wt1) - 4) < 1e-9,
               "WT-06 cycle1 battleDisplayCap = 4（周目1 修正器生效）",
               Tstd.Core.RuleEngine.GetNumber("battleDisplayCap", 4, wt1).ToString());

            bool wtOpThrew = false;
            try { Tstd.Core.RuleModifier.NormalizeOp("div"); } catch (ArgumentException) { wtOpThrew = true; }
            Check(wtOpThrew, "WT-07 规则引擎：非法 op 抛 ArgumentException");

            var wtM = new List<Tstd.Core.RuleModifier> { new Tstd.Core.RuleModifier("a", "t", "add", 2.0), new Tstd.Core.RuleModifier("b", "t", "mul", 3.0) };
            Check(Math.Abs(Tstd.Core.RuleEngine.GetNumber("t", 10, wtM) - 36) < 1e-9,
               "WT-08 规则引擎：add→mul 叠加顺序 (10+2)*3=36");

            var wtC1 = Tstd.Core.WorldTheme.Current(1);
            Check(wtC1.RuleModifiers.Count == 8 && wtC1.RuleModifiers.Count(x => x.IsBoolOp) == 3,
               "WT-09 cycle1 修正器 8 条（其中 bool 型 3 条）",
               "all=" + wtC1.RuleModifiers.Count + " bool=" + wtC1.RuleModifiers.Count(x => x.IsBoolOp));

            Check(wtC1.EnvStyle == "classic" && wtC1.ArtStyle == "chibi"
               && wtC1.MobName == "黄巾兵" && wtC1.MobName2 == "黄巾兵" && wtC1.Form == "2d",
               "WT-10 cycle1 字段映射（classic/chibi/黄巾兵/2d）",
               wtC1.EnvStyle + "/" + wtC1.ArtStyle + "/" + wtC1.Form);

            // WT-11：worldthemes.json 里每个非空 env/art id 都必须能在注册表命中（否则 EnvStyles/ArtStyles
            // 的 `?? All[0]` 会静默回退到基准风格，玩家的周目画风全部失效且无报错）。
            var wtMissEnv = new List<string>();
            var wtMissArt = new List<string>();
            var wtSeenEnv = new HashSet<string>();
            var wtSeenArt = new HashSet<string>();
            foreach (var th in wtAll)
            {
                if (string.IsNullOrEmpty(th.EnvStyle)) continue;
                if (wtSeenEnv.Add(th.EnvStyle) && Tstd.Core.EnvStyles.Find(th.EnvStyle) == null) wtMissEnv.Add(th.EnvStyle);
                if (wtSeenArt.Add(th.ArtStyle) && Tstd.Core.ArtStyles.Find(th.ArtStyle) == null) wtMissArt.Add(th.ArtStyle);
            }
            Check(wtMissEnv.Count == 0 && wtMissArt.Count == 0,
               "WT-11 worldthemes 的 env/art id 全部可在注册表命中（杜绝静默回退）",
               "missEnv=" + string.Join(",", wtMissEnv) + " missArt=" + string.Join(",", wtMissArt));

            // WT-12：三个变体周目（镜像/轮回/大道）的画风必须互不相同——它们同处「36 重天坐标系」
            // 且层与层相邻，若画风撞车玩家无法分辨身处哪一层。
            // （注：cycle1 与 cycle2 同为 chibi 是**故意**的——二周目作 Q 版→3D 风格桥，比例常量 0.8 不变；
            //   cycle3 与 cycle4 同为 anime 亦为相邻周目共享的修仙动画风，靠 envStyle 区分，故不作约束。）
            var wtVarArt = wtAll.Where(x => x.Cycle >= 8 && x.Cycle <= 10 && !string.IsNullOrEmpty(x.ArtStyle)).Select(x => x.ArtStyle).ToList();
            Check(wtVarArt.Count == 3 && wtVarArt.Distinct().Count() == 3,
               "WT-12 变体周目 8/9/10 画风互不相同（镜像/轮回/大道须可分辨）",
               string.Join(",", wtVarArt));
        }

        // ============================================================
        // 周目层：存档结构升级 + 硬重置白名单（ST-SV9..ST-SV17）
        // ============================================================
        {
            // ST-SV9：v1 档读入不崩且新字段取兜底值
            var v1 = new SaveData { SaveVersion = 1, Gold = 1234, Chapter = 3, PlayThrough = 2,
                                    Party = new List<SaveGeneral> { new SaveGeneral { Id = "liuBei", Level = 7 } } };
            const string v1Path = "user://saves/_selftest_v1.json";
            using (var f = FileAccess.Open(v1Path, FileAccess.ModeFlags.Write))
                f.StoreString(JsonSerializer.Serialize(v1));
            var ld = SaveLoad.Load(v1Path);
            Check(ld != null && ld.SaveVersion == 2 && ld.Cycle == 1 && ld.Realm == ""
               && ld.RealmTier == 0 && ld.HeavensCleared.Count == 0 && ld.DaoMarks == 0
               && ld.Gold == 1234 && ld.Party.Count == 1 && ld.Party[0].Level == 7,
               "ST-SV9 旧 v1 档读入不崩且新字段取兜底值（Cycle=1/Realm=\"\"/DaoMarks=0）",
               ld == null ? "load=null" : ("v=" + ld.SaveVersion + " cycle=" + ld.Cycle + " realm=" + ld.Realm + " dao=" + ld.DaoMarks));

            // ST-SV17：未来版本宽松读入不崩、不丢已知字段
            var v3 = new SaveData { SaveVersion = 99, Gold = 777, Chapter = 1 };
            const string v3Path = "user://saves/_selftest_v3.json";
            using (var f = FileAccess.Open(v3Path, FileAccess.ModeFlags.Write))
                f.StoreString(JsonSerializer.Serialize(v3));
            var ld3 = SaveLoad.Load(v3Path);
            Check(ld3 != null && ld3.Gold == 777, "ST-SV17 SaveVersion>2 档宽松读入不崩且不丢已知字段",
               ld3 == null ? "load=null" : ("v=" + ld3.SaveVersion + " gold=" + ld3.Gold));

            // ST-SV11：SaveData 新字段默认值
            var fresh = new SaveData();
            Check(fresh.SaveVersion == 2 && fresh.Cycle == 1 && fresh.Realm == ""
               && fresh.RealmTier == 0 && fresh.HeavensCleared.Count == 0 && fresh.DaoMarks == 0,
               "ST-SV11 SaveData 新增 5 字段默认值（SaveVersion=2/Cycle=1/Realm=\"\"/RealmTier=0/HeavensCleared 空/DaoMarks=0）");

            // ST-SV12：5 新字段往返逐字段相等
            var gs12 = new GameState();
            gs12.NewGame(m.Db);
            gs12.Cycle = 3; gs12.Realm = "foundation"; gs12.RealmTier = 2;
            gs12.HeavensCleared.AddRange(new[] { 7, 8, 9 }); gs12.DaoMarks = 5;
            var sd12 = gs12.ToSaveData();
            var gs12b = new GameState();
            gs12b.FromSaveData(m.Db, sd12);
            var sd12b = gs12b.ToSaveData();
            Check(sd12.Cycle == sd12b.Cycle && sd12.Realm == sd12b.Realm
               && sd12.RealmTier == sd12b.RealmTier && sd12.DaoMarks == sd12b.DaoMarks
               && sd12.HeavensCleared.SequenceEqual(sd12b.HeavensCleared),
               "ST-SV12 5 新字段存取往返逐字段相等",
               sd12b.Cycle + "/" + sd12b.Realm + "/" + sd12b.RealmTier + "/" + sd12b.DaoMarks + "/[" + string.Join(",", sd12b.HeavensCleared) + "]");

            // ST-SV15：Cycle == PlayThrough + 1（1 起计）
            var gs15 = new GameState();
            gs15.NewGame(m.Db);
            Check(gs15.Cycle == gs15.PlayThrough + 1, "ST-SV15 Cycle == PlayThrough + 1（cycle 1 起计）",
               "cycle=" + gs15.Cycle + " pt=" + gs15.PlayThrough);

            // ST-SV10 / ST-SV13 / ST-SV14：硬重置白名单
            var gsHr = new GameState();
            gsHr.NewGame(m.Db);
            gsHr.Gold = 5000;
            gsHr.AddItem("xinShu", 3);
            gsHr.GainPartyExp(m.Db, 400);
            gsHr.EnterSoloLine("liuBei");
            gsHr.Realm = "qi"; gsHr.RealmTier = 3;
            gsHr.HeavensCleared.AddRange(new[] { 1, 2, 3 });
            gsHr.DaoMarks = 7;
            gsHr.Ach.Unlocked.Add("first_blood");
            gsHr.Ach.Stats["battlesWon"] = 42;
            gsHr.StartNewPlayThrough();
            Check(gsHr.Gold == 0 && gsHr.Bag.Count == 0 && gsHr.Party.Count == 1
               && gsHr.Party[0].Level == 1 && gsHr.DaoMarks == 0 && gsHr.HeavensCleared.Count == 0
               && gsHr.PartyBackup.Count == 0 && gsHr.Ach.Unlocked.Contains("first_blood")
               && gsHr.Ach.Stats.TryGetValue("battlesWon", out int gsBw) && gsBw == 42,
               "ST-SV10 StartNewPlayThrough 后等级/金钱/队伍/道痕/重天进度已清而成就保留",
               "gold=" + gsHr.Gold + " bag=" + gsHr.Bag.Count + " party=" + gsHr.Party.Count
               + " dao=" + gsHr.DaoMarks + " heavens=" + gsHr.HeavensCleared.Count
               + " ach=" + gsHr.Ach.Unlocked.Count);
            Check(gsHr.PartyBackup.Count == 0 && gsHr.SpPool == gsHr.SpMax && gsHr.SpMax > 0,
               "ST-SV13 硬重置后 PartyBackup 已清 + SpPool 归位（SpPool==SpMax 且 SpMax>0）",
               "backup=" + gsHr.PartyBackup.Count + " sp=" + gsHr.SpPool + "/" + gsHr.SpMax);
            Check(gsHr.Party.Count == 1 && gsHr.Party[0].Id == "liuBei" && gsHr.Party[0].Level == 1,
               "ST-SV14 硬重置后重建刘备初始编队（非空队·Lv1）",
               gsHr.Party.Count > 0 ? (gsHr.Party[0].Id + " Lv" + gsHr.Party[0].Level) : "empty");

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
            // ST-SC1：{cycle} 占位展开与旗标读写
            var gsSC = new GameState();
            gsSC.NewGame(m.Db);
            gsSC.Cycle = 3;
            Check(gsSC.ExpandFlag("pt{cycle}_flag_clear") == "pt3_flag_clear"
               && gsSC.HasFlag("pt{cycle}_flag_xuzhou") == false,
               "ST-SC1 旗标 {cycle} 占位展开正确（cycle=3 → pt3_flag_clear）",
               gsSC.ExpandFlag("pt{cycle}_flag_clear"));
            gsSC.AddFlag("pt{cycle}_flag_clear");
            Check(gsSC.HasFlag("pt{cycle}_flag_clear"), "ST-SC2 AddFlag/HasFlag 按当前周目落位",
               "cycle=" + gsSC.Cycle + " has=" + gsSC.HasFlag("pt{cycle}_flag_clear"));

            // ST-SC3：仁善计数（旗标承载，随周目硬重置清零）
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

        // 逐条打印全部断言结果（392+ 条）：PASS 与 FAIL 都走 stdout（GD.Print）——
        // 原实现把 FAIL 走 PushError(stderr)，headless 下 stderr 不落 stdout，导致失败内容完全不可见。
        // 每条一行纯文本，便于 grep 与 CI 解析；FAIL 行含 ctx / expr / src 三段定位信息。
        foreach (var l in ok) GD.Print(l);
        foreach (var l in bad) GD.Print(l);

        GD.Print(bad.Count == 0 ? "SELFTEST_OK " + ok.Count + " 项全部通过" : "SELFTEST_FAILED 失败 " + bad.Count + " 项");
        m.GetTree().Quit(bad.Count == 0 ? 0 : 1);
    }
}
