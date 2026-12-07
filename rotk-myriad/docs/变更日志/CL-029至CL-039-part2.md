# 变更日志档案 · CL-029至CL-039-part2（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-01 · CL-31：-1 落点语义正向实证 + 截图回归门禁解阻塞记录【P1】

- **背景**：CL-30 落地 `ExitDef.toX/toY=-1` 语义（落目标图 spawn）只有加载期负向校验（-1 无 spawn=拦），无运行时正向实证；且历次交接均记「截图回归门禁仍阻塞（headless GL 挂起）」。
- **-1 正向实证**：落点解析从 `Main.EnterMap` 内联逻辑提取为 `MapDef.ResolveLanding(x,y)` 纯函数（显式优先/-1→spawn/无 spawn 兜底 (0,0)/越界钳入——行为逐值不变，EnterMap 改调唯一实现）；selftest 增 CL-31 断言块（-1,-1→spawn / 单边 -1→spawn / 99,99 钳入 / 显式透传 / 无 spawn→(0,0)）；红 bar×1（删 -1 分支）双断言命中 FAIL 后还原，复跑 74P/0F。
- **截图通道解阻塞（根因坐实）**：`SaveShot` 取视口纹理，`DisplayServer.GetName()=="headless"` 时跳过——此前探针全走 console headless 版故「无效挂起」；正解=**GUI 版引擎**（`Godot_v4.7.2-stable_mono_win64.exe`）+ `--shot=<png>[,<mapId>[,<x>,<y>]]`，直接落盘。mapId：title/record/introseq/battle/任意地图 id/chain 十帧全链；`--shot` 为用户参数须在 `--` 后。
- **截图回归（CL-29/30 后状态，GUI 版捕获）**：title（logo+笔触+版本行）/record（记录码网格+菜单）/introseq（消息窗）/chain 十帧（标题→登记→槽位→码 0146→START→菜单→开始→速度→序章→宫殿）/管理菜单/战斗胜利帧全部渲染正常（UI 家具与文案链完好）；**battle 探针增加第 4 参 x=确认次数**（诊断结论：指令提交后引擎同步结算，默认 14 连确认足以自然打完回图——既有 harness 时序特性，非渲染回归；战斗中帧需 x≤2）。
- **已知视觉态（非缺陷，CL-29 中间态；已消隐，以 CL-32 条目为准）**：50 张贴图（22 角色/17 瓦片/7 NPC/3 序章插图/1 笔触）全部未落盘 → 地图/立绘/头像为空（MapScene 无占位绘制，呈默认清屏灰；UI 家具层不受影响）；按 `docs/素材需求清单.md` 落盘即消隐，零代码改动。
- **门禁**：build 0/0 · import 码 0 · selftest **74P/0F** · doc gate **DOC_GATE_OK（185 键）**。
- **交付**：`MapDef.ResolveLanding`；`scripts/Core/SelfTest.cs`（+CL-31 块）；`scripts/Main.cs`（battle 探针参数化）；本文档；`docs/地图与规则配置说明.md` §6 接口清单同步。
- **未落**：贴图资产交付（50 张，UI 层已验证兜底正常）；CL-08 地形语义表；GUI chain 人工终审待用户在真机 GUI 通道复核。

## 2026-12-01 · CL-30 地图与规则配置化：地图数据全配置驱动 + 规则值外置 rules.json【P1】

