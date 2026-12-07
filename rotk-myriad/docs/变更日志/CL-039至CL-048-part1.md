# 变更日志档案 · CL-039至CL-048-part1（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-02 · CL-48 标题装饰改横置旋转宝剑（用户「下面的那个横线重新设计下」→「改成旋转的宝剑」→「宝剑应该是横着的 用来替代原本的横线的」）【P2】

- **背景**：CL-47 三方案比选期间，用户逐级细化装饰形态：横线重设计 → 旋转宝剑 → **横置**替代原横线槽位。
- **落地**：
  - 新资产 `assets/title/sword.png`（64×192 垂直剑：剑尖/剑身中槽/金剑格/深蓝缠柄/宝石剑首，10 色全落 palette.json NES 色表，零硬编码色值；生成器 `.workbuddy/tools/gen_sword.py`，含越界色自检）；manifest `title.brush` → `title.sword`（image 类 optional:true）。
  - 渲染：`DrawSetTransform` 绕剑自身中心旋转，起始角=π/2（**水平、剑尖朝右**），周期 `rules title.layout.sword.cycle=3.0s`；粗细=长×64/192 等比（length=240px → 粗 80px）；shot 模式 `_t` 冻结保证截图确定（CL-47 同款）。
  - **原笔触横线下线**：brush.png/.import 删除、manifest/ SelfTest 键清单（`title.brush`→`title.sword`）与代码渲染段同步移除（不留死资产，不兼容旧代码）。
  - 参数外置：`title.layout.sword {length, cycle}` + 各方案 `brushTop`→`swordTop`（剑中心 y：s1=520 / s2/s3=410，按旋转扫掠包络避让文字与 PUSH START）；`ValidateTitleLayout` 增剑长/周期>0 与剑位域校验。
- **轴向坑（留痕）**：90° 旋转下贴图长轴（192）落屏幕 X 轴——DrawTextureRect 的局部矩形必须为（粗×长）而非（长×粗），初版写反致剑身竖长横短，截图目检才发现。
- **验证**：三方案 × 宝剑窗口实跑逐张目检（水平/剑尖朝右/无重叠/包络避让）；对比图更新；title ref 重建（宝剑替换横线为有意变化）。
- **门禁**：build 0/0 · import 码 0（sword.png 导入生成 .import）· selftest 77 PASS/0 FAIL · doc gate OK · shotgate --check 11/11 PASS 0 差异。
- **未决**：三方案裁定（随 CL-47 一并待用户比选）后瘦身；宝剑形态（尺寸/转速/配色）可在 rules.json 单点调。

## 2026-12-02 · CL-47 标题 logo 版式三方案开关（副题移除后首页重设计，用户「看不出效果分不出哪个方案好」）【P2】

- **背景**：CL-46 移除副题后「万象书」位置重设计提出三方案（两行式/错落/分色），用户无法凭文字描述决策 → 要求效果可见 + 评分辅助。
- **落地**：版式参数全部外置 `data/rules.json title.layout`（scheme 1..3 × 字号/基线/降位/笔触位/NES 色码，合法域校验见 `Rules.ValidateTitleLayout`）；`--title-scheme=N`（用户参数，`--` 后）可覆盖 scheme（截图对比用，缺省走 rules）；`TitleScene._Draw` 按方案分发（先描边后填充两遍遍历，避免段间互覆），`_t` 在 `Main.ShotMode` 下冻结（CL-45 同款确定性，呼吸/blink 跨运行逐像素可复现）。
- **文本拆分（不兼容旧代码）**：`title.logo` 整串拆为 `title.logoMain`/`title.logoSep`/`title.logoSub` 三件套（全串由版式拼接；旧键删除，SelfTest 断言随改，无兼容分支）。
- **顺手修复（既有缺陷）**：`Rules.Loaded` 标志从未置 true——每个访问器调用都重读盘 + 重解析 + 重校验（`TitleScene._Draw` 每帧命中）；补 `Loaded = true`（一次加载尝试即完成，与「幂等」文档契约一致）。连带坑：Validate 期禁走 `ViewportH` 访问器（`_def` 未就绪会经 `Def()` 递归回 `Load`），校验函数改为直取 def 入参。
- **验证**：三方案窗口实跑截图（`--title-scheme=1/2/3`，相位冻结绿相 + PUSH START 可见）逐张视觉核验：两行无重叠、错落降位可见、金色副组分明；合成对比图 `.workbuddy/shots/schemes/title_scheme_compare.png`（1409×2887）待用户裁定。
- **门禁**：build 0/0 · import 码 0 · selftest 77 PASS/0 FAIL（标题三件套 + title.layout 参数断言）· doc gate OK（187 键）· shotgate title 视点 ref 重建（冻结相位后内容变化：黄相→绿相、PUSH START 由隐变显）→ --check 10/10 PASS 0 差异。
- **未决**：待用户比选三方案后瘦身（rules.json 仅保留选定方案参数 + 代码同区精简，`--title-scheme` 开关与另两套参数删除）。

## 2026-12-02 · CL-46 首页调整：游戏名改为「三国演义·万象书」+ 移除副题「三国外传」（用户试玩反馈）【P2】

- **背景（用户指令）**：「当前游戏的名字是 三国演义·万象书 需要修正下开始的界面」→「首页的三国外传这几个字是多余的需要移除掉」。
- **改动**：`title.logo`「吞食天地」→「三国演义·万象书」（zh_cn 键值；logo 布局宽度自适应居中，代码零改）；移除副题渲染段 + `title.sub` 键（不留死代码）；SelfTest 标题断言五要素→四要素（按新设计直改，不加兼容分支）。
- **门禁**：build 0/0 · import 码 0 · selftest 77 PASS/0 FAIL · doc gate OK · shotgate --ref 重建（title 视点）→ 11/11 PASS。
- **未决**：首页「重新设计」待方案决策（副题移除后 logo 下缘 386px→PUSH 640px 出现 254px 纵向空隙，与笔触线/版本行的节奏重组方案见交接文档待办）。

