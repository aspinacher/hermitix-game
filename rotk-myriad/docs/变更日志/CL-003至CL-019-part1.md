# 变更日志档案 · CL-003至CL-019-part1（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-01 · 批次 C：CL-10 战斗命令补全：总攻/防御/敌情报（+退逃大将限定）【P1】

- **背景**：CL-10 卡——M5 战斗命令全集：たたかう（已有）/そうこうげき（总攻，大将限定，一方全灭才停，B 可中断重选）/たいきゃく（退逃，大将限定）/ぶしょう（敌情报）/ぼうぎょ（防御，非大将限定=全员可用）/さくりゃく。旧指令窗=攻击/策略/道具/阵形/退逃，缺总攻/防御/敌情报，且退逃未限大将。
- **变更点**：
  - `scripts/Core/Battle.cs`：① `IsLeader`（大将=战斗名册首位，与 CL-06 队首=大将同口径；首位阵亡不替补=E 不发明）；② `ChooseAllOut/AllOutHit/InterruptAllOut/AllOut`——总攻=引擎连击态 `_allOut`：Continue 玩家分支自动攻击首敌（不给人指令窗），CheckEnd 收束至一方全灭；中断仅清态+播报，下一位照常进指令窗（回合不消耗）；③ `ChooseDefend`+Battler `Defending` 标志——防御姿态受击减半（E 半减值，M5 无数值记载），下次行动时 Continue 玩家分支清除；④ `EnemyInfoAt` 只读快照（Name/HP/攻/防/速），不推进相位不产日志；⑤ `ChooseFlee` 补大将限定门（M5：たいきゃく 大将限定；UI 主防=菜单不显示，引擎安全网拒答+消耗回合，E）；⑥ `ChooseAttack` 重构出 `DoAttack` 单体伤害应用点（总攻连击复用）；EnemyAct 接入防御减半。
  - `scripts/Scenes/BattleScene.cs`：指令窗重建为条件化选项表（大将限定项对非大将隐藏）——攻击/总攻/防御/敌情报/策略/阵形/道具/退逃（功能分组，UI 精确序无取证=E）；新增 `ShowEnemyInfo`（复用消息窗逐行渲染存活敌状态，数据源=EnemyInfoAt；原作用法窗样式待界面取证，interim 消息窗实现）；`_Process` 总攻中断轮询——**Input.JustPressed 为共享沿状态**，与消息窗同帧轮询存在读取顺序竞争，改用 `Input.Down` 原始轮询+场景自有边沿跟踪（`_bWasDown`）确保中断必达。
  - `scripts/Core/Input.cs`：`Down(GAct)` private→public（纯增量只读轮询，供自有边沿跟踪用；无行为变化）。
  - `data/text/zh_cn.json`：+10 键 `battle.cmdAllOut/cmdDefend/cmdInfo/leaderOnly/allOutStart/allOutStop/defendSet/infoTitle/infoRow/noEnemyInfo`；键数 147→**157**。
  - `scripts/Core/SelfTest.cs`：+4 条 CL-10 断言——A 总攻连击链（大将开启→连击至敌全灭且我方存活；中断后下一位=关羽进指令窗且回合未消耗）；B 大将限定（IsLeader=名册首位、非大将总攻/退逃均拒答、大将退逃正常走链）；C 防御减伤（同 seed 双实例对照：第 1 击随机序列一致、第 2 击恰为 max(1,基数/2) 整数口径；ChooseDefend 置位+播报+消耗回合+下次行动清除）；D 敌情报只读（快照值/阵亡 null/越界 null/无日志/相位不变/后续指令照常）。
