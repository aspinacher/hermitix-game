# 变更日志档案 · CL-039至CL-048-part2（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-02 · CL-42 记录码界面汉字化 + 文字漂移根因链修复（用户报障「登记记录/输入密码界面文字漂移」→ 三轮：「依旧漂移」→「上下漂移」）【P2】

- **背景（用户现场报障/两轮裁定）**：「登记记录和输入密码的界面文字出现了漂移，输入密码的界面不应该是数字应该是很多汉字在界面上」→「这里记录码调整为输入汉字」→ 终裁「上面那个所谓的原来是数字的界面是渲染错误，原作本来就是汉字，你思考下也知道全部都是数字不符合逻辑」——档案 §3.4 屏显 0-9 截图判为渲染错误（87 格阶梯全数字不合逻辑：10 个重复数字填 86 格无意义）。
- **根因定性（四层，全部实测定位；前两轮水平侧修复未命中用户真实报障点，教训：先量化截图再定性）**：
  1. **码录入阶梯网格 `grid +` 双加 grid.Y**：`rowY = grid.Y + r*cellH` 已含 grid.Y，再经 `grid + new Vector2(...)` 加一次 → 网格整体下移 320px（=grid.Y），压住底部键位提示行。对照实验：grid.Y 320→200，网格首行实测 605→370（≈2×grid.Y 关系，证实双加）；
  2. **「▶登记记录」框文字水平偏移不对称**（左 24 vs 右 96 留白，框按裸文本测量、文字写死 +24）；
  3. **「▶登记记录」框文字垂直偏移（用户第三轮报障「上下漂移」的真因）**：框内文字 y 为拍脑袋常量 +20，而 Godot DrawString 的 position.y 是 baseline（外部公知语义；本项目上下文未载明，故以截图实测闭环验证）——34px 字号 ascent≈27px 使字形顶贴/越出框顶、框底空 36px。ASCII 亮度概览实测（1409×881 窗口截图）：框 y[288,384] vs 文字亮部 y[288,336]（顶端 gap=0、底端 gap=48）。修复=度量驱动垂直居中：`BoxTextBaseline = 框顶 + (框高 - font.GetHeight)/2 + font.GetAscent`；改后 ASCII 复核行盒中心与框中心重合（332=332）；
  4. **▶ 闪烁拼接加固（防御性，跨字体）**：原实现 `cur + text` 直接把 ▶ 与后续文本拼成一串，若字体 ▶ 推进 ≠ 全角空格（雅黑实测 23.7 vs 34px），文本每闪周期（16 帧）横移约 10px。改为固定全角前缀槽 + 分两次绘制后，任何字体下文本坐标恒定（双相对拍实证：亮/暗相差异 415px 全部落在光标槽区，文本区 0 差异）。*历史定性修正*：曾据此将「依旧漂移」归因为旧构建窗口未重启——该定性不完整，真实主因为上述根因 3（垂直偏移）。
- **修复/改造**：
  - 字表数据化（反硬编码）：`data/assets/record_code.json`（《千字文》前 86 字逐字截取、无重字）+ manifest 新增 `key=record_code`（type=data）；新增 `Core/RecordCodeGrid.cs`（幂等 Init + 校验：条数=∑RowWidths、单字、无重字 + `CharAt(row,col)/CharAtFlat(flat)` 取字，越界返可见占位【?】不静默吞错）；`Main._Ready` 在 T2.Init 后调 RecordCodeGrid.Init；
  - `RecordFlow`：Code 由「格位数字」改存行主序展平格位索引；`CodeText()`→`CodeChars()`（格位汉字映射、未满补全角空格）；新增纯函数 `CellIndex(row,col)/CellPos(flat)`（round-trip）；`RowWidth` 实例→静态（纯访问器）；PickCell 改存 CellIndex；
  - `RecordCodeScene`：grid.Y 还原 320 并去除双加；网格与四位码位改渲染千字文汉字（格内居中）；登记框文字水平居中并改按全角前缀（最宽态）测量框宽；**登记框文字垂直居中**（新增 `BoxTextBaseline` 字体度量 helper，消除 +20 拍脑袋常量，仅改用户报障的 RegisterBox 一处——其余 5 处框垂直位置同源未动，登记待办）；5 处 ▶ 闪烁项改 `DrawCursorItem` 固定槽绘制（登记框/槽位/管理菜单/从哪开始/速度）；
  - `Main.cs` `--shot` 协议增第 5 参数 holdMs（record_entry 分支截图前额外等待，闪烁态对拍用；修 ShotFlow→ShotFlowInner 漏传参数的转译 bug）。**协议盲区（工程坑留痕）**：holdMs 只在 `record_entry` 分支实现，`record`/`record_slot` 分支传 holdMs 静默无效（固定时序）——曾据此对 record 分支做「双相对拍」得 0 差异，系无信息量实验；且 shotgate 视点名与内容错位：`record` 实截码录入界面（CodeEntry）、`record_entry` 才截「▶登记记录」单框（RegisterBox），首轮分析因此全部建立在错误视点前提上；
  - `SelfTest`：实录码断言 0146→「天地宇洪」（格位 0/1/4/6）；新增字表完整性断言（86 字/单字/无重字/CJK 区/首末取样天/服/索引 round-trip/网格映射一致）；CL-26 ⑤ 码位断言改 `CellIndex(6,7)`；selftest 76→**77 PASS**。
