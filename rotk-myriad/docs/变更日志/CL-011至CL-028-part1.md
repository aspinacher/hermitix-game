# 变更日志档案 · CL-011至CL-028-part1（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-01 · 素材管理重构：manifest 注册表 + Assets 模块，素材引用全量数据驱动【P1】

- **背景（用户指令）**：「请检查当前项目设计并重构素材管理方式：将游戏中使用的图片、音频、动画、字体等资源从代码中抽离，改为独立的资源清单或素材管理模块统一维护；替换所有硬编码的素材路径和名称引用。请确保原有游戏功能保持不变，并说明新增的素材管理方式、需要迁移的素材清单以及已更新的引用范围。」
- **勘查结论（改前）**：全部素材引用=**4 处 res:// 硬编码**（Data.cs `res://data`、Text.cs `res://data/text/zh_cn.json` 与 `res://fonts/cjk.ttf`×2）+**配方/色表硬编码**（QFace AccentCode 9 条+Build 配方、QMonster BodyCode 4 条、MapScene RoleColor/RoleTag switch、Palette NES 64 色 Raw）；`data/assets/characters.json`（6 条，且 liuBei 条把 `"//"` 注释键写在条目内部）与 `npc_roles.json`（5 条，depot 的 labelKey="shop.depot" 指向不存在键）**已存在但代码未接**；二进制素材仅 icon.svg（fonts/ 实为空目录，字体走系统回落）；无音频/动画资产。
- **三项说明（交付口径）**：
  1. **新增素材管理方式**：新建统一注册表 `data/assets/manifest.json`（assets[] 每项 key/type/path/optional；type 白名单 font|text|icon|image|audio|animation|data|characters|npc_roles|palette）+ 管理模块 `scripts/Core/Assets.cs`（key→res:// 路径解析、子清单加载、加载期校验 Errors、角色/NPC 外观/NES 色查表访问器）。访问器懒加载自足，静态初始化顺序无坑。
  2. **需迁移素材清单**：① 新登记 7 键（font.cjk/text.zh_cn/icon.app/data.root/characters/npc_roles/palette.nes）；② **NES 64 色表从 Palette.cs 搬入 data/assets/palette.json**；③ **characters.json 补全 6 条**（董卓/吕布/献帝/曹操/朱灵/路昭，配方与 QFace 硬编码逐值对齐：accentCode 0x16/0x12/0x27/0x1A/0x19/0x30）；④ npc_roles.json 补 formation 条目（编成所，bodyCode 33=0x21，labelKey 复用 formation.title）；⑤ 文案表 +`shop.depot`=「役所」（185 键）。
  3. **已更新引用范围**：Data.cs（数据根走 `Assets.Path("data.root")` + NPC 头像/Role 死链门禁）、Text.cs（FontService/T2.Init）、Palette.cs（Nes→Assets.Nes，Raw 表删除）、QFace.cs（AccentCode/Build 静态配方→characters.json 懒建缓存，渲染算法逐字不变）、QMonster.cs（BodyCode/id=="touMu"→清单 bodyCode/horns，未登记回落 0x16）、MapScene.cs（RoleColor/RoleTag→Assets.RoleBody/RoleLabel 后删除两个 switch）、Main.cs（_Ready 增 Assets.Load()）。
- **行为保持（回归口径）**：9 将主色码/配方像素、4 贼躯干色、七 role 衣色（含未知 role 回落 0x2D）与标签文案（宿屋/武器店/道具店/训练所/役所/编成所/空）、字体回落链（cjk.ttf 缺失→系统雅黑）、NES 全值域+越界抛错——全部与原硬编码版逐值一致（selftest 65 断言含既有 CL-28 形象断言不改为佐证）。
- **变更点（工程）**：
  - 新增 `data/assets/manifest.json`（注册表）/ `data/assets/palette.json`（64 色）/ `scripts/Core/Assets.cs`（约 300 行：manifest+characters+npc_roles+palette 四加载器、Validate 六类门禁、Path/Entry/Character/NpcRole/Nes/RoleBody/RoleLabel 七访问器）。
  - `data/assets/characters.json`：6→**13 条**（9 qface+4 qmonster）；`npc_roles.json`：5→**7 条**（+formation）。
  - `scripts/Core/SelfTest.cs`：+7 断言（58→**65P/0F**）——A 素材清单零违例；B 七 key 解析（未登记 key 抛错）；C 角色清单驱动 QFace（9 主色码+按头型分区判产+冕冠/怒眉像素+4 贼躯干色+双角标志）；D NPC 外观清单（七 role 衣色/标签逐项+未知回落）；E 调色板外置锚点（0x00/0x16/0x27/0x30 值+越界抛错）；F 字体回落链；G NPC 头像/Role 死链门禁（全地图+宫殿/world1 正抽样）。
  - `tools/doc_consistency_check.py`：D4 增补——npc_roles.json 的 labelKey 计入文本表引用集（labelKey 死链即 FAIL；动态引用不再误报孤儿）。
