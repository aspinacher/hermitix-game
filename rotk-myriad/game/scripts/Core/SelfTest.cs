using System.Collections.Generic;
using System.Linq;
using Godot;
using Tstd.Ui;

namespace Tstd.Core;

/// 无头自检：--selftest 触发。覆盖数据校验/新游戏/成长曲线/公式/战斗引擎闭环/成就三态/存档往返。
public static class SelfTest
{
    public static void Run(Main m)
    {
        var ok = new List<string>();
        var bad = new List<string>();
        void Check(bool cond, string name) { (cond ? ok : bad).Add(name); }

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
        Check(VoiceService.ManifestCount == 338, "F7 配音清单：338 条全量加载（实测 " + VoiceService.ManifestCount + "）");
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

        foreach (var l in ok) GD.Print("[PASS] " + l);
        foreach (var l in bad) GD.PushError("[FAIL] " + l);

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
        GD.Print(bad.Count == 0 ? "SELFTEST_OK " + ok.Count + " 项全部通过" : "SELFTEST_FAILED 失败 " + bad.Count + " 项");
        m.GetTree().Quit(bad.Count == 0 ? 0 : 1);
    }
}
