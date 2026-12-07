# 变更日志档案 · CL-003至CL-019-part2（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-01 · 批次 C：CL-06 队伍 7/5 + 军师任命 + 编成所【P1】

- **背景**：CL-06 卡——移动队 7 人（くわえる/はずす/ならび）、战斗先头 5 人、军师任命与三态规则（M4/M7/M11）、编成所设施。旧工程 WIP 口径为 4 显示上限 / 40 招募上限（工程假设），与说明书证据级 M 冲突。
- **口径裁定**：**规模以说明书 M 为准**（证据级 M > 工程假设）——`PartyMoveMax=7`、`PartyBattleMax=5`；旧 4/40 记为废止工程假设，**Q-08 登记 ROM 运行时 dump 复核自洽性**（离队后 Reserve 是否自动提升入队=不提升，现口径）。
- **军师规则三态**（M4/M11）：任命+移动队 ≤5 → 参战（进先头名册）；任命+队 ≥6 → **不参战且从名册剔除、不补位**（E 假设，Q-08 复核）；未任命 → `CanUseTactics=false`，兵法入口直接拒绝（M11：不任命军师无法用策略）。`StrategistId` 为任命权威（沿用旧工程第 23 轮口径），跨存档保持。
- **变更点**：
  - `scripts/Core/GameState.cs`：① 规模常量 `PartyMoveMax=7`/`PartyBattleMax=5`（AddGeneral 满 7 溢 Reserve；Deserialize 缺员判定 4→7 同步）；② 军师 API `IsStrategist/AppointStrategist/DismissStrategist/StrategistJoinsBattle/CanUseTactics/BattleRoster()`（名册=先头 5 活人 − ≥6 人队军师）；③ 编成所队列 API `PromoteFromReserve`（くわえる）/`DemoteToReserve`（はずす，大将=队首不可离队）/`SwapOrder`（ならび，限列内 E 假设）；④ SaveDto 增 `StrategistId`，恢复置于**缺员兜底块之后**并校验仍在队（防悬挂）；⑤ **不变量修复**：`RemoveGeneral` 移除任命者时即刻清 `StrategistId`（M11：策略门控不得悬挂指向已离队者；はずす 不动任命——军师入后备的参战语义属 Q-08 未取证领域）。
  - `scripts/Core/Battle.cs`：`FromInfo` 玩家侧旧 `Party.Where(Alive).Take(4)` → `State.BattleRoster()`（旧 4 截取口径废止；战斗名册单一口径）。
  - `scripts/Scenes/BattleScene.cs`：兵法入口 M11 门控（未任命→`battle.noStrategist` 提示，不入兵法选择）；结算经验**仅参战名册**（`_eng.Spec.Players`）获得（军师≥6 不参战不得经验——E 假设随 Q-08 复核）。
  - `scripts/Scenes/MapScene.cs`：`case "formation"` → `Formation()` 编成所主菜单（加入队列/离队休整/调整顺序/任命军师/能力浏览/离开）+ 五子流全走 UiStack 回调嵌套，复用上述 API；RoleTag「编成所」+ RoleColor 配色。
  - `data/text/zh_cn.json`：新增 `formation.*` 21 键 + `battle.noStrategist`；键数 113→**135**。
  - `scripts/Core/SelfTest.cs`：改 CL-03 断言（Party 5 人时张飞入 Party，注释 Q-08/CL-15 扩员后才有溢出试探）；CL-04 ①改双实例（关羽手工置 Reserve 覆盖兜底路径）；新增 3 条 CL-06 断言——A 规模口径（7/5 常量+加/减/排序 API+大将锁）、B 战斗名册（≤5 军师参战/手工第 6 人军师剔除且 FromInfo 接线/解散后复归）、C 军师三态+任命 API+存档 round-trip（含离队清任命的不变量断言）。