- **偏离留痕**：
  - **字表选源**：原作网格字符表未取证；屏显数字经用户裁定为渲染错误 → 汉字选源按《千字文》前 86 字替代（繁体正字蒙学经典、FC 时代文化层契合、全文无重字；备选 zh_cn 语料频率 Top87 因「随文本表变动导致存档码失配 + 菜单词偏置」落选，评分过程见当日 memory）；
  - **总格数笔误修正**：档案 §3.4「共 87 格」与其自行宽 10,10,9,9,9,8,8,8,8,7（求和 86）矛盾——行宽为 B+S 级实证（§7-1 修正记录），总格数从未独立取证，按「不得发明数值」纪律判为算术笔误：RowWidths 不动、字表取前 86 字、档案 §7 补修正行 #8。
- **门禁**：build 0/0 · import 码 0 · `-- --selftest` **77 PASS/0 FAIL** · doc gate OK（186 键，无新增文案键）· shotgate 终态 **--ref 重建 → 10/10 PASS 0 差异**。过程留痕：① 垂直修复后 record_entry 变化 0.37%（<容差 0.5%，已 PASS——变化幅度与文字位移 24px 的理论占比吻合），仍随 --ref 固化修复后形态；② title 一度 FAIL 6.17%——取证排除回归：`git diff TitleScene.cs` 为空 + 同代码连跑两次 0 差异，定性为 ref/title.png 基准生成时呼吸动画（LogoCycle/PushCycle）相位与现今不同（基准过期），重建后全绿。

## 2026-12-02 · CL-41 相机视野运行时调整：[ ] 点按步进 + 按住连续重复（域钳制 rules.json camera）【P2】

- **背景（用户指令）**：CL-40 把宫殿 view.zoom 由 1.5 调至 1.4 后，用户进一步要求「**相机位置可以任意拉高降低**」——固定配置值无法运行时调校视角。
- **设计**（CL-40 交接文档立项，本 CL 落地）：键位 `[`=拉高视野（zoom↓，见更多）/ `]`=降低视野（zoom↑，见更少）；**点按一步**（camera.zoomStep=0.1）、**按住连续重复**（camera.zoomRepeatSec=0.15s/步）；倍率钳于 camera.zoomMin/Max=[0.5,4.0]（与 Data.Validate 地图配置域同源）；调整后瞬显当前倍率 camera.zoomHintSec=1.5s（无 HUD 常驻，`field.zoomHint`="视野 {0}×" 顶居中黑描边）。
- **变更点**：
  - `data/rules.json` 新增 `camera` 分区五字段（zoomMin/zoomMax/zoomStep/zoomRepeatSec/zoomHintSec），注释区登记；
  - `Rules.cs` 新增 `CameraRuleDef` + 四条合法域校验（zoom 域 min>0 且 <max、step>0、repeat>0、hint≥0）+ 五个静态访问器；
  - `Input.cs` `GAct` +`ZoomOut`/`ZoomIn`（`[`/`]`，与具体按键解耦层一致）；
  - `Data.cs` 地图 view.zoom 越界校验域由字面量 `[0.5,4]` 改读 `Rules.CameraZoomMin/Max`（配置域与运行时调整域唯一来源）；
  - `MapScene.cs`：`HandleZoomInput`（点按沿立即一步 / 按住按 repeatSec 重复 / 全松复位 / 双键同按取拉高优先 / 抵域端不跳变不刷提示；UI 模态不响应，移动插值中亦可调——`_cell` 同帧重算，绘制/相机/NPC 贴图偏移全跟随）；`CameraOffset` 增 `float? zoom` 覆盖参（缺省读地图配置，静态口径不变）；新增纯函数 `ClampZoom`（供 selftest 复用）；`_Draw` 尾加瞬显提示（仅 `_zoomHint>0` 时绘制）；
  - `SelfTest.cs` 新增 CL-41 断言块（rules 五值解析 + ClampZoom 端钳/域内恒等/步进链往返 + 域端值加载期合法 + 运行时倍率覆盖下相机即时重算 palace 1.4→(498,684) vs 2.0→(1020,1170)）；selftest 75→**76 PASS**；
  - `data/text/zh_cn.json` +`field.zoomHint`（doc gate 185→**186 键**）。
