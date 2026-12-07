# 变更日志档案 · CL-099至CL-170-part1（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-07 · CL-170 关羽事件机制探明 + 市区采集阻断定位【P0】

- **event-probe 场景**（tools/mesen_capture --scene event-probe）：boot+spam → 关出生框 → 南行至事件框出现 → 慢按 A（每 400 帧）×24，逐步打印 box/文本哈希/OAM。
- **机制实证**：① 出生对话关闭后南行全程 box=False（步行不触发对话）；② city-walk 的 s13 框 = **踏步触发**（每次 Down 尝试进城门格 → 事件框开 → 自动关）；③ 疑点：A 连打未完成关羽入队（是否框应答方式未明）。
- **数据覆盖比对**：orig_city 旧链 walk 集只到 scrollY 208；Mesen 新链到 **336**（更南 = 城门内瓮城），但两链都未入市区主体——关羽入队事件是硬门槛。
- **下一轮第一动作**：走至关羽 NPC 旁（OAM 可见其 2×2 sprite）→ 按 A 对话 → 慢按翻页至是否框 → 定向键+A 应答 → 入队后城门开放 → 续行抓市区（店铺/役所/宿屋）。

## 2026-12-07 · CL-169 城市采集链推进：出宫/城门段 Mesen 真值到手，关羽入队事件阻断自动步行【P0】

- **Mesen city-walk 场景落地**（tools/mesen_capture --scene city-walk）：boot+spam → 出生对话框关闭检测（0x7D 占位）→ 向南步行 70 步，NT 签名变化即 dump。已得 18 帧：宫殿南出廊道（s0-s7，scroll 240→448）→ 徐州北门瓮城（s8-s17，scroll 272→336）。
- **真值参考资产**：`.workbuddy/tools/out/mesen_reference/` 增补 palace_exit_true.png / gate_approach_true.png / city_gate_true.png（Mesen 捕获态渲染，含双白墙/兵马俑/红毯廊道）。
- **已知阻断（诚实登记）**：s13 起玩家被**关羽入队事件**循环卡住——对话框关闭后事件因玩家仍在触发格上立即重开（"关羽"抬头+白光标），A 连打无法脱出，步行全被吃掉，scroll 冻结在 336。市区主体（店铺/役所）尚待取。
- **下一步**：事件脱出三策——① 绕开触发格（先左右移再南下）；② 补 B/方向键应答是否框；③ orig_city NT 几何 + Mesen 真值调色板重渲校色。

## 2026-12-07 · CL-168 对话框按 Mesen 原版真值重造（黑底白框全宽）+ Mesen 采集链全线打通【P0】

- **Mesen 输入链打通（成熟模拟器路线落地）**：tools/mesen_capture 完成三处修复——① MemoryType 枚举序号修正（NesWorkRam=47/NametableRam=49/SpriteRam=51/PaletteRam=53/ChrRam=54，此前错位 4-5 位读的全是错内存区）；② 启动链补 A 连打（序章 17 页需连打，每 55 帧一次，cl35 同参）；③ 实测时序：标题约 f400 才就绪，START 需在其后按。capture palace-spawn 全通：16 sprite/OAM 网格与此前分析一致， palacespawn 态 PPU/显存直读成功。
- **Mesen 真值墙色结论（纠正此前错误分析）**：Mesen 属性表实测宫殿 cols0-1/28-29 全部为 **g3 白紫色组**（$0F/$20/$23/$13）——用户提供的参考图（白底紫砖）正确；此前依据自研 nesemu dump 得出的「左墙棕褐 g0」结论错误，已按用户参考废弃并删除基于该结论的生成器/门禁。
- **对话框重造（用户报障「风格不统一/字体位置偏移」）**：Mesen 捕获实测原版对话框 = **黑底 + 白细边 + 白字、全宽（x19-254/y147-220，占屏 89%×30.8%)、文字左上锚定**；复刻改为同口径：rules.json ui.msgDefault 288/864/277 → **107/1328/278**、msgPadX 40→24、msgFontSize 40→48、msgLinePitch 64→76；MsgBox._Draw 改黑底白框 + 顶部锚定（MsgTopPad=18）；战斗消息框 battle.layout.msgX/Y/W/H 同步为 107/551/1328/278。
- **真值参考资产**：`.workbuddy/tools/out/mesen_reference/palace_spawn_true.png`（Mesen 捕获状态渲染的原版 spawn 屏，含对话框与双墙白紫）。
- **门禁**：build 0/0 · selftest 99P/0F · 单次实拍确认黑底白框全宽对话框 + 白字左上 + 双墙白紫。


