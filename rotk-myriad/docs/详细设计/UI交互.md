# UI 与交互 · 施工九节详设 [现行 | 待评审 | v0.1 | 2026-11-26]

> 定位：输入抽象层、FC 式窗口/打字机演出、设置中枢与多语言/多风格文案体系。数值以代码为准（code-wins）。

## §1 定位

- 一句话：**GAct 动作抽象 → 键位轮询** + **UiLayer 模态栈（打字机消息框+菜单栈）** + **Settings 一键值盘**，惯性零 UI 框架、全程序化绘制（`FcWindow/FcPanel/UiKit`）。
- 九周目关系：文字风格切换（文言/白话/方言/戏谑 16 变体）即周目「对白层」载体；主题色随 `WorldTheme.ArtStyle` 联动。
- 涉及代码：`Core/GameInput.cs`（214 行）、`Core/Settings.cs`、`Ui/UiLayer.cs`（183 行）、`Ui/UiKit.cs`、`Ui/SettingsUi.cs`、`Core/Text.cs`（L.T）、`data/texts/`（16 份）。

## §2 机制

### 2.1 输入层（`GameInput`）

- 9 个动作：`GAct { Up, Down, Left, Right, Confirm, Cancel, Menu, QuickSave, QuickLoad }`。
- 绑定模型：`GBinding { Kind: "key"|"joy", Code }`，**一个动作可绑多个键**（`Map[GAct] = List<GBinding>`）。
- 持久化：`user://input_bindings.json`；静态构造器 `LoadBindings()` **访问前必就绪**。
- 默认键位：Menu=C/Esc；QuickSave=F5；Confirm=Z；Cancel=X（`Keys` 常量，FC 口径）。
- 轮询式消费（非事件分发）+ `InjectPress/InjectSteps` 注入口（控制台/DebugServer 远程驱动）。

### 2.2 消息框（打字机）

- `ShowMessages(lines, onDone)`：逐行打字机；确认键推进，**取消键整段跳过**。
- 逐句配音联动：`StartLine` 时 `VoiceService.SpeakText` 按台查表播（未映射/缺文件静音不报错）。
- 显示汉字速率与 `settings.*` 解耦——**无文字速度设置项**（见 §9 风险 R-3）。

### 2.3 模态栈（`UiLayer`）

- `Push/Pop` + `IsBlocked`：栈非空 → 场景侧输入暂停（演出优先）。
- 面板样式：`UiKit.PanelBg/PanelBorder(NesPal.C20 原版白框)/TextMain/TextDim/Accent`。
- 消费方：`Overlays`（宿屋/商店/编成/装备）、`CapturePanel`（画风/风格拾取）、战斗命令菜单、NPC 交互弹窗。

### 2.4 设置中枢（`Settings`，`user://settings.json`）

| 分组 | 键 | 取值 |
|---|---|---|
| 语言 | `language` | `zh-Hans` / `en`（含 12 种 zh-Hans 风格变体） |
| 文本风格 | `textStyle` | default/classical/cantonese/dongbei/cute/funny/henan/meme/pinghua/sanguo/shanghai/corporate |
| 角色画风 | `artStyle` | manga 等（`ArtStyles`） |
| 场景风格 | `envStyle` | classic 等（`EnvStyles`） |
| 字体/字号 | `fontFamily` / `fontScale` | `fc_bitmap` 三套之一；0.8/1.0/1.25/1.5 |
| 音频 | 音量/配音开关 | `settings.voiceOn/Off` |

- 类型安全 `Get<T>/Set<T>` + **改动即写盘**、重启保留（F1 统一管理）。
- 重绑键位：`Rebind(act, binding)` → `SaveBindings()`；`ResetDefaults()` 复位。
- 自定义文案：`OpenTextStyle` 复制当前语言文本到 `user://texts/custom.json`（玩家改词，UGC 层）。

### 2.5 语言/风格文件矩阵

```
data/texts/：16 份 = en ×2 + zh-Hans ×11 + zh-Hant ×2
```

- `L.T(key, args...)` 契约：从 `res://data/texts/{Settings.Language}.json` 取串；缺失回退（基础键兜底 `app.title` 断言看门）。
- **风格变体=纯文案替换**，不动代码键——周目差异层主力实现手段。

## §3 数值表

| 项 | 值 | 说明 |
|---|---|---|
| 动作数 | 9 | GAct 枚举 |
| 语言文件 | 16 | texts/ |
| 字号档 | 4 | 0.8/1.0/1.25/1.5 |
| 加速度 | 0.8×~1.5× | fontScale |
| 默认键 | Z=确认 X=取消 C/Esc=菜单 F5=快存 | FC 手感 |

