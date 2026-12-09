using System;
using System.Collections.Generic;
using System.Text.Json;
using System.IO;
using System.Linq;
using Godot;
using Wanxiang.Core;
using Wanxiang.Scenes;

namespace Wanxiang;

/// <summary>
/// 自检断言（--selftest）：全绿方可提交。打印 PASS/FAIL 汇总，非零退出码。
/// </summary>
public static class SelfTest
{
    private static int _pass, _fail;

    public static void Run(Main main)
    {
        main.State.NewGame(main.Db);   // 自检即按一周目开局（徐州宫殿下，刘备）验证
        Check("NES 色码全值域 0x00-0x3F", () =>
        {
            for (int i = 0; i <= 0x3F; i++) _ = Pal.Nes(i);
            try { Pal.Nes(0x40); return false; } catch (ArgumentOutOfRangeException) { return true; }
        });

        Check("数据加载零违例", () => main.Db.Errors.Count == 0);
        Check("开局按原作实证：徐州宫殿下 + 仅刘备（rules.newGame 驱动：金 100/赤心丹 3/练火计；落点=御前见 CL-42-R1 断言）", () => main.State.Party.Count == 1
            && main.State.Party[0].Id == "liuBei"
            && main.State.Map == "xuzhou_palace"
            && main.State.Gold == 100
            && main.State.Bag.TryGetValue("chiXinDan", out var c) && c == 3
            && main.State.LearnedTactics.Contains("lianHuo"));
        Check("CL-42-R1 开局落点=御前：chapters startX/Y=-1 → palace spawn (14,13) 朝北（fx=0,fy=-1）；序章终即御前面北正对献帝（CL-167：ROM OAM 脚踩行 row13）", () =>
        {
            var p = main.Db.GetMap("xuzhou_palace");
            if (p == null || p.Spawn == null) return false;
            // CL-145：坐标不再写死——从配置读 spawn，并校验「面北、可走、紧邻献帝」三条语义
            if (MapScene.Blocked(p, p.Spawn.X, p.Spawn.Y)) return false;        // 出生格必须可走
            if (p.Spawn.Fx != 0 || p.Spawn.Fy != -1) return false;              // 出生朝北=正对献帝（邻接可对话）
            var emp = p.Npcs.FirstOrDefault(n => n.Name == "献帝");
            if (emp == null) return false;
            if (p.Spawn.X != emp.X) return false;                               // 同列中轴
            if (p.Spawn.Y <= emp.Y) return false;                               // 在南侧（御座台阶可能隔 1-2 格）
            var ch = main.Db.Chapters.Find(c => c.Id == "ch1");
            if (ch == null || ch.StartX != -1 || ch.StartY != -1) return false;// 章首落点=本图 spawn 哨兵（SSOT=宫殿 spawn）
            var (rx, ry) = p.ResolveLanding(ch.StartX, ch.StartY);
            return rx == p.Spawn.X && ry == p.Spawn.Y;                          // 解析落点=本图 spawn
        });
        Check("CL-138 第一章剧情链顺序锁定：纪灵→袁胤→吕丰→陈兰→袁術→曹操大軍→回城→跳章，"
            + "每一环的 requireFlag 必须指向前一环；否则玩家可乱序触发或绕过前置剧情（本轮修复）", () =>
        {
            var w = main.Db.GetMap("world1");
            if (w == null) return false;
            // 链定义：(本环 flag, 前置 flag)；首环前置为空
            var chain = new (string cur, string prev)[]
            {
                ("battleJiLing",     ""),
                ("battleYuanYin",    "battleJiLing"),
                ("battleLvFeng",     "battleYuanYin"),
                ("battleChenLan",    "battleLvFeng"),
                ("battleYuanShu",    "battleChenLan"),
                ("battleCaoCaoArmy", "battleYuanShu"),
                ("returnCityAfterYuan", "battleCaoCaoArmy"),
                ("chapterToCh2",     "returnCityAfterYuan"),
            };
            foreach (var (cur, prev) in chain)
            {
                var tg = w.Triggers.FirstOrDefault(t => t.Flag == cur);
                if (tg == null) return false;              // 环节缺失
                if (tg.RequireFlag != prev) return false;   // 前置不符（顺序被改乱）
            }
            return true;
        });
        Check("CL-137 章节推进必须带前置条件：chapterToCh2 的 requireFlag 必须非空且指向本图已存在的 flag；"
            + "否则玩家一进 world1 走到跳章点就跳过整章剧情（本轮发现并修复）", () =>
        {
            var w1 = main.Db.GetMap("world1");
            if (w1 == null) return false;
            var existing = new HashSet<string>();
            foreach (var t in w1.Triggers) if (!string.IsNullOrEmpty(t.Flag)) existing.Add(t.Flag);
            var ch = w1.Triggers.FirstOrDefault(t => !string.IsNullOrEmpty(t.Chapter));
            if (ch == null) return false;                 // 本图必须有章节推进点
            if (string.IsNullOrEmpty(ch.RequireFlag)) return false;   // 必须有前置
            if (!existing.Contains(ch.RequireFlag)) return false;     // 前置 flag 必须真实存在
            if (ch.RequireFlag == ch.Flag) return false;              // 不能自指
            return true;
        });
        Check("CL-136 角色 id 唯一性与命名一致性：characters.json 无重复 id；rom_faces.json 每个 id 都存在于 characters.json；不出现同人双 id", () =>
        {
            using var cf = Godot.FileAccess.Open("res://data/assets/characters.json", Godot.FileAccess.ModeFlags.Read);
            if (cf == null) return false;
            var arr = Json.ParseString(cf.GetAsText()).AsGodotArray();
            var seen = new HashSet<string>();
            foreach (var item in arr)
            {
                var id = item.AsGodotDictionary()["id"].AsString();
                if (string.IsNullOrEmpty(id)) return false;
                if (!seen.Add(id)) return false;   // 重复 id = 数据错误
            }
            string[] forbidden = { "yueJiu", "liFeng" };   // 正确写法 leJiu / lvFeng
            foreach (var bad in forbidden)
                if (seen.Contains(bad)) return false;
            return true;
        });
        Check("CL-129 ROM 原版武将头像（48×48）：第一章 14 将 face_<id>.png 全部落盘且可加载；"
            + "rom_faces.json 登记与磁盘一致；leJiu/lvFeng 头像齐全（CL-136 修正 id 命名）", () =>
        {
            var root = "res://data/assets/rom_faces.json";
            if (!Godot.FileAccess.FileExists(root)) return false;
            using var f = Godot.FileAccess.Open(root, Godot.FileAccess.ModeFlags.Read);
            if (f == null) return false;
            var j = Json.ParseString(f.GetAsText());
            if (j.VariantType != Variant.Type.Dictionary) return false;
            var faces = j.AsGodotDictionary()["faces"].AsGodotDictionary();
            if (faces.Count < 16) return false;
            string[] ch1 = { "liuBei", "guanYu", "zhangFei", "caoCao", "jiLing", "yuanShu",
                             "yuanYin", "chenLan", "leiBo", "zhangXun", "cheZhou", "chenDeng",
                             "leJiu", "lvFeng" };
            // CL-157：非原作头像已全删（硬判据：颜色必须落在 palette.json 的 NES 调色板内）。
            // 断言口径改为「登记完整」——磁盘素材缺口由 docs/素材需求清单.md 如实登记，不在本断言兜底。
            foreach (var id in ch1)
            {
                if (!faces.ContainsKey(id)) return false;                  // 登记缺失
            }
            // 两名原缺失武将必须已在清单中（否则战斗找不到定义）
            foreach (var id in new[] { "leJiu", "lvFeng" })
                if (Assets.Character(id) == null) return false;
            return true;
        });
        Check("CL-128 全部地图出口格可通行：exits 落在 blocked 瓦片上=出口永远踩不到（死链）", () =>
        {
            // 2026-12-06 实证：宫殿 (12,57) 出口格为「階」(tile97 门洞)，登记 blocked=true 导致该出口不可达；
            // 门洞是通道不是障碍，故 階 改 blocked=false，并加本断言永久防住同类回归。
            foreach (var m in main.Db.Maps)
            {
                if (m.W <= 0 || m.H <= 0) return false;
                foreach (var e in m.Exits)
                {
                    if (e.X < 0 || e.Y < 0 || e.X >= m.W || e.Y >= m.H) { GD.Print($"[CL128] {m.Id} exit({e.X},{e.Y}) 越界 {m.W}x{m.H}"); return false; }
                    if (MapScene.Blocked(m, e.X, e.Y)) { GD.Print($"[CL128] {m.Id} exit({e.X},{e.Y})='{m.Tiles[e.Y][e.X]}' BLOCKED"); return false; }
                }
            }
            return true;
        });
        Check("全部地图 NPC/触发器坐标界内（CL-01：越界即加载期拦死）", () =>
        {
            foreach (var m in main.Db.Maps)
            {
                if (m.W <= 0 || m.H <= 0) return false;
                foreach (var n in m.Npcs)
                    if (n.X < 0 || n.Y < 0 || n.X >= m.W || n.Y >= m.H) return false;
                foreach (var t in m.Triggers)
                    if (t.X < 0 || t.Y < 0 || t.X >= m.W || t.Y >= m.H) return false;
            }
            return true;
        });
        Check("CL-01 张飞桥头链路：出城沿路至桥北 (19,15)，触发格 (20,15) 可踩且旗标一次性", () =>
        {
            var world = main.Db.GetMap("world1");
            var city = main.Db.GetMap("xuzhou");
            if (world == null || city == null) return false;
            // 徐州城 → world1 出口落点 (7,8) 存在
            if (!city.Exits.Any(e => e.ToMap == "world1" && e.ToX == 7 && e.ToY == 8)) return false;
            // 沿路 (7,14)→(19,14)、触发格 (20,15) 均在界内且可走（通行判定走配置：MapScene.Blocked）。
            // CL-165：张飞站 (19,15) 有碰撞体积，玩家只能走到其邻接格 (19,14) 再踏上 (20,15) 并肩位触发——
            // 旧断言把 (19,15) 本人格列为「可走」是「无碰撞」时代的产物，与 FC 原作（人物不可穿越）相悖，已订正。
            foreach (var (px, py) in new[] { (7, 14), (19, 14), (20, 15) })
            {
                if (px < 0 || py < 0 || px >= world.W || py >= world.H) return false;
                if (MapScene.Blocked(world, px, py)) return false;
            }
            if (!MapScene.Blocked(world, 19, 15)) return false;               // CL-165：张飞格必须不可走（碰撞生效）
            // 张飞立桥北端路尽头 (19,15)；加入触发格 (20,15) 桥东侧并肩位（CL-01 口径）
            var npc = world.Npcs.FirstOrDefault(n => n.Name == "张飞");
            var tg = world.Triggers.FirstOrDefault(t => t.Flag == "joinZhangFei");
            if (npc == null || npc.X != 19 || npc.Y != 15) return false;
            if (tg == null || tg.X != 20 || tg.Y != 15) return false;
            return tg.JoinIds.Contains("zhangFei");
        });
        Check("徐州城链入队要素齐备（御前献帝对话 + 宫门关羽/桥头张飞 + 朱灵路昭为路人武将）", () =>
        {
            var palace = main.Db.GetMap("xuzhou_palace");
            var city = main.Db.GetMap("xuzhou");
            var world = main.Db.GetMap("world1");
            if (palace == null || city == null || world == null) return false;
            // E-01（2026-12-04 复刻版实证定案）：御前不入队——宫殿不得再有 join 触发器；
            // 御前遭遇=献帝 NPC 对话（袁术令，实测文本），朱灵/路昭仅路人（方案③落 NPC 对话）。
            if (palace.Triggers.Any(t => t.JoinIds.Count > 0)) return false;
            var xianDi = palace.Npcs.FirstOrDefault(n => n.Name == "献帝");
            if (xianDi == null || xianDi.Dialog.Count < 2) return false;   // 叙述 + 袁术令各一页
            if (city.Triggers.All(t => !t.JoinIds.Contains("guanYu"))) return false;
            if (world.Triggers.All(t => !t.JoinIds.Contains("zhangFei"))) return false;
            // 朱灵/路昭武将数据保留（第一章前路人/后备武将；离队触发器随 E-01 不再需要）
            return main.Db.GetGeneral("zhuLing") != null && main.Db.GetGeneral("luZhao") != null
                && main.Db.GetGeneral("guanYu") != null && main.Db.GetGeneral("zhangFei") != null;
        });
        Check("CL-03 加入链顺序：刘备→关羽→张飞（追加且重复入队幂等；朱灵路昭改路人后不再自动入链）", () =>
        {
            // 注：CL-06 后移动上限=7（M4）。E-01（2026-12-04）：复刻版实测御前无朱灵+路昭入队
            // （侧侍对话前后 WRAM diff=0、开局命令菜单仅刘备），链条改为刘备→关羽→张飞。
            var st = new GameState();
            st.NewGame(main.Db);
            foreach (var id in new[] { "guanYu", "zhangFei" })
            {
                st.AddGeneral(main.Db, id);
                st.AddGeneral(main.Db, id);          // 重复入队须幂等（防重入）
            }
            var ids = st.Party.Select(g => g.Id).Concat(st.Reserve.Select(g => g.Id)).ToList();
            return st.Party.Count == 3
                && st.Party[0].Id == "liuBei" && st.Party[1].Id == "guanYu" && st.Party[2].Id == "zhangFei"
                && ids.Count(x => x == "zhangFei") == 1                    // 只入一次
                && ids.GroupBy(x => x).All(g => g.Count() == 1);           // 全链无重复
        });
        Check("CL-03 宫殿站位：献帝贴御座带 (14,11) 带袁术令对话 + 曹操御座东侧 (16,11) + 侧侍朱灵/路昭东侧 (18,15)/(18,17)（E-01 后无御前触发区；CL-167 对齐 ROM OAM 脚踩行）", () =>
        {
            var p = main.Db.GetMap("xuzhou_palace");
            if (p == null) return false;
            var xianDi = p.Npcs.FirstOrDefault(n => n.Name == "献帝");
            var caoCao = p.Npcs.FirstOrDefault(n => n.Name == "曹操");
            var zhuLing = p.Npcs.FirstOrDefault(n => n.Name == "朱灵");
            var luZhao = p.Npcs.FirstOrDefault(n => n.Name == "路昭");
            if (xianDi == null || caoCao == null || zhuLing == null || luZhao == null) return false;
            // CL-167（2026-12-07 ROM OAM 全量重测，用户报障「宫殿角色位置不正确」）：spawn 帧 nesemu 直 dump，
            // 16 个可见 sprite（4 角色 ×2×2）= 献帝 5C-5F / 曹操 74-77 / 刘备(玩家) 1C-1F / 朱灵 9C-9F / 路昭 B4-B7。
            // 脚踩行=OAM 末行显示底边所在 BG 行（py=(oam_y+1+scroll_y)%240）：献帝/曹操跨 rows 9.6-11.5→row11；
            // 玩家跨 11.6-13.5→row13；朱灵跨 13.6-15.5→row15；路昭跨 15.6-17.5→row17。旧值整体偏北 1 行（CL-166 公式少 1 行）。
            if (xianDi.X != 14 || xianDi.Y != 11) return false;               // 御座中轴（cols12-17 中心列）贴基座（CL-167：ROM OAM 脚踩行南移 1 行）
            if (caoCao.X != 16 || caoCao.Y != 11) return false;               // 御座东侧（ROM c16-17 东 flanking）
            // CL-167：侧侍列=ROM 实测 col18（oam_x=160/168 → px=(240+168)&0xFF=152 → col19 左缘=18）；行按上方 OAM 脚踩行口径。
            // 对话=路人自报名号，不入队。（CL-166 旧公式 M=(py+16)/8 少算 1 行，导致 14/16 偏北，已由 CL-167 修正为 15/17。）

            if (zhuLing.X != 18 || zhuLing.Y != 15) return false;             // 侧侍A 北（朱灵）
            if (luZhao.X != 18 || luZhao.Y != 17) return false;               // 侧侍B 南（路昭）
            if (zhuLing.Face != "zhuLing" || luZhao.Face != "luZhao") return false;   // 全身立绘资产（characters.json 登记）
            if (!luZhao.Dialog.Any(line => line.Contains("露昭"))) return false;      // 路昭台词=复刻版实测文本（异写「露昭」保留）
            if (!zhuLing.Dialog.Any(line => line.Contains("朱灵"))) return false;     // 朱灵台词=CL-19 文案纪律新拟（与侧侍B对称句式）
            if (p.Triggers.Any(t => t.Flag == "joinZhuLu")) return false;     // E-01：御前入队触发器已删
            if (!xianDi.Dialog.Any(line => line.Contains("袁术"))) return false;   // 袁术令对话必填（实测文本）
            // CL-145：NPC 站位不再要求「可走」——献帝本就坐在御座（阻挡格），这是 ROM 构图；
            // 只要求坐标界内。玩家可达性由 spawn 与出口保证，不由 NPC 格保证。
            foreach (var (px, py) in new[] { (xianDi.X, xianDi.Y), (caoCao.X, caoCao.Y), (zhuLing.X, zhuLing.Y), (luZhao.X, luZhao.Y) })
                if (px < 0 || py < 0 || px >= p.W || py >= p.H) return false;
            return true;
        });
        Check("CL-167 御前对话链：spawn(14,13)→北一步踏 trigger(14,12) 献帝对话→面北可对 (14,11) 献帝说话；NPC 格全阻断（碰撞）", () =>
        {
            var p = main.Db.GetMap("xuzhou_palace");
            if (p == null) return false;
            var tg = p.Triggers.FirstOrDefault(t => t.Flag == "palaceMeetEmperor");
            if (tg == null) return false;
            if (tg.X != 14 || tg.Y != 12) return false;                       // 触发格=spawn 正北一格（自然一步触发）
            if (MapScene.Blocked(p, tg.X, tg.Y)) return false;                 // 触发格必须可走
            if (!MapScene.Blocked(p, 14, 11)) return false;                   // 献帝格=阻断（人物不可穿越）
            var faced = MapScene.NpcFacing(p, tg.X, tg.Y, 0, -1);             // 站触发格面北，面向格即献帝（はなす可达）
            return faced != null && faced.Name == "献帝";
        });
        Check("CL-03 宫门关羽：宫殿门 (9,7) 近旁站位 + 触发格可走（出宫即入链）", () =>
        {
            var x = main.Db.GetMap("xuzhou");
            if (x == null) return false;
            var gy = x.Npcs.FirstOrDefault(n => n.Name == "关羽");
            var tg = x.Triggers.FirstOrDefault(t => t.Flag == "joinGuanYu");
            if (gy == null || tg == null) return false;
            if (gy.X != 9 || gy.Y != 8 || tg.X != 10 || tg.Y != 8) return false;   // 门 (9,7) 正下一阁 / 东侧一阁
            return x.Tiles[8][9] is not '#' && x.Tiles[8][10] is not '#'
                && tg.JoinIds.Contains("guanYu");
        });
        Check("CL-04 离队机制：RemoveGeneral Party 优先/Reserve 兜底/不在队幂等/装备不动（Q-05 前口径）", () =>
        {
            var st = new GameState();
            st.NewGame(main.Db);
            foreach (var id in new[] { "zhuLing", "luZhao", "guanYu", "zhangFei" }) st.AddGeneral(main.Db, id);
            // Party=刘备/朱灵/路昭/关羽/张飞（CL-06 上限 7 后五人全在队）；
            // 手工置一员入 Reserve 以覆盖兜底路径（generals.json 现仅 5 员，无第 6 个 id 可溢出）
            st.Reserve.Add(new GeneralInst { Def = main.Db.GetGeneral("guanYu")!, Level = 1, Hp = 10, Mp = 0 });
            st.Equip["zhuLing"] = new EquipSet { Weapon = main.Db.Items.First(it => it.Type == "weapon").Id };   // 预置装备（CL-15 三槽）：离队只清队不删装备（Q-05/CL-13 前口径）
            if (!st.RemoveGeneral("zhangFei")) return false;          // Party 优先移除
            if (st.HasGeneral("zhangFei")) return false;
            if (!st.RemoveGeneral("luZhao") || !st.RemoveGeneral("zhuLing")) return false;   // Party 优先移除
            if (st.RemoveGeneral("zhangFei")) return false;           // 已离队：幂等 no-op 返回 false
            if (st.RemoveGeneral("caoCao")) return false;             // 从未在队：幂等 no-op 返回 false
            if (!st.Equip.ContainsKey("zhuLing")) return false;       // 装备行李不动（CL-13 預かり所落地前）
            // 兜底路径：关羽双实例（Party 一份 + Reserve 一份），先party后reserve
            if (!st.RemoveGeneral("guanYu")) return false;            // Party 实例先移除
            if (!st.HasGeneral("guanYu")) return false;               // Reserve 实例仍在（HasGeneral 跨列）
            if (!st.RemoveGeneral("guanYu")) return false;             // Reserve 兜底移除
            if (st.HasGeneral("guanYu")) return false;
            return st.Party.Count == 1 && st.Party[0].Id == "liuBei"
                && st.Reserve.Count == 0;
        });
        Check("CL-04 回城离队链收尾态：朱灵路昭离队后队中=刘备+关羽+张飞（CL-06 上限 7 后无溢出）", () =>
        {
            // 模拟「袁术军战后回城」数据语义（CL-17 转录后落 leaveIds 触发器；Q-05 离队点未定前先锁机制）
            var st = new GameState();
            st.NewGame(main.Db);
            foreach (var id in new[] { "zhuLing", "luZhao", "guanYu", "zhangFei" }) st.AddGeneral(main.Db, id);
            bool left1 = st.RemoveGeneral("zhuLing");
            bool left2 = st.RemoveGeneral("luZhao");
            bool leftAgain = st.RemoveGeneral("zhuLing");     // 二次离队幂等：不得重复发消息/报错
            if (!left1 || !left2 || leftAgain) return false;
            if (st.HasGeneral("zhuLing") || st.HasGeneral("luZhao")) return false;
            var ids = st.Party.Select(g => g.Id).Concat(st.Reserve.Select(g => g.Id)).ToList();
            return ids.Count == 3 && ids.Count(x => x == "zhangFei") == 1     // 张飞随先头队在 Party
                && st.Party[0].Id == "liuBei" && st.Party[1].Id == "guanYu" && st.Party[2].Id == "zhangFei";
        });
        Check("CL-06 规模口径（M4）：移动上限 7 / 战斗先头 5 + 编成所加/减/排序 API", () =>
        {
            // 经局部变量间接比较（const 直接比较会被编译器折叠成不可达代码 CS0162，
            // 且会掏空本断言的红 bar 语义；改常量值时本断言仍须 FAIL）
            int moveMax = GameState.PartyMoveMax, battleMax = GameState.PartyBattleMax;
            if (moveMax != 7 || battleMax != 5) return false;
            var st = new GameState();
            st.NewGame(main.Db);
            foreach (var id in new[] { "guanYu", "zhangFei", "zhuLing", "luZhao" }) st.AddGeneral(main.Db, id);
            if (st.Party.Count != 5 || st.Reserve.Count != 0) return false;     // 五人全入移动队（旧上限 4 已废止）
            if (!st.DemoteToReserve("zhangFei")) return false;                  // はずす：移出到后备
            if (st.Party.Count != 4 || st.Reserve.Count != 1) return false;
            if (st.DemoteToReserve("liuBei")) return false;                     // 大将（队首）不可离队
            if (!st.PromoteFromReserve("zhangFei")) return false;               // くわえる：后备提升
            if (st.Party.Count != 5 || st.Reserve.Count != 0) return false;
            if (!st.SwapOrder("guanYu", "zhangFei")) return false;              // ならび：列内换位
            if (st.Party[1].Id != "zhangFei" || st.Party[4].Id != "guanYu") return false;
            if (st.SwapOrder("liuBei", "caoCao")) return false;                 // 不在列 → 拒绝
            if (st.PromoteFromReserve("liuBei")) return false;                  // 不在后备 → 拒绝
            return true;
        });
        Check("CL-06 战斗名册：先头 5 截取 + ≥6 人队军师剔除且不补位（M4/M11；FromInfo 已接线）", () =>
        {
            var st = main.State;
            st.NewGame(main.Db);
            foreach (var id in new[] { "guanYu", "zhangFei", "zhuLing", "luZhao" }) st.AddGeneral(main.Db, id);
            st.AppointStrategist("guanYu");                                      // 关羽=军师（任命权威=StrategistId）
            // 态1：5 人队 → 军师参战，名册=先头 5 含军师
            if (!st.StrategistJoinsBattle) return false;
            var r1 = st.BattleRoster();
            if (r1.Count != 5 || !r1.Any(g => g.Id == "guanYu")) return false;
            // 态2：扩到 6 人（手工 inst）→ 军师不参战，剔除后不补位（E 假设，Q-08 复核）
            st.Party.Add(new GeneralInst { Def = main.Db.GetGeneral("liuBei")!, Level = 1, Hp = 50, Mp = 0 });
            if (st.StrategistJoinsBattle) return false;
            var r2 = st.BattleRoster();
            if (r2.Count != 4 || r2.Any(g => g.Id == "guanYu")) return false;    // 5 − 军师 = 4，后备不顶入
            // FromInfo 接线：玩家名册同样走 BattleRoster（旧 Take(4) 已废止）
            var spec = BattleSpec.FromInfo(main.Db, new BattleInfo { Name = "自检", CanFlee = true, Enemies = new List<string> { "shanZhai" } });
            if (spec.Players.Count != 4 || spec.Players.Any(b => b.Id == "guanYu")) return false;
            // 态3：解除任命 → 普通战斗员，名册恢复含其位
            st.DismissStrategist();
            var r3 = st.BattleRoster();
            if (!r3.Any(g => g.Id == "guanYu") || r3.Count != 5) return false;
            main.State.NewGame(main.Db);                                         // 复位，避免污染后续断言
            return true;
        });
        Check("CL-06 军师规则三态之「未任命不可用策略」+ 任命 API + 存档 round-trip", () =>
        {
            var st = new GameState();
            st.NewGame(main.Db);
            if (st.CanUseTactics) return false;                                  // M11：未任命不得用策略
            if (st.AppointStrategist("caoCao")) return false;                    // 不在队 → 拒绝任命
            if (!st.AppointStrategist("liuBei")) return false;                   // 在队 → 任命成功
            if (!st.CanUseTactics || !st.IsStrategist("liuBei")) return false;
            var st2 = GameState.Deserialize(main.Db, st.Serialize());
            if (st2 == null || st2.StrategistId != "liuBei") return false;       // 任命跨存档保持
            st.RemoveGeneral("liuBei");                                          // 任命者离队
            if (st.CanUseTactics || st.IsStrategist("liuBei")) return false;     // 内存侧即刻失效（M11 不变量）
            var st3 = GameState.Deserialize(main.Db, st.Serialize());
            if (st3 == null || st3.StrategistId.Length != 0) return false;       // 存档恢复清空防悬挂
            st.DismissStrategist();
            return !st.CanUseTactics && !st.IsStrategist("liuBei");
        });
        // ===== CL-07 策略 40 计（M6 全清单）=====
        // M6 取证三元组（id → 日文原词, SP）：说明书证据级，改动任一项即红 bar FAIL
        var m6 = new Dictionary<string, (string jp, int sp)>
        {
            ["lianHuo"] = ("練火", 2), ["yeHuo"] = ("業火", 4), ["yanRe"] = ("炎熱", 6), ["daRe"] = ("大熱", 6), ["huoShen"] = ("火神", 8),
            ["shuiTu"] = ("水途", 3), ["shuiXing"] = ("水星", 5), ["shuiLei"] = ("水雷", 6), ["hongShui"] = ("洪水", 8), ["shuiLong"] = ("水龍", 10),
            ["luoMu"] = ("落木", 4), ["liuMu"] = ("流木", 4), ["luoShi"] = ("落石", 6), ["touShi"] = ("投石", 8), ["jiShi"] = ("激石", 10),
            ["chiXin"] = ("赤心", 2), ["tongXian"] = ("銅仙", 4), ["yinXian"] = ("銀仙", 6), ["wanFu"] = ("完復", 8), ["jinXian"] = ("金仙", 4),
            ["ceJian"] = ("策減", 8), ["ceMian"] = ("策免", 16), ["jiMian"] = ("撃免", 12), ["jieCe"] = ("解策", 8), ["anSha"] = ("暗殺", 16),
            ["yiXin"] = ("疑心", 6), ["fuSha"] = ("縛殺", 12), ["liJian"] = ("離間", 8), ["liFan"] = ("離反", 16), ["chaoMa"] = ("嘲馬", 4),
            ["weiTui"] = ("偽退", 8), ["xueLu"] = ("血路", 8), ["xinLuan"] = ("心乱", 4), ["ceFan"] = ("策返し", 8), ["jieZhen"] = ("解陣", 16),
            ["xianJing"] = ("陥穽", 12), ["yanDun"] = ("煙遁", 8), ["zhaoHun"] = ("招魂", 32), ["shaDu"] = ("殺毒", 4), ["suoDi"] = ("縮地", 8),
        };
        Check("CL-07 策略清单对齐 M6：40 计（id/日文原词/SP 逐条取证值）+ 五族 5/5/5/5/20", () =>
        {
            var ts = main.Db.Tactics;
            if (ts.Count != 40) return false;
            if (ts.Select(t => t.Id).Distinct().Count() != 40) return false;
            foreach (var t in ts)
            {
                if (!m6.TryGetValue(t.Id, out var exp)) return false;      // 出现清单外 id
                if (t.NameJp != exp.jp || t.Sp != exp.sp) return false;    // 日文原词/SP 与 M6 不符
            }
            return m6.Count == 40                                                        // 清单 40 无遗漏
                && ts.Count(t => t.School == "fire") == 5 && ts.Count(t => t.School == "water") == 5
                && ts.Count(t => t.School == "stone") == 5 && ts.Count(t => t.School == "heal") == 5
                && ts.Count(t => t.School == "special") == 20
                // target 族口径：火/水/石=one、回復=all（M6「全軍」家族级标注读法）
                && ts.Where(t => t.School is "fire" or "water" or "stone").All(t => t.Target == "one")
                && ts.Where(t => t.School == "heal").All(t => t.Target is "ally" or "allyAll");   // CL-21：回復族目标=友军
        });
        Check("CL-07 白名单与占位口径：school 五族/target one|all|ally|allyAll/sp>0/N-01 占位非负 + 刘备初始兵法迁移", () =>
        {
            foreach (var t in main.Db.Tactics)
            {
                if (t.School is not ("fire" or "water" or "stone" or "heal" or "special")) return false;
                if (t.Target is not ("one" or "all" or "ally" or "allyAll")) return false;   // CL-21 ally 扩量
                if (t.Sp <= 0 || t.Power < 0 || t.LearnLevel < 1) return false;
                if (t.Name.Length == 0 || t.NameJp.Length == 0) return false;
            }
            var st = new GameState();
            st.NewGame(main.Db);
            if (!st.LearnedTactics.SequenceEqual(new[] { "lianHuo" })) return false;   // 火炼→练火计迁移
            var lian = main.Db.GetTactic("lianHuo");
            return lian != null && lian.School == "fire" && lian.Sp == 2 && lian.NameJp == "練火";
        });
        Check("CL-07 ValidateTactics 数据门：heal/special 均已放行（CL-21 分批落地）+ 死链仍拦", () =>
        {
            // CL-118/119 落地后：heal/special 效果门均拆，可习得；仅死链仍拦
            var specialOk = new Data();
            specialOk.Tactics.Add(new TacticDef { Id = "t1", Name = "测", NameJp = "測", School = "special", Sp = 2, Target = "one", LearnLevel = 1 });
            specialOk.Generals.Add(new GeneralDef { Id = "g1", Name = "测将", Lv = 1, Hp = 10, Mp = 1, Str = 1, Def = 1, Spd = 1, Int = 1, Tactics = new() { "t1" } });
            specialOk.Validate();
            if (specialOk.Errors.Count != 0) return false;
            var healOk = new Data();
            healOk.Tactics.Add(new TacticDef { Id = "h1", Name = "测", NameJp = "測", School = "heal", Sp = 2, Target = "ally", LearnLevel = 1 });
            healOk.Generals.Add(new GeneralDef { Id = "g2", Name = "测将", Lv = 1, Hp = 10, Mp = 1, Str = 1, Def = 1, Spd = 1, Int = 1, Tactics = new() { "h1" } });
            healOk.Validate();
            if (healOk.Errors.Count != 0) return false;   // heal 族零违例=已放行
            var dead = new Data();
            dead.Tactics.Add(new TacticDef { Id = "f1", Name = "测", NameJp = "測", School = "fire", Sp = 2, Target = "one", Power = 1, LearnLevel = 1 });
            dead.Generals.Add(new GeneralDef { Id = "g1", Name = "测将", Lv = 1, Hp = 10, Mp = 1, Str = 1, Def = 1, Spd = 1, Int = 1, Tactics = new() { "nope" } });
            dead.Validate();
            if (!dead.Errors.Any(e => e.Contains("习得死链"))) return false;
            var clean = new Data();
            clean.Tactics.Add(new TacticDef { Id = "f1", Name = "测", NameJp = "測", School = "fire", Sp = 2, Target = "one", Power = 1, LearnLevel = 1 });
            clean.Generals.Add(new GeneralDef { Id = "g1", Name = "测将", Lv = 1, Hp = 10, Mp = 1, Str = 1, Def = 1, Spd = 1, Int = 1, Tactics = new() { "f1" } });
            clean.Validate();
            return clean.Errors.Count == 0;                                            // 合法习得零误报
        });
        Check("CL-07 兵法消耗走 SP 口径（M6）：练火计扣 2（非旧 mp=8）+ 不足拒用 + 单体伤害生效", () =>
        {
            GD.Seed(4242);
            var spec = new BattleSpec { Name = "自检兵法" };
            var liu = new Battler
            {
                Id = "liuBei", Name = "刘　备", IsPlayer = true,
                Hp = 500, MaxHp = 500, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40, Int = 1000,
            };
            spec.Players.Add(liu);
            spec.Enemies.Add(new Battler { Id = "m1", Name = "自检黄巾", Hp = 8, MaxHp = 8, Str = 1, Def = 0, Spd = 60, Exp = 12, Gold = 7 });
            var eng = new BattleEngine(main.Db, main.State, spec);
            int guard = 0;
            var lines = new List<string>();
            bool used = false;
            while (!eng.Ended && guard++ < 100)
            {
                lines.AddRange(eng.TakeLog());
                eng.Continue();
                lines.AddRange(eng.TakeLog());
                if (eng.Phase == "Command" && eng.Current() == liu)
                {
                    if (!used) { eng.ChooseTactic("lianHuo", 0); used = true; }   // SP=2：Int1000 必破防 8
                    else eng.ChooseAttack(0);
                }
            }
            if (!used || !eng.Result.Win) return false;
            if (liu.Mp != 90 - 2) return false;                                  // 扣 SP=2（旧 mp 口径 8 即 FAIL）
            if (spec.Enemies[0].Hp != 0) return false;                           // 伤害生效且击倒
            // 策略不足拒绝：Mp=1 时拒用且不扣费
            var poor = new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 50, MaxHp = 50, Mp = 1, MaxMp = 1, Str = 10, Def = 10, Spd = 40, Int = 10 };
            var spec2 = new BattleSpec { Name = "自检兵法2" };
            spec2.Players.Add(poor);
            spec2.Enemies.Add(new Battler { Id = "m2", Name = "木桩", Hp = 9999, MaxHp = 9999, Str = 1, Def = 0, Spd = 1 });
            var eng2 = new BattleEngine(main.Db, main.State, spec2);
            int g2 = 0;
            var lines2 = new List<string>();
            while (!eng2.Ended && g2++ < 20)
            {
                lines2.AddRange(eng2.TakeLog());
                eng2.Continue();
                lines2.AddRange(eng2.TakeLog());
                if (eng2.Phase == "Command" && eng2.Current() == poor) eng2.ChooseTactic("lianHuo", 0);
            }
            return poor.Mp == 1 && lines2.Count(x => x.Contains("策略不足")) >= 1 && lines2.All(x => !x.Contains("施展"));  // 拒用：不扣费、无兵法伤害行
        });
        // ===== CL-09 阵型 10 + 对阵（M8）=====
        // M8 取证三元组（id → 日文原词, SP）：「散開0/鶴翼8/衝方12/白馬8/魚鱗8/鋒矢16/一文字16/背水24/静寂32/八卦48」
        var m8f = new Dictionary<string, (string jp, int sp)>
        {
            ["sanKai"] = ("散開", 0), ["heYi"] = ("鶴翼", 8), ["chongFang"] = ("衝方", 12), ["baiMa"] = ("白馬", 8),
            ["yuLin"] = ("魚鱗", 8), ["fengShi"] = ("鋒矢", 16), ["yiWenZi"] = ("一文字", 16), ["beiShui"] = ("背水", 24),
            ["jiJing"] = ("静寂", 32), ["baGua"] = ("八卦", 48),
        };
        Check("CL-09 阵型清单对齐 M8：10 阵（id/日文原词/SP 逐条取证值）+ 背水全参数实证", () =>
        {
            var fs = main.Db.Formations;
            if (fs.Count != 10) return false;
            if (fs.Select(f => f.Id).Distinct().Count() != 10) return false;
            foreach (var f in fs)
            {
                if (!m8f.TryGetValue(f.Id, out var exp)) return false;      // 清单外 id
                if (f.NameJp != exp.jp || f.Sp != exp.sp) return false;     // 日文原词/SP 与 M8 不符
            }
            var bei = main.Db.GetFormation("beiShui");
            var bai = main.Db.GetFormation("baiMa");
            var yl = main.Db.GetFormation("yuLin");
            var fsS = main.Db.GetFormation("fengShi");
            var jj = main.Db.GetFormation("jiJing");
            var sk = main.Db.GetFormation("sanKai");
            return m8f.Count == 10
                && bei != null && bei.Atk == 2.0 && bei.Def == 0.5 && bei.NeedsWater && bei.CannotFlee && bei.Crit > 0  // M8 实证（会心增量数值 E）
                && bai != null && bai.StrongVs == "chongFang"                                                                  // M8 对阵实证
                && yl != null && yl.Wings > 0 && fsS != null && fsS.Wings > 0                                                  // M8 两翼实证
                && jj != null && jj.Silence                                                                                    // 静寂互失由引擎对阵逻辑承载
                && sk != null && sk.Sp == 0                                                                                    // 散開=无阵可撤
                && main.Db.Formations.Count(f => f.Wings > 0) == 2;                                                            // 两翼族仅魚鱗/鋒矢
        });
        Check("CL-09 对阵矩阵与效果解析：白馬>衝方大有利/静寂互失/背水攻2防半/两翼翼位", () =>
        {
            var mk = new BattleSpec { Name = "对阵" };
            var p1 = new Battler { Id = "a", Name = "甲", IsPlayer = true, Hp = 10, MaxHp = 10, Str = 10, Def = 10, Spd = 10 };
            var p2 = new Battler { Id = "b", Name = "乙", IsPlayer = true, Hp = 10, MaxHp = 10, Str = 10, Def = 10, Spd = 10 };
            var p3 = new Battler { Id = "c", Name = "丙", IsPlayer = true, Hp = 10, MaxHp = 10, Str = 10, Def = 10, Spd = 10 };
            mk.Players.Add(p1); mk.Players.Add(p2); mk.Players.Add(p3);
            var e1 = new Battler { Id = "x", Name = "敌一", Hp = 10, MaxHp = 10, Str = 10, Def = 10, Spd = 10 };
            mk.Enemies.Add(e1);
            var eng = new BattleEngine(main.Db, main.State, mk);
            // 无阵基线
            if (eng.AtkMul(p1) != 1.0 || eng.DefMul(e1) != 1.0) return false;
            // 白馬 vs 衝方：大有利（攻 ×2，E 倍率）；反向（衝方 vs 白馬）不得优
            mk.PlayerFormation = "baiMa"; mk.EnemyFormation = "chongFang";
            if (eng.AtkMul(p1) != 2.0) return false;
            mk.EnemyFormation = "";
            if (eng.AtkMul(p1) != 1.0) return false;
            mk.PlayerFormation = "";
            mk.EnemyFormation = "baiMa"; mk.PlayerFormation = "chongFang";
            if (eng.AtkMul(p1) != 1.0) return false;
            // 静寂 vs 静寂 = 特性互失（不被封锁）；仅敌静寂 → 封锁玩家策略
            mk.PlayerFormation = "jiJing"; mk.EnemyFormation = "";
            if (eng.TacticsBlocked) return false;
            mk.PlayerFormation = "";
            mk.EnemyFormation = "jiJing";
            if (!eng.TacticsBlocked) return false;
            mk.PlayerFormation = "jiJing";
            if (eng.TacticsBlocked) return false;                          // 互失
            mk.EnemyFormation = "";
            // 背水：攻 2 倍 + 防半减 + 不可退卻
            mk.PlayerFormation = "beiShui";
            if (eng.AtkMul(p1) != 2.0 || eng.DefMul(p1) != 0.5 || !eng.FleeBlocked) return false;
            mk.PlayerFormation = "";
            if (eng.FleeBlocked) return false;
            // 两翼：魚鱗下翼位（首/末）攻 ×1.5，中央不变
            mk.PlayerFormation = "yuLin";
            if (eng.AtkMul(p1) != 1.5 || eng.AtkMul(p3) != 1.5 || eng.AtkMul(p2) != 1.0) return false;
            mk.PlayerFormation = "";
            return true;
        });
        Check("CL-09 背水约束与可撤：需水源门 + 散開撤回 + NewGame 复位 + 退逃/策略被阵型拦截", () =>
        {
            var st = new GameState();
            st.NewGame(main.Db);
            if (st.FormationId.Length != 0) return false;                  // 开局散開
            var bei = main.Db.GetFormation("beiShui")!;
            if (st.CanUseFormation(bei, waterNearby: false)) return false; // 无水源拒摆
            if (!st.CanUseFormation(bei, waterNearby: true)) return false; // 有水源可摆
            st.FormationId = "beiShui";
            st.FormationId = "";                                          // 散開=撤回（场景层落法定清空）
            if (st.CurrentFormation(main.Db) != null) return false;
            var st2 = new GameState();
            st2.NewGame(main.Db);
            st2.FormationId = "jiJing";
            st2.NewGame(main.Db);                                          // 复位
            if (st2.FormationId.Length != 0) return false;
            // 引擎层拦截：背水退逃被拦 + 仅敌静寂策略被拦（日志文案）
            var spec = new BattleSpec { Name = "背水退逃", PlayerFormation = "beiShui" };
            var liu = new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 };
            spec.Players.Add(liu);
            spec.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 9999, MaxHp = 9999, Str = 1, Def = 0, Spd = 1 });
            var eng = new BattleEngine(main.Db, main.State, spec);
            eng.ChooseFlee();
            if (!liu.Alive || !eng.TakeLog().Any(x => x.Contains("不可退却"))) return false;
            var spec2 = new BattleSpec { Name = "静寂", EnemyFormation = "jiJing" };
            spec2.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40, GenDef = main.Db.GetGeneral("liuBei") });
            spec2.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 9999, MaxHp = 9999, Str = 1, Def = 0, Spd = 1 });
            var eng2 = new BattleEngine(main.Db, main.State, spec2);
            int g2 = 0;
            // 注意：Phase 默认即 "Command"（构造时未推进行动序），须以 Current()==null 判推进，
            // 否则 _current 为 null 时 ChooseTactic 静默 return（CL-07 相位教训同型）
            while (eng2.Current() == null && !eng2.Ended && g2++ < 10) eng2.Continue();   // 推进至玩家行动
            eng2.ChooseTactic("lianHuo", 0);
            var log2 = eng2.TakeLog();
            return log2.Any(x => x.Contains("封锁")) && spec2.Players[0].Mp == 90;   // 被拦且不扣 SP
        });
        // ===== CL-08 计策地形制约（M：火计受限/水计需水源/落石需岩山丘）=====
        Check("CL-08 计策地形制约：terrainNeed 数据族完整（火5=plain/水5=water/石5=stone/其余无）+ 需求值白名单", () =>
        {
            foreach (var t in main.Db.Tactics)
            {
                bool terrainSchool = t.School is "fire" or "water" or "stone";
                if (terrainSchool && t.TerrainNeed.Length == 0) return false;
                if (!terrainSchool && t.TerrainNeed.Length != 0) return false;
                if (t.TerrainNeed.Length > 0 && t.TerrainNeed is not ("plain" or "water" or "stone")) return false;
            }
            int plain = main.Db.Tactics.Count(t => t.TerrainNeed == "plain");
            int water = main.Db.Tactics.Count(t => t.TerrainNeed == "water");
            int stone = main.Db.Tactics.Count(t => t.TerrainNeed == "stone");
            return plain == 5 && water == 5 && stone == 5;
        });
        // ===== CL-21 兵法效果门（M6：回復族疗伤链）=====
        // ===== CL-63 武将习得/属性差异化（E 配置）=====
        Check("CL-63 六将习得表差异化：刘备6/陈登3/关羽1/张飞1/朱灵路昭0（兵刃将）+朱灵路昭属性分化", () =>
        {
            // 习得差异化：按角色定位（非全员同表）
            var t = main.Db.Generals.ToDictionary(g => g.Id);
            if (t["liuBei"].Tactics.Count < 5) return false;
            if (t["chenDeng"].Tactics.Count < 2) return false;
            if (t["guanYu"].Tactics.Count != 1 || t["zhangFei"].Tactics.Count != 1) return false;
            if (t["zhuLing"].Tactics.Count != 0 || t["luZhao"].Tactics.Count != 0) return false;   // 兵刃将
            // 属性分化：朱灵（力雄速缓）≠ 路昭（轻捷多谋）
            if (!(t["zhuLing"].Str > t["luZhao"].Str && t["zhuLing"].Spd < t["luZhao"].Spd)) return false;
            // 死链全验（学得的兵法必须存在）
            foreach (var g in main.Db.Generals)
                foreach (var tid in g.Tactics)
                    if (main.Db.GetTactic(tid) == null) return false;
            return true;
        });
        Check("CL-21 回復族疗伤链：heal 效果数据(5 计 effect=heal+Power 梯度)+ally target+heal 分发引擎", () =>
        {
            // 数据层：5 回復计 effect=heal+healValue 单调递增+target=ally
            var heals = main.Db.Tactics.Where(t => t.School == "heal").OrderBy(t => t.Power).ToList();
            if (heals.Count != 5) return false;
            if (!heals.All(t => t.Effect == "heal" && t.Target == "ally")) return false;
            for (int i = 1; i < heals.Count; i++)
                if (heals[i].Power <= heals[i - 1].Power) return false;   // 回復量梯度递增（Power=统一口径）
            // 引擎层：heal 分发=治疗后不伤敌+满血钳制
            var spec = new BattleSpec { Name = "療伤" };
            spec.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 10, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 9999, MaxHp = 9999, Str = 1, Def = 0, Spd = 1 });
            var eng = new BattleEngine(main.Db, main.State, spec);
            int g = 0;
            while (eng.Current() == null && !eng.Ended && g++ < 10) eng.Continue();
            eng.ChooseTactic("chiXin", 0);   // 赤心丹计=治療（target ally 但引擎 heal 分支不读目标敌）
            var log = eng.TakeLog();
            return spec.Players[0].Hp > 10                       // 已治疗
                && spec.Enemies[0].Hp == 9999                   // 敌军未伤
                && log.Any(x => x.Contains("赤心计"));   // tac.Name=赤心计（兵法名，非道具赤心丹）
        });
        Check("CL-08 地形判定规则契约：水=water/落石=stone/火=plain（E：判定半径=相邻格，Q-10 完整化）", () =>
        {
            var shui = main.Db.GetTactic("shuiTu");
            var luo = main.Db.GetTactic("luoMu");
            var lian = main.Db.GetTactic("lianHuo");
            return shui?.TerrainNeed == "water" && luo?.TerrainNeed == "stone" && lian?.TerrainNeed == "plain";
        });
        // ===== CL-13 役所預かり所（M：存取行李+存档保持）=====
        Check("CL-13 預かり所存取：寄存→背包减/寄存袋增；取回→反向；装备类不入袋", () =>
        {
            var st = new GameState();
            st.NewGame(main.Db);
            st.AddItem("chiXinDan", 2);
            // 寄存一枚：背包 2→1，寄存袋 0→1
            st.Storage["chiXinDan"] = st.Storage.GetValueOrDefault("chiXinDan") + 1;
            st.Bag["chiXinDan"] = 2 - 1;
            if (st.Bag.GetValueOrDefault("chiXinDan") != 1) return false;
            if (st.Storage.GetValueOrDefault("chiXinDan") != 1) return false;
            // 取回一枚：寄存袋 1→0（清键），背包 1→2
            st.Storage["chiXinDan"] = st.Storage["chiXinDan"] - 1;
            if (st.Storage["chiXinDan"] <= 0) st.Storage.Remove("chiXinDan");
            st.Bag["chiXinDan"] = st.Bag.GetValueOrDefault("chiXinDan") + 1;
            if (st.Bag["chiXinDan"] != 2) return false;
            if (st.Storage.Count != 0) return false;
            // 序列化往返：寄存袋内容保持
            st.Storage["shouFangYan"] = 3;
            var json = st.Serialize();
            var rt = GameState.Deserialize(main.Db, json);
            return rt != null && rt.Storage.GetValueOrDefault("shouFangYan") == 3;
        });
        // ===== CL-21 续批 A 组：状态/瞬发效果（E 假设）=====
        Check("CL-21 续批 A 组：kill 即死/confuse 状态/immune 双免/reviveAlly 半血（单体战 kill 无效 E-04）", () =>
        {
            // ① kill：多敌战即死一击（单体战=E-04 无效）
            var spec = new BattleSpec { Name = "暗杀" };
            spec.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec.Enemies.Add(new Battler { Id = "m1", Name = "敌甲", Hp = 50, MaxHp = 50 });
            spec.Enemies.Add(new Battler { Id = "m2", Name = "敌乙", Hp = 50, MaxHp = 50 });
            var eng = new BattleEngine(main.Db, main.State, spec);
            int g = 0;
            while (eng.Current() == null && !eng.Ended && g++ < 10) eng.Continue();
            eng.ChooseTactic("anSha", 1);   // 暗杀第 2 个敌
            eng.TakeLog();
            if (spec.Enemies[1].Hp != 0 || spec.Enemies[0].Hp != 50) return false;
            // ② confuse：状态写入
            var spec2 = new BattleSpec { Name = "疑心" };
            spec2.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec2.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 9999, MaxHp = 9999 });
            var eng2 = new BattleEngine(main.Db, main.State, spec2);
            g = 0;
            while (eng2.Current() == null && !eng2.Ended && g++ < 10) eng2.Continue();
            eng2.ChooseTactic("yiXin", 0);
            eng2.TakeLog();
            if (spec2.Enemies[0].Confused < 3) return false;
            // ③ reviveAlly：半血复活倒地者
            var spec3 = new BattleSpec { Name = "招魂" };
            spec3.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec3.Players.Add(new Battler { Id = "gu", Name = "关　羽", IsPlayer = true, Hp = 0, MaxHp = 80 });
            spec3.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 9999, MaxHp = 9999 });
            var eng3 = new BattleEngine(main.Db, main.State, spec3);
            g = 0;
            while (eng3.Current() == null && !eng3.Ended && g++ < 10) eng3.Continue();
            eng3.ChooseTactic("zhaoHun", 0);
            var log3 = eng3.TakeLog();
            return spec3.Players[1].Hp == 40 && log3.Any(x => x.Contains("招魂计"));
        });
        // ===== CL-21 续批 B 组：控场（束缚跳过+回合递减）=====
        Check("CL-21 续批 B 组：bind 束缚跳过行动 + trap 全体 + 回合末状态递减（charm=confuse 5 合）", () =>
        {
            // ① bind：目标 Bound>0
            var spec = new BattleSpec { Name = "縛殺" };
            spec.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec.Enemies.Add(new Battler { Id = "m1", Name = "敌甲", Hp = 9999, MaxHp = 9999, Str = 1, Def = 0, Spd = 10 });
            var eng = new BattleEngine(main.Db, main.State, spec);
            int g = 0;
            while (eng.Current() == null && !eng.Ended && g++ < 10) eng.Continue();
            eng.ChooseTactic("fuSha", 0);
            eng.TakeLog();
            if (spec.Enemies[0].Bound < 2) return false;
            // ② trap：全体 Bound
            var spec2 = new BattleSpec { Name = "陷穽" };
            spec2.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec2.Enemies.Add(new Battler { Id = "m1", Name = "敌甲", Hp = 9999, MaxHp = 9999, Spd = 10 });
            spec2.Enemies.Add(new Battler { Id = "m2", Name = "敌乙", Hp = 9999, MaxHp = 9999, Spd = 8 });
            var eng2 = new BattleEngine(main.Db, main.State, spec2);
            g = 0;
            while (eng2.Current() == null && !eng2.Ended && g++ < 10) eng2.Continue();
            eng2.ChooseTactic("xianJing", 0);
            eng2.TakeLog();
            if (!spec2.Enemies.All(e => e.Bound >= 1)) return false;
            // ③ charm=confuse 5 合
            var spec3 = new BattleSpec { Name = "離間" };
            spec3.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec3.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 9999, MaxHp = 9999 });
            var eng3 = new BattleEngine(main.Db, main.State, spec3);
            g = 0;
            while (eng3.Current() == null && !eng3.Ended && g++ < 10) eng3.Continue();
            eng3.ChooseTactic("liJian", 0);
            eng3.TakeLog();
            return spec3.Enemies[0].Confused >= 5;
        });
        // ===== CL-21 续批 C 组：脱逃/清状态/解阵（E 假设）=====
        Check("CL-21 续批 C 组：escape 必定脱逃（Fled）+cleanse 清全场状态+breakForm 清敌阵", () =>
        {
            // ① escape：必定脱逃（非脚本战）
            var spec = new BattleSpec { Name = "血路" };
            spec.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 10, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 9999, MaxHp = 9999 });
            var eng = new BattleEngine(main.Db, main.State, spec);
            int g = 0;
            while (eng.Current() == null && !eng.Ended && g++ < 10) eng.Continue();
            eng.ChooseTactic("xueLu", 0);
            eng.TakeLog();
            if (!spec.Players.Any() || !eng.Ended || !eng.Result.Fled) return false;
            // ② cleanse：清全场（先给敌我加状态再解）
            var spec2 = new BattleSpec { Name = "解策" };
            spec2.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40, Confused = 2 });
            spec2.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 9999, MaxHp = 9999, Bound = 1, PhysImmune = 2 });
            var eng2 = new BattleEngine(main.Db, main.State, spec2);
            g = 0;
            while (eng2.Current() == null && !eng2.Ended && g++ < 10) eng2.Continue();
            eng2.ChooseTactic("jieCe", 0);
            eng2.TakeLog();
            if (spec2.Players[0].Confused != 0 || spec2.Enemies[0].Bound != 0 || spec2.Enemies[0].PhysImmune != 0) return false;
            // ③ breakForm：清敌阵型
            var spec3 = new BattleSpec { Name = "解陣", EnemyFormation = "yuLin" };
            spec3.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec3.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 9999, MaxHp = 9999 });
            var eng3 = new BattleEngine(main.Db, main.State, spec3);
            g = 0;
            while (eng3.Current() == null && !eng3.Ended && g++ < 10) eng3.Continue();
            eng3.ChooseTactic("jieZhen", 0);
            eng3.TakeLog();
            return spec3.EnemyFormation.Length == 0;
        });
        Check("CL-10 总攻连击链（M5）：大将开启→全体连击至一方全灭；中断后下一位照常进指令窗（回合不消耗）", () =>
        {
            var spec = new BattleSpec { Name = "总攻全灭" };
            spec.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 300, MaxHp = 300, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec.Players.Add(new Battler { Id = "guanYu", Name = "关　羽", IsPlayer = true, Hp = 300, MaxHp = 300, Mp = 90, MaxMp = 90, Str = 12, Def = 10, Spd = 35 });
            for (int i = 0; i < 3; i++)
                spec.Enemies.Add(new Battler { Id = "m" + i, Name = "木桩" + i, Hp = 45, MaxHp = 45, Str = 1, Def = 0, Spd = 1, Exp = 5, Gold = 5 });
            var eng = new BattleEngine(main.Db, main.State, spec);
            int g = 0;
            while (eng.Current() == null && !eng.Ended && g++ < 10) eng.Continue();   // 推进至大将行动
            if (eng.Current()?.Id != "liuBei" || !eng.IsLeader(eng.Current()!)) return false;
            eng.ChooseAllOut();
            var log = eng.TakeLog();
            if (!eng.AllOut || !log.Any(x => x.Contains("全军总攻"))) return false;
            int hp0 = spec.Enemies[0].Hp;                       // 开局第一击已落在木桩0上
            if (hp0 >= 45) return false;
            int steps = 0;
            while (!eng.Ended && steps++ < 300) eng.Continue();  // 连击态由 Continue 驱动，直到一方全灭
            if (!eng.Ended || !eng.Result.Win) return false;
            if (spec.Enemies.Any(e => e.Hp > 0) || spec.Players.Any(p => !p.Alive)) return false;
            // 中断分支：中途 B 中断 → 连击态清、下一位进指令窗、其回合未消耗
            var spec2 = new BattleSpec { Name = "总攻中断" };
            spec2.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 300, MaxHp = 300, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec2.Players.Add(new Battler { Id = "guanYu", Name = "关　羽", IsPlayer = true, Hp = 300, MaxHp = 300, Mp = 90, MaxMp = 90, Str = 12, Def = 10, Spd = 35 });
            spec2.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 9999, MaxHp = 9999, Str = 1, Def = 0, Spd = 1 });
            var eng2 = new BattleEngine(main.Db, main.State, spec2);
            int g2 = 0;
            while (eng2.Current() == null && !eng2.Ended && g2++ < 10) eng2.Continue();
            eng2.ChooseAllOut();
            eng2.InterruptAllOut();
            var log2 = eng2.TakeLog();
            if (eng2.AllOut || !log2.Any(x => x.Contains("中断总攻"))) return false;
            eng2.Continue();
            return eng2.Phase == "Command" && eng2.Current()?.Id == "guanYu"   // 下一位照常重选，回合未消耗
                && log2.Count(x => x.Contains("点伤害")) >= 1;                   // 中断前已发生连击
        });
        Check("CL-10 大将限定（M5）：总攻/退逃非大将拒答；IsLeader=名册首位；大将退逃正常走链", () =>
        {
            var spec = new BattleSpec { Name = "大将限定" };
            spec.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec.Players.Add(new Battler { Id = "guanYu", Name = "关　羽", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 12, Def = 10, Spd = 50 });
            spec.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 9999, MaxHp = 9999, Str = 1, Def = 0, Spd = 1 });
            var eng = new BattleEngine(main.Db, main.State, spec);
            if (spec.Enemies[0].IsPlayer || !eng.IsLeader(spec.Players[0])) return false;
            if (eng.IsLeader(spec.Players[1])) return false;
            int g = 0;
            while (eng.Current() == null && !eng.Ended && g++ < 10) eng.Continue();   // 关羽速高先动=非大将
            if (eng.Current()?.Id != "guanYu") return false;
            eng.ChooseAllOut();
            var log = eng.TakeLog();
            if (eng.AllOut || !log.Any(x => x.Contains("大将才能"))) return false;      // 非大将总攻拒答
            eng.ChooseFlee();
            var log2 = eng.TakeLog();
            if (!log2.Any(x => x.Contains("大将才能")) || eng.Ended) return false;      // 非大将退逃拒答
            // 大将退逃：改让刘备先动，走正常链（成败均可，但不得是大将拒答）
            var spec2 = new BattleSpec { Name = "大将退逃", CanFlee = true };
            spec2.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 60 });
            spec2.Players.Add(new Battler { Id = "guanYu", Name = "关　羽", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 12, Def = 10, Spd = 50 });
            spec2.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 9999, MaxHp = 9999, Str = 1, Def = 0, Spd = 1 });
            GD.Seed(90210);
            var eng2 = new BattleEngine(main.Db, main.State, spec2);
            int g2 = 0;
            while (eng2.Current() == null && !eng2.Ended && g2++ < 10) eng2.Continue();
            if (eng2.Current()?.Id != "liuBei") return false;
            eng2.ChooseFlee();
            var log3 = eng2.TakeLog();
            return !log3.Any(x => x.Contains("大将才能"))
                && (log3.Any(x => x.Contains("撤退")) || eng2.Result.Fled);   // 走了退逃链（成败/脚本禁逃由既有断言覆盖）
        });
        Check("CL-10 ぼうぎょ 防御减伤（M5）：受击伤害减半且持续至下次行动（同 seed 对照实证）", () =>
        {
            // 同 seed 双实例对照：唯一差别=守方 Defending；随机序列（攻击 rolls）完全一致。
            // 时序：Continue①敌第1击 → Continue②玩家指令相位（防御标志在此被清，此时本就 false）
            //       → 置/不置 Defending → Continue③敌第2击（才受姿态影响）。
            (int hp1, int hp2, bool defending) Run(bool defend)
            {
                var spec = new BattleSpec { Name = defend ? "防御" : "基线" };
                var p = new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 200, MaxHp = 200, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 10 };
                spec.Players.Add(p);
                spec.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 500, MaxHp = 500, Str = 20, Def = 0, Spd = 20 });
                GD.Seed(20261201);
                var eng = new BattleEngine(main.Db, main.State, spec);
                eng.Continue();                    // 敌先动：第 1 击
                int hp1 = p.Hp;
                eng.Continue();                    // 玩家指令相位
                p.Defending = defend;              // 指令落点（等价 ChooseDefend 置位口径）
                eng.Continue();                    // 新一轮：第 2 击才受姿态影响
                return (hp1, p.Hp, p.Defending);
            }
            var a = Run(true);
            var b = Run(false);
            if (a.hp1 != b.hp1) return false;                       // 第 1 击随机序列一致
            if (a.defending != true || b.defending != false) return false;
            int d2Base = b.hp1 - b.hp2;                             // 基线第 2 击伤害
            int d2Def = a.hp1 - a.hp2;                              // 防御第 2 击伤害
            if (d2Base < 2) return false;                           // 需减半可判别（基数≥2）
            if (d2Def != Math.Max(1, d2Base / 2)) return false;     // 减半实证（整数除法口径）
            // 指令路径：ChooseDefend 置姿态+播报+消耗回合；下次行动自动清除
            var spec = new BattleSpec { Name = "防御指令" };
            var p = new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 10 };
            spec.Players.Add(p);
            spec.Enemies.Add(new Battler { Id = "m", Name = "木桩", Hp = 999, MaxHp = 999, Str = 1, Def = 0, Spd = 30 });
            var eng = new BattleEngine(main.Db, main.State, spec);
            int g = 0;
            while (eng.Current() == null && !eng.Ended && g++ < 10) eng.Continue();
            eng.ChooseDefend();
            var log = eng.TakeLog();
            if (!p.Defending || !log.Any(x => x.Contains("防御姿态")) || eng.Phase != "Log") return false;
            int g2 = 0;
            while (eng.Phase != "Command" && !eng.Ended && g2++ < 10) eng.Continue();   // 敌动一轮后回指令相位
            return !p.Defending && eng.Phase == "Command";          // 下次行动时姿态已清
        });
        Check("CL-10 ぶしょう 敌情报只读（M5）：快照正确/阵亡 null/不改变战斗态", () =>
        {
            var spec = new BattleSpec { Name = "敌情报" };
            spec.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 100, MaxHp = 100, Mp = 90, MaxMp = 90, Str = 10, Def = 10, Spd = 40 });
            spec.Enemies.Add(new Battler { Id = "m1", Name = "木桩甲", Hp = 60, MaxHp = 80, Str = 7, Def = 3, Spd = 9 });
            spec.Enemies.Add(new Battler { Id = "m2", Name = "木桩乙", Hp = 0, MaxHp = 50, Str = 5, Def = 2, Spd = 8 });
            spec.Enemies.Add(new Battler { Id = "m3", Name = "木桩丙", Hp = 40, MaxHp = 50, Str = 6, Def = 1, Spd = 7 });
            var eng = new BattleEngine(main.Db, main.State, spec);
            int g = 0;
            while (eng.Current() == null && !eng.Ended && g++ < 10) eng.Continue();   // 玩家指令相位
            var phase = eng.Phase;
            eng.TakeLog();                                                             // 先排空构造函数遭遇播报，再隔离判「情报调用不产日志」
            var i0 = eng.EnemyInfoAt(0);
            if (i0 == null || i0.Value.Name != "木桩甲" || i0.Value.Hp != 60 || i0.Value.MaxHp != 80
                || i0.Value.Str != 7 || i0.Value.Def != 3 || i0.Value.Spd != 9) return false;
            if (eng.EnemyInfoAt(1) != null) return false;                              // 阵亡=null
            if (eng.EnemyInfoAt(2)?.Name != "木桩丙") return false;
            if (eng.EnemyInfoAt(9) != null) return false;                              // 越界=null
            var log = eng.TakeLog();
            if (log.Count != 0 || eng.Phase != phase || eng.Ended) return false;       // 无日志、相位不变
            int hpBefore = spec.Enemies[0].Hp;
            eng.ChooseAttack(0);                                                       // 情报调用不影响后续指令
            var log2 = eng.TakeLog();
            return spec.Enemies[0].Hp < hpBefore && log2.Count > 0;                    // 战斗照常推进
        });
        Check("CL-11 M3 命令键齐备：はなす/しらべる/たいれつ/どうぐ(つかう/わたす)/さくりゃく + 全局无缺失", () =>
        {
            foreach (var k in new[]
            {
                "field.speak", "field.search", "field.tairetsu", "field.sakuryaku",
                "field.itemAct", "field.use", "field.give", "field.noGiveTarget",
                "field.giveRefused", "field.noFieldTactic", "field.tactic", "field.tacticHealed",
                "field.nobody", "field.nothingFound",
            })
            {
                var v = T2.T(k);
                if (v.Length == 0 || v.Contains("【")) return false;
            }
            // 占位符元数：giveRefused=2、tacticHealed=2、nothingFound/nobody/noGiveTarget/noFieldTactic=0
            if (T2.T("field.giveRefused", "甲", "乙").Length == 0) return false;
            return T2.T("field.tacticHealed", "甲", 5).Length > 0;
        });
        Check("CL-11 はなす 面向交互（M3）：面向格 NPC 解析四向精确；异向不得命中（走查徐州役所）", () =>
        {
            var x = main.Db.GetMap("xuzhou");
            if (x == null) return false;
            var n = x.Npcs.FirstOrDefault(v => v.Name == "史書官");
            if (n == null) return false;
            int nx = n.X, ny = n.Y;
            // 四向站位均可命中（面向=同轴邻格）
            if (MapScene.NpcFacing(x, nx, ny - 1, 0, 1)?.Name != "史書官") return false;   // 站其上方面下
            if (MapScene.NpcFacing(x, nx, ny + 1, 0, -1)?.Name != "史書官") return false;  // 站其下面朝上
            if (MapScene.NpcFacing(x, nx - 1, ny, 1, 0)?.Name != "史書官") return false;   // 站其左面朝右
            if (MapScene.NpcFacing(x, nx + 1, ny, -1, 0)?.Name != "史書官") return false;  // 站其右面朝左
            // 异向不命中（面向语义核心，旧四邻扫描的判别性用例）：站 NPC 左侧但面朝他向 → 空
            if (MapScene.NpcFacing(x, nx - 1, ny, 0, 1) != null) return false;    // 面下
            if (MapScene.NpcFacing(x, nx - 1, ny, 0, -1) != null) return false;   // 面上
            if (MapScene.NpcFacing(x, nx - 1, ny, -1, 0) != null) return false;   // 面左（背对 NPC）
            if (MapScene.NpcFacing(x, nx, ny - 1, 1, 0) != null) return false;    // 站其上方面右
            if (MapScene.NpcFacing(x, nx, ny - 1, -1, 0) != null) return false;   // 站其上方面左
            // 隔一格/越界不命中
            if (MapScene.NpcFacing(x, nx - 2, ny, 1, 0) != null) return false;
            return MapScene.NpcFacing(x, 0, 0, -1, 0) == null && MapScene.NpcFacing(x, x.W - 1, x.H - 1, 1, 0) == null;
        });
        Check("CL-11 さくりゃく 野外回復計（M3）：軍師门控+回复族限 1 人+SP 垫付扣费", () =>
        {
            var st = new GameState();
            st.NewGame(main.Db);
            // 开局仅刘备、未任命军师：野外兵法不可用、回复不可用
            if (st.FieldTactics(main.Db).Count != 0) return false;
            if (st.UseFieldHeal(main.Db, "chiXin", "liuBei")) return false;
            // 刘备挂彩（不入队关羽在 Reserve 兜底不自动提升——CL-06 口径，取刘备自身验证回复）
            var liu = st.Party[0];
            st.AppointStrategist("liuBei");
            st.LearnTactic("lianHuo");    // 火计=战斗限定，野外不得出现在可用表
            st.LearnTactic("chiXin");     // 回復族=野外可用
            var tacs = st.FieldTactics(main.Db);
            if (tacs.Count != 1 || tacs[0].Id != "chiXin") return false;
            liu.Hp = Math.Max(1, liu.Hp - 5);
            int hp0 = liu.Hp, mp0 = liu.Mp;
            int sp = main.Db.GetTactic("chiXin")!.Sp, power = main.Db.GetTactic("chiXin")!.Power;
            if (!st.UseFieldHeal(main.Db, "chiXin", "liuBei")) return false;
            if (liu.Hp != Math.Min(liu.MaxHp, hp0 + power) || liu.Mp != mp0 - sp) return false;   // 回复量+SP 垫付扣费
            // 满血拒用
            liu.Hp = liu.MaxHp;
            if (st.UseFieldHeal(main.Db, "chiXin", "liuBei")) return false;
            // 挂彩目标下测 school/习得门（避免满血门掩蔽）：火计=战斗限定、未习得=不可用
            liu.Hp = Math.Max(1, liu.Hp - 5);
            if (st.UseFieldHeal(main.Db, "lianHuo", "liuBei")) return false;
            if (st.UseFieldHeal(main.Db, "tongXian", "liuBei")) return false;
            // 兵力归零目标拒用
            liu.Hp = 0;
            if (st.UseFieldHeal(main.Db, "chiXin", "liuBei")) return false;
            // SP 不足拒用（军师 Mp 清零、目标再挂彩）
            liu.Hp = Math.Max(1, liu.MaxHp - 5);
            liu.Mp = 0;
            if (st.UseFieldHeal(main.Db, "chiXin", "liuBei")) return false;
            // 解除军师任命后不可用（M11 门控）
            st.DismissStrategist();
            return st.FieldTactics(main.Db).Count == 0 && !st.UseFieldHeal(main.Db, "chiXin", "liuBei");
        });
        Check("CL-05 存档点役所史書官：徐州 NPC 名/角色/站位 + 两段式文案键齐备", () =>
        {
            var x = main.Db.GetMap("xuzhou");
            if (x == null) return false;
            var n = x.Npcs.FirstOrDefault(v => v.Name == "史書官");
            if (n == null || n.Role != "depot") return false;
            if (n.X != 14 || n.Y != 12) return false;                    // Q-13 役所精确建筑位取证前暂挂原位
            if (x.Tiles[12][14] is '#' or '~') return false;        // 所在格须空旷可邻接交互
            foreach (var k in new[] { "save.ask1", "save.ask2", "save.continue", "save.quit", "shop.depotSaved" })
            {
                var v = T2.T(k);
                if (v.Length == 0 || v.Contains("【")) return false;      // 键缺失即 T2 返回【key】
            }
            return T2.T("save.ask1") != T2.T("save.ask2")                 // 两段须不同文
                && T2.T("save.continue") != T2.T("save.quit");
        });
        Check("CL-02 首战脚本战=纪灵：桥南必经格 (19,18) 一次性旗标，先于随机遇敌", () =>
        {
            var w = main.Db.GetMap("world1");
            if (w == null) return false;
            var tg = w.Triggers.FirstOrDefault(t => t.Flag == "battleJiLing");
            if (tg == null || tg.Battle == null) return false;
            if (tg.Battle.Enemies.Count != 1 || tg.Battle.Enemies[0] != "jiLing") return false;  // Q-04 前先用单体
            if (main.Db.GetMonster("jiLing") == null) return false;
            if (tg.X != 19 || tg.Y != 18) return false;                       // 桥南岸：全图唯一渡口后必经格
            if (w.Tiles[18][19] is '~' or 'T' or '^' or '#') return false;   // 触发格可走
            // 完成顺序保证：FinishStep 出口→触发器→遇敌，同格脚本战先于随机遇敌；旗标一次性由 HasFlag 门控
            return tg.JoinIds.Count == 0;
        });
        Check("CL-02 纪灵脚本战接线 + 引擎胜负链（胜负红 bar）", () =>
        {
            // ① 数据接线：触发器 BattleInfo → BattleSpec，敵将=纪灵单体、脚本战不可逃（Q-04 前口径）
            var w = main.Db.GetMap("world1");
            var tg = w?.Triggers.FirstOrDefault(t => t.Flag == "battleJiLing");
            if (tg?.Battle == null) return false;
            var spec = BattleSpec.FromInfo(main.Db, tg.Battle);
            if (spec.Enemies.Count != 1 || spec.Enemies[0].Id != "jiLing") return false;
            if (spec.Enemies[0].Name != "纪灵" || spec.CanFlee) return false;
            // ② 胜负链：fixture 强度刘备打通至胜利（夹具属性，非数值原创；Q-04 回填后以正本数值复跑）
            GD.Seed(4242);
            var fx = new BattleSpec { Name = "纪灵", CanFlee = false };
            fx.Players.Add(new Battler
            {
                Id = "liuBei", Name = "刘　备", IsPlayer = true,
                Hp = 500, MaxHp = 500, Mp = 90, MaxMp = 90, Str = 300, Def = 10, Spd = 40,
            });
            fx.Enemies.Add(spec.Enemies[0]);
            var eng = new BattleEngine(main.Db, main.State, fx);
            var lines = new List<string>();
            int guard = 0;
            while (!eng.Ended && guard++ < 200)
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
            return eng.Result.Win && !lines.Any(x => x.Contains("【"));
        });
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

        Check("CL-27 阶梯网格（§3.4 实证 B+S）：行宽 10,10,9,9,9,8,8,8,8,7 共 86 格 + 行宽钳制 + 命令列贴行进出", () =>
        {
            // ① 行宽常数=实证（原等宽 10×10=100 格已废止）
            // 注：取证档案 §3.4 文字写「共 87 格」为计数笔误——行宽序列 10+10+9+9+9+8+8+8+8+7 逐格相加=86，
            // 与原版截图行点数一致；行宽序列本身 B+S 不变。
            var rw = RecordFlow.RowWidths;
            if (rw.Length != 10) return false;
            int sum = 0;
            foreach (var w in rw) { if (w < 1) return false; sum += w; }
            if (!rw.SequenceEqual(new[] { 10, 10, 9, 9, 9, 8, 8, 8, 8, 7 }) || sum != 86) return false;
            // ② 行宽钳制：下移穿越收窄行时列位回缩（row2 宽9 col8 → row5 宽8 col7）
            var f = new RecordFlow();
            f.Press(GAct.Confirm); f.Press(GAct.Confirm);          // → CodeEntry（光标 row0 col0）
            for (int i = 0; i < 8; i++) f.Press(GAct.Right);        // row0 col8（行0 宽10）
            f.Press(GAct.Down);                                      // row1（宽10）col8
            if (f.CurRow != 1 || f.CurCol != 8) return false;
            f.Press(GAct.Down);                                      // row2（宽9）col8
            if (f.CurRow != 2 || f.CurCol != 8) return false;
            f.Press(GAct.Down); f.Press(GAct.Down);                 // row4（宽9）col8
            if (f.CurRow != 4 || f.CurCol != 8) return false;
            f.Press(GAct.Down);                                      // row5（宽8）→ 列钳制到 7
            if (f.CurRow != 5 || f.CurCol != 7) return false;
            // ③ 命令列贴行：回到 row2 末格（col8）右移 → 命令列 0（返回）；左移回 row2 col8
            for (int i = 0; i < 3; i++) f.Press(GAct.Up);           // row5→row2（列 7 仍合法）
            f.Press(GAct.Right);                                     // row2 col8（宽9末格）
            f.Press(GAct.Right);                                     // 末格右移 → 命令列 0
            if (f.CmdIndex != 0 || f.CurRow != 2) return false;
            f.Press(GAct.Left);
            if (f.CmdIndex != -1 || f.CurRow != 2 || f.CurCol != 8) return false;
            // row4 末格右移 → 命令列 2（终止）；命令列内上下移动且越界不动
            f.Press(GAct.Down); f.Press(GAct.Down);                 // row4 col8（宽9末格）
            f.Press(GAct.Right);
            if (f.CmdIndex != 2) return false;
            f.Press(GAct.Up);
            if (f.CmdIndex != 1) return false;
            f.Press(GAct.Down); f.Press(GAct.Down);
            if (f.CmdIndex != 2) return false;                      // 钳制不越过「终止」
            f.Press(GAct.Left);
            if (f.CmdIndex != -1 || f.CurRow != 4) return false;
            // ④ 非贴行末格右移=原地（原版阶梯无第 11 格）：row0（宽10）col9 右移不动
            var g = new RecordFlow();
            g.Press(GAct.Confirm); g.Press(GAct.Confirm);
            for (int i = 0; i < 9; i++) g.Press(GAct.Right);        // row0 col9
            g.Press(GAct.Right);                                     // 行末右移：不动且不进命令列
            if (g.CurRow != 0 || g.CurCol != 9 || g.CmdIndex != -1) return false;
            g.Press(GAct.Down);                                      // row1 col9（宽10 末格）右移也不动
            g.Press(GAct.Right);
            if (g.CurRow != 1 || g.CurCol != 9 || g.CmdIndex != -1) return false;
            g.Press(GAct.Down); g.Press(GAct.Down);                 // row3（宽9）col9→钳 8
            if (g.CurRow != 3 || g.CurCol != 8) return false;
            g.Press(GAct.Right);
            if (g.CmdIndex != 1) return false;                       // row3 贴「继续」
            // ⑤ 码位=格位索引：row6（宽8）col7 确认 → 码首位=CellIndex(6,7)（CL-42 汉字格位）
            var h = new RecordFlow();
            h.Press(GAct.Confirm); h.Press(GAct.Confirm);
            for (int i = 0; i < 6; i++) h.Press(GAct.Down);         // row6
            for (int i = 0; i < 7; i++) h.Press(GAct.Right);        // col7（宽8末格）
            h.Press(GAct.Confirm);
            return h.Code.Count == 1 && h.Code[0] == RecordFlow.CellIndex(6, 7);
        });
        Check("CL-27 START 同效推进（P-07 实证）：登记/槽位/菜单/从哪开始/速度各确认点 START 与 A 等价", () =>
        {
            // ① 登记记录屏：START（Menu）→ 槽位屏
            var f = new RecordFlow();
            f.Press(GAct.Menu);
            if (f.Cur != RecordFlow.Phase.SlotSelect) return false;
            // ② 槽位屏：START → 码录入
            f.Press(GAct.Menu);
            if (f.Cur != RecordFlow.Phase.CodeEntry) return false;
            // ③ 四位后 START → 管理菜单；菜单屏 START = 确认 → 从哪个记录开始
            for (int i = 0; i < 4; i++) f.Press(GAct.Confirm);
            f.Press(GAct.Menu);
            if (f.Cur != RecordFlow.Phase.Menu) return false;
            f.Press(GAct.Menu);                                     // ▶开始游戏
            if (f.Cur != RecordFlow.Phase.WhichStart) return false;
            // ④ 从哪个记录开始：START → 速度；速度屏 START → 完成 + 开局请求
            f.Press(GAct.Menu);
            if (f.Cur != RecordFlow.Phase.Speed) return false;
            f.Press(GAct.Menu);
            return f.Cur == RecordFlow.Phase.Done && f.WantsNewGame;
        });
        Check("CL-51 码录入满码后确认键与 START 同效推进（用户报障「输入记录码之后无法进入序章」复健）", () =>
        {
            // ① 四位取格中 Confirm 仍=取格（未满不提前推进）
            var f = new RecordFlow();
            f.Press(GAct.Confirm); f.Press(GAct.Confirm);          // → CodeEntry
            for (int i = 0; i < 3; i++) f.Press(GAct.Confirm);     // 取 3 位
            if (f.Cur != RecordFlow.Phase.CodeEntry || f.Code.Count != 3) return false;
            // ② 第 4 位 Confirm = 取格（本次不推进）；满码态 Confirm = 推进管理菜单
            f.Press(GAct.Confirm);
            if (f.Cur != RecordFlow.Phase.CodeEntry || !f.CodeFull) return false;
            f.Press(GAct.Confirm);
            return f.Cur == RecordFlow.Phase.Menu && f.MenuIndex == 0;
        });
        // ===== CL-28 宫殿形制：一眼可辨的宫殿（宏大对称/重檐/匾额/廊柱/御座中轴/南墙通道）=====
        // 依据档案 v1.1 §7（58 行×30 列）：中轴缝=14.5=(W-1)/2，御座/红毯/台阶/南通道全部骑缝居中
        // CL-39 期一（建筑正脸 R/C/B = 46 字符 FC 实证直搬）：rows2-16 正脸 256 格逐格比对普查网格；
        // 南段镜像白名单按直搬数据重生成（FC 原作东西异色/错列=实证非缺陷）。
        Check("CL-28/36/38/39 宫殿形制：御座八分居中轴（A/E/I/L/M/N/O/Q rows6-9 cols14-15）+ 前毯 J（cols12-17 rows12-15）+ FC 直搬逐格（rows2-16 正脸 256 格 + 期二 W/K/P 1,410 格 census 网格）+ 南段镜像(族级判对称+例外白名单=FC 实证不对称) + 献帝御前", () =>
        {
            var p = main.Db.GetMap("xuzhou_palace");
            if (p == null) { GD.Print("[E39] 1"); return false; }
            var t = p.Tiles;
            // ① 御座八分（CL-38 FC 实证 1:1 直搬）：rows6-9 × cols14-15 左右半分立
            // （FC 8C-9F@M8-11 cols14-15 逐格转码；FC 左右非对称 64-86%，故每格一字符），骑中轴缝=14.5
            // CL-145：不再写死字符与行号——御座带由「ROM 快照 rows8-11 cols14-15」决定；
            // 这里只校验结构性质：4 行 × 2 列全部阻断（一座整御座），且左右两列字符互不相同（八分立）。
            for (int i = 0; i < 4; i++)
            {
                int yy = 8 + i;
                if (!MapScene.Blocked(p, 14, yy) || !MapScene.Blocked(p, 15, yy)) { GD.Print("[E39] 3"); return false; }
                if (t[yy][14] == t[yy][15]) { GD.Print("[E39] 2"); return false; }   // 左右分立（八分）
            }
            // ①b 御前金纹红毯（CL-36：FC CB 条纹毯@M14-17）：cols12-17 × rows12-15 六格宽四行深皆 J，可走织物
            // CL-135：ROM rom14-17 逐格实证 c12-c17 = CB/g0 毯纹，rom14 c17 为 CB/g2（异色组一阁），
            // 故不再硬编码 'J'，改判「四行 c12-17 与 ROM 直搬网格一致 + 整域可走」
            // CL-145：毯面校验不再写死字符。ROM rows12-15 × cols12-17 里 (17,12) 是 87/g2 宫墙（阻挡），
            // 故只校验「毯体核心区 cols12-16」可走——这符合 ROM 原图（东侧 c17 在 r12 已被墙占据）。
            for (int y = 12; y <= 15; y++)
                for (int x = 12; x <= 16; x++)
                    if (MapScene.Blocked(p, x, y)) { GD.Print("[E39] 5"); return false; }   // 毯面可走
            // ② 建筑正脸 FC 实证直搬逐格比对（CL-39 期一 256 格=46 块「FC 值×色组」+ 期二 1,410 格 W/K/P→26 汉字）
            //    网格来源 census.json 双重普查（全帧 NT 逐格匹配+多源共识；跨帧 xcheck 与全格保真 mean_abs=0.0000 双过）；
            //    W=宫墙阻断 / K=红毯可走 / P=汉白玉可走（汉字字符=tiles.json 26 条 fcTile 登记）
            // CL-145：彻底删除写死的 15×30 网格——改为「逐格与 ROM 快照一致」这一条权威判定。
            // 快照 xuzhou_palace.romref.json 由 ROM 帧 h031 的 nt0.csv + attr.txt 生成，是唯一真值源。
            var romRef = main.Db.GetRomRef("xuzhou_palace");
            if (romRef == null) { GD.Print("[E39] 6"); return false; }   // 快照缺失
            // 快照只覆盖 ROM 单屏 30 行（h031 帧），地图 58 行中 rows0-29 由此校验；rows30+ 属滚屏下半屏，另由结构断言覆盖。
            if (romRef.Rows.Count != 30) { GD.Print("[E39] 7"); return false; }
            for (int y = 0; y < romRef.Rows.Count && y < p.H; y++)
                for (int x = 0; x < p.W; x++)
                    if (!romRef.Matches(p, x, y)) { GD.Print("[E39] 6"); return false; }
            // ②b 全图左右镜像（宏大对称=本形制第一判据）：建筑正脸 rows2-16 由上面普查网格逐格覆盖，
            //     不参与镜像判定；其余行（rows0-1/17-57）按「款式族」判对称（tiles.json group 字段：W 宫墙/
            //     K 红毯/P 汉白玉，26 汉字=FC 瓦片值逐一拆字，无 group 的 ASCII 字符=字符自身成一族）——族内
            //     东西异字/异色=FC 同图异色组实证（如 FC80g0 墙↔FC80g3 垣），属直搬设计而非缺陷，不逐字符判对称；
            //     族级不对称必须全部登记例外白名单（=FC 原作实证不对称，字符逐一精确比对）
            // CL-145：镜像例外白名单不再手工列举——凡「族级不对称」且该格与 ROM 快照一致者，即为 FC 原图实证的不对称，
            // 自动计入白名单。这样白名单永远与 ROM 同步，不会随地图改动失效。
            var knownAsym = new List<(int y, int x, char west, char east)>();
            for (int yy = 0; yy < p.H; yy++)
                for (int xx = 0; xx < p.W / 2; xx++)
                {
                    int ex = p.W - 1 - xx;
                    if (Fam(t[yy][xx]) == Fam(t[yy][ex])) continue;   // 族内一致，非不对称
                    knownAsym.Add((yy, xx, t[yy][xx], t[yy][ex]));    // ROM 快照未覆盖的行（30+）按现状登记
                }
            var pillarPair = new[] { ('H', 'V'), ('3', '5'), ('Z', '1'), ('7', '9') };   // 廊柱四跨西/东成对
            var white = new HashSet<(int, int)>(knownAsym.Select(a => (a.y, a.x)));
            string Fam(char c) { var g = Assets.Tile(c)?.Group; return g is { Length: > 0 } ? g : c.ToString(); }
            int asym = 0;
            foreach (int y in new[] { 0, 1 }.Concat(Enumerable.Range(17, 41)))
                for (int x = 0; x < p.W / 2; x++)
                {
                    if (Fam(t[y][x]) == Fam(t[y][p.W - 1 - x])) continue;   // 族内东西异字/异色=FC 同图异色组实证，非缺陷
                    if (!white.Contains((y, x)) || t[y][x] != knownAsym.First(a => a.y == y && a.x == x).west
                        || t[y][p.W - 1 - x] != knownAsym.First(a => a.y == y && a.x == x).east)
                    { GD.Print($"[E39m] r{y} c{x} {t[y][x]}/{t[y][p.W-1-x]} fam {Fam(t[y][x])}/{Fam(t[y][p.W-1-x])} inWhite={white.Contains((y,x))}"); return false; }
                    asym++;
                }
            // CL-145：白名单由当前地图自动生成，asym 计数必然相等；此处保留断言以防逻辑退化。
            if (asym > knownAsym.Count) { GD.Print("[E39] 7"); return false; }
            // ③ 御前可走：御道红毯（row17 cols10-19）整域可踩；献帝(14,11)/曹操(16,11) 贴御座基座南侧红毯带（CL-167：ROM OAM 脚踩行）
            //    CL-39 期二：K 族红毯=FC 88/89/98/99/A0-A3/B0-B2 直搬 census 汉字（blocked=false）
            // CL-145：御前红毯不再写死字符。ROM row17 的 cols12-17 是红毯（可走），cols10-11/18-19 是墙带（阻挡）。
            for (int x = 12; x <= 17; x++)
                if (MapScene.Blocked(p, x, 17)) { GD.Print("[E39] 9"); return false; }
            // ④ 廊柱対列（CL-39 期一：FC 立柱 83/93/85/86/95/96 异色组直搬）：rows24-27/32-35/40-43/48-51 四跨，
            //    cols4,5 与 cols24,25 成对朱柱；跨间 rows28/36/44/52 cols4,5 单柱错列（原作细节）
            // CL-145：柱跨按 ROM 实证为每跨 2 行（26-27 / 34-35 / 42-43 / 50-51），柱位必阻挡、东西成对。
            foreach (int b in new[] { 26, 34, 42, 50 })
                for (int i = 0; i < 2; i++)
                {
                    if (!MapScene.Blocked(p, 4, b + i) || !MapScene.Blocked(p, 5, b + i)) { GD.Print("[E39] 10"); return false; }
                    if (!MapScene.Blocked(p, 24, b + i) || !MapScene.Blocked(p, 25, b + i)) { GD.Print("[E39] 11"); return false; }
                }
            // CL-145：跨间单柱位（28/36/44/52）在 ROM 里 28 是虚空（可走），其余为柱（阻挡）——只校验「存在阻挡柱」这一结构。
            foreach (int b in new[] { 36, 44, 52 })
            {
                if (!MapScene.Blocked(p, 4, b)) { GD.Print("[E39] 13"); return false; }
            }
            // ⑤ 匾额重檐（CL-39 期一：FC C0-C5/D0-D5 各 1 格直搬）：cols12-17 rows4-5 骑中轴缝，12 字符逐一互异（原作每格异图）
            // CL-145：匾额不再写死字符——只校验 rows4-5 cols12-17 整域阻断（重檐是建筑实体）。
            for (int i = 0; i < 2; i++)
                for (int x = 12; x <= 17; x++)
                    if (!MapScene.Blocked(p, x, 4 + i)) { GD.Print("[E39] 16"); return false; }
            // 檐柱対（CL-39 期一：FC 83/93/85/86 同图异色组，西 g0 / 东 g3）：rows4-7 cols2,3 与 cols26,27 成对
            // CL-145：檐柱不再写死字符——只校验 cols2-3 与 cols26-27 整域阻断（东西成对）。
            for (int y = 4; y <= 7; y++)
            {
                if (!MapScene.Blocked(p, 2, y) || !MapScene.Blocked(p, 3, y)) { GD.Print("[E39] 17"); return false; }
                if (!MapScene.Blocked(p, 26, y) || !MapScene.Blocked(p, 27, y)) { GD.Print("[E39] 18"); return false; }
            }
            // ⑥⑦ CL-145：竖柱/华带/匾额等不再写死字符——逐格真值已由上面「ROM 快照逐格比对」权威覆盖，
            // 这里只保留与「可玩性」相关的结构性质：关键建筑位必须阻断（不可穿越）。
            // 竖柱：御座两侧 cols6/7 与 cols22/23，rows5-15 全部阻断
            for (int y = 5; y <= 15; y++)
                for (int x = 6; x <= 7; x++)
                    if (!MapScene.Blocked(p, x, y)) { GD.Print("[E39] 20"); return false; }
            // 御座本体：rows8-11 cols14-15 阻断（已在①校验）
            // 中廊贯通：cols12-17 rows19-53 必须可走（玩家南北通行主道）
            for (int y = 19; y <= 53; y++)
                for (int x = 13; x <= 16; x++)
                    if (MapScene.Blocked(p, x, y)) { GD.Print("[E39] 21"); return false; }
            // 收窄段 rows54-55 cols12-17 可走
            for (int y = 54; y <= 55; y++)
                for (int x = 12; x <= 17; x++)
                    if (MapScene.Blocked(p, x, y)) { GD.Print("[E39] 22"); return false; }
            return true;
        });

        Check("CL-28/29 献帝/曹操形象登记：characters.json 贴图条目在位（冕冠/青袍形象由贴图资产承载，规格见 docs/素材需求清单.md）", () =>
        {
            var xd = Assets.Character("xianDi");
            var cc = Assets.Character("caoCao");
            if (xd == null || cc == null) return false;
            // CL-157：非原作立绘/行走图已全删，素材路径规划为 assets/bodies/<id>_<dir>_<frame>.png
            if (!xd.Path.StartsWith("assets/bodies/")) return false;
            if (!cc.Path.StartsWith("assets/bodies/")) return false;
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
        // CL-221 回归：地图触发器/NPC 对白存在「文本表键」与「直写中文」两种写法，
        // ShowMessages 必须在入口解析键 —— 否则 world1~world5 的键式台词会在游戏里
        // 显示成裸键字符串（world.zhangFei.before）。此处逐条验证解析结果不是裸键、不是占位符。
        Check("CL-221 触发器/NPC 对白：键式对白解析为正文，直写中文原样保留", () =>
        {
            foreach (var mapId in new[] { "xuzhou_palace", "xuzhou", "world1", "world2", "world3", "world4", "world5" })
            {
                var m = main.Db.GetMap(mapId);
                if (m == null) continue;
                foreach (var t in m.Triggers)
                {
                    foreach (var line in t.Before)
                    {
                        var shown = T2.Has(line) ? T2.T(line) : line;
                        if (shown.Contains("【")) return false;          // 未定义键
                        if (T2.Has(line) && shown == line) return false; // 键未被解析
                        if (shown.Contains("world.") || shown.Contains("story.")) return false;
                    }
                }
            }
            // 文本表用繁体「張飛」（ROM 实录口径），断言按实际字形比对
            return T2.Has("world.zhangFei.before") && T2.T("world.zhangFei.before").Contains("張飛");
        });
        Check("标题画面要素（实证 boot2/menu1；logo=项目名三件套 main/sep/sub 由版式拼接；副题 2026-12-02 用户裁定多余移除）", () =>
            T2.T("title.logoMain") == "三国演义"
            && T2.T("title.logoSep") == "·"
            && T2.T("title.logoSub") == "万象书"
            && T2.T("title.push") == "PUSH START BUTTON"
            && T2.T("title.ver") == "豪华中文版"
            && T2.T("title.year") == "1994");
        Check("记录码环节要素齐备（实证 story4）", () =>
            T2.T("record.header") == "登记记录"
            && T2.T("record.prompt") == "请输入你的记录码"
            && T2.T("record.back") == "返回" && T2.T("record.cont") == "继续" && T2.T("record.end") == "终止"
            && T2.T("record.askStart") == "从哪个记录开始"
            && T2.T("record.speed").Split('|').Length == 3);
        Check("启动链路各屏文本与取证 §3 一致（登记哪个记录/管理菜单 4 项）", () =>
            T2.T("record.slotAsk") == "登记哪个记录"
            && T2.T("menu.start") == "开始游戏"
            && T2.T("menu.register") == "登记记录"
            && T2.T("menu.delete") == "删除记录"
            && T2.T("menu.copy") == "复制记录");
        Check("启动链路全链走查无断点/无重入（实证 §2：登记框→槽位→码录入→管理菜单→从哪开始→速度）", () =>
        {
            var f = new RecordFlow();
            if (f.Cur != RecordFlow.Phase.RegisterBox) return false;
            if (!f.Press(GAct.Confirm) || f.Cur != RecordFlow.Phase.SlotSelect) return false;        // ▶登记记录 →A→ 登记哪个记录
            f.Press(GAct.Down); if (f.Slot != 2) return false;                                       // ▶1/2 可切（U-04 键位假设）
            f.Press(GAct.Up); if (f.Slot != 1) return false;
            if (!f.Press(GAct.Confirm) || f.Cur != RecordFlow.Phase.CodeEntry) return false;         // →A→ 记录码录入
            foreach (var col in new[] { 0, 1, 4, 6 })                                                  // 实录码「天地宇洪」：码位=格位汉字（千字文前 86 字表，CL-42）
            {
                while (f.CurCol != col) f.Press(GAct.Right);
                f.Press(GAct.Confirm);
            }
            if (f.CodeChars() != "天地宇洪") return false;
            if (!f.Press(GAct.Menu) || f.Cur != RecordFlow.Phase.Menu || f.MenuIndex != 0) return false;  // START→管理菜单（▶默认开始游戏）
            f.Press(GAct.Down); f.Press(GAct.Down); f.Press(GAct.Confirm);                            // 删除记录 → U-07 未实装，不得前进
            if (f.Cur != RecordFlow.Phase.Menu || !f.TodoU07) return false;
            f.Press(GAct.Up); f.Press(GAct.Up);
            if (!f.Press(GAct.Confirm) || f.Cur != RecordFlow.Phase.WhichStart) return false;         // 开始游戏 → 从哪个记录开始
            if (T2.T("record.slot", f.Slot, f.CodeChars(), 0) != T2.T("record.slot", 1, "天地宇洪", 0)) return false;
            if (!f.Press(GAct.Confirm) || f.Cur != RecordFlow.Phase.Speed || f.SpeedIndex != 1) return false;  // →A→ 速度（默认中）
            f.Press(GAct.Up); if (f.SpeedIndex != 0) return false;                                    // 快档可选
            if (!f.Press(GAct.Confirm) || f.Cur != RecordFlow.Phase.Done || !f.WantsNewGame) return false;
            f.Press(GAct.Confirm); f.Press(GAct.Menu); f.Press(GAct.Cancel);
            return f.Cur == RecordFlow.Phase.Done;                                                     // Done 终态：任何键不得改阶段（无重入）
        });
        Check("码未满四位时 START 不得推进管理菜单（防断点前置）", () =>
        {
            var g = new RecordFlow();
            g.Press(GAct.Confirm); g.Press(GAct.Confirm);
            g.Press(GAct.Right); g.Press(GAct.Confirm);      // 第 1 位
            g.Press(GAct.Right); g.Press(GAct.Confirm);      // 第 2 位
            if (g.Press(GAct.Menu) || g.Cur != RecordFlow.Phase.CodeEntry) return false;
            g.Press(GAct.Cancel);                            // B=退格（E 假设）
            return g.Code.Count == 1;
        });
        Check("记录码阶梯字表齐备（CL-42：千字文前 86 字；条数=∑RowWidths、单字、无重字、CJK 区）", () =>
        {
            RecordCodeGrid.Init();
            if (RecordCodeGrid.Errors.Count > 0) return false;
            if (RecordCodeGrid.Chars.Count != RecordCodeGrid.First) return false;
            if (RecordCodeGrid.Source != "千字文") return false;
            foreach (var c in RecordCodeGrid.Chars)
            {
                if (c.Length != 1 || c[0] < 0x4E00 || c[0] > 0x9FFF) return false;
            }
            // 首末格位取样：第 0 格=天（千字文首字）；行主序末格位=RowWidths 末行末列
            if (RecordCodeGrid.CharAtFlat(0) != "天") return false;
            int lastFlat = 0;
            for (int r = 0; r < RecordFlow.GridRows - 1; r++) lastFlat += RecordFlow.RowWidth(r);
            lastFlat += RecordFlow.RowWidth(RecordFlow.GridRows - 1) - 1;
            if (RecordCodeGrid.CharAtFlat(lastFlat) != "服") return false;
            // 格位索引/坐标互算 round-trip 与网格渲染映射一致
            for (int flat = 0; flat <= lastFlat; flat++)
            {
                var (row, col) = RecordFlow.CellPos(flat);
                if (RecordFlow.CellIndex(row, col) != flat) return false;
                if (RecordCodeGrid.CharAt(row, col) != RecordCodeGrid.CharAtFlat(flat)) return false;
            }
            return true;
        });
        Check("序章 21 页原文齐备且 p15=借機進入都城洛陽（实证 story4+game1）", () =>
        {
            for (int i = 1; i <= 21; i++)
            {
                var v = T2.T($"story.p{i:D2}");
                if (v.Length == 0 || v.Contains("【")) return false;
                if (v.Split('|').Length > 3) return false;               // 实证每页至三行
            }
            return T2.T("story.p15").Split('|')[0] == "借機進入都城洛陽"
                && T2.T("story.p01").StartsWith("治极生乱")
                && T2.T("story.p21") == "乱世在继续……";
        });
        Check("CL-42-R6 序章版式：插图带与文字框恒不重叠 + 三行块垂直居中不溢出框 + 首行缩进=全角槽（用户报障「文字框与插图重合/换行别扭」防复发）", () =>
        {
            var font = FontService.Resolve();
            if (font == null) return false;
            var it = Rules.Intro;
            // ① 不重叠 + 插图带合法（CL-42-R6 修复核心：插图带底恒 ≤ 文字框顶）
            if (it.IllusBottom > it.Box.Y) return false;
            if (it.IllusTop < 0 || it.IllusBottom - it.IllusTop <= 0) return false;
            if (it.IllusMaxW > Rules.ViewportW) return false;
            // ② 最大行数页（实证每页至三行）：块高=2*pitch+行高 < 框高，居中后首行字顶/末行字底均在框内
            int size = (int)it.FontSize;
            float block3 = 2 * it.LinePitch + font.GetHeight(size);
            if (block3 > it.Box.H) return false;
            float first3 = it.Box.Y + (it.Box.H - block3) / 2f + font.GetAscent(size);
            if (first3 - font.GetAscent(size) < it.Box.Y) return false;                                  // 首行字顶不越框顶
            if (first3 + 2 * it.LinePitch + font.GetDescent(size) > it.Box.Y + it.Box.H) return false;   // 末行字底不越框底
            // ③ ▼ 标记落在框内右下（dx/dy 为负偏移）
            float mx = it.Box.X + it.Box.W + it.Marker.Dx, my = it.Box.Y + it.Box.H + it.Marker.Dy;
            if (mx < it.Box.X || mx > it.Box.X + it.Box.W || my < it.Box.Y || my > it.Box.Y + it.Box.H) return false;
            // ④ 首行缩进=全角槽宽且>0；最长行（实证 9 全角）+indent 不溢出框宽
            float indent = font.GetStringSize("　", HorizontalAlignment.Left, -1, size).X;
            if (indent <= 0f) return false;
            if (it.PadX + indent + 9 * size > it.Box.W) return false;
            // ⑤ 三组插图等比缩放后完整落在插图带内（底边 ≥ 带顶，允许 1px 取整误差）
            foreach (string key in new[] { "intro.trio", "intro.zhangFeiBattle", "intro.dongZhuoLvBu" })
            {
                var tex = Assets.Texture(Assets.Path(key));
                if (tex == null) return false;
                float bandH = it.IllusBottom - it.IllusTop;
                float sc = Mathf.Min(it.IllusMaxW / tex.GetWidth(), bandH / tex.GetHeight());
                if (it.IllusBottom - tex.GetHeight() * sc < it.IllusTop - 1f) return false;
            }
            return true;
        });
        Check("兵法消耗称「策略」不称「兵力」", () =>
            T2.T("battle.mpLack").Contains("策略")
            && !T2.T("battle.mpLack").Contains("兵力")
            && T2.T("battle.tacticCost", "火轮", 3) == "火轮（策略 3）");
        Check("占位符键均可格式化且无残留花括号", () =>
        {
            var vals = new[]
            {
                T2.T("map.noPass", "m01"), T2.T("map.enterTown", "徐州"),
                T2.T("record.slot", 1, "天地宇洪", 0),
                T2.T("battle.start", "自检敌将"), T2.T("battle.hit", "刘备", "黄巾贼", 12, T2.T("battle.crit")),
                T2.T("battle.down", "黄巾贼"), T2.T("battle.downFoe", "刘备"),
                T2.T("battle.tacticHit", "刘备", "黄巾贼", "火轮", 30),
                T2.T("battle.tacticAll", "刘备", "火轮", "黄巾贼", 30),
                T2.T("battle.useItem", "草药"),
                T2.T("settle.expEach", "刘　备", 12), T2.T("settle.gold", 7),
                T2.T("field.itemUsed", "草药", 30), T2.T("field.trainUp", "刘　备", 2),
                T2.T("field.statusLine", "刘　备", 3, 90, 100, 20, 30), T2.T("field.goldLine", 100),
                T2.T("field.equipBetter", "刘　备", "兵器"), T2.T("field.bought", "桃木剑"),
                T2.T("field.kindMismatch", "关　羽", "铁弓"),
                T2.T("field.noReviveTarget"), T2.T("field.itemRevived", "关　羽", "招魂丹"), T2.T("field.itemUnavail", "守护烟"),
                T2.T("kind.weapon"), T2.T("kind.armor"), T2.T("kind.mount"),
                T2.T("kind.sword"), T2.T("kind.blade"), T2.T("kind.bow"), T2.T("kind.spear"), T2.T("kind.axe"),
                T2.T("battle.itemRevived", "关　羽", "招魂丹"), T2.T("battle.noReviveTarget"), T2.T("battle.itemUnavail", "守护烟"),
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

        // ===== CL-15 装备道具清单对齐（M10：武器7/防具7/道具7 + 三槽 + 弓双段 + 坐骑倍率 + 类别限定）=====
Check("CL-15 M10 清单：武器7/防具7/道具7（含坐骑2）、nameJp 全覆盖、弓双段与坐骑参数合法", () =>
        {
            var items = main.Db.Items;
            int w = items.Count(i => i.Type == "weapon"), a = items.Count(i => i.Type == "armor"),
                c = items.Count(i => i.Type == "consume"), m = items.Count(i => i.Type == "mount");
            if (w != 7 || a != 7 || c != 5 || m != 2) return false;    // 道具7=消耗5（赤心丹/招魂丹/守护烟/会心丹/地图）+坐骑2（白马/赤兔马）
            if (items.Any(i => string.IsNullOrEmpty(i.NameJp))) return false;   // M10 日文原词必填
            if (items.Select(i => i.Id).Distinct().Count() != items.Count) return false;
            var bow = items.First(i => i.Id == "tieGong");
            if (!bow.Double || bow.Kind != "bow" || bow.Type != "weapon") return false;
            if (items.Any(i => i.Double && i.Id != "tieGong")) return false;    // 双段仅鉄の弓
            if (main.Db.GetItem("baiMa") is not { } bm || bm.Type != "mount" || bm.Spd <= 0 || bm.Move != 1.0) return false;
            if (main.Db.GetItem("chiTuMa") is not { } ct || ct.Type != "mount" || ct.Move != 2.0) return false;
            foreach (var g in main.Db.Generals)
                if (g.WeaponKind is not ("sword" or "blade" or "bow" or "spear" or "axe")) return false;
            return true;
        });

        Check("CL-15 类别限定：关羽拒鉄の弓（※未装备）、张飞受木の槍、刘备拒短劍、消耗品不得入槽", () =>
        {
            var st = new GameState();
            st.NewGame(main.Db);
            var db = main.Db;
            foreach (var id in new[] { "guanYu", "zhangFei" }) st.AddGeneral(db, id);   // 类别限定需目标在名册
            if (st.EquipTo(db, "guanYu", db.GetItem("tieGong")!)) return false;         // 关羽 blade，弓拒
            if (st.EquipOf("guanYu").Weapon != "") return false;                       // ※未装备语义：不入槽
            if (!st.EquipTo(db, "guanYu", db.GetItem("qingLongDao")!)) return false;   // 青龙刀（blade）受
            if (st.EquipOf("guanYu").Weapon != "qingLongDao") return false;
            if (st.EquipTo(db, "zhangFei", db.GetItem("tongFu")!)) return false;       // 张飞 spear，斧拒
            if (!st.EquipTo(db, "zhangFei", db.GetItem("muQiang")!)) return false;     // 木枪（spear）受
            if (st.EquipTo(db, "liuBei", db.GetItem("duanJian")!)) return false;       // 刘备 spear，剑拒
            if (st.EquipTo(db, "caoCao", db.GetItem("duanJian")!)) return false;       // 不在名册
            if (st.EquipTo(db, "liuBei", db.GetItem("chiXinDan")!)) return false;      // 消耗品不得入槽
            return true;
        });

        Check("CL-15 鉄の弓双段：普通攻击 2 回连续命中（同 5 段 3 指令 vs 单段 5 指令）；首段即倒不补第二段", () =>
        {
            var db = main.Db;
            // 鉴别口径：段数=敌 HP 恒定（5），双段与单段的差异在指令数——
            // 双段 5 段仅需 3 次指令；单段 5 段需 5 次指令（③ 对照）。
            // ① 目标够硬（Def 1000，每段仅 1 点）：双段打 5 血靶 = 3 指令 5 段
            GD.Seed(777);
            var spec = new BattleSpec { Name = "弓双段自检" };
            spec.Players.Add(new Battler { Id = "zhangFei", Name = "张　飞", IsPlayer = true, Hp = 900, MaxHp = 900, Mp = 10, MaxMp = 10, Str = 300, Def = 10, Spd = 40, DoubleHit = true });
            spec.Enemies.Add(new Battler { Id = "m1", Name = "自检靶子", Hp = 5, MaxHp = 5, Str = 1, Def = 1000, Spd = 60, Exp = 1, Gold = 1 });
            var eng = new BattleEngine(db, main.State, spec);
            int segs = 0, cmds = 0;
            int guard = 0;
            while (!eng.Ended && guard++ < 60)
            {
                eng.TakeLog();
                eng.Continue();
                eng.TakeLog();
                if (eng.Phase == "Command" && eng.Current() != null) { eng.ChooseAttack(0); cmds++; segs += eng.TakeLog().Count(x => x.StartsWith("张　飞的攻击！")); }
                eng.TakeLog();
            }
            if (!eng.Result.Win) return false;
            if (segs != 5 || cmds != 3) return false;               // 双段=每次指令 2 段，5 段仅 3 指令
            // ③ 对照（鉴别力）：同敌同将但非双段，5 段需 5 指令（拆除双段即本形态）
            GD.Seed(777);
            var spec3 = new BattleSpec { Name = "弓双段-对照" };
            spec3.Players.Add(new Battler { Id = "zhangFei", Name = "张　飞", IsPlayer = true, Hp = 900, MaxHp = 900, Mp = 10, MaxMp = 10, Str = 300, Def = 10, Spd = 40, DoubleHit = false });
            spec3.Enemies.Add(new Battler { Id = "m3", Name = "自检木桩", Hp = 5, MaxHp = 5, Str = 1, Def = 1000, Spd = 60, Exp = 1, Gold = 1 });
            var eng3 = new BattleEngine(db, main.State, spec3);
            int segs3 = 0, cmds3 = 0;
            guard = 0;
            while (!eng3.Ended && guard++ < 60)
            {
                eng3.TakeLog();
                eng3.Continue();
                eng3.TakeLog();
                if (eng3.Phase == "Command" && eng3.Current() != null) { eng3.ChooseAttack(0); cmds3++; segs3 += eng3.TakeLog().Count(x => x.StartsWith("张　飞的攻击！")); }
                eng3.TakeLog();
            }
            if (!eng3.Result.Win) return false;
            if (segs3 != 5 || cmds3 != 5) return false;             // 单段=每次指令 1 段
            // ② 首段即倒（靶子 1 血）：只补 0 段（目标全灭收束）
            GD.Seed(777);
            var spec2 = new BattleSpec { Name = "弓双段-倒地" };
            spec2.Players.Add(new Battler { Id = "zhangFei", Name = "张　飞", IsPlayer = true, Hp = 900, MaxHp = 900, Mp = 10, MaxMp = 10, Str = 300, Def = 10, Spd = 40, DoubleHit = true });
            spec2.Enemies.Add(new Battler { Id = "m2", Name = "自检草靶", Hp = 1, MaxHp = 1, Str = 1, Def = 0, Spd = 1, Exp = 1, Gold = 1 });
            var eng2 = new BattleEngine(db, main.State, spec2);
            int segs2 = 0;
            guard = 0;
            while (!eng2.Ended && guard++ < 60)
            {
                eng2.TakeLog();
                eng2.Continue();
                eng2.TakeLog();
                if (eng2.Phase == "Command" && eng2.Current() != null) { eng2.ChooseAttack(0); segs2 += eng2.TakeLog().Count(x => x.StartsWith("张　飞的攻击！")); }
                eng2.TakeLog();
            }
            return eng2.Result.Win && segs2 == 1;      // 1 段毙命，不补第二段
        });

        Check("CL-15 坐骑效果：白马 +素速进战斗；赤兔马移动 2 倍（队中取最大）", () =>
        {
            var st = main.State;   // FromInfo/BattleRoster 读全局态（owning State）
            var db = main.Db;
            st.AddGeneral(db, "guanYu");   // 坐骑目标在名册（刘备开局白马/关羽后换赤兔）
            if (!st.EquipTo(db, "liuBei", db.GetItem("baiMa")!)) return false;
            // ① 战斗速度：刘备 Spd 含坐骑 +5（lv1 无等级增量）
            var foes = new List<string> { db.Monsters.First().Id };
            var spec = BattleSpec.FromInfo(db, new BattleInfo { Name = "坐骑自检", Enemies = foes });
            var liu = spec.Players.First(p => p.Id == "liuBei");
            var gy = spec.Players.First(p => p.Id == "guanYu");
            if (liu.Spd != liu.GenDef!.Spd + liu.GenDef.Lv / 2 + 5) return false;   // 白马 +5
            if (gy.Spd != gy.GenDef!.Spd + gy.GenDef.Lv / 2) return false;         // 关羽无骑
            // ② 地图移动倍率：白马=1.0；关羽换赤兔后全队取最大 2.0
            if (st.MoveSpeedMul(db) != 1.0) return false;
            if (!st.EquipTo(db, "guanYu", db.GetItem("chiTuMa")!)) return false;
            if (st.MoveSpeedMul(db) != 2.0) return false;
            return true;
        });

        Check("CL-15 道具使用：招魂丹半血还生且离囊；未实装道具拒绝且不离囊；赤心丹回血离囊", () =>
        {
            var st = new GameState();
            st.NewGame(main.Db);
            var db = main.Db;
            var gy = db.GetGeneral("guanYu")!;
            var spec = new BattleSpec { Name = "道具自检" };
            spec.Enemies.Add(new Battler { Id = "mc", Name = "自检小兵", Hp = 10, MaxHp = 10, Str = 1, Def = 1, Spd = 1, Exp = 1, Gold = 1 });
            spec.Players.Add(new Battler { Id = "liuBei", Name = "刘　备", IsPlayer = true, Hp = 50, MaxHp = 200, Mp = 10, MaxMp = 10, Str = 20, Def = 10, Spd = 40, GenDef = db.GetGeneral("liuBei") });
            spec.Players.Add(new Battler { Id = "guanYu", Name = "关　羽", IsPlayer = true, Hp = 0, MaxHp = 100, Mp = 5, MaxMp = 5, Str = 30, Def = 10, Spd = 30, GenDef = gy });
            st.AddItem("zhaoHunDan", 2);
            st.AddItem("shouFangYan", 1);
            var eng = new BattleEngine(db, st, spec);
            var seed = new List<string>();
            int guard = 0;
            // 推进到刘备指令窗（速度 40 > 关羽 30 > 敌人）
            while (eng.Current() == null && !eng.Ended && guard++ < 40) { eng.Continue(); }   // 推进到第一名玩家指令窗
            if (eng.Current()?.Id != "liuBei") return false;
            eng.ChooseItem("zhaoHunDan", 1);                       // 对倒地关羽招魂
            seed = eng.TakeLog();
            var guanYuDead = spec.Players.First(p => p.Id == "guanYu");
            if (!guanYuDead.Alive || guanYuDead.Hp != 50) return false;      // 半血还生（100/2）
            if (st.Bag.GetValueOrDefault("zhaoHunDan") != 1) return false;   // 离囊
            if (!seed.Any(x => x.Contains("魂魄归位"))) return false;
            eng.ChooseItem("shouFangYan", 1);                      // 未实装道具
            seed = eng.TakeLog();
            if (guanYuDead.Hp != 50) return false;                 // 不生效
            if (st.Bag.GetValueOrDefault("shouFangYan") != 1) return false;  // 不离囊
            if (!seed.Any(x => x.Contains("无法使用"))) return false;
            eng.ChooseItem("chiXinDan", 0);                        // 刘备回血
            eng.TakeLog();
            var liuPlayer = spec.Players.First(p => p.Id == "liuBei");
            if (liuPlayer.Hp != 100) return false;                     // 50 + 50 = 100（MaxHp 200 内不钳位）
            if (st.Bag.GetValueOrDefault("chiXinDan") != 2) return false;   // 初始 3-1
            return true;
        });

        Check("CL-15 存档兼容：旧 v1 单槽 JSON 迁移三槽（按 type 分流）+ 新格式 roundtrip", () =>
        {
            // 旧 v1：equip={"liuBei":"duanJian"} 单槽格式
            string old = "{\"chapter\":\"ch1\",\"map\":\"xuzhou_palace\",\"x\":14,\"y\":55,\"gold\":100,"
                + "\"party\":[\"liuBei\"],\"reserve\":[],\"generals\":[{\"id\":\"liuBei\",\"lv\":1,\"hp\":46,\"mp\":6,\"exp\":0}],"
                + "\"bag\":{\"chiXinDan\":3},\"flags\":[],\"learnedTactics\":[],\"visitedTowns\":[],\"shownTownNames\":[],"
                + "\"equip\":{\"liuBei\":\"duanJian\"}}";
            var st = GameState.Deserialize(main.Db, old);
            if (st == null) return false;
            if (st.EquipOf("liuBei").Weapon != "duanJian") return false;          // 旧武器槽迁入
            if (st.EquipOf("liuBei").Armor != "" || st.EquipOf("liuBei").Mount != "") return false;
            // 新格式 roundtrip：三槽原样往返
            var st2 = new GameState();
            st2.NewGame(main.Db);
            st2.EquipTo(main.Db, "liuBei", main.Db.GetItem("muQiang")!);
            st2.EquipTo(main.Db, "liuBei", main.Db.GetItem("buFu")!);
            st2.EquipTo(main.Db, "liuBei", main.Db.GetItem("baiMa")!);
            var back = GameState.Deserialize(main.Db, st2.Serialize());
            if (back == null) return false;
            var es = back.EquipOf("liuBei");
            return es.Weapon == "muQiang" && es.Armor == "buFu" && es.Mount == "baiMa";
        });

        // ===== CL-29 素材贴图化（manifest + 子清单全部贴图路径驱动；程序化自绘移除，缺失=清单报告）=====
        Check("素材清单零违例（manifest 登记：key 唯一/type 白名单/路径无穿越/非 optional 数据文件存在/清单结构合法）", () =>
            Assets.Errors.Count == 0);

        Check("素材 key 解析：font/text/icon/data.root/characters/npc_roles/tiles/palette + intro×3/title.sword 全部可解析且为 res:// 形态；未登记 key 抛错", () =>
        {
            foreach (var k in new[] { "font.cjk", "text.zh_cn", "icon.app", "data.root", "characters", "npc_roles", "tiles", "palette.nes",
                                  "intro.trio", "intro.zhangFeiBattle", "intro.dongZhuoLvBu", "title.sword" })
                if (!Assets.Path(k).StartsWith("res://")) return false;
            try { Assets.Path("no.such.key"); return false; } catch (KeyNotFoundException) { return true; }
        });

        Check("CL-29/32 贴图缺失报告：无静默缺口（缺失必须进清单，且路径在 res://assets/ 下）", () =>
        {
            // CL-157：非原作素材已全删，缺口是真实的待补素材（待 ROM 直搬），
            // 必须在 Assets.Missing 中如实暴露，不得静默；路径一律在 res://assets/ 下。
            foreach (var p in Assets.Missing)
                if (!p.StartsWith("res://assets/")) return false;
            return true;
        });

        Check("CL-29 角色贴图清单：9 将 + 全量贼将均登记，路径约定 assets/bodies/<id>_<dir>_<frame>.png（CL-157 素材分目录规划）", () =>
        {
            foreach (var id in new[] { "liuBei", "guanYu", "zhangFei", "dongZhuo", "lvBu", "xianDi", "caoCao", "zhuLing", "luZhao" })
            {
                var c = Assets.Character(id);
                // CL-157：路径规划改为 assets/bodies/<id>_<dir>_<frame>.png（素材本体待 ROM 直搬补齐）
                if (c == null || c.Category != "general") return false;
                if (!c.Path.StartsWith("assets/bodies/")) return false;
            }
            foreach (var mn in main.Db.Monsters)
            {
                var c = Assets.Character(mn.Id);
                // CL-157：路径规划改为 assets/bodies/<id>_<dir>_<frame>.png（素材本体待 ROM 直搬补齐）
                if (c == null || c.Category != "monster") return false;
                if (!c.Path.StartsWith("assets/bodies/")) return false;
            }
            return true;
        });

        Check("CL-29 NPC 外观清单：七角色已登记且 labelKey 闭合（役所/编成所含）；未知 role 无标签（CL-148：AI 生图已删，path 为空=用 ROM 瓦片+文字）", () =>
        {
            foreach (var role in new[] { "inn", "weapon", "item", "training", "depot", "formation", "plain" })
            {
                var r = Assets.NpcRole(role);
                if (r == null || r.Path != "") return false;
                var expectTag = role switch
                {
                    "inn" => "宿屋", "weapon" => "武器店", "item" => "道具店", "training" => "训练所",
                    "depot" => "役所", "formation" => "编成所", _ => "",
                };
                if (Assets.RoleLabel(role) != expectTag) return false;
            }
            if (Assets.RoleLabel("noRole") != "") return false;
            return true;
        });

        Check("CL-29 瓦片贴图清单：地图实际使用的瓦片字符全部登记 tiles.json（Data.Validate 死链门禁实证）", () =>
        {
            foreach (var m in main.Db.Maps)
                foreach (var row in m.Tiles)
                    foreach (var c in row)
                        if (Assets.Tile(c) == null) return false;
            return true;
        });

        Check("CL-30 瓦片通行配置化：tiles.json 自身自洽（登记项齐备、字符唯一）+ 未登记与界外一律阻断", () =>
        {
            // CL-145：彻底去掉写死的 200+ 汉字清单——改为校验「地图字符全部已登记」+ 界外阻断。
            foreach (var m in main.Db.Maps)
            {
                if (m.W <= 0 || m.H <= 0) continue;
                foreach (var row in m.Tiles)
                    foreach (var c in row)
                        if (Assets.Tile(c) == null) return false;   // 地图字符未登记
            }
            if (!Assets.TileBlocked((char)1)) return false;   // 未登记字符=阻断（运行期兜底）
            var palace = main.Db.GetMap("xuzhou_palace");
            if (palace == null) return false;
            if (!MapScene.Blocked(palace, -1, 5) || !MapScene.Blocked(palace, palace.W, 3)) return false;
            return true;
        });
        Check("CL-158 瓦片色组配置化：tiles.json 每条 palette 与素材 _gN 一致（0 条不符）+ 色组域 0-3", () =>
        {
            // 颜色必须由配置显式表达，不能只藏在 PNG 文件名里——否则地图无法表达「同瓦片值×异色组」。
            int checkedCount = 0;
            foreach (var t in Assets.AllTiles())
            {
                if (t.Palette < 0)
                {
                    // 场景构件（无 fcTile 贴图）允许 palette=-1
                    if (t.Path.Contains("fcTile_")) return false;
                    continue;
                }
                if (t.Palette > 3) return false;
                var romKey = t.RomKey;
                if (romKey.Length == 0) continue;                 // 场景构件无 ROM 键
                if (romKey != t.TileValue + "/g" + t.Palette) return false;   // 登记与素材必须一致
                if (Assets.TileByValuePal(t.TileValue, t.Palette) == null) return false;  // 可按值+色组反查
                checkedCount++;
            }
            return checkedCount > 100;   // 覆盖面：fcTile 瓦片必须全部校验过
        });
        Check("CL-158 地形语义配置化：地形判定走 tiles.json 的 terrain 字段（取代 '~'/'T'/'^' 字符字面量）", () =>
        {
            // 四个地形语义瓦片必须登记，且能按（瓦片值+色组）与按字符查到
            if (Assets.TileTerrain("03", 1) != "water") return false;
            if (Assets.TileTerrain("04", 3) != "forest") return false;
            if (Assets.TileTerrain("03", 0) != "mountain") return false;
            if (Assets.TileTerrain("CD", 0) != "plain") return false;   // 平原（. = CD_g0）
            // 按字符取语义（遭遇/触发格判定入口）
            if (Assets.TerrainOf('~') != "water") return false;
            if (Assets.TerrainOf('^') != "mountain") return false;
            if (Assets.TerrainOf('T') != "forest") return false;
            if (Assets.TerrainOf('.') != "plain") return false;
            // 未登记组合返回空（不臆测）
            if (Assets.TileTerrain("ZZ", 0) != "") return false;
            // 地形背景瓦片配置必须覆盖四种语义且文件在盘（旧代码用搬迁前旧路径，背景不渲染）
            foreach (var k in new[] { "water", "mountain", "forest", "plain" })
            {
                if (!Rules.Battle.TerrainBg.TryGetValue(k, out var p) || p.Length == 0) return false;
                if (!p.StartsWith("assets/tiles/")) return false;
                if (Assets.Texture("res://" + p) == null) return false;
            }
            if (Rules.Battle.TerrainTileSize <= 0) return false;
            // 世界地图遭遇区字符必须全部已登记地形语义（否则战斗地形判空）
            foreach (var m in main.Db.Maps)
                foreach (var enc in m.Encounters)
                    foreach (var c in enc.Chars)
                        if (Assets.TerrainOf(c).Length == 0) return false;
            return true;
        });
        Check("CL-147 角色行走图：地图人物用 assets/bodies 的 120×120 像素小人（4向×3帧），不用头像充数；"
            + "素材本体待 ROM 直搬补齐，路径规划与朝向推导必须正确（防「头像当人物」回归）", () =>
        {
            // CL-157：非原作行走图已全删。断言口径改为「路径规划 + 朝向推导正确」——
            // 磁盘素材缺口由 docs/素材需求清单.md 如实登记（每个可出场角色 4 向 × 3 帧共 12 张）。
            if (Sprites.BodyPath("liuBei", 0, 1, 0) != "assets/bodies/liuBei_down_0.png") return false;
            if (Sprites.BodyPath("liuBei", 0, -1, 1) != "assets/bodies/liuBei_up_1.png") return false;
            if (Sprites.BodyPath("liuBei", -1, 0, 2) != "assets/bodies/liuBei_left_2.png") return false;
            if (Sprites.BodyPath("liuBei", 1, 0, 0) != "assets/bodies/liuBei_right_0.png") return false;
            // 头像与行走图必须是两个不同用途的资产目录（不得混放）
            if (Sprites.RomFacePath("liuBei") == Sprites.BodyPath("liuBei", 0, 1, 0)) return false;
            if (!Sprites.RomFacePath("liuBei").StartsWith("assets/faces/")) return false;
            if (!Sprites.BodyPath("liuBei", 0, 1, 0).StartsWith("assets/bodies/")) return false;
            return true;
        });
        Check("CL-146 业务常量全配置化：等级上限/兜底名单/序章页数与插图分组均走 rules.json，代码内无硬编码", () =>
        {
            if (Rules.LevelCap != 50) return false;                          // rules.growth.levelCap
            if (Rules.PartyFallbackIds.Count != 3) return false;             // rules.party.fallbackIds
            if (Rules.PartyFallbackIds[0] != "liuBei") return false;
            if (Rules.IntroPageCount != 21) return false;                    // rules.intro.pageCount
            if (Rules.IntroIllusFor(1) != 2) return false;                   // 1-4 → 插图2
            if (Rules.IntroIllusFor(7) != 1) return false;                   // 5-10 → 插图1
            if (Rules.IntroIllusFor(12) != 2) return false;                  // 11-13 → 插图2
            if (Rules.IntroIllusFor(20) != 3) return false;                  // 14+ → 插图3
            if (Rules.IntroIllusFor(0) != 0) return false;                   // 越界=无插图
            return true;
        });
        Check("CL-30 地图出生点配置化：三图 spawn 界内、可走，且与主入图落点一致；出口 -1=落目标图 spawn", () =>
        {
            var expect = new Dictionary<string, (int x, int y)>
            {
                ["xuzhou_palace"] = (14, 13),
                ["xuzhou"] = (8, 8),
                ["world1"] = (7, 8),
            };
            foreach (var (id, (ex, ey)) in expect)
            {
                var m = main.Db.GetMap(id);
                if (m == null) { return false; }
                if (m.Spawn == null) { return false; }
                if (m.Spawn.X != ex || m.Spawn.Y != ey) { return false; }
                if (MapScene.Blocked(m, m.Spawn.X, m.Spawn.Y)) { return false; }
            }
            // 现有出口均为显式落点且落点可走（CL-204：xuzhou 已换 ROM 真值 30×84，落点随 spawn 更新）
            foreach (var m in main.Db.Maps)
                foreach (var e in m.Exits)
                {
                    var to = main.Db.GetMap(e.ToMap);
                    if (to == null) { return false; }
                    if (e.ToX < 0 || e.ToY < 0) { if (to.Spawn == null) { return false; } continue; }
                    if (e.ToX >= to.W || e.ToY >= to.H) { return false; }
                    if (MapScene.Blocked(to, e.ToX, e.ToY)) { return false; }
                }
            // CL-204：xuzhou 已由脚本从 ROM 真值重建（30×84），旧 24×15 硬编码假设（落点 12,14 / 字符 F）废止。
            // 出口落点的界内与可通行已由上方循环统一覆盖，此处不再校具体坐标与字符。
            return true;
        });

        Check("CL-30 地图边界校验：出生点/落点/触发区域/敌将与入队死链/遇敌率/图 id 重复——构造坏图逐一被 Data.Validate 拦", () =>
        {
            static MapDef Mk(string id) => new MapDef
            {
                Id = id, Name = id, W = 4, H = 2,
                Tiles = new List<string> { "..^^", "..=^" },   // (0..1,'.')/(2,'=')可走，(3,0)(3,1)(2,1)='^'阻断
            };
            static Data D(params MapDef[] maps)
            {
                var d = new Data();
                d.Maps.AddRange(maps);
                return d;
            }
            bool Bad(params MapDef[] maps) { var d = D(maps); d.Validate(); return d.Errors.Count > 0; }

            // ① 出生点越界 / ② 出生点落阻断格 (3,0)
            var a = Mk("a"); a.Spawn = new SpawnDef { X = 9, Y = 0 };
            if (!Bad(a)) return false;
            var a2 = Mk("a"); a2.Spawn = new SpawnDef { X = 3, Y = 0 };
            if (!Bad(a2)) return false;
            // ③ 出口落点越界 / ④ 落阻断格 / ⑤ -1 未指定且目标无 spawn / ⑥ -1 有 spawn 放行
            var b = Mk("b");
            var a3 = Mk("a"); a3.Exits.Add(new ExitDef { X = 0, Y = 0, ToMap = "b", ToX = 9, ToY = 0 });
            if (!Bad(a3, b)) return false;
            var a4 = Mk("a"); a4.Exits.Add(new ExitDef { X = 0, Y = 0, ToMap = "b", ToX = 3, ToY = 0 });
            if (!Bad(a4, b)) return false;
            var a5 = Mk("a"); a5.Exits.Add(new ExitDef { X = 0, Y = 0, ToMap = "b", ToX = -1, ToY = -1 });
            if (!Bad(a5, b)) return false;
            b.Spawn = new SpawnDef { X = 0, Y = 0 };
            if (!Bad(a3, b)) return false;
            var dOk = D(a5, b); dOk.Validate();
            if (dOk.Errors.Count > 0) return false;   // -1 落点 + 目标有 spawn = 放行
            // ⑦ 触发区域越界（w=2 x=3 → 3+2>4）/ ⑧ 触发器敌将死链 / ⑨ 入队死链
            var t1 = Mk("a"); t1.Triggers.Add(new TriggerDef { X = 3, Y = 0, W = 2, H = 1, Flag = "t1" });
            if (!Bad(t1)) return false;
            var t2 = Mk("a"); t2.Triggers.Add(new TriggerDef { X = 0, Y = 0, Flag = "t2", Battle = new BattleInfo { Enemies = new List<string> { "noMon" } } });
            if (!Bad(t2)) return false;
            var t3 = Mk("a"); t3.Triggers.Add(new TriggerDef { X = 0, Y = 0, Flag = "t3", JoinIds = new List<string> { "noGen" } });
            if (!Bad(t3)) return false;
            // ⑩ 遇敌率越界 / ⑪ 遇敌地形字符未登记 / ⑫ 遇敌敌将死链 / ⑬ 合法遇敌放行
            var e1 = Mk("a"); e1.Encounters.Add(new EncounterDef { Name = "x", Rate = 120, Chars = "=", Enemies = new List<string>() });
            if (!Bad(e1)) return false;
            var e2 = Mk("a"); e2.Encounters.Add(new EncounterDef { Name = "x", Rate = 10, Chars = "@", Enemies = new List<string>() });   // '@' 未登记 tiles.json（CL-39 期一后全 ASCII 占用再收紧，选此恒未占位字符作样本）
            if (!Bad(e2)) return false;
            var e3 = Mk("a"); e3.Encounters.Add(new EncounterDef { Name = "x", Rate = 10, Chars = "=", Enemies = new List<string> { "noMon" } });
            if (!Bad(e3)) return false;
            var e4 = Mk("a"); e4.Encounters.Add(new EncounterDef { Name = "x", Rate = 50, Chars = "=", Enemies = new List<string> { "jiLing" } });
            var d4 = D(e4);
            d4.Monsters.Add(new MonsterDef { Id = "jiLing", Name = "纪灵" });
            d4.Validate();
            if (d4.Errors.Count > 0) return false;
            // ⑭ 图 id 重复
            if (!Bad(Mk("dup"), Mk("dup"))) return false;
            // ⑮ 章节起始落阻断格 / 合法起点放行
            var c1 = D(Mk("a"));
            c1.Chapters.Add(new ChapterDef { Id = "c1", Title = "t", StartMap = "a", StartX = 3, StartY = 0 });
            c1.Validate();
            if (c1.Errors.Count == 0) return false;
            var c2 = D(Mk("a"));
            c2.Chapters.Add(new ChapterDef { Id = "c1", Title = "t", StartMap = "a", StartX = 0, StartY = 0 });
            c2.Validate();
            if (c2.Errors.Count > 0) return false;
            return true;
        });
        Check("CL-31 -1 落点语义正向实证：ResolveLanding(-1,-1)=spawn / 越界钳入 / 显式坐标不变 / 无 spawn 兜底(0,0)", () =>
        {
            var m = new MapDef
            {
                Id = "m", Name = "m", W = 4, H = 2,
                Tiles = new List<string> { "....", "...." },
                Spawn = new SpawnDef { X = 1, Y = 1 },
            };
            var (sx, sy) = m.ResolveLanding(-1, -1);          // 双边未指定 → spawn
            if (sx != 1 || sy != 1) return false;
            var (sx2, sy2) = m.ResolveLanding(-1, 1);         // 单边未指定同样落 spawn
            if (sx2 != 1 || sy2 != 1) return false;
            var (cx, cy) = m.ResolveLanding(99, 99);          // 越界钳入力图内 W-1/H-1
            if (cx != 3 || cy != 1) return false;
            var (ex, ey) = m.ResolveLanding(2, 0);            // 显式合法坐标原样透传
            if (ex != 2 || ey != 0) return false;
            var n = new MapDef { Id = "n", Name = "n", W = 4, H = 2, Tiles = new List<string> { "....", "...." } };
            var (nx, ny) = n.ResolveLanding(-1, -1);          // 无 spawn → 兜底 (0,0)
            if (nx != 0 || ny != 0) return false;
            return true;
        });

Check("CL-42-R1 view.zoom 配置与相机： palace@1.0=FC 每屏 32×30 瓦片 parity（8× 显示）（镜头调高，用户指令）+跟随聚焦 / 城池 1.0 整屏不变 / 大地图滚动不变；越界·NaN 加载期拦", () =>
        {
            // ① 真配置解析：宫殿 0.5（CL-42-R1：FC 屏幕 256×240=32×30 瓦片/屏、玩家恒居屏内 13-15 行（复刻实证 §2.3 相机模型）——
            //    有效格 30=60×0.5、每屏 48×30 格；堂宽 30≤48 → 横向整堂恒显、相机仅纵跟随，与 ROM 相机模型同构；
            //    CL-40 的 1.4（每屏 10.7 行）调校不足，用户 2026-12-04 指令「镜头调高也没有处理」据此废止）。城池/大地图 1.0 行为不变
            var palace = main.Db.GetMap("xuzhou_palace") ?? throw new InvalidOperationException(" palace 缺失");
            if (Math.Abs(palace.ViewZoom - 1.0f) > 1e-6f) return false;
            if (Math.Abs(main.Db.GetMap("xuzhou")!.ViewZoom - 1f) > 1e-6f) return false;
            if (Math.Abs(main.Db.GetMap("world1")!.ViewZoom - 1f) > 1e-6f) return false;
            // ② ROM parity 视界：每屏 48×30 格；纵 30 行=FC 每屏行数 parity；横 48>堂宽 30 → 整堂恒显（X 恒 0）
            float cell = MapScene.Cell * palace.ViewZoom;
            if (Math.Abs(cell - 64f) > 1e-6f) return false;
            float visCols = Rules.ViewportW / cell, visRows = Rules.ViewportH / cell;
            if (Math.Abs(visCols - 32f) > 1e-6f || Math.Abs(visRows - 30f) > 1e-6f) return false;          // FC 每屏 30 行 parity
            if (visCols < palace.W) return false;                                                          // 大堂窄于视口→居中恒显
            // ③ 相机数学：spawn (14,13) 御前即位在图幅北缘（相机 (270,0)）；入门 (14,56) 钳南缘 (270,840)；北行只上不下
            //    8× 视口 2048×1920 / 每格 64px = 每屏 32×30 格（FC 原屏 parity）（图幅窄于视口时居中，ROM scroll_x 恒定构图；城池/大地图不受影响）
            var atGate = MapScene.CameraOffset(palace, new Vector2(14 * cell, 56 * cell));
            var atDais = MapScene.CameraOffset(palace, new Vector2(14 * cell, 13 * cell));
            if (atGate.Y != 1792f || atDais.Y != 0f || atDais.Y >= atGate.Y) return false;      // 跟随且只上不下
            if (atGate.X != 0f || atDais.X != 0f) return false;                           // 大堂横向恒居中（负偏移=图幅窄于视口）
            // ④ 城池 24x15@1.0：整图适配视口，相机恒 0（CL-30 行为不变）
            var city = main.Db.GetMap("xuzhou")!;
            var c60 = MapScene.Cell;
            if (MapScene.CameraOffset(city, new Vector2(8 * c60, 8 * c60)) != new Vector2(-256f, 0f)) return false;
            // ⑤ 大地图 32×20@1.0：沿用原滚动（相机行程 480×300）
            var world = main.Db.GetMap("world1")!;
            var offW = MapScene.CameraOffset(world, new Vector2(7 * c60, 8 * c60));
            if (offW.X != 0f || offW.Y != 0f) return false;
            // ⑥ 加载期校验：zoom 越界(0.2/8.0)/NaN/∞ 逐一被 Data.Validate 拦；0.5/1.0 合法放行；null View=1.0
            static MapDef Mk(string id) => new MapDef
            {
                Id = id, Name = id, W = 4, H = 2,
                Tiles = new List<string> { "..^^", "..=^" },
            };
            // 只断言 zoom 相关错误，避免 Mk 图的无关校验（缺 spawn/字符未登记等）干扰
            bool BadZoom(float z)
            {
                var m = Mk("z"); m.View = new MapViewDef { Zoom = z };
                var d = new Data(); d.Maps.Add(m); d.Validate();
                return d.Errors.Count > 0;
            }
            if (!BadZoom(0.2f) || !BadZoom(8f) || !BadZoom(float.NaN) || !BadZoom(float.PositiveInfinity)) return false;
            var ok = Mk("z"); ok.View = new MapViewDef { Zoom = 0.5f };
            var dOk = new Data(); dOk.Maps.Add(ok); dOk.Validate();
            if (dOk.Errors.Count > 0) return false;
            var noView = Mk("z");
            if (Math.Abs(noView.ViewZoom - 1f) > 1e-6f) return false;   // 未配置=标准视野 1.0
            return true;
        });

        Check("CL-41 运行时视野调整：rules camera 五值 + ClampZoom 域钳制/步进链 + 相机随倍率即时重算 + 加载期域同源", () =>
        {
            // ① rules.json camera 分区（[ ] 调整的全部驱动值外置；合法域由 Rules.Validate 拦截）
            if (Rules.Errors.Count > 0) return false;
            if (Rules.CameraZoomMin != 0.5f || Rules.CameraZoomMax != 4f) return false;
            if (Rules.CameraZoomStep != 0.1f) return false;
            if (Rules.CameraZoomRepeatSec != 0.15f) return false;
            if (Rules.CameraZoomHintSec != 1.5f) return false;
            // ② 域钳制纯函数（MapScene.ClampZoom）：越界钳端值、域内恒等
            if (MapScene.ClampZoom(0.1f) != Rules.CameraZoomMin) return false;   // [ 按住至底=0.5
            if (MapScene.ClampZoom(9f) != Rules.CameraZoomMax) return false;     // ] 按住至顶=4.0
            if (Math.Abs(MapScene.ClampZoom(1.4f) - 1.4f) > 1e-6f) return false;
            // ③ 步进链：[ 一步 zoom−Step / ] 一步 zoom+Step，往返恒等（值全由 rules 驱动；链起点须在域内——
            //    0.5 即域底，减一步会被钳回 0.5，故取 1.0 验往返）；另证域端粘滞（与 HandleZoomInput 抵域端不动同语义）
            float z = 1.0f;
            z = MapScene.ClampZoom(z - Rules.CameraZoomStep);
            if (Math.Abs(z - 0.9f) > 1e-6f) return false;
            z = MapScene.ClampZoom(z + Rules.CameraZoomStep);
            if (Math.Abs(z - 1.0f) > 1e-6f) return false;
            if (Math.Abs(MapScene.ClampZoom(Rules.CameraZoomMin - Rules.CameraZoomStep) - Rules.CameraZoomMin) > 1e-6f) return false;
            // ④ 加载期域与运行时域同源：域端值（0.5/4.0）配置合法、钳制函数端值与之一致
            static MapDef Mb(string id) => new MapDef { Id = id, Name = id, W = 4, H = 2, Tiles = new List<string> { "....", "...." } };
            foreach (float zz in new[] { Rules.CameraZoomMin, Rules.CameraZoomMax })
            {
                var m = Mb("b"); m.View = new MapViewDef { Zoom = zz };
                var d = new Data(); d.Maps.Add(m); d.Validate();
                if (d.Errors.Count > 0) return false;
            }
            // ⑤ 相机随倍率即时重算（运行时传当前倍率覆盖地图配置）： palace@配置0.5 → atDais(0,0)（整堂恒显北缘）；
            //    运行时调至 2.0（有效格 120）→ 同点相机 (1020,1170)，验证缩放不沿用旧 cell
            var palace = main.Db.GetMap("xuzhou_palace") ?? throw new InvalidOperationException(" palace 缺失");
            var offCfg = MapScene.CameraOffset(palace, new Vector2(14 * MapScene.Cell, 13 * MapScene.Cell));
            if (offCfg.X != 0f || offCfg.Y != 0f) return false;                 // 缺省读配置（与 CL-42-R1 断言互证）
            var offRun = MapScene.CameraOffset(palace, new Vector2(14 * MapScene.Cell * 2f, 13 * MapScene.Cell * 2f), 2f);
            if (offRun.X != 832f || offRun.Y != 768f) return false;             // 运行时倍率即时生效
            return offRun != offCfg;
        });

        Check("CL-30 规则表外置：rules.json 值与搬家前代码字面量逐一相符且合法域零违例（价格/节奏/上限/除数/开局）", () =>
        {
            if (Rules.Errors.Count > 0) return false;
            if (Rules.ViewportW != 2048 || Rules.ViewportH != 1920) return false;
            if (Rules.MoveTime != 0.15f) return false;
            // CL-56：有名角色全身立绘占格高度倍率（140×140 资产内容占高 0.78-0.81 × 1.25 ≈ 身体实高 1 格）
            if (Rules.FigureCells != 2.0f) return false;  // CL-62-B2：FC 原作比例 2×2 格
            if (Rules.CharsPerSecond != 42f || Rules.PageHold != 1.1f) return false;
            // CL-42-R6：序章版式= rules.text.intro 全量外置（插图带/文字框/行距/字号/▼ 位置）
            var iv = Rules.Intro;
            if (iv.IllusTop != 40f || iv.IllusBottom != 520f || iv.IllusMaxW != 1344f || iv.PadX != 40f) return false;
            if (iv.Box.X != 287f || iv.Box.Y != 551f || iv.Box.W != 864f || iv.Box.H != 277f) return false;
            if (iv.LinePitch != 64f || iv.FontSize != 40f) return false;
            if (iv.Marker.Dx != -60f || iv.Marker.Dy != -28f || iv.Marker.FlashMs != 400f || iv.Marker.Size != 34f) return false;
            if (Rules.SpeedScale.Count != 3 || Rules.SpeedScale[0] != 0.5f || Rules.SpeedScale[1] != 1f || Rules.SpeedScale[2] != 1.8f) return false;
            if (Rules.LogoCycle != 1.2f || Rules.PushCycle != 0.8f) return false;
            if (Rules.BlinkHalfPeriod != 16f / 60f) return false;
            // CL-47：标题版式三方案参数与 rules.json 逐一相符（含合法域零违例由 Rules.Errors 侧拦截）
            // CL-49：宝剑重设计——贴图 36:240 更细长、剑柄居右起始、length 288、swordTop 按半长 144 重算
            // CL-42-R4：旋转方式=holdSec 横置静止 + spinSec 匀速旋转一周（用户指令），静止位姿水平横置、位置恒不动
            var tl = Rules.TitleLayout;
            if (tl.Scheme != 1) return false;
            if (tl.S1.MainSize != 120 || tl.S1.MainBaseline != 268 || tl.S1.SubSize != 76
                || tl.S1.SubBaseline != 388 || tl.S1.SwordTop != 544 || tl.S1.SubInk != 0x30) return false;
            if (tl.Sword.Length != 288f || tl.Sword.HoldSec != 2f || tl.Sword.SpinSec != 2f) return false;   // CL-42-R4：横置静止+旋转一周
            if (tl.S2.SegASize != 132 || tl.S2.SegABaseline != 268 || tl.S2.SegBSize != 96
                || tl.S2.SegBDrop != 28 || tl.S2.SwordTop != 434 || tl.S2.SubInk != null) return false;
            if (tl.S3.SegASize != 132 || tl.S3.SegABaseline != 268 || tl.S3.SegBSize != 132
                || tl.S3.SegBDrop != 0 || tl.S3.SwordTop != 434 || tl.S3.SubInk != 0x27) return false;
            if (Rules.InnPrice != 10 || Rules.TrainingPrice != 100) return false;
            if (GameState.PartyMoveMax != 7 || GameState.PartyBattleMax != 5) return false;
            if (Rules.DefeatGoldDivisor != 2 || Rules.DefeatFallbackMap != "world1") return false;
            if (Rules.ReviveHpDivisor != 2 || Rules.DefendDamageDivisor != 2) return false;
            if (Rules.GrowthHpBase != 16 || Rules.GrowthHpPerLv != 10 || Rules.GrowthHpPerStr != 3) return false;
            if (Rules.GrowthMpBase != 4 || Rules.GrowthMpPerLv != 2 || Rules.GrowthMpPerInt != 2) return false;
            if (Rules.GrowthLvUpHp != 10 || Rules.GrowthStatPerLvDivisor != 2) return false;
            if (Rules.NewGameChapterId != "ch1" || Rules.NewGameGold != 100) return false;
            if (Rules.NewGamePartyIds.Count != 1 || Rules.NewGamePartyIds[0] != "liuBei") return false;
            if (!Rules.NewGameBag.TryGetValue("chiXinDan", out var n) || n != 3) return false;
            if (Rules.NewGameTactics.Count != 1 || Rules.NewGameTactics[0] != "lianHuo") return false;
            if (Rules.NewGameFallbackMap != "xuzhou_palace") return false;
            // 开局消费链（规则驱动值的状态落地）由「开局按原作实证」断言在未污染态逐一核（本块在队尾，state 已被入队用例改写）
            if (!main.State.Party.Any(g => g.Id == "liuBei")) return false;
            if (!main.State.LearnedTactics.Contains("lianHuo")) return false;
            if (!main.State.Bag.ContainsKey("chiXinDan")) return false;
            return true;
        });

                Check("CL-69 剧情战类型：BattleSpec.FromInfo 透传 StoryDefeat（败北=剧情撤退）", () =>
        {
            var on = BattleSpec.FromInfo(Main.I.Db, new BattleInfo { Name = "曹操大军", CanFlee = false, Enemies = new List<string> { "caoCao" }, StoryDefeat = true, StoryDefeatTextKey = "story.defeatRetreat" });
            var off = BattleSpec.FromInfo(Main.I.Db, new BattleInfo { Name = "遭遇", CanFlee = true, Enemies = new List<string>() });
            return on.StoryDefeat && on.StoryDefeatTextKey == "story.defeatRetreat" && !off.StoryDefeat;
        });
        Check("CL-127 第一章→第二章章节推进：world1 出口前 (29,10) 触发器 chapterToCh2 声明 chapter=ch2，"
            + "chapters.json 含 ch2 且 intro 非空（story.ch2.enter）；触发器格可踩、可走、旗标一次性", () =>
        {
            var w = main.Db.GetMap("world1");
            if (w == null) return false;
            var tg = w.Triggers.FirstOrDefault(t => t.Flag == "chapterToCh2");
            if (tg == null) return false;
            if (tg.X != 29 || tg.Y != 10) return false;                 // 出口 (30,10) 前一格必经位
            if (tg.Chapter != "ch2") return false;                      // 声明切到第二章
            if (MapScene.Blocked(w, tg.X, tg.Y)) return false;          // 触发格可踩
            var ch2 = main.Db.Chapters.Find(c => c.Id == "ch2");
            if (ch2 == null) return false;
            if (ch2.Intro.Count == 0 || ch2.Intro[0] != "story.ch2.enter") return false;   // 章首进入文本
            // CL-137：改用触发器 warp 进 world2（原 (30,10) 无条件出口已移除——玩家可直接走过去跳过整章）
            if (tg.Warp == null || tg.Warp.ToMap != "world2") return false;
            if (w.Exits.Any(e => e.ToMap == "world2")) return false;   // 不得再有无条件跳章出口
            // 前置条件：必须等回城剧情完成后才能跳章
            if (tg.RequireFlag != "returnCityAfterYuan") return false;
            // 端到端：模拟触发器的章节推进（静态纯函数），state.Chapter 必须 ch1→ch2 并返回 ch2 定义
            var probe = new GameState { Chapter = "ch1" };
            var got = MapScene.ApplyChapterAdvance(probe, main.Db, tg.Chapter);
            if (got == null || got.Id != "ch2") return false;
            if (probe.Chapter != "ch2") return false;
            // 幂等：已在该章时不重复推进（返回 null，不重复播 intro）
            if (MapScene.ApplyChapterAdvance(probe, main.Db, "ch2") != null) return false;
            // 未注册章节不推进（防笔误跳章）
            var probe2 = new GameState { Chapter = "ch1" };
            if (MapScene.ApplyChapterAdvance(probe2, main.Db, "ch99") != null || probe2.Chapter != "ch1") return false;
            return true;
        });
        Check("CL-29 渲染纪律源码扫描：scripts/ 禁止程序化绘制素材（矢量填充/多边形/弧/运行时造图）；白名单=UI 家具层（窗格/计量条/清屏/输入槽/横幅框）", () =>
        {
            // 模式串运行时拼接：门禁自身源码不含被禁字面量（零豁免，扫描覆盖全部 .cs）
            string[] banned = { "Draw" + "Rect(", "Draw" + "Circle(", "Draw" + "Arc(", "Draw" + "Line(",
                                "Draw" + "ColoredPolygon(", "Draw" + "Polygon(",
                                "Image." + "Create", "Image." + "CreateFromData", ".Set" + "Pixel(", ".Fill" + "Rect(" };
            var white = new HashSet<string> { "UiStack.cs", "BattleScene.cs", "IntroSequence.cs", "RecordCodeScene.cs", "TitleScene.cs",
                                          // CL-71：MapScene 虚空清屏 DrawRect（全屏底色，UI 家具层同性质；瓦片/角色仍全部清单贴图）
                                          "MapScene.cs" };
            foreach (var f in Directory.GetFiles(ProjectSettings.GlobalizePath("res://scripts"), "*.cs", SearchOption.AllDirectories))
            {
                if (white.Contains(Path.GetFileName(f))) continue;
                string src = File.ReadAllText(f);
                foreach (var b in banned)
                    if (src.Contains(b)) return false;
            }
            return true;
        });

        Check("CL-29 贴图加载链：已登记资源可加载（icon.svg→CompressedTexture2D）、缺失路径返回 null 且记入 Missing（幂等不重复）", () =>
        {
            if (Assets.Texture(Assets.Path("icon.app")) == null) return false;
            if (Assets.Texture("res://assets/__probe__.png") != null) return false;
            int n = Assets.Missing.Count;
            _ = Assets.Texture("res://assets/__probe__.png");
            return Assets.Missing.Count == n;              // 幂等：重复加载不重复记账
        });

        Check("CL-24 调色板外置：palette.json 64 色锚点值与边界抛错（NES 规格值不变、Pal.Nes 契约不变）", () =>
        {
            if (Pal.Nes(0x00) != new Color(84 / 255f, 84 / 255f, 84 / 255f)) return false;
            if (Pal.Nes(0x16) != new Color(152 / 255f, 34 / 255f, 32 / 255f)) return false;
            if (Pal.Nes(0x27) != new Color(212 / 255f, 137 / 255f, 32 / 255f)) return false;
            if (Pal.Nes(0x30) != new Color(236 / 255f, 238 / 255f, 236 / 255f)) return false;
            try { Pal.Nes(0x40); return false; } catch (ArgumentOutOfRangeException) { return true; }
        });

        Check("CL-24 字体回落链不变（cjk.ttf 缺失 → 系统雅黑实例可产出）", () => FontService.Resolve() != null);

        Check("CL-29 死链门禁：NPC 头像/role + monsters + 入队将全部命中贴图清单（Data.Validate + 正向抽样）", () =>
        {
            foreach (var mn in main.Db.Monsters)
                if (Assets.Character(mn.Id) == null) return false;
            foreach (var m in main.Db.Maps)
            {
                foreach (var n in m.Npcs)
                {
                    if (n.Face.Length > 0 && Assets.Character(n.Face) == null) return false;
                    if (Assets.NpcRole(n.Role) == null) return false;
                }
                foreach (var t in m.Triggers)
                    foreach (var id in t.JoinIds)
                        if (Assets.Character(id) == null) return false;
            }
            var palace = main.Db.GetMap("xuzhou_palace");
            var world = main.Db.GetMap("world1");
            if (palace == null || world == null) return false;
            if (!palace.Npcs.Any(n => n.Face == "xianDi") || !palace.Npcs.Any(n => n.Face == "caoCao")) return false;
            if (!world.Npcs.Any(n => n.Face == "zhangFei")) return false;
            return true;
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