- **背景（用户指令）**：「将游戏地图相关逻辑改为配置化驱动：梳理当前地图中可变的尺寸、地形与障碍物、出生点、NPC/怪物刷新点、传送点、事件触发区域等数据，抽象为清晰的配置文件或数据结构；实现统一加载、解析与校验流程，并让地图初始化和运行时逻辑从配置读取。请保持现有玩法行为不变，说明需要修改的文件、配置字段含义及新增或调整的接口，并补充必要的边界校验和错误提示。」+ 扩围：「其他的我没有提到的也应该配置化」。
- **勘查结论（改前）**：地图可变数据**本已在配置**（w/h/tiles/npcs/exits/triggers/encounters + chapters.json 章节点），但 ① 通行阻断集 `~T^#HWBRC` 硬编码在 `MapScene.Blocked()`；② 无出生点结构（坐标散落 NewGame 兜底 11,12 / HandleDefeat 兜底 2,2 字面量）；③ 触发区域仅单格；④ 出口落点无校验；⑤ 规则值满天飞：宿屋 10/训练 100、MoveTime 0.15、打字 42cps、页停顿 1.1s、logo 1.2/push 0.8、▶16/60、队伍 7/5、败走 /2、还生 /2、防御 /2、成长系数、开局三件套（金 100/赤心丹 3/练火计）、视口 1440×900。
- **变更点（工程）**：
  - `data/assets/tiles.json`：17 瓦片逐条加 `blocked`（与旧硬编码集逐字符对齐）→ `Assets.TileBlocked`（**未登记字符=阻断**）/ `MapScene.Blocked(map,x,y)` 静态纯函数（校验与运行同一语义）。
  - `data/maps/*.json`：三图加 `spawn`（palace 11,13 / xuzhou 8,8 / world1 7,8=各自自然入图落点）；**存量缺陷修正**：world1→xuzhou 出口旧落点 (12,13)='H' 阻断格（入城即卡墙）→ 改城门 (12,14)——新校验拦获并修复，见「红 bar」④。
  - `MapDef.Spawn`（出生点）/ `TriggerDef.W,H`（触发区域，缺省 1×1=行为不变）/ `ExitDef.toX,toY=-1`（落目标图 spawn）/ `Main.EnterMap` 按此解析。
  - `Data.Validate` 增 9 类边界校验：图 id 重复/瓦片字符全覆盖/出生点界内+可走/传送落点界内+可走+-1 须有 spawn/触发区域界内/触发器敌将+入队+离队死链/遇敌率 0-100+地形字符+敌将死链/章节起始界内+可走（`ValidateLanding` 出口与 warp 复用；死链查表改表内查找=手工构造实例亦可校验）。
  - **新建** `data/rules.json` + `scripts/Core/Rules.cs`（11 分区 30+ 访问器，懒加载+缺省兜底+合法域校验）：viewport/map.moveTime/text（cps/pageHold/speedScale）/title/cursor/shop/party/defeat/revive/battle/**growth（成长系数）**/newGame；manifest +`rules` 键（type 白名单同步）。
  - 消费方改配置读（行为值逐值不变）：MapScene（MoveTime/宿屋/训练/还生/视口）、UiStack（打字）、IntroSequence（打字/页停顿/视口）、TitleScene（logo/push 周期+居中）、RecordCodeScene（▶闪烁/速度档）、BattleScene（视口）、Battle（还生/防御除数/属性公式）、GameState（上限委托/NewGame 全规则驱动/成长系数）、Main（败走除数+兜底图 spawn）。
- **自检（69→73P/0F）**：+4 断言——CL-30 瓦片通行（blocked 集+未登记阻断+实例走查）；CL-30 出生点（三图 spawn 界内可走+出口落点全可走+存量修正实证）；CL-30 边界校验（构造坏图 15 项逐一 FAIL + 合法图放行：spawn 越界/阻断格、出口越界/阻断格/-1 无 spawn、触发区越界、敌将/入队死链、遇敌率/字符/敌将、图 id 重复、章节起点阻断格）；CL-30 规则表外置（30+ 值与搬家前字面量逐一相符+Rules.Errors 零）；「开局按原作实证」补金 100/赤心丹 3/练火剂断言；CL-01 张飞链路断言阻断字符硬编码改走 `MapScene.Blocked`（消除第二事实源）。
- **红 bar ×4**（一次命中均还原复跑 73P/0F）：① tiles.json P 汉白玉 blocked 改 true → `[FAIL] CL-30 瓦片通行配置化`（69P/1F）；② palace spawn 改 (99,99) → `[FAIL] 数据加载零违例` + `[FAIL] CL-30 出生点`（70P/2F）；③ palace spawn 改 (0,0)='W' → 同上双 FAIL（70P/2F，出生点可走校验实证）；④ rules.json innPrice 10→999 → `[FAIL] CL-30 规则表外置`（72P/1F）。
- **门禁**：build 0 警告 0 错误 · mono import 码 0 · `-- --selftest` **PASS=73 FAIL=0** · doc gate **DOC_GATE_OK（185 键）**。
- **交付**：`docs/地图与规则配置说明.md`（地图字段字典+瓦片 blocked 表+9 类边界校验+规则表字段+接口清单+刻意不改边界）；`data/rules.json`；`scripts/Core/Rules.cs`；`scripts/Core/Rules.cs.uid`。
- **未落/待确认**：地形效果语义（背水 '~'、战斗地形字符、站位常量）待 CL-08 地形表统一；输入重复延时 0.22s 与 UI 家具布局常量为 UI 细节未外置；截图回归门禁状态以 CL-31 条目为准（已解阻塞：GUI 版引擎 + --shot；本批视觉零变更仅配置搬家，人工核对随 CL-31 批次完成）。

## 2026-12-01 · CL-29 素材贴图化：角色/场景/插图全部贴图文件驱动，程序化自绘移除【P1】