## §4 数据结构

```csharp
enum GAct { Up..QuickLoad }                       // 输入抽象
class GBinding { Kind: "key"|"joy"; int Code; }   // 绑定
class Settings { static Get<T>/Set<T>; Language; TextStyle; ArtStyle; EnvStyle; FontFamily; FontScale; ... }  // user://settings.json
// 文本层：L.T(key, args) → data/texts/{language}.json
// user://input_bindings.json / user://texts/custom.json
```

## §5 交互

- F1/系统菜单：`SettingsUi.OpenSettingsMenu` → 语音/字体/键位/语言/文本风格/画风/场景风格/重置。
- `CapturePanel`：画风与风格的分镜捕获（调试用）。
- 战斗菜单：`ShowCommandMenu` + `L.T("battle.cmd*")`（见 [战斗.md](战斗.md) §5）。
- 地形提示：`L.T("map.encounter", 名)` 遭遇战报。
- 窗口化运行 gl_compatibility 960×720 基准（Godot project.godot）。

## §6 边界用例

| # | 场景 | 期望行为 | 现状 |
|---|---|---|---|
| U1 | 模态中按键 | 只播 UI，地图不动 | `IsBlocked` 已实现 |
| U2 | 语言缺失键 | 回退基础语言键，不显裸键 | 已实现（断言看门） |
| U3 | 键位绑定冲突（双激活作） | 允许并存（后绑优先消费） | 已实现 |
| U4 | 键位文件损坏 | 回默认绑定 | 已实现（异常兜底） |
| U5 | 自定义 custom.json 语法错 | 回退内置文本 | **待核验** |
| U6 | 字号 1.5 溢出窗口 | 文本裁切 | 待核验 |
| U7 | 触摸/无键盘环境 | 无虚拟按键 | **缺**（桌面游戏，延后） |

## §7 验收断言

| ID | 断言 |
|---|---|
| ST-U1 | `L.T("app.title") != "app.title"`（文本层已加载，selftest 已有） |
| ST-U2 | 16 份语言文件全部可解析且含 `app.title` |
| ST-U3 | `Settings.Set → 重新读盘 = 值`（roundtrip 持久化） |
| ST-U4 | `GameInput.LoadBindings()` 后 Menu 至少绑一个键；坏文件回默认 |
| ST-U5 | `Rebind/ResetDefaults` 往返：默认 C → 改 V → 复位回 C |
| ST-U6 | `InjectSteps(Menu, n)` 模拟 n 帧菜单键，无异常 |
| ST-U7 | 模态栈：Push 后 `IsBlocked=true`，Pop 后 false |

## §8 任务卡

| ID | 任务 | 验收 | 优先级 |
|---|---|---|---|
| T-U1 | custom.json 容错（U5） | ST 补坏文件用例 | P2 |
| T-U2 | 文字速度设置项（慢/中/快） | `settings.textSpeed` 键 + 落盘 | P2 |
| T-U3 | 字号 1.5 溢出实测与最小可读尺寸 | 截图走查 | P3 |
| T-U4 | 九周目主题色一键预览（ArtStyle×语言矩阵） | 视觉走查表 | P3 |
| T-U5 | 手柄全键位映射清单（Start=菜单） | 走查 | P3 |

## §9 风险

| 风险 | 影响 | 缓解 |
|---|---|---|
| **无文字速度设置** | 阅读体验单一，慢读者吃亏 | T-U2（打字机速率入 Settings） |
| 16 份文本手工平维护 | 风格变体漏译累积 | selftest 全文件键覆盖断言 |
| 程序化 UI 无无障碍（无高对比/读屏） | 可访问性仅基础 | `美术.md` 可访问性分级承接 |
| `Keys` 硬编码 Z/X 与 GBinding 双轨 | 代码内直接用 Keys 处绕过重绑 | 逐步迁移全部走 GAct |
| user:// 三盘（settings/bindings/whats texts）无版本号 | 布局漂移丢配置 | 集中加 meta 版本头 |

---

**接口备忘**：`GameInput.Bindings/InjectPress/Rebind`；`Ui.ShowMessages/ShowMenu`；`Settings.Get<T>/Set<T>`；`L.T`。编辑型 UI 入口见 [任务与剧情演出.md](任务与剧情演出.md) §2.5。模板见 [框架-方案-模板与并入规则.md](<../历史归档/快照-2026-11-25/方案/90-31 周目方案升级模板与并入规则.md>)。