## 2026-12-02 · CL-45 试玩反馈两缺陷修复：终止不再退出程序 + 四位码位汉字贴下划线槽（+shot blink 冻结）【P1】

- **背景（用户试玩反馈）**：「我在输入密码界面选择结束不应该退出游戏，输入的密码字体位置不对」。
- **缺陷 1（行为）**：`RecordFlow` 命令列「终止」旧口径 `WantsQuit=true`（退出程序，注释自证）→ 改 `WantsTitle=true`（放弃录入回标题画面，与取消键同义）。用户裁定：不应退出游戏。
- **缺陷 2（渲染）**：四位码位汉字 `position.y=cell.Y=180` 系 DrawString baseline 语义 → 字形 y[145,190] 与下划线槽 y244 分离 54px（字高悬）；改 `基线=槽线-GetDescent(44)/2`（ink 底距 baseline≈descent/2 实测依据：雅黑 44px descent=12、千字文 ink 距 5.5，PIL 五天取样 5/5/5/6/6）→ 实测 ink 底距槽线 **2px**（record_full 满码态视点像素实测）。
- **附带（截图确定性）**：record_slot 曾因场景切换时序抖动使 ▶ blink 相位在 --ref/--check 两次运行间翻转（FAIL 9.02%）→ `Main.ShotMode`（--shot 入口置位）+ RecordCodeScene `_t` 冻结，含 ▶ 视点全部确定化；新增 `record_full` 视点（注入 4 格选位，满码态回归）。
- **门禁**：build 0/0 · import 码 0（一次偶发 rc=1 重跑 rc=0，留痕）· selftest 77 PASS/0 FAIL · doc gate OK · shotgate --ref 重建 → 11/11 PASS 0 差异（record_full ink 底距线 2px 实测）。

## 2026-12-02 · CL-44 ◆/★ 菜单标记移至行尾：修复 mark 行首致文本列参差（雅黑 advance≠全角）【P2】

- **背景（待办清理）**：CL-42 期登记的「◆/★ 菜单标记列对齐」—— strategist 军师菜单（MapScene）与两处阵型菜单（MapScene.FieldFormation / BattleScene.ShowFormationMenu）。
- **根因实证（PIL 四字体 advance 测量，34px）**：雅黑 ★27.7 / ◆20.4 / ▶23.7px ≠ 全角空格 34px（黑体/宋体/等线均 34）——mark 拼在行首时，有标记行文本列比无标记行前移 6.3px（★）/13.6px（◆）；本机 Godot 解析命中雅黑（CL-42 已证），故本机可见列参差。
- **方案取舍**：mark 前置槽需改 MenuWindow 固定列（影响全部菜单）或与 ▶ 光标抢槽（选中即装备行信息丢失）；**采用行尾方案**——mark 从 opts 行首剥离，opts 恢复裸文本，文本列由 MenuWindow 既有固定列（x=76）结构保证恒定，mark 追加行尾（`"　★"`/`"　◆"`）。
- **改动面**：MapScene.cs（strategist ★ / FieldFormation ◆）/ BattleScene.cs（ShowFormationMenu ◆）三处 opts 构造；无 UI 框架改动、无文案键变化。
- **门禁**：build 0/0 · import 码 0 · selftest 77 PASS/0 FAIL · doc gate OK（186 键）· shotgate --check 10/10 PASS 0 差异（三处菜单均不在现有视点面内，无回归）。
- **未落**：行尾方案的实机视觉确认（阵型菜单截图视点未建——需带装备态注入，列入后续）；用户试玩反馈优先。

## 2026-12-02 · CL-43 记录系五处框内文字垂直居中（CL-42 同源修复收尾）【P2】

- **背景**：CL-42 只修了用户报障的 RegisterBox 一处；槽位选择/管理菜单/从哪开始/速度四画面五处框内文字 y 同为拍脑袋常量（+52/+54/+60），按待办依次处理。
- **修复**：`BoxListBaseline`（多行列表按「列表总高=(rows-1)*lineGap+行高」整体垂直居中）+ 单行沿用 CL-42 `BoxTextBaseline`；水平偏移与行距不变，仅 y 基线度量驱动化。
- **过程留痕（自纠错）**：初版直接把单行 `BoxTextBaseline` 用于多行列表 → 首行被置于框中心、末行溢出框底（menu 新字底到 y592 > 框底 540，diff bbox 实证）→ 增加 `BoxListBaseline` 修正，menu 末行归位 y488。
- **验证（改前 chain 基线 vs 改后逐 phase 像素 diff + WinBg(0,30,116) 分割测量）**：SlotSelect 上框（双行并集上24/下27）、SlotSelect 大框（24/25，centerΔ=0）、Menu（42/39，centerΔ=+2）、WhichStart（23/20，centerΔ=+2）、Speed（28/25，centerΔ=+2）——全部垂直居中。截图通道两处抖动留痕：chain 07 帧偶发全黑（重跑恢复）、07/08 帧窗口装饰尺寸 1403×877 vs 1409×881（diff 需尺寸对齐或颜色分割直测）。
- **门禁**：build 0/0 · import 码 0 · selftest 77 PASS/0 FAIL · doc gate OK（186 键）· shotgate --check 10/10 PASS（record_slot 变化 0.4199% < 容差 0.5%，为 SlotSelect 位移预期面，免重建基准）。