- **红 bar**：掏空 `RemoveGeneral` 的离队清任命 → `[FAIL] CL-06 军师规则三态`（32P/1F）→ 还原 **33P/0F**。
- **工程坑（新）**：const 直接比较会被 C# 编译器常量折叠（`PartyMoveMax != 7` → `return false` 判不可达，CS0162），且掏空红 bar 语义——**断言中的常量口径须先读入局部变量再比**。
- **门禁**：build 0/0 · import 0（`--headless --editor --quit`）· `-- --selftest` **33P/0F** · doc gate **DOC_GATE_OK（135 键、零孤儿、D6 通过）**。
- **未落数据（按纪律不发明）**：**Q-17**（编成所 NPC 建筑位/哪些城有此设施——UI 代码就绪但未落世界坐标，待 game1 走查取证）；CL-15 扩员（>5 武将入队）后才形成 7 上限溢出场景。
- **待确认**：Q-08（ROM 运行时 dump：7/5 与 40 招募/4 显示旧口径的自洽性、军师剔除补位、军师不得经验）；Q-17（编成所建筑位）；军师任命者被はずす 后的兵法可用性（现口径任命保留，待 Q-08）。

## 2026-12-01 · 批次 C：CL-04 朱灵+路昭离队（机制层）【P1】

- **背景**：CL-04 卡——「回城朱灵路昭离队」【O】（袁术军战后）；GameState 原无离队接口。
- **变更点（机制层）**：
  - `scripts/Core/GameState.cs`：新增 `RemoveGeneral(id) → bool`（与 AddGeneral 对偶）——**Party 优先移除、Reserve 兜底**；不在队为幂等 no-op 返回 false（不抛异常，仿 RemoveItem 语义）；**Q-05（行李处置）未取证前只清队不动装备**（Equip 保留，CL-13 役所預かり所落地时补齐）。
  - `scripts/Core/Data.cs`：`TriggerDef` 新增 `LeaveIds`（与 JoinIds 对偶；System.Text.Json 反射加载，旧 JSON 无该键时默认空 List，「数据加载零违例」覆盖）。
  - `scripts/Scenes/MapScene.cs` `TriggerReward`：joinIds 循环后增 leaveIds 循环——**仅真在队移除成功才发离队消息**（幂等，防重入重复播报），消息入 t.After 与 joinMsg 同链。
  - `data/text/zh_cn.json`：新增 `field.leaveMsg` = "{0}离开了队伍！"（与 field.joinMsg 对偶）；键数 112→**113**。
  - `scripts/Core/SelfTest.cs`：新增 2 断言——① 机制语义（Party 优先/Reserve 兜底/不在队幂等×2/装备不动）；② 回城离队链收尾态（朱灵路昭离队后队中=刘备+关羽，张飞 Reserve 兜底不自动提升——Q-08 前不改编成）。
- **红 bar**：掏空 `RemoveGeneral` 的 Reserve 兜底 → `[FAIL] CL-04 离队机制`（29P/1F）→ 还原 **30P/0F**。注：断言②天然只从 Party 移除，兜底缺失抓不住——由断言①专责，符合「关键断言各有专职」。
- **门禁**：build 0/0 · import 0 · `-- --selftest` **30P/0F** · doc gate **DOC_GATE_OK（113 键、零孤儿、D6 通过）**。
- **未落数据（按纪律不发明）**：离队触发器坐标/旗帜依赖 **Q-05**（离队点与行李处置）+ **CL-17**（袁术军脚本战胜后回城剧情链，P2）；本卡只锁机制与收尾态，Q-05/CL-17 转录后在 world1/xuzhou 落 leaveIds 触发器。
- **待确认**：Q-05（离队点与行李处置）；Q-08（Party 7/5，离队后 Reserve 是否自动提升入队——现口径不提升）；

## 2026-12-01 · 批次 C：CL-05 存档点=役所史書官（两段式确认）【P1】