## 2026-12-07 · CL-167 宫殿角色位 ROM OAM 修正 + 右墙角宽统一 + 墙色回退用户参考【P0】

- **用户报障**：宫殿角色位置不正确、右侧墙窄、右上/右下墙角宽度不一致、左边异色；并明确「墙色以我提供的参考为准」「你的分析代码有错，不以错误结论为基准」「右上和右下宽度不一致直接对比可知」「错误不应成为对比基准」。
- **角色位（ROM OAM 实测脚踩行，各南移 1 行）**：献帝 (14,10)→(14,11)、曹操 (16,10)→(16,11)、玩家 spawn (14,12)→(14,13)、朱灵 (18,14)→(18,15)、路昭 (18,16)→(18,17)；献帝对话 trigger 移至 spawn 正北一格 (14,12)——出生后自然北一步即触发（与 ROM spawn 即对话框同构）。
- **右墙角宽统一（用户实测原版同宽）**：rows 2-57 的 col29 全部为「墉」（90/g3），右墙恒 2 格，与右下角一致；romref 快照 col29 rows2-29 同步修正并在 source 登记（旧快照 0A 系捕获态伪迹，用户参考优先）。
- **墙色回退用户参考**：fcTile_80/81/82/90/91/92_g0 恢复白紫色组（#ECEEEC/#B062EC/#5C1EE4），与用户 Nestopia 参考一致——此前一轮依据属性表分析得出的「左墙棕褐 g0」结论错误，已按用户参考废弃。
- **删除自研错误实现**：tools/rom_fidelity_check.py、tools/extract_rom_tiles.py（基于被否定分析的生成器/门禁）删除；.tmp 本会话诊断脚本清理 453 项。
- **改用成熟模拟器路线**：tools/mesen_capture/（Mesen2 MesenCore.dll 无头采集器）已入库——InitDll/InitializeEmu/LoadRom/帧回调/GetMemoryValues 直读 NT/CHR/pal/OAM/WRAM 全通；输入链按源码定位（keyManager 需窗口句柄、SetNesConfig 注入 Port1.Type=NesController+键位已回读验证、IsInputEnabled 门），剩轮询接线待验证。
- **门禁**：build 0/0 · selftest **99P/0F**（含 CL-167 御前对话链新断言）· 单次实拍确认双墙白紫/右墙 2 格/角色踏御座。


## 2026-12-06 · CL-125 测试基建根治：shotgate 单次批量（21 视点 1 次启动）+撤销错误 ROM 背景【P0】

- **用户批评根因**：shotgate.py 原逐视点 `subprocess.run(godot --shot=)`，21 视点=21 次启动、每次从 title 重走——用户多次明确禁止。
- **修复**：① 游戏侧 `--shots=name:map:x,y;...` 批量入口，ShotBatch 复用 ShotFlowInner 全分支（title/record*/introseq*/地图），batch=true 各视点完成不退出；② shotgate.py capture 改单进程批量；③ timeout 120→300s。
- **实测**：单次批量运行拿到 21/21 视点（SHOTBATCH_OK×21），**零重启**。
- **撤销错误背景**：此前存入 assets/maps/xuzhou_palace_rom.png 的 1409×881 图=游戏视口尺寸（非 ROM 渲染），来源不明的错误素材——已撤销 MapScene 背景分支+Assets.RomPalace+逐格 tile 跳过，恢复 ROM tile 逐格渲染。
- **宫殿网格错乱发现（待决，不盲改）**：ROM NT=30 行（1:1），当前 palace.json=58 行；selftest 契约按 1:1 坐标（御座 rows6-9/毯 rows12-15），当前 58 行与之冲突。楼梯 ROM 陛@(8,7-13) vs 当前@(8,5-11)。整体重建牵涉 NPC/出口/旗标落点，**按止损规则暂停，待方向确认**。
- **门禁**：build 0/0 · selftest **89P/0F**。
## 2026-12-06 · CL-124 异常素材清理：3 角色换 ROM 真容+452 孤儿素材归档【P0】