- **背景（用户指令）**：「游戏角色、场景、道具、图标等素材应使用独立的图片或贴图资源文件，不要通过脚本在运行时绘制、拼凑或生成这些素材。代码只负责加载、显示和管理已有资源，并保证素材路径清晰、易于替换；若素材缺失，请列出所需资源清单，而不要用代码绘制临时替代。」
- **勘查结论（改前）**：程序化自绘面=QFace（48×48 像素网格 Fill/Circle 配方）+ QMonster/QPerson（DrawCircle/Arc 矢量拼凑）+ MapScene.DrawTile（17 种瓦片 DrawRect/ColoredPolygon）+ IntroSequence 三组插图（QFace/QPerson/矩形拼合）+ TitleScene 毛笔笔触（DrawRect/Line/Circle）。CL-24 的 manifest 已建但 image 类未接线、characters.path 为空占位。
- **变更点（工程）**：
  - `scripts/Core/Assets.cs` 重写：CharacterDef/NpcRoleDef 改**贴图路径驱动**（配方字段全部删除）；新增 TileDef + tiles 清单加载器（manifest type 白名单增 `tiles`）；新增 `Texture(resPath)`（ResourceLoader 加载+缓存，缺失返回 null）、`Missing` 缺失清单、`ReferencedArtPaths` 引用集、`Res(path)`、`ReportMissing()`；Errors 收窄为「注册表/结构/数据文件」违例，**美术贴图缺失不算违例**——统一进 Missing（不静默、不以代码自绘替代）。
  - `data/assets/characters.json`：13→**22 条**贴图条目（9 将 + monsters.json 全量 9 敌将 + 既定 4 贼；path=`assets/characters/<id>.png`）。
  - `data/assets/npc_roles.json`：7 条各加 path=`assets/npc/<role>.png`（删 bodyCode 死字段）。
  - 新建 `data/assets/tiles.json`：17 瓦片字符→贴图（60×60 原生）+ `data/assets/manifest.json` 增补 tiles/intro×3/title.brush 共 5 键（image 类 optional:true=缺失走报告）。
  - **删除** `scripts/Scenes/QFace.cs`、`scripts/Scenes/QMonster.cs`；**新增** `scripts/Scenes/Sprites.cs`（Key/Face/Battler/Role/Tile 五绘制助手，只经 Assets.Texture 加载显示）。
  - `MapScene`（瓦片/NPC/玩家贴图化，DrawTile 整段删除）、`BattleScene`（我军 Face 120px/敌军 Battler 140px，去影子圆）、`IntroSequence`（三插图=manifest intro.* 单张贴图）、`TitleScene`（笔触线=title.brush 贴图）；`Main._Ready` 增 `Assets.ReportMissing()`。
  - `scripts/Core/Data.cs`：NPC 头像死链门禁改为「命中 characters 贴图条目即可」（Kind 字段已删）。
- **自检（65→69P/0F）**：新增/重写 9 条——素材清单零违例（收窄口径）/12 key 解析/缺失报告无静默缺口/角色贴图清单 22 条路径约定/NPC 七角色贴图+标签闭合/瓦片字符全覆盖/渲染纪律源码扫描/贴图加载链（icon.svg 可加载+缺失 null+幂等）/死链门禁（monsters+joins+faces）。CL-28 献帝/曹操**像素断言**改为贴图条目断言（形象复刻改由贴图资产承载，规格见 `docs/素材需求清单.md`）。
- **红 bar ×3**（一次命中均还原）：① liuBei path 改小写 → `[FAIL] CL-29 角色贴图清单`（68P/1F）；② tiles.json 删 `~` 条目 → `[FAIL] CL-29 瓦片贴图清单`（68P/1F）；③ MapScene 注入 DrawCircle → `[FAIL] CL-29 渲染纪律源码扫描`（68P/1F，改 C# 后重 build 再跑）。复跑 **69P/0F**。
- **渲染纪律门禁**：源码扫描禁 DrawRect/DrawCircle/DrawArc/DrawLine/ColoredPolygon/Polygon + 运行时造图（Image.Create/SetPixel/FillRect）；白名单=UI 家具层（UiStack 窗格 / BattleScene 计量条与清屏 / IntroSequence 横幅框 / RecordCodeScene 输入槽 / TitleScene 清屏）——门禁自身模式串运行时拼接，零豁免。
- **门禁**：build 0 警告 0 错误 · mono import 码 0 · `-- --selftest` **PASS=69 FAIL=0** · doc gate **DOC_GATE_OK（185 键）**。
- **交付**：`docs/素材需求清单.md`（40 张贴图需求：9 头像 48×48 / 13 立绘 140×140 / 7 NPC 60×60 / 17 瓦片 60×60 / 3 序章插图 / 1 标题笔触 / 21 道具图标预留）+ `assets/` 六目录骨架（.gitkeep）。
- **未落/待确认**：贴图资产本身全部缺失（按清单落盘即消隐，CL-30 前置容忍）；截图回归门禁仍阻塞（headless GL 挂起）——人工视觉核对待 GUI chain 通道；序章插图/标题笔触的最终美术风格以实证帧为准，清单仅载形制要点。