- **背景**：CL-05 卡——存档点=役所史書官（非民居老人）：对话→两段式菜单（记录吗 是/否 → 记录后续旅程/终了）；やめる=回标题（E 假设，随 Q-13 取证复核）。原实现为 depot 分支直接静默存盘 + 单行提示，无确认环节，且 NPC 名/标签均挂「民居」旧口径。
- **变更点**：
  - `scripts/Scenes/MapScene.cs`：`TalkTo` depot 分支 → `Archive()` 两段式：`save.ask1` 菜单（是/否，复用 common.yes/no）→ 是则 `SaveGame()` + `shop.depotSaved` 消息 → onDone 回调接 `save.ask2` 菜单（继续旅程/结束游戏；结束=回标题）；NPC 设施标签 `RoleTag`「民居」→「**役所**」（CL-19 已删死键 shop.depot，标签随功能落地）。
  - `data/maps/xuzhou.json`：depot NPC「民居老人」→「**史書官**」，对白改为役所口吻（数据保留，菜单流不渲染）；坐标 (14,12) 暂挂原位（Q-13 役所精确建筑位取证后回填）。
  - `data/text/zh_cn.json`：新增 4 键 `save.ask1/save.ask2/save.continue/save.quit`（是/否复用既有 common.yes/no，不造重复概念）；键数 108→**112**。
  - `scripts/Core/SelfTest.cs`：新增断言「CL-05 存档点役所史書官」——数据层（NPC 名=史書官、role=depot、(14,12) 界内可邻接交互）+ 文案层（5 键非空非【key】、两段文案互异）。
- **红 bar ×2**：① NPC 名改回「民居老人」→ `[FAIL] CL-05 存档点役所史書官`（27P/1F）；② 删 `save.ask2` 键 → CL-05 + 「全程无缺失键」双 FAIL（26P/2F）→ 双双还原复跑 **28P/0F**。
- **门禁**：build 0/0 · import 0（`--headless --editor --quit` 方式，见下坑）· `-- --selftest` **28P/0F** · doc gate **DOC_GATE_OK（112 键、零孤儿、D6 通过）**。
- **工程坑（新）**：本 session Godot 启动出现过两次 init 期 TLS 握手挂起（headless 首进程卡在 mbedtls 握手阶段、0 用户态 CPU）；`--import`（无 editor 标志）在本环境亦挂起，**等效替代 `--headless --editor --path <proj> --quit`（exit 0，完成 import + C# 程序集重建）**；另发现 stdout 重定向时 GD.Print 块缓冲，进程被 kill 时输出全丢——排查挂死时勿以「无输出=没跑到」下结论（曾以文件探针定位过全部 28 步均 executed）。
- **待确认**：Q-13（徐州役所在 ROM 中的确切建筑位——现暂挂民居位 (14,12)）；やめる 回标题语义随 Q-13 复核。

## 2026-12-01 · 批次 C 首步：CL-19 文案键纪律【P1】

- **背景**：CL-19 要求「本批次所有新增键统一入 zh_cn；多语策略=Q-15；模板占位符同参格式化后比对；验收=doc gate 键数一致、无孤儿键」。
- **变更点**：
  - `tools/doc_consistency_check.py` 增 **D6 占位符元数校验**：扫描 C# 调用点 `T("k", 实参...)`（含一层嵌套实参、剥离注释），与键值 `{n}` 占位符个数比对，并要求索引从 0 连续；不一致即 FAIL（string.Format 错参与花括号泄漏的统一防线）。doc gate 头输出 `[INFO] zh_cn.json 键数 = N` 供批次登记。
  - `data/text/zh_cn.json`：删除死键 `shop.depot`（"民居"，零引用；役所史書官标签由 CL-05 实现时按 CL-19 纪律随功能键一并落）。**孤儿键清零**（原 shop.depot 的 WARN 随之消除）。
  - 键数登记：本批后 zh_cn=**108 键**（104→+CL-23 六键→-shop.depot 死键→108；增量按批在此登记）。
