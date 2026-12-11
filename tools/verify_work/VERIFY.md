# 实机像素级验收报告 — 吞食天地2 复刻版（标题屏 + 第一章流程）

- 验收子智能体：pixel-verify；日期：2026-12-11 08:00–08:35
- 被测对象：`rotk-myriad/game`（**08:00–08:20 快照**。验收进行中该目录被并行会话重写：assets/*.png 于 ~08:29 被删除重建、StoryPlayer.cs 08:21 / Chapter1Map.cs 08:25 / GameConfig.cs 08:28 / TitleScreen.cs 08:27 相继修改，我的游戏实例也被外部杀死。本报告结论适用于所测快照；文末「对当前代码是否仍成立」逐条核对。）
- 截图：PowerShell PrintWindow(PW_RENDERFULLCONTENT)+客户区裁剪（`cap_window.ps1`）；键盘：wincu 桌面被并行会话长期占用（COMPUTER_USE_BUSY），按任务许可降级为 keybd_event 前台注入并前后校验焦点（`send_key.ps1` / `focus_tap.ps1`）
- 实机屏幕 1440×900（DPI 100%）→ 1024×960 窗口物理放不下（需 999px 高），被系统钳制为窗口 1040×920 / **客户区 1024×881**

## 一、渲染管线实测模型（所有像素对比的前提）
`project.godot`：viewport 1024×960 + stretch canvas_items/keep。客户区高 881 ⇒ stretch 系数 k=881/960≈**0.9177（非整数）**，左右各 42px 黑边；`PixelPerfectRoot._Process` 整数倍 s=min(1024÷256, 881÷240)=**3**，在客户区内再居中。
⇒ 实测内容区 = 客户区 (159.6, 73.9) 起、704.8×660.8，**有效缩放 2.753x**。地标拟合（首/末亮行/列）与该模型误差 ≤3px，对比即按此模型做像素中心采样（`verify_title2.py`，推导过程 `analyze_title.py` 留档）。

## 二、对比 1：标题屏 → ✅ 通过（100% 一致）
| 项 | 值 |
|---|---|
| 实机截图 | `shot_title.png`（客户区 1024×881，PrintWindow） |
| ROM 真值 | `rotk-myriad/tools/dump/png_01_title.png`（256×240） |
| 采样点数 | 256×240 = 61,440（模型变换下逐像素中心采样） |
| **不一致像素** | **0 / 61,440（0.0000%）**，最大通道偏差 0 |
| 差异热图 | `title_diff_heat.png`（全黑） |

说明：早期按「4x 充满客户区」的错误假设对比得 8.93% 不一致，经行/列亮像素轮廓拟合证明系采样模型错误（真实缩放 2.753x），非渲染缺陷，修正模型后归零。另：截图恰逢复刻版自加的 "- PUSH START -" 闪烁提示（TitleScreen 在 ROM 帧没有的 (88,216) 处绘制）熄灭相位；该提示点亮时会在该行引入差异——属设计增项，见问题 4。

## 三、对比 2：故事对话框 → ⚠️ 实机不可见（坐标系缺陷），几何以配置+代码核对
### 实机表现（`shot_story1/2/3.png`）
标题按 Z 后进入第一章**地图**（含调试 HUD「位置 (3224,2010) 附近: 新野」），**对话框从未出现**；继续按 Z 推进仍无框。对话框真值区域 (49,145,158×78) 映射到屏幕 ≈(294,546)-(730,762)，实测该区域 71% 为亮像素（地图地形）；三帧逐像素相同。按 png_09/10/11 对比同区域不一致率 87.7–88.4%（即框缺失+地形差异，`verify_dialog.py` 数字留档）。
### 根因（代码级，快照实测 + 新版复核一致）
- StoryPlayer（快照版 L93-102 / 新版 L94）：`_sprites = new Node2D{Position=(49,145)}`（map_config.json `dialog_box_story` x=49,y=145,w=158,h=78）——框被放进**世界坐标系**
- Chapter1Map 的 Camera2D 挂在玩家节点上，玩家初始 (3224,2010)；SubViewport 256×240 只显示玩家周围 ±128/±120 ⇒ 框 (49..207,145..223) 在视口外约 3000px
- ROM 中该框是**屏幕空间**覆盖层；复刻画进了世界空间。同场景的调试 HUD 用 CanvasLayer 正常可见，反证渲染/截图链路本身无恙
- **新版（08:25 Chapter1Map.cs + 08:21 StoryPlayer.cs）结构未变（仍是 Camera2D + 世界坐标 Node2D，map_config 坐标亦未改）→ 该缺陷在当前代码仍未修复**
### 替代验证状态
框几何真值已在 `assets/dialog_box_truth.json` 与 `config/map_config.json` 固化：rect (49,145,158,78) 与任务给定几何一致 ✅。计划中的资产级像素对比（`assets/dialog_box_truth.png` vs png_09 框区域，脚本 `verify_box_asset.py` 已留档）因该 PNG 在验收中途被并发重构删除而无法执行，待资产恢复后可直接复跑。

## 四、流程验证（标题 → 第一章）→ ✅ 可跑通（但剧情画面不可见）
1. ✅ 启动 → 标题屏（`shot_title.png`，且与 ROM 帧 100% 一致）
2. ✅ 按 Z → 第一章加载（`shot_story1.png`：地图 + HUD）
3. ✅ 剧情播放器真实激活：F5 触发 AutoSave 成功写出存档文件（仅 Chapter1 场景内可写，证明 Chapter1Map._Process 在跑、StoryPlayer 已加入且 _storyActive 门控生效）；chapter1_script.json 场景 s01–s21 共 21 场景完整
4. ⚠️ 玩家视角等效于「按 Z 直接进地图」——21 场景剧情全程隐形播放（问题 1）
5. 键盘注入备注：Godot 仅处理焦点窗口的键盘输入；无焦点时 PostMessage 与 keybd_event 均无效（本次反复“按键无效”的根因）。所有最终按键均在 GetForegroundWindow==游戏窗口 校验通过后发送

## 五、问题清单
1. 【高·阻塞验收】故事/地图对话框绘制于世界坐标系，相机恒在玩家处 ⇒ 对话框永远在视口外（StoryPlayer.cs、Chapter1Map.ShowEventDialog 同款；新版仍未修）
2. 【高】1024×960 窗口在 1440×900 屏被钳制 ⇒ stretch(0.9177)×整数 3x = **2.753x 非整数缩放**，“整数 4x 像素完美”管线在本机不成立（内容 704.8×660.8、左右 42px 黑边、上下不对称）。建议按屏幕自适应窗口或改用 stretch=viewport+integer
3. 【中】SaveSystem.SaveData 用 public 字段 + System.Text.Json（默认只序列化属性）⇒ 存档恒为 `{}`（本次 F5 实测）、F9 读档得 (0,0)（本次 F9 实测玩家被瞬移到地图原点）。存/读档事实性损坏
4. 【低】标题屏自加 "- PUSH START -" 闪烁提示（ROM 帧无此内容，位于 (88,216)）→ 破坏 1:1（设计增项，需确认去留）
5. 【低】调试 HUD（font_size=20 非 ROM 字库）常驻叠加在 256×240 视口内（截图可见「位置 (x,y) 附近: 新野」），发布前应移除

## 六、产物清单（均在 tools/verify_work/）
- 截图：shot_title.png（✅有效）、shot_story1/2/3.png（✅有效，证明框不可见）、flow_t*.png 与 fx_t*.png（被并行会话窗口遮挡期间的无效截屏，留档备查）
- 工具：cap_window.ps1、send_key.ps1、focus_tap.ps1、boxcheck.ps1、master_probe.ps1
- 对比：analyze_title.py、compare_title.py、verify_title2.py、verify_dialog.py、verify_box_asset.py（待资产恢复可复跑）
- 证据图：title_diff_heat.png（全黑=0 差异）、dialog_compare_story1~3.png（框缺失对照）
- 真值引用：rotk-myriad/tools/dump/png_01_title.png、png_09~14_story_*.png
