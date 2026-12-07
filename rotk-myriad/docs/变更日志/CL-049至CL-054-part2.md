# 变更日志档案 · CL-049至CL-054-part2（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-03 · CL-53 修复导出构建 res:// 裸盘读失效：Io 层统一 + --smoke 发版冒烟钩子【P1】

- **背景**：CL-52 收口后为实跑 v0.1.0 一键发版做清障。导出手测暴露一类编辑器无法发现的根缺陷：**编辑器四门禁全绿，导出包启动即素材/数据全缺**。
- **根因**：启动数据读取走 `ProjectSettings.GlobalizePath("res://…")` + System.IO.File 裸盘读。res:// 在编辑器下映射到工程目录，裸盘读碰巧有效；导出后资源全部封装进 .pck（本例内嵌于 exe），磁盘上不存在对应文件——GlobalizePath 返回的路径下无文件，`File.Exists` 恒 false、`ReadAllText` 抛 FileNotFoundException。**IO 通道差异 = 门禁盲区**（editor/export 双通道）。
- **修复（口径：所有 res:// 启动数据读统一走 Godot FileAccess 通道）**：
  - 新建 `scripts/Core/Io.cs`：res:// 感知统一 IO（FileExists/DirExists/AnyExists/ReadAllText/ListFiles），底层 Godot.FileAccess/DirAccess（编辑器/导出行为一致）；读失败显式抛 FileNotFoundException（缺必填显式失败，不兜底默认值）。
  - `scripts/Core/Assets.cs`：manifest 读、ValidateEntry 两处存在性、LoadCharacters/Roles/Tiles/Palette 四读、图标存在性共 13 处改 `Io.*`。
  - `scripts/Core/Rules.cs` / `Text.cs` / `RecordCodeGrid.cs`：各读点改 `Assets.Path(...)` 直得 res:// + `Io.FileExists/Io.ReadAllText`。
  - `scripts/Core/Data.cs`：root=`Assets.Path("data.root")`；六表路径 `Path.Combine`→`root+"/x.json"`；maps 目录列举 `Directory.Exists/GetFiles`→`Io.ListFiles`+`Io.ReadAllText`。
  - `scripts/Main.cs`：新增 `--smoke` 发版冒烟分支——数据加载后汇总 Assets/Rules/RecordCodeGrid/Db/T2 错误，输出 `SMOKE_SUMMARY`/`SMOKE_OK`/`SMOKE_FAIL`，任一失败 rc=1。
  - 适用范围限定：启动数据读；user:// 存档（SaveLoad 走 OS.GetUserDataDir，不涉 res://）与编辑器源码扫描（SelfTest F-11）不经此类。
- **验证**：编辑器四门禁绿（build 0/0 · import rc=0 · selftest 78P/0F · doc gate 187 键）+ shotgate 11 视点全 0.0000%（证渲染零变化）；**导出包冒烟**（.workbuddy/release-test/rotk-myriad.exe 内嵌 pck，`--headless -- --smoke`）：`SMOKE_SUMMARY maps=3/generals=5/items=21/tactics=40/formations=10/monsters=9/chapters=1/recordChars=86/textKeys=187/artReport=126` → `SMOKE_OK` rc=0（修复前此包必然 SMOKE_FAIL）。
- **工程坑（新，登记经验库 C-13/P-13）**：编辑器门禁只覆盖编辑器通道；凡读 res:// 一律经 Io 层，发版前必须对**导出产物**跑 --smoke。
- **未落**：--smoke 尚未接入 release.sh（发版链脚本本批落地）。

## 2026-12-03 · CL-52 宫殿匾额两侧虚空黑底修复：王座背后画面割裂（用户现场报障）【P2】

- **背景（用户指令）**：「王座背后，画面割裂」。按纪律直接定位（未要求复现实证）。
- **根因（实证比对 FC 原作）**：王座背后=匾额横幅带（引擎 row4=M6）。比对唯一基准 `research/tunshi-fc/调查档案/宫殿布局全链实证_20261202.md` §Z4 + `full_map.csv` M6 行逐格：FC cols8-11/18-21=**0A 虚空（黑底）**，`full_map_render.png` 实测 RGB=(0,0,0)；而本引擎 M6 两侧 8 格映射为草原 `.`（绿）——即经验库/档案登记的 **T-1/T-2 已知差异**（绿 vs 黑）一直悬置。渲染上形成「绿|暗横幅|绿」硬割裂（row5 两侧又为红毯边，色带三裂），用户目击即「画面割裂」。
- **修复（口径=还原 FC 虚空黑底，通行性=可走同 FC 空格）**：
  - `.workbuddy/tools/gen_void_tile.py`：按 palette.json NES 0x0F 黑生成 60×60 `assets/tiles/void.png`（色值外置查表，不硬编码）。
  - `data/assets/tiles.json`：新增字符 `虚`=「FC虚空·黑底·0A原作空格」（blocked=false）。
  - `data/maps/xuzhou_palace.json`：row4 cols8-11/18-21 由 `.` → `虚`（数据表不加行内注释，F-1/F-2 纪律）。
  - `scripts/Core/SelfTest.cs`：CL-28/36/38/39 宫殿普查网格 row4 同步 `虚虚虚虚…虚虚虚虚`；CL-30 通行族断言增 `虚`（可走）+ 实例探针 `Tiles[4][9]=='虚'` 可走。