- **红 bar ×4**：① QFace 旁路清单（`Assets.Character("liuBei")` 固定错条目）→ `[FAIL] CL-24 角色清单驱动 QFace` + `[FAIL] CL-28 献帝形象`（63P/2F）→ 还原；② Assets.RoleBody 硬编码 0x2D → `[FAIL] CL-24 NPC 外观清单驱动地图`（64P/1F）→ 还原；③ manifest palette 路径改坏 → `[FAIL] 素材清单零违例` + 色表连环 5 FAIL（59P/6F，缺失显式抛错不静默）→ 还原，复跑 **65P/0F**；④ doc gate 红 bar：删 `shop.depot` 键 → `[FAIL] D4 引用未定义键：shop.depot`（DOC_GATE_FAILED）→ 还原复跑 DOC_GATE_OK（零孤儿）。
- **调试坑（重要）**：① **`"//"` 注释键写在条目对象内部是工程既有惯例**（characters/npc_roles/items 表同款）—— Assets 加载器首版按「整条对象含 // 即跳过」处理，把 liuBei 与 inn 两条静默丢弃（Db.Errors 与查表双 FAIL 才发现）；改为与 `Data.LoadList` 一致的「反序列化默认忽略 // 属性」，并靠空 id/role 校验维持严格性。② 自检断言两度坐标误判：band 头型实际是「上 2 行主色 '4' + 下 2 行 '3'」（判产坐标 g[6,20] 而非 g[5,20]）；scarf 的巾缘压发 g[9,20] 只对 scarf 成立（band/crown 角色该点是底色 '2'）——头型分区判产修正后才命中。③ 红 bar 3 揭示**色表缺失的失败形态**：palette.json 丢失时 Pal.Nes 抛 InvalidOperationException（旧版硬编码永不失败）——manifest 登记为 optional:false + 启动门禁即拦，属有意从严（NES 色表是全绘制硬约束，静默错色比启动失败更糟）。
- **门禁**：build 0 警告 0 错误 · import 码 0 · `-- --selftest` **PASS=65 FAIL=0** · doc gate **DOC_GATE_OK（185 键、零孤儿）**。
- **未落/待确认**：位图接入预留（characters path 字段/清单已备，Q 版仍全程序化自绘）；音频/动画素材（当前无资产，manifest type 已预留 image/audio/animation 白名单）；截图回归门禁仍阻塞（headless GL 挂起，CL-28 同因）——本批以 selftest 断言兜底，人工视觉核对待 GUI chain 通道。

## 2026-12-01 · 批次 C：CL-15 装备道具清单对齐：武器7/防具7/道具7 + 三槽 + 弓双段 + 坐骑【P1】