- **红 bar**：record.slot 调用暂少传 1 实参 → `[FAIL] D6 占位符元数不符：record.slot 需 3 实参 2` → DOC_GATE_FAILED(1) → 还原复跑 DOC_GATE_OK。
- **门禁**：build 0/0 · import 0 · `-- --selftest` **27P/0F** · doc gate **DOC_GATE_OK（108 键、零孤儿、D6 启用）**。
- **未决**：Q-15（重建期是否恢复 en/ja 三语）——关闭前 D5 对称校验暂不触发；新增键继续单语落 zh_cn。

## 2026-12-01 · 批次 B：CL-03 开局加入链 + CL-02 紀靈首战脚本战【P0】

- **CL-03 开局加入链对齐**（口径：宫殿献帝坐中/曹操在侧→对话后朱灵+路昭→宫门关羽→桥头张飞【O】）：
  - `xuzhou_palace.json`：献帝 (7,5)→**(12,7)**（御座 H 块 cols11-14 rows5-6 正前方中轴；方案卡文本 x≈11,12 与御座资产 (9,6) 冲突，按资产证据取御前一阁，Q-12 取证帧复核）；曹操 (17,3)→**(13,7)**（御侧）；joinZhuLu 触发器 (17,4)→**(14,7)** 并补 before 对话文案 2 行（「与曹操对话→入队消息链」近似：靠近触发 + before/after；CL-11 はなす 落地后改面向对话）。
  - `xuzhou.json`：关羽 (10,9)→**(9,8)**（宫殿门 (9,7) 正下一阁，Q-02 取证后精确化）；joinGuanYu 触发器 (10,10)→**(10,8)**（东侧并肩位），关羽 dialog 补 1 行。
  - `SelfTest.cs` 增 3 断言：加入链顺序（刘备→朱灵→路昭→关羽→张飞，重复入队幂等；**Party≤4 为现 WIP 口径，张飞溢出 Reserve——Q-08 7/5 队列未决前不改容量**）+ 宫殿站位（含 before 文案必填、站位/触发格可走）+ 宫门关羽（门旁站位、触发格可走）。
  - **红 bar**：掏空 `AddGeneral` 的 HasGeneral 幂等门 → `[FAIL] CL-03 加入链顺序`（24P/1F）→ 还原 25P/0F。
- **CL-02 首战=紀靈脚本战**（口径：第一章第一战=紀靈【O】，非随机遇敌）：
  - `world1.json`：新增一次性脚本战触发器 `battleJiLing` @**(19,18)**（桥南岸——全图唯一渡口（桥 b@col19 rows16-17）后必经格，FinishStep 顺序 出口→触发器→遇敌 保证同格脚本战先于随机遇敌）；编成=紀靈单体、CanFlee=false（Q-04 编成/可逃/掉落未取证前口径）；战胜奖励沿用 TriggerReward（无给金/给物）。
  - `SelfTest.cs` 增 2 断言：① 数据断言（触发格 (19,18) 可走、敵将=紀靈单体、旗标一次性由 HasFlag 门控）；② 接线+胜负链（BattleInfo→BattleSpec 敌将/名字/不可逃校验 + fixture 强度刘备打通至胜利——**夹具属性非数值原创，Q-04 正本回填后复跑**）。
  - **红 bar**（必做项）：脚本战敌将暂换 shanZhai → 两断言齐 FAIL（25P/2F）→ 还原 27P/0F。
- **门禁复跑**：build 0/0 · import 0 · `-- --selftest` **PASS=27 FAIL=0** · doc gate DOC_GATE_OK。批次 B 链：序章→宫殿（对话）朱灵路昭→出宫关羽→出城桥头张飞→首战紀靈，数据层全链闭环。
- **工程坑**：改 C# 未 build 直接 selftest=读旧 DLL 假绿（本批两次踩到，已入 2026-12-01 CL-23 条目，复犯一次）。
- **待确认**：Q-02（关羽精确站位/触发方式）、Q-03（张飞同上）、Q-04（紀靈编成/可逃/掉落）、Q-08（Party 7/5 队列，当前容量 4）、Q-12（宫殿第一帧）。