**执行背景**：用户指出张飞/敌军素材问题 60 轮未修+反复无效验证。本批停止盘点，直接替换。

### ROM 真容替换（静夜直提，未启动游戏）

| 角色 | 原状 | 替换源 | 说明 |
|---|---|---|---|
|---|---|---|---|
|---|---|---|
| 张飞 | AI 768×768 | intro/zhangFeiBattle.png 右下白框 88×88 | FC 序章张飞真容（赭石虬髯） |
| 袁术 | AI 768×768 | intro/dongZhuoLuBu.png 右下白框 88×88 | 该文件名误导，实为**曹操+袁术**插图 |
| 曹操 | AI 768×768 | 同图左上白框 88×88 | 同上 |

- 12 行走帧（down/up/left/right×0/1/2）+ face 全部覆盖；ROM 无行走帧→静态真容直用（原 FC 仅绘队长，队员无行走帧=本就如此）。

### 孤儿素材归档（452→.workbuddy/asset-trash/2026-12-06，可回滚）

- 引用扫描口径：data/*.json + scripts/*.cs 的 assets/ 路径字面量；452 个无引用文件（parts/ 116、tiles 74、characters 255、weapons 5、backDeco/beard/face/hair/headwear/lower/shoulder/upper 各 1）全部移入归档区，未硬删。

### 仍未换的 14 个敌军 AI 素材（诚实登记）

dongZhuo/luBu/jiLing/yuanYin/lvFeng/chenLan/leJiu/leiBo/zhangXun/cheZhou/shanZei/shuiZei/touMu/huangJinZei/chenDeng——**ROM 静态 PRG 无其形象**（战斗 CHR 运行时按屏上传），需启动游戏捕获（用户已授权过一次性捕获）。若继续静态方案只能保持 AI 占位。

**门禁**：build 0/0 · selftest 89P/0F · doc gate OK（shotgate 视点未涉及 3 角色 = 免 ref）。
## 2026-12-06 · CL-123 成长曲线审计：公式健康无缺陷（初始 HP 疑云解除）【P1】

- **公式实证**：MaxHp = 16 + Lv×10 + 力×3 / MaxMp = 4 + Lv×2 + 智×2（Lv30 刘备 352/92、关羽 364/76）——曲线单调无奇点。
- **初始 HP 疑云解除**：generals.json 的 hp 字段仅存档占位——AddGeneral 走 FullRestore()=开局满血（46→62 是 Lv1 MaxHp 与字段差，非 bug）。
- **个体成长判定**：六将共用 Rules.growth 参数（无个体成长差）——**判定为复刻可信**（FC 原作成长=固定公式同型），不引入原创分化。
- **战斗属性成长**：力=基础+Lv（每级 +1）/防速智=基础+Lv/2——武斗倾向符合三国 SRPG 直觉。
- **结论**：成长体系无需改动，审计通过登记。
- **门禁**：build 0/0 · selftest 89P/0F · doc gate OK。
## 2026-12-06 · CL-122 CL-63 武将习得/属性差异化（E 配置）+断言【P1】

- **习得表差异化**（按角色定位）：刘备 6（主公军师）/陈登 3（谋将：练火+赤心+策减）/关羽 1（疑心）/张飞 1（心乱）/朱灵路昭 0（兵刃将）——破除「全员同表」的均质感。
- **朱灵路昭属性分化**：朱灵力 12/速 8/智 5（沉稳力雄）vs 路昭力 10/速 11/智 7（轻捷多谋）——原完全同型。
- **selftest +1 断言**（习得分层+属性分化+死链全验）→ **89P/0F**。
- **门禁**：build 0/0 · selftest **89P/0F** · doc gate OK · shotgate **21/21 PASS**。
## 2026-12-06 · CL-121 CL-21 续批 C 组完成：效果门 40 计全覆盖（25 实装+15 默认径）【P0】

- **数据层**（E 假设）：xueLu/yanDun=escape 必定脱逃 / weiTui=counter 3 合反击 / ceFan=reflect 1 合策返 / jieCe=cleanse 清全场状态 / jieZhen=breakForm 清敌阵 / shaDu/suoDi=poisonImmune/dungeonExit 野外部。
- **引擎层**：`Battler.Counter/Reflect` 字段 + escape 走 ChooseFlee 同径（Ended+Result.Fled）+ cleanse 全场清零 + breakForm 清 EnemyFormation + 野外部占位拒绝。
- **踩坑（自纠）**：① escape 初版引用不存在的 Outcome 属性 → 改 Ended/Phase/Result.Fled（与 ChooseFlee 成功径一致）；② FleeBlocked 文案 fleeLocked 缺键 → 补。
- **selftest +1 断言**（escape 必定 Fled+cleanse 清状态+breakForm 清阵）→ **88P/0F**；刘备习得表 +解策计（6 计）。
- **CL-21 效果门总账**：**40/40 计效果层全覆盖**（heal 5 实装 + special 20 中 17 实装 + 3 走默认伤害径；另 15 火/水/石=既有伤害径）——说明书 M6 效果体系闭环。
- **门禁**：build 0/0 · selftest **88P/0F** · doc gate OK · shotgate **21/21 PASS**。
## 2026-12-06 · CL-120 CL-21 续批 B 组：控场 4 计落地（束缚跳过+回合末递减引擎）【P0】

- **数据层**（E 假设）：liJian=charm 5 合（離間=混乱强化）/fuSha=bind 2 合 / xianJing=trap 全体 1 合 / liFan=defect（倒戈简化为半血+束缚 1 合）。
- **引擎层**：`Battler.Bound` 字段 + **Continue 循环束缚跳过**（被缚单位不行动直接过）+ **NewRound 合末全状态递减**（混乱/束缚/免疫/攻降/速降各 -1 合）——CL-21 状态生命周期闭环。
- **文案 +5**（boundSkip/charm/bind/trap/defect）。
- **selftest +1 断言**（bind≥2/trap 全体/charm≥5）→ **87P/0F**；刘备习得表 +縛殺（5 计）。
- **门禁**：build 0/0 · selftest **87P/0F** · doc gate OK · shotgate **21/21 PASS**。
## 2026-12-06 · CL-119 CL-21 续批 A 组：special 族 8 计效果落地（kill/confuse/免疫/降攻/复活）【P0】

- **数据层**：special 族 8 计填 effect+duration（E 假设）：anSha=kill 即死 / yiXin+confuse 3 合 / xinLuan=confuse 5 合 / chaoMa=spdDown 3 / ceJian=atkDown 3 / jiMian=physImmune 3 / ceMian=magicImmune 3 / zhaoHun=reviveAlly 半血复活。
- **引擎层**：`Battler` 加 5 状态字段（Confused/AtkDown/SpdDown/PhysImmune/MagicImmune）+ `Battle.ResolveSpecial` 分发（单体战 kill=E-04 无效、满血钳制、倒地者半血）。
- **习得门全拆**：CL-21 效果门（heal+special）分批落地后门②整体移除；刘备习得表扩为 4 计（练火/赤心/疑心/暗杀）。
- **selftest +1 断言**（kill 多敌即死+confuse 状态+reviveAlly 半血）→ **86P/0F**；CL-07 数据门断言更新（heal/special 均放行）。
- **踩坑**：CS8602 空引用警告 7 处（_current! 修正）——0 警告纪律保持。
- **门禁**：build 0/0 · selftest **86P/0F** · doc gate OK · shotgate **21/21 PASS**。