- **红 bar ×2**：① 掏空总攻连击态（Continue 玩家分支 `_allOut` 判 false）→ `[FAIL] CL-10 总攻连击链`（43P/1F）→ 还原；② 掏空防御减半（EnemyAct 分支 false）→ `[FAIL] CL-10 ぼうぎょ 防御减伤`（43P/1F）→ 还原 **44P/0F**。
- **工程坑（新，重要）**：**data/text/*.json 严禁 `//` 注释行**——文本表加载器未开 CommentHandling，注释行直接致整表加载失败（`[T2] 文本表加载失败`），随后 T2 全量返回占位、连带 11 条文本类断言雪崩（CL-07/09 引擎断言因日志文案比对亦挂）。仅 data/formations.json 等 data 侧加载器开了 ReadCommentHandling.Skip。data/text 的登记注释一律写入变更日志/JSON 不留行。
- **门禁**：build 0/0 · import 0（`--headless --editor --quit`）· `-- --selftest` **44P/0F** · doc gate **DOC_GATE_OK（157 键、零孤儿、D6 通过）**。
- **未落/待确认**：总攻中断的 UI 表现（连击动画节奏）与「大将阵亡后总攻/退逃是否对替补开放」无取证（现口径不开放=E）；ぼうぎょ 减半值为 E；敌情报窗版式（FC 原作用法窗）待界面取证，现为 interim 消息窗；UI 命令序为功能分组 E 值。

## 2026-12-01 · 批次 C：CL-09 阵型清单对齐说明书 10 阵 + 对阵效果【P1】

- **背景**：CL-09 卡——阵型系统全空（无数据/无引擎效果/无 UI），说明书 M8 载十阵（散開/鶴翼/衝方/白馬/魚鱗/鋒矢/一文字/背水/静寂/八卦）及对阵大有利、静寂互失、背水攻防变化等效果。
- **口径（M8 取证十阵全表）**：散開0/鶴翼8/衝方12/白馬8/魚鱗8/鋒矢16/一文字16/背水24/静寂32/八卦48（SP=布阵消耗，M8 实证）；**白馬 vs 衝方大有利**（倍率 E 2.0，方向性=仅 StrongVs 方获优）；**静寂静寂特性互失**（仅敌静寂且我非静寂时封锁策略）；**背水**=攻2倍+防半减+会心易出(+0.10 E)+需邻近水源+不可退却；**魚鱗/鋒矢两翼攻击变化**（翼位=同侧名册首/末，倍率 E 1.5）；无 M8 记载族（散開/鶴翼/衝方/一文字/八卦效果、静寂特性本体）= E 中性占位，Q-09 回验。
- **变更点**：
  - `data/formations.json`（新建）：10 阵，字段 id/name/nameJp/sp/atk/def/spd/crit/wings/silence/needsWater/cannotFlee/strongVs/strongMul/desc；nameJp+sp 为 M8 取证值；E 倍率逐条 JSON 注释标注（Q-09）。
  - `scripts/Core/Data.cs`：`FormationDef` + `GetFormation` + `ValidateFormations`（id/nameJp 必填、sp≥0、倍率非正拦、crit 0~1、wings≥0、strongMul>0、**strongVs 死链拦**）；BattleInfo 增 `Terrain`/`EnemyFormation` 语境字段。
  - `scripts/Core/GameState.cs`：`FormationId`（空=散開，**不入存档**=E 模型，每战重摆）+ `CurrentFormation`/`CanUseFormation`（背水水源门）+ NewGame 复位。
  - `scripts/Core/Battle.cs`：阵型效果区——`AtkMul`（本阵 atk × 两翼翼位 × 大有利）/`DefMul`/`SpdMul`/`CritBonus`/`TacticsBlocked`（静寂互失）/`FleeBlocked`（背水）；ChooseAttack/ChooseTactic 两分支/EnemyAct 均改走 AtkPower/DefValue/CritBonus；NewRound 排序改 `Spd × SpdMul`；`RollDamage` 增 critBonus 参数（会心率 0.08+阵型增量）；ChooseFlee 增 FleeBlocked 门（`battle.fleeBlocked`）；ChooseTactic 增 TacticsBlocked 门（`battle.silenced`，扣费前）。
  - `scripts/Scenes/BattleScene.cs`：指令窗第 5 项「阵形」→ `ShowFormationMenu()`（M8 表序、◆ 当前标记、散開清空=撤回、背水水源门 `Terrain.IndexOf('~')`、SP 由 cur.Mp 垫付）。
  - `scripts/Scenes/MapScene.cs`：TryEncounter 与脚本战触发器传 `Terrain`（当前地图格字符；CL-08 落完整地形表后细化）。
  - `data/text/zh_cn.json`：+7 文案键 `battle.formation/formationCost/formationSet/formationClear/noWater/fleeBlocked/silenced`；键数 140→**147**。
  - `scripts/Core/SelfTest.cs`：+3 条 CL-09 断言——A 清单硬比对（10 阵 id/nameJp/sp 三元组 + 背水全参数 atk2/def0.5/needsWater/cannotFlee/crit>0 + 白馬 strongVs=chongFang + 两翼族恰 2）；B 对阵矩阵与效果（无阵基线 1.0/白馬vs衝方 2.0/反向不优/静寂三态含互失/背水攻2防半+FleeBlocked/魚鱗翼位 1.5+中央 1.0）；C 背水约束与可撤（开局空、水源门、撤回清空、NewGame 复位、引擎 ChooseFlee 日志「不可退却」、静寂拦 ChooseTactic 且 Mp 不扣）。
- **红 bar**：篡改 M8 取证值（鶴翼 sp 8→9）→ `[FAIL] CL-09 阵型清单`（39P/1F）→ 还原 **40P/0F**。
- **断言编写坑（登记）**：推进战场相位用 `Phase != "Command"` 判失效——**Phase 默许值即 "Command"**（构造时未推进行动序），while 体不执行 → `_current` 为 null → ChooseTactic 静默 return。修正：以 `Current() == null && !Ended` 为推进条件（CL-07 相位教训同型第二例）。
- **门禁**：build 0/0 · import 0（`--headless --editor --quit`）· `-- --selftest` **40P/0F** · doc gate **DOC_GATE_OK（147 键、零孤儿、D6 通过）**。
- **未落数据（按纪律不发明）**：Q-09（对阵倍率/会心增量/两翼倍率=E 值，正本导入后回验）；敌军阵型分配（EnemyFormation 字段预留）；静寂特性本体效果无 M8 记载=E；散開=无阵（清空）落法为场景层口径。
- **待确认**：Q-09；布阵 UI 实机走查依赖截图回归门禁（长期阻塞，根因未定位）——当前仅有状态层+引擎层断言覆盖。

## 2026-12-01 · 批次 C：CL-07 策略清单对齐说明书 40 计【P1】

- **背景**：CL-07 卡——tactics.json 仅 3 计（火炼/烈火/火蒙，mp 制，target 四档），与说明书 M6 全清单冲突；卡边界=数据+菜单分组（SP 池消耗语义属 CL-20、特殊 20 计效果属 CL-21，均 P2 不在本卡）。
- **口径（M6 取证全表）**：火計×5（练火2/业火4/炎热6/大热6/火神8，地形效果受限）、水計×5（水途3/水星5/水雷6/洪水8/水龙10，需邻近水源）、落石計×5（落木4/流木4/落石6/投石8/激石10，需邻近岩山/丘）、回復計×5（赤心2/铜仙4/银仙6/完复8/金仙4，**全軍**——家族级标注读法，Q-19 复核）、特殊×20（策减8/策免16/击免12/解策8/暗杀16/疑心6/缚杀12/离间8/离反16/嘲马4/伪退8/血路8/心乱4/策返8/解阵16/陷穽12/烟遁8/招魂32/杀毒4/缩地8）。
- **变更点**：
  - `data/tactics.json`：3 条 → **40 条**（id/name/nameJp/school/sp/target/power/learnLevel/desc）。日文原词 nameJp 与 sp 为 M6 取证值；旧「火炼/烈火/火蒙」按说明书系更名迁移（火炼→练火计 huoLian→lianHuo；烈火→业火计；火蒙不在 M6 清单，由炎热/大热/火神顶替）。**E 占位标注**：power/learnLevel=N-01 挂起（原创占位曲线仅保可玩，正本 characters/兵法表导入后回验）；target 族口径=火/水/石 one、回復 all、特殊 one（族内逐条目标语义待 CL-21，Q-19）；JSON 注释逐条 E 标注（加载器 ReadCommentHandling.Skip 兼容）。
  - `scripts/Core/Data.cs`：`TacticDef` 迁秒新schema（Mp→Sp，增 School/NameJp/LearnLevel；Target 改 one|all 口径）；`ValidateTactics` 白名单段（school 五族/target one|all/sp>0/占位非负/id 唯一/日文原词必填）+ 两道数据门：武将习得死链、**回復/特殊族 CL-21 前不得被习得**（防未实现效果族经数据侧流入引擎；表内查找实现以便手工构造 Data 也可校验）。
  - `scripts/Core/Battle.cs`：`ChooseTactic` 消耗 mp→**sp（M6）**（interim 桥接：SP 值暂由武将个人 Mp 垫付，CL-20 落地 SP 池后仅切换扣费对象，已注释）；target 分支改 one|all（all=全体敌将；ally 旧档移除）。
  - `scripts/Scenes/BattleScene.cs`：兵法菜单改**按 school 分组显示 SP**（组序火→水→落石→回復→特殊=M6 清单序；组头行为标题行）；`SchoolLabel` 字面量键映射（防 doc gate 孤儿键）。
  - `scripts/Ui/UiStack.cs`：`ShowMenu`/`MenuWindow` 增 `skipRows`（组头行不可选、导航跳过、置灰）——FC 原作兵法菜单分组式样；无 skipRows 时行为不变。
  - `scripts/Core/GameState.cs` + `data/generals.json`：NewGame 初始兵法 huoLian→**lianHuo**（练火计）。
  - `data/text/zh_cn.json`：+5 键 `battle.school.fire/water/stone/heal/special`；键数 135→**140**。
  - `scripts/Core/SelfTest.cs`：+4 条 CL-07 断言——A M6 三元组硬比对（40 计 id/日文原词/SP 逐条 + 五族 5/5/5/5/20 + target 族口径）；B 白名单+占位+初始兵法迁移；C ValidateTactics 数据门（heal/special 习得拦截+死链+零误报，手工构造 Data）；D 引擎 SP 消耗链（练火扣 2 非旧 8、MP 不足拒用不扣费、单体伤害击倒）。
- **红 bar ×2**：① 篡改 M6 取证值（练火 sp 2→3）→ `[FAIL] CL-07 策略清单` 连带 3 FAIL（34P/3F）→ 还原；② Battle.cs 掏空 SP 口径（扣费改固定 8）→ `[FAIL] CL-07 兵法消耗走 SP 口径`（36P/1F）→ 还原 **37P/0F**。
- **断言编写坑（登记）**：两条断言先后误判——「策略不足」分支只播 mpLack 无计名（莫查计名）；敌军普攻日志 battle.hit 也含「点伤害」（判无伤害行应用「施展」）。教训：日志模式断言须先确认各分支实际文案。
- **门禁**：build 0/0 · import 0（`--headless --editor --quit`）· `-- --selftest` **37P/0F** · doc gate **DOC_GATE_OK（140 键、零孤儿、D6 通过）**。
- **待确认**：Q-09（威力与习得等级=N-01，正本导入后回验）；Q-19（新登记：回復族「全軍」家族级读法、特殊 20 计逐条 target/效果语义——CL-21 逐条取证）；中文正式名待 ROM 文本域导入（不发明）。