- **口径裁定**：
  - **会话级**：倍率调整不写存档、不写地图 JSON——每次入图重置为该图 `view.zoom` 配置值（可复现、防「调乱了的视角」沉淀）；
  - **同帧即时跳变**（无 zoom 插值动画）：FC 原作风貌无平滑变焦，且 `_cell` 一改全部几何自洽；CL-40 已定「即时跳变可接受」；
  - **UI 模态不响应**（Ui.IsBlocked 时Return）：与移动/确认键同款门控，防模态层误触；
  - 提示文案走 T2 文本表（反硬编码纪律）：视口顶端居中、16px、黑描边白字（同 NPC 设施标签 DrawLabel 口径）。
- **未影响面实证**：[ ] 仅在按住时改变 `_zoom`，截图流程无按键注入 → shotgate `--check` **10/10 PASS 0 差异**（基准图无需重建）。
- **门禁**：build 0/0 · import 码 0 · `-- --selftest` **76 PASS/0 FAIL** · doc gate OK（186 键）· shotgate 10/10 PASS。

## 2026-12-02 · CL-40 宫殿相机视角调高：view.zoom 1.5→1.4（用户指令「视角稍拉高一点」）【P2】

- **背景（用户指令）**：「摄像机的视角稍微拉高一点」——宫殿内相机视野过近（CL-34 定 1.5=每屏 16×10 格），入门与殿堂内可读范围不足。
- **口径裁定**：仅动宫殿（CL-34 起唯一 zoom>1 的图）：城池 24×15 与大地图 32×20 均为 1.0 整屏/滚动适配，再缩只出黑边，不动。幅度取一档：1.5→**1.4**（有效格 90→84px，每屏可见 16×10→**17.1×10.7** 格，面积占比 9.2%→10.6%，仍远低于「大部分」红线）。原作每屏 16 格同比例口径（界面取证_20261201 §3）让位于用户可读性指令，代码注释已如实标注。
- **变更点**：`data/maps/xuzhou_palace.json` view.zoom 1.5→1.4（唯一数据改动）；`SelfTest.cs` CL-34 断言按新值重算（zoom/有效格 84/视口 120÷7×75÷7 格/相机钳位 atGate=(498,3972)→atDais=(498,684) 跟随只上不下）；`MapScene.cs`/`Data.cs` 注释同步（顺带修掉两处陈旧「24×15@1.5 44%」叙述——宫殿 CL-35 重建后为 30×58）；docs 表格两处。
- **门禁补强**：shotgate 宫殿视点 ref 重建（相机偏移变，截图必变；非宫殿视点不受影响）。
- **门禁**：build 0/0 · import 码 0 · selftest 75P/0F（CL-34 断言按新值重算）· doc gate OK · shotgate PASS（ref 重建后 0 差异）。

## 2026-12-02 · 登记记录界面文字溢出文本框修复：框宽测量口径补全角前缀【P2】

- **背景（用户现场报障）**：「登记记录文字溢出文本框」。
- **根因定性**：RecordCodeScene 三个画面的 FC 双线框宽度均按**裸文本** `GetStringSize(header/ask)` 推导，而实际绘制串是「全角前缀（▶ / 全角空格）+ 文本」——一个全角色宽（34–40px）从未计入框宽。以「登记哪个记录」帧为甚：6 汉字 @40px ≈ 240px，框宽 240+80=320，绘制串全宽 ≈ 280px、左距 40px 后右缘恰好压框，位图字体测量误差下即溢出深蓝内框；「▶登记记录」帧同源（闪烁态 ▶ 使绘制串压穿右框）。同类风险：Menu 帧下方 U07 注记无右界。
- **修复**：RegisterBox/SlotSelect 框改按「▶+文本」完整绘制串测量（▶ 为该串最宽前缀，闪烁态空格同为全宽）；U07 注记加显式右界（视口右缘留 24px，超出由 DrawString width 裁剪）。绘制位置/字号/FC 视觉不变。
- **门禁补强**：Main.cs `--shot` 协议新增 `record_entry`（登记首帧）/`record_slot`（槽位帧）两个视点帧（原 `record` 帧固定推进到码录入，不覆盖本修复面）；shotgate cases 7→10。
- **红 bar**：两处修复改回裸字测量 → `record_slot` **FAIL changed=0.8320%**（超容差命中）、`record_entry` 0.4889%（框小、变化量低于防抖容差未判 FAIL，方向正确已记录）；还原复跑 10/10 PASS 0 差异。
- **门禁**：build 0/0 · selftest 75P/0F · shotgate 10/10 PASS（0 差异，含 3 个 record 系新视点）· doc gate 未受影响（无文案变更）。