- **背景**：CL-15 卡（M10 装备道具清单对齐）——用户令其让位两批（CL-27/CL-28）后恢复。原 items.json 仅 6 条工程原创件（伤药/草药/铜剑/铁剑/布盔/皮甲），Equip 为武将 id→道具 id 单槽，无类别限定、无弓双段、无坐骑。
- **口径（M10 说明书）**：武器 7（短剣/稲妻の剣/銅の刀/青龍刀/**鉄の弓 2 回连续攻击**/木の槍/銅の斧，武将可装类别限定）/ 防具 7（布の服/革の鎧/銅の鎧/はちまき/銅の兜/木の盾/鱗の盾）/ 道具 7（赤心丹/招魂丹/守りの煙/会心丹/**白馬 素速↑**/**赤兎馬 移动 2 倍**/地図）；装备分武器/防具/坐骑三槽。
- **变更点**：
  - `scripts/Core/Data.cs`：`ItemDef` 扩字段（nameJp/kind/spd/move/double，type 增 mount）；`GeneralDef` 增 `WeaponKind`（sword|blade|bow|spear|axe）；新增 `ValidateItems()`——type 四类/kind 五类/effect 白名单（smoke|gill|map 未实现效果数据放行）/id 唯一/nameJp 必填/Double 仅 bow/mount 速移加成非空/武将类别合法域/触发器 giveItems 死链（顺手）。
  - `data/items.json`：全量重排为 **21 条 M10 清单**（旧 6 条工程原创件退役：伤药/草药/铜剑/铁剑/布盔/皮甲——新清单含同级替代，存档死键在反序列化过滤）；数值（武力/防御/回复/价格/坐骑加成）=E-原创值（说明书无数值记载，正本导入后回验，Q-07 待 dump 登记于木枪 desc）。
  - `data/generals.json`：五员 weaponKind（刘备 spear=Q-07 M 提示「最初重要武器=木の槍」推定、关羽 blade、张飞 spear、朱灵/路昭 sword）。
  - `scripts/Core/GameState.cs`：`EquipSet`（Weapon/Armor/Mount 三属性）+ `Equip` 字典换型；`EquipOf/EquipItem/EquipTo`（类别限定拒绝=※未装备语义、消耗品不得入槽、不在名册拒）；`MoveSpeedMul`（移动队坐骑最大倍率=赤兔 2.0）；`SaveDto.Equip` 改 `object?`（反序列化落 JsonElement）——`ParseEquip` 分流新格式{weapon|armor|mount}与**旧 v1 单槽 string 按 type 迁移**；Bag 顺手加存在性过滤；`NewGame` 初始行囊 huiYao→**chiXinDan×3**。
  - `scripts/Core/Battle.cs`：`BattleSpec.FromInfo` 读三槽（武器+武力/护甲+防御/坐骑+素速）；Battler 增 `DoubleHit`；`DoAttack` 拆单段 `HitOnce`+双段补击（第二段目标全灭收束）；`ChooseItem` 分流 heal/revive（半血还生，E）+ smoke/gill/map 未实现拒绝，**顺手修复既有缺陷：战斗中使用道具不扣行囊库存**（新账本字段 `_st`）。
  - `scripts/Scenes/MapScene.cs`：`Shop` 泛化（坐骑入武器店、武器类别限定拒绝、坐骑替换同型允许、坐骑不走 equipBetter）；`_Process` 步进耗时吃 `MoveSpeedMul`（相机随插值跟随无需另改）；`UseItemOnParty` 效果分流（revive 半血还生/未实现拒绝/均发生在生效判定后扣库存）。
  - `scripts/Scenes/BattleScene.cs`：revive 目标选择放行倒地者（`BeginTarget/TargetInput` allowDead、`DoTarget` 去 !t.Alive，引擎自有存活护栏兜底）。
  - `data/text/zh_cn.json`：+14 键（kind.mount/sword/blade/bow/spear/axe、field.kindMismatch/noReviveTarget/itemRevived/itemUnavail、battle.itemRevived/noReviveTarget/itemUnavail）；171→**184**。
  - `scripts/Core/SelfTest.cs`：+6 断言（52→**58P/0F**）——A M10 清单结构（7/7/5+2、nameJp、双段仅弓、坐骑参数、类别合法域）；B 类别限定（关羽拒铁弓※未装备/张飞木枪/刘备拒剑/消耗品不得入槽/不在名册）；C 弓双段（**指令数鉴别口径**：同 5 血靶双段 3 指令 vs 单段 5 指令 + 首段即倒不补段）；D 坐骑（白马+5 素速进战斗/赤兔 MoveSpeedMul=2.0 队中取最大）；E 道具使用（招魂丹半血还生离囊/未实现拒绝不离囊/赤心丹回血离囊）；F 存档兼容（旧 v1 单槽迁移 + 新格式 roundtrip）。
- **红 bar ×3**：① 拆 EquipTo 类别限定（`if (false && ...)`）→ `[FAIL] CL-15 类别限定`（57P/1F）→ 还原；② 拆弓双段第二段 → `[FAIL] CL-15 鉄の弓双段`（57P/1F）→ 还原；③ `MoveSpeedMul` 常返 1.0 → `[FAIL] CL-15 坐骑效果`（57P/1F）→ 还原复跑 **58P/0F**。
- **断言鉴别坑（第五例同型，登记）**：弓双段首版断言用「总段数=敌 HP=5」判双段——**单段 5 指令与双段 3 指令的总段数恰好都是 5，红 bar 拆除双段不 FAIL**（假绿）。改为**指令数鉴别**（双段 3 / 单段 5）并加非双段对照支后重放命中。教训同 CL-11：红 bar 不 FAIL=断言弱，先修鉴别力再重放。
- **调试坑（第四例同型系列）**：① `BattleSpec.Enemies` 只读（对象初始化器不可赋值）→ Add；② `EquipSet` 字段不被 System.Text.Json 序列化 → 改属性（存档 roundtrip 静默丢槽才发现）；③ SelfTest 中 `BattleSpec.FromInfo` 读 `Main.I.State` 全局态而非本地 new GameState——断言必须在全局态加将；④ `BattleEngine.Phase` 初值即 "Command" 但 `_current=null`，推进循环须判 `Current()==null`；⑤ doc gate D6 抓 revive 文案占位符 {0} 与两实参不符（"服下{1}"补上）。
- **顺手修复的既有缺陷**：战斗中使用道具不扣行囊库存（CL-U1 商店扣币同型的「道具不消失」问题）。
- **门禁**：build 0/0 · import 码 0 · `-- --selftest` **PASS=58 FAIL=0** · doc gate **DOC_GATE_OK（184 键、零孤儿）**。
- **未落/待确认**：Q-07（刘备初装=木の槍？待 initial-state dump）；会心丹/守护烟/地图效果与 UI（P2，CL-21 前使用即拒）；そうび/すてる 行囊子菜单（CL-15 效果条已备，UI 仍 P2）；CL-15 效果档（威力数值回验）随正本导入。