- **验证**：门禁四绿 build 0/0 · import 0 · selftest 78P/0F · doc gate OK；shotgate 全 11 视点 ref 重建后 11/11 PASS（受影响视点 palace_throne/palace_front/palace_front_e）；**效果实测**：新 palace_throne 截图匾额两侧黑占比 1.000/绿占比 0.000（修复前绿），横幅本体颜色均值不变（FC 形态一致）。
- **工程坑（新，登记经验库 B-9/P-12）**：已登记差异项（T 系）在「未被用户目击」前一直悬置——差异登记必须带**用户可见性标注**，且截图回归视点须覆盖用户可见区，否则「已记录的偏差」会以用户报障形式回头。
- **未落/待确认**：其余 0A 虚空格（row0/1/17 col29 图外黑带、row4 之外）仍映射 `.`——均在视点边缘/滚动沟，用户未目击，维持 T-1/T-2 登记不动；若后续目击同诉再同法处理。

# 06-变更日志（追加式）

> 每条 = 缺陷定性 / 口径裁定 / 红 bar 实证 / 工程坑。新条目追加到顶部。

## 2026-12-03 · CL-51 双缺陷修复：宝剑旋转方式改为原位往复摆动 + 记录码满码后确认键可推进（用户现场报障）【P1】

- **背景（用户指令）**：①「在输入记录码之后无法进入序章需要修复下」；②「剑的旋转方向错误 应该是剑在原地横线的方式不动，旋转」。
- **缺陷① 根因（实证走链定位）**：PostMessage 真实按键走查 title→登记记录→槽位→码录入→四位满（z×4 截图 04 证实填满）→C→管理菜单→开始游戏→从哪个记录开始→速度→序章首页（08 截图证实「治极生乱」正常显示并可翻页）全链无断；用户报障实为**码录入屏四位满后仅 GAct.Menu(C 键)有响应，GAct.Confirm(Z/Enter/Space)无响应**——Confirm 在 `PickCell` 内被 `CodeFull` 静默吸收（`if (!CodeFull) Code.Add(...)`）。PC 用户按 Enter 习惯推进即卡在本屏，表现为「输入记录码之后无法进入序章」；且与 P-07「START≡确认」在其余五确认屏已落地的口径**不对称**（该屏单向：START 推进而确认不可）。
- **缺陷① 修复**：
  - `scripts/Core/RecordFlow.cs`：CodeEntry 的 `GAct.Confirm` 分支改为「未满=取格（原语义不变），满码=推进管理菜单（MenuIndex=0）」，与命令列「继续」及 START 三者同效。
  - `scripts/Scenes/RecordCodeScene.cs`：满码态键位提示切换为「确认进入 + 菜单」（明示可用键，防再卡）。
  - `scripts/Core/SelfTest.cs`：新增「CL-51 码录入满码后确认键与 START 同效推进」断言（未满不提前推进/第 4 位=取格/满码 Confirm=Menu 三段）。
  - **红 bar**：掏空满码分支（`if (false && CodeFull)`）→ FAIL 77P/**1F** 精确命中 CL-51 断言 → 还原复跑 **78P/0F**。
- **缺陷② 根因（多帧 PCA 实测）**：宝剑 `angle=-π/2+τ·t/cycle` 为持续 360° 翻滚——四帧主轴角 -164°/60°/106°/151°，周期性竖起（f2/f3 近竖直），「横置线状位姿」不成立，与用户要求「在原地、横线的方式、旋转」不符。
- **缺陷② 修复（口径：静止位姿=CL-49 已裁定的水平横置，绕自身中心有限幅度往复摆动）**：
  - `scripts/Scenes/TitleScene.cs`：`angle = -π/2 + DegToRad(swayDeg)·Sin(τ·t/cycle)`（中心仍=视口中线×swordTop，位置恒不动）。
  - `scripts/Core/Rules.cs`：`TitleSwordDef` 增 `SwayDeg`（缺省 15f）+ Validate 合法域 0..90；`data/rules.json` title.layout.sword 增 `"swayDeg": 15.0`（注释同步，值与注释同源于规则表）。
  - `scripts/Core/SelfTest.cs`：CL-47/49 规则断言同步 `tl.Sword.SwayDeg != 15f`。
  - **效果实测（5 帧 PCA）**：主轴角 [-15.0°,+8.8°] 恒在摆动带内、剑心恒 (728,550) 像素级不动（修复前近竖直 106°）；「原地+横线位姿+往复旋转」全部达成。
- **门禁四绿 + 截图门禁**：build 0/0 · import 码 0 · selftest **78P/0F**（77→78，+CL-51 块）· doc gate OK（187 键）· shotgate 11/11 PASS（record_full 有意变化 0.4541%<容差捕获后重建 ref 固化；title 0.0000% 见下）。
- **工程坑（新，登记经验库）**：shotgate 的 title 视点冻结在亮相相位（ShotMode _t=0），而摆动角 sin(0)=0 恰与旧 360° 实现起步角同——**运动方式变更在冻结相位截图下零差异（0.0000%），截图回归对此有结构性盲区**；此类变更须另用多帧定量（PCA 主轴角/中心）或人工动态核对，不能以 0 差异判定「无回归」。同理 record_full 的 hint 变化仅 0.4541% 未超 0.5% 防抖容差，靠 --check 判 PASS 会漏——故有意 UI 变更一律重建 ref 固化。
- **未落/待确认**：宝剑 swayDeg=15° 为用户口径「横线方式」的工程取值（幅度可经 rules.json 单点调，用户试玩后可再校）；序章节奏/翻页行为维持 CL-30 原口径未动。

## 2026-12-03 · CL-50 缺陷经验库初稿：CL-01–49 全量归纳（A–G 七类）【文档】

- **背景（用户指令）**：系统整理项目中已出现并修复的各类缺陷，总结其中的经验教训；按类型归纳问题的根因、修复方法与验证结果，并提炼出可落地的预防措施与检查清单，以避免同类缺陷再次发生。
- **落地**：新建 `docs/缺陷经验库.md`（v0.1 初稿）。源料=CL-01–CL-49 变更日志 + memory 2026-12-01/12-02 两册逐日日志 + 34 份交接文档，全部条目可回溯至具体 CL。
- **归纳结论（七类 68 条）**：
  - A 渲染几何与字体度量 10 条：高频根因=「度量拍脑袋」——DrawString baseline 语义、全角前缀漏计、mark advance≠全角（★27.7/◆20.4/▶23.7 vs 34）、偏移双加（A-2）、窄行描边吞色（A-9）；修复一律度量驱动（BoxTextBaseline/BoxListBaseline）
  - B 数据契约与校验缺口 7 条：张飞 y=25 越界、落点踩阻断格等「坏数据加载期无眼睛」→ Validate 族前置
  - C 门禁与工程链 12 条：假绿家族主战场（读旧 DLL、命令误用 `--import` 位置、standard 版无 loader、TLS 挂起、截图门禁长期误判）
  - D 断言与红 bar 方法论 10 条：**「红 bar 不 FAIL 先修断言再重放」**（判别力不足/门相互掩蔽/同义反复判据）；const 常量折叠；Phase 默许值两例同型
  - E 截图回归与证据链 11 条：视点名与内容错位、holdMs 分支盲区、周期动画相位冻结、玩家被探针钉 (0,0)
  - F 素材与配置治理 11 条：text 表禁 // 注释行、// 注释键静默丢首条、普查摘要不实须实测处置
  - G 取证方法论 7 条：截图×二进制双证；用户审美口径落到实证比例上算；御座八分而非四切片
- **复发根因 TOP3**：假绿家族 12 例（跨 C/D 两类）、度量拍脑袋 8 例、默认值与合法性缺口 8 例 → 主线结论：缺陷集中在**接口边界**（引擎协议/数据边界/验证边界），改进重心是边界检查自动化
- **预防措施/检查清单**：已落地防线 8 条 + 建议补强 P-01~P-10；检查清单五张（每卡提交前 12 项/红 bar 6 项/数据表 8 项/截图视点 6 项/取证判据 5 项）——初版待用户评审后细化
- **门禁四绿**：build 0/0 · import 码 0 · selftest 77P/0F · doc gate OK（187 键）；（本次为纯文档变更，截图面无动，shotgate 免重建）
- **文档同步**：`docs/文档地图.md` 工程侧表登记新文档。

