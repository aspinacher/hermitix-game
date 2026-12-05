# 项目长期记忆（hermitix-game）

## 用户协作规则（2026-12-01 新增，强制）

- **交接文档纪律**：每完成一个可独立验证/交付的最小任务后，必须立即提供交接文档，含：任务目标、完成范围、关键改动与决策、验证方式及结果、已知限制或风险、未完成事项、后续接手上下文。未达可交付状态时说明原因，不得提前生成。
- 远程提交：用户提供 gitee token `37f9ab861d6eff6074ddd743e6f2512c`，要求及时提交推送（gitee remote 已配置）。

## 工程基线（rotk-myriad）

- 定位：一周目 = FC《吞食天地2 诸葛孔明传》Q 版风格忠实复刻（玩法规则忠实/数值原创/剧情文案重写/素材原创）；旧实现已归档 `_backup/rotk-myriad_旧实现_20261130`，从零重建中（469d4f2 WIP 基线）。
- 四重门禁：dotnet build → mono `--import`（引擎参数须在 `--` 前）→ selftest（`-- --selftest`，用户参数在 `--` 后）→ doc gate；全绿方可提交。
- 门禁命令与既往坑见 `.workbuddy/交接说明_2026-11-30.md` §7.2 与 `.workbuddy/memory/2026-12-01.md` 环境备注。
- 截图回归门禁已上线（CL-37/CL-38，`py .workbuddy/tools/shotgate.py --check|--ref`，11 视点；窗口模式实跑，PIL 须 `py` launcher）：既往「headless GL 挂起 exit 124」为误判——headless 下 SaveShot 显式守卫静默 exit 0 无产物；渲染确定性实测逐像素 0 差异（容差 strict 0.5%/2.0 防抖）。冻结相位截图对运动变更有盲区（见 CL-51）。
- 缺陷经验库（CL-50 起建，`rotk-myriad/docs/缺陷经验库.md`）：七类 A–G，新卡开工前对照 §9 防线 + §10 检查清单。
- **CL-51 教训（2026-12-03）**：冻结相位截图（_t=0）对运动方式变更有结构性盲区（sin(0)=0 恰同旧实现起步角 → 0.0000% 零差异）；运动/姿态类变更须多帧定量（PCA 主轴角+中心）或动态核对，有意 UI 变更一律 --ref 重建；各输入屏「确认键」语义须与 START 等价逐屏核对（P-07）。
- **发版链已上线（2026-12-03）**：`rotk-myriad/scripts/release.sh` 一键链（GODOT_BIN/GITEE_TOKEN/SEVENZIP_BIN 三环境变量，缺显式失败；BUMP=none|patch|minor|major；`--dry-run` 彩排）。Gitee v5 附件端点=`POST /repos/{o}/{r}/releases/{id}/attach_files`（multipart `file`+`access_token`），**单文件硬限 100MB**（exe ~109MB 不可直传）→ MSI+7z 双制品；v0.1.0 已上线 Release 1400866（main=cb7fc70）。
- **CL-55 教训（P-15）**：暂存 exe 曾在 wix 构建完成窗口（~130ms）被外部因素删除（实跑 2/2、受控 0/2，Defender 无事件，根因未定位）→ 发版链对暂存区不信任：中间产物即用即固化 stash（`.workbuddy/release-portable-src/`），下游一律取固化源，异常留痕（WARN + `release-logs/anomaly.txt`）不阻断。
- **CL-58 教训（P-16，2026-12-04）**：工程结构变更（扁平化/目录更名/外部交付件迁移）必须同步跑 `tools/pathlint.py` 路径引用静态检查——死路径漏到运行期才炸。ROM 等外部交付件须归档进 `.rom-research/roms/`（gitignore 既有约定不入库），rom_config.json 一律引用 vault 副本，Desktop 路径只许出现在 provenance 注记。已接入 doc gate D7 项。
- **复刻保真比对纪律（2026-12-04 用户指令，强制）**：后续所有「复刻程度」结论必须分维度量化——① 逐维度差异度+评分（双口径：FC 原版/复刻参照版分别比对，现行基准档 `research/tunshi-fc/调查档案/原版vs引擎差异度比对_20261204.md`，基线 vs 原版 6.1 / vs 复刻参照版 6.5）；② <7 分必须修复或有意注记；③ 门禁 PASS 只能称「自一致性 PASS」，禁止表述为「复刻通过」——四门禁全部自指（selftest=我方断言、shotgate=当前渲染 vs 自身 ref、doc gate=文档键），**无一测原作保真度**（D-11 在案）；④ 双源皆无 oracle 的维度须显式标注未验证；⑤ 防假绿（mono 引擎+输出特征串）；⑥ 滚动更新。W-01（引擎献帝/曹操落位在御座基座以南 8 行 vs FC 首帧坐御座）三方案已评分待用户拍板，确认前不动引擎。
- **CL-42-R1 开局链路纠偏 + R2 序章插图重生（2026-12-04，用户七连指令）**：
  - 开局链路：palace spawn (14,56)门口→**(14,11) 御前**（chapters startX/Y=-1 哨兵=spawn SSOT，Data.Validate 放行 -1）；spawn 新增 fx/fy 出生朝向（宫殿朝北=正对献帝，缺省面南不变）；**W-01 修复**：献帝(13,17)→(14,10)、曹操(14,17)→(16,10)（ROM 首帧 M9.5-11.5 坐御座；NPC 贴基座 row9 南一阁，1.25 格立绘上探叠基座）；**镜头调高落实**：zoom 1.4→**0.5**（FC 每屏 30 行 parity；CL-41 热键域底=默认值）；CameraOffset 图幅窄于视口时**负偏移居中**（堂 900px<视口 1440，ROM scroll_x 恒定构图；城池/大地图不受影响）。selftest 79P/0F（新增 CL-42-R1 断言+5 处重写），shotgate ref 11/11 重建。
  - 序章插图重生（**本地 ComfyUI** aaaki v3 @127.0.0.1:8188，anything-v5-PrtRE）：ROM 参照帧 story4 4640/5090/5780 bbox 裁切→.workbuddy/tools/out/rom_refs/；**comfy_sweep.py**（新增，6 变体扫射，参数仍取登记表 SSOT）+ comfy_gen.py 增 ref_mode=stretch；**像素参照必须 NEAREST**（LANCZOS 平滑=糊面熔脸，用户实证）；**denoise 0.40**（0.55 起自由发挥）；负面词去 solo/background/multiple boys 类禁令只留质量禁令；择优=ROM mean_abs 接近度排序+联络图人工目检（trio_v00 12.4 / zhangFeiBattle_v01 8.3 / dongZhuoLuBu_v01 11.6）。
  - **Godot 导入缓存坑**：覆盖 assets/*.png 后不删 `.import` 重导（--headless --editor --quit）仍渲染旧贴图（截图实证）——贴图替换固定动作=删 import→重导入→再截图。
  - **doc gate 假崩（待修）**：pathlint 输出含中文 broken 行时 doc_consistency_check.py 读子进程 stdout 硬 utf-8 解码→UnicodeDecodeError（0 broken 不触发）；修法=解码 errors='replace'。
  - 导出坑：--export-release 必须带 `--path rotk-myriad`，且**输出目录须预先存在**（否则「准备模板: 导出的可执行文件路径不存在」）。
  - 交接：`.workbuddy/交接_CL42-R1开局链路纠偏_R2序章插图重生_20261204.md`；剩余素材重生队列（characters 22 立绘/npc_roles/tiles 复查/title）同管道排队中。
- **CL-42-R5 序章插图全批重生 + R4 宝剑动画（2026-12-05 提交，a2ad779 之后在途批）**：用户否掉 R2 全部三张序章插图 → `intro_regen.py`（新增，.workbuddy/tools）生成尺寸降至 640/864/720×384、steps30、denoise 0.25/0.35/0.45×2seed=18 候选 + **18 色 MEDIANCUT 无抖动**后处理（非黑bbox裁切→黑底补齐→LANCZOS2×→18色→NEAREST回尺寸）；ROM 接近度择优 **trio_d0.25_s0(12.7)/zhangFeiBattle_d0.25_s0(15.2)/dongZhuoLuBu_d0.25_s50(12.9)**（0.25 档全数，0.35/0.45 自由发挥升高）。R4：宝剑 = holdSec 2s 横置静止 + spinSec 2s **绕剑身纵轴滚转**（姿态角恒 -90°，厚度向 0.08+0.92|cos(2π·进度)| 收缩，一周两次侧锋），替代 CL-51 往复摆动；`--shot` 第 4 参改 float 相位秒 + TitleScene.ShotTime 冻结；多帧定量（CL-51 冻结相位盲区防复发）：hold vs back 剑身带 0 差异、hold vs edge 3520px（18px→侧锋一线）、hold vs cycle 剑身带 0 差异（4s 周期回环逐像素一致）。**shotgate 增 introseq10/12/15 三视点**（CL-42-R2 的 --shot=introseq<N> 入口首次接回归门禁）→ --ref 重建 14 视点 → --check 14/14 PASS 0.0000%。四门禁全绿（build 0/0 · import rc=0 · selftest 79P/0F · doc gate 187 键 OK）。**用户最新指令（下一批）**：序章文字框与插图重合 + 换行别扭待重新设计；**所有人物角色素材参考原作重生**（R3 队列主项）。
- **C-16 门禁假绿教训（2026-12-04，C-3 复犯）**：`/d/SoftWare/Godot/godot.exe` 是 **standard 非 mono 构建**——mono 项目场景加载全失败、游戏未启动而 rc 仍=0（受控实验实证）。mono 引擎在 `/d/SoftWare/Godot/mono/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe`（shotgate_cases.json 本就配此路径）。纪律：手工门禁一律固定 mono console 引擎 + rc 之外校验输出特征串（`SELFTEST PASS=/FAIL=`、`SHOTGATE_PASS`、`SMOKE_OK`）。另：渲染形态变更（立绘升级等）必须触发 shotgate ref 重建，否则旧 ref 掩盖变更（CL-56 实证 5 视点 ~0.85% FAIL）。
- 提交纪律：精确 `git add` 具体文件；`.workbuddy/` 既有跟踪文件（如 memory/MEMORY.md）随更随提、新文件不入库；发版链产物（project.godot/RotkMyriad.sln/export_presets.cfg）勿混入功能提交。
- **Python 侧读 rotk-myriad/data JSON 两坑（2026-12-04 census_gt.py 实证）**：① 引擎 ReadCommentHandling=Skip 容忍数据文件头 `// 注释行`，Python json 不容忍 → 自定义 load 剥离；② 数据表为 camelCase 键（引擎 PropertyNameCaseInsensitive 兼容），分析工具按 PascalCase 口径需转换。
- **shell heredoc/内联 python 传中文正则易被转义损坏**（CL-58 迁移脚本踩坑两次）：中文正则一律用 ASCII 锚点+`[^'"]+` 通配；中文精确匹配用子串替换而非正则。

## 环境变量配置（2026-12-05 用户指令，CL-61）

- User 级 PATH 已重排：D:\SoftWare 工具目录全部前置，WindowsApps 垫底（Store python stub 曾抢占 python 解析→rc=9009；现 python=D:\SoftWare\Python\python.exe 3.15.2）。已清理旧 cargo 残留（~/.cargo\bin）。
- 新设 User 变量：DOTNET_ROOT=D:\SoftWare\dotnet、JAVA_HOME=D:\SoftWare\jdk\jdk-27.0.1.1+4、GOROOT=D:\SoftWare\Go、CARGO_HOME=D:\SoftWare\Rust\cargo、RUSTUP_HOME=D:\SoftWare\Rust\rustup。
- PATH 另含 D:\SoftWare\Godot\mono\Godot_v4.7.2-stable_mono_win64（mono console 引擎）。
- tools/dev_env.ps1 与 dev_env.sh 已镜像上述配置（注入前置 + 导出同名变量）。
- 交接：.workbuddy/交接_CL61工具链环境变量配置_20261205.md。已开终端不热更新，新终端生效。

## 工具链位置（2026-12-05 本机重装，全部在 D:\SoftWare）

> 背景：2026-12-05 本机原工具链全丢（旧路径下 Godot/ComfyUI/dotnet 均不在盘），按用户指示统一装回 **D:\SoftWare**，并注册 User 级 PATH + DOTNET_ROOT。**任何门禁/生图/构建命令执行前先读本节，禁止再凭旧记忆猜路径。**

| 工具 | 版本 | 位置 | 备注 |
|---|---|---|---|
| Godot mono | 4.7.2-stable | D:\SoftWare\Godot\mono\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe（shotgate 用）与 D:\SoftWare\Godot_v4.7.2\ 同名 exe（run_selftest.sh 用，双份同内容） | C-16 纪律：mono 项目必须用 mono console 引擎 |
| .NET SDK | 8.0.428（运行时 8.0.34） | D:\SoftWare\dotnet\dotnet.exe | User PATH 与 DOTNET_ROOT 已注册；**Godot mono 启动要求 PATH 能找到 dotnet**，否则 dotnet --list-sdks fork 失败 → hostfxr 加载失败 → 0xC0000005 崩（2026-12-05 实证） |
| Rust | stable（rustup 默认） | D:\SoftWare\Rust\cargo\bin\cargo.exe | CARGO_HOME/RUSTUP_HOME=D:\SoftWare\Rust\cargo|rustup；MSVC 链接器未装（无 VS Build Tools，用户待定；GTK4 开发走 MSYS2 gcc） |
| GTK4 | 4.24.2 | D:\SoftWare\MSYS2\msys64\ucrt64\bin\gtk4.dll | MSYS2（base 20261120）pacman：mingw-w64-ucrt-x86_64-gtk4 + pkgconf + pkg-config + gcc 16.2.0 |
| JDK | 27.0.1.1+4（最新稳定 GA） | D:\SoftWare\jdk\jdk-27.0.1.1+4\bin\java.exe | Eclipse Temurin；JDK 25 为最新 LTS |
| Python | 3.15.2（pip 26.2） | D:\SoftWare\Python\python.exe | 已装 pillow 13.0.0 + numpy 2.5.5（shotgate/registry/ComfyUI 管道用）；旧 py launcher 习惯作废 |
| Golang | 1.27.4 | D:\SoftWare\Go\bin\go.exe | |
| ComfyUI | 最新 master | D:\SoftWare\ComfyUI\ComfyUI\main.py（venv=.venv\Scripts\python.exe） | 模型 anything-v5-PrtRE.safetensors（2.13GB）在 models\checkpoints\；requirements 剔除 kornia（cp315 无轮子且非必需） |
| Git | 2.x | C:\Program Files\Git\cmd\git.exe | github.com 网页/clone 直连被重置；release 资产与 codeload tarball 可下载；HF 走 hf-mirror.com 镜像 |

- tools/dev_env.ps1 与 dev_env.sh 已内置自动注入上述 bin 目录；跑门禁无需手工设 PATH。
## 复刻基准

- 原作实证唯一基准：`research/tunshi-fc/调查档案/开场全链实证.md`（标题五要素→登记记录→记录码→记录选择→序章 17 页逐字原文 + game1 互证尾段；开局=徐州城宫殿）。
- 数据挂起项 N-01/N-04 等：不得发明数值，按正本导入后回验（见 `缺口登记册_20261129.md`）。- **CL-61 环境变量 + CL-62-A 角色白框透明化（2026-12-05）**：User PATH 重排（D:\SoftWare 前置压 WindowsApps——Store python stub 曾抢占 python 解析 rc=9009）+ 新设 JAVA_HOME/GOROOT/CARGO_HOME/RUSTUP_HOME + dev_env 镜像。用户报障「角色大小/颜色/形象都不对」根因=**全部 22 角色+7 NPC 不透明白底拖白框**（定量 throne 白像素 1345）→ cl56_post 输出 RGBA 真实透明（四角 flood 掩码，内部白衣保留 liuBei 86.3% 透明+白衣 155px）+ 敌军/NPC 就地转透明（边框连通+近白 lum>=195 BFS——柔渐变底单 seed flood 只出 16px 的修正）→ 白像素 1345→19。**未修完**：9 角色 img2img 参照为松散构图（主体占比低、mean_abs 被白主导误导）→ CL-62-B 紧裁参照重生；序章插图模糊→CL-62-C 小尺寸重生；文字位置→CL-62-D 按 FC 实证（文本框 x153-614/y441-662）复核。另：C:\Program Files\Git 已被外部清空，bash 走 D:\SoftWare\Git\bin\bash.exe。
- **调试精准化纪律（2026-12-05 用户指令，强制）**：「调试的时候不应该每次都从头开始运行游戏，应该降低调试的成本，精准调试」。已落地：① IntroSequence.JumpTo(page) 精准跳页（Main.cs introseq<N> 截图分支，21s→0.5s/视点）；② shotgate.py --only=<视点> 单视点模式（日常迭代用，2s vs 全量 ~90s；收口门禁才跑全量）；③ 动画/闪烁类状态 shot 模式相位冻结（墙钟时间依赖=截图不确定，CL-45 纪律泛化：IntroSequence ▼ 已冻结，TitleScene/RecordCodeScene 早先已冻结）。**新增截图视点或改渲染后**：先 --only 单点迭代，收口时 --ref 重建+全量 --check。
