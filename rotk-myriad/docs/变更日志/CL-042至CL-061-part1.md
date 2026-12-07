# 变更日志档案 · CL-042至CL-061-part1（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-05 · CL-61 工具链环境变量配置 + CL-42-R7/CL-62-A 角色白框透明化整改（用户报障「角色大小/颜色/形象都不对」根因批）【P0】

- **背景**：① 用户指令「上面安装的工具链需要配置下环境变量」；② 用户试玩反馈「游戏角色的大小、颜色、形象等等都不对」——定量取证：全部 22 个在编角色资产（9 我军/宫殿角色 + 13 敌军）+ 7 NPC 全部为**不透明白底**（HEAD 版 enemy/npc 均 RGBA 但 alpha 恒 255；9 角色 RGB 白底 38-92%），引擎按方形绘制 → 每个角色拖一个**白框方块**（palace_throne 御座区白色像素 1345，占角色区域大面积）。

- **CL-61 工具链环境变量配置**（User 级注册表，8/8 干净环境实测）：
  - PATH 重排：D:\SoftWare 工具目录全部前置、WindowsApps 垫底——原配置 D:\SoftWare\Python 排在 WindowsApps 之后，python 解析被 Store stub 抢占（rc=9009 无输出版本号，本次实证）；新增 mono console 引擎目录 D:\SoftWare\Godot\mono\Godot_v4.7.2-stable_mono_win64；清理旧 cargo 残留 ~/.cargo\bin。
  - 新设变量：JAVA_HOME / GOROOT / CARGO_HOME / RUSTUP_HOME（DOTNET_ROOT 已有）；tools/dev_env.ps1 与 dev_env.sh 同步镜像（注入前置 + 导出同名变量）。
  - 验证：dotnet 8.0.428 · cargo/rustc 1.100.1 · gcc 16.2.0 · gtk4 4.24.2 · java 27.0.1.1 · python 3.15.2 · go 1.27.4 · Godot mono 4.7.2 · ComfyUI 8188 listening。
  - 交接：.workbuddy/交接_CL61工具链环境变量配置_20261205.md。

- **CL-62-A 角色白框透明化（本批根因修复）**：
  - 管道（cl56_post.py post()）升级：flood_fill 同步产出背景掩码，装箱/缩放全程伴随，输出 **RGBA 真实透明**——四角 flood 连通背景 alpha=0，**内部白衣/浅色人物保留不透明**（liuBei 测试：86.3% 透明 + 内部白衣 155px 保留）；--no-alpha 保留旧行为（满幅插图用）。
  - 9 角色（R3/CL-60 优胜 raw）按新管线重落盘；敌军 13 + NPC 7 就地转透明（判据=边框连通 + 近白 lum>=195 BFS——柔渐变底单 seed tol flood 失效（jiLing 仅 16px）的修正），构图不变。
  - 29 资产删 .import 重导入（缓存纪律）→ 截图定量：palace_throne 白像素 **1345→19**、palace_stripe 1342→19、palace_spawn 297→9，角色不再套白框。
  - 登记表 SSOT 回填：9 角色 generation.raw=优胜序号 + history（CL-60/62-A）；29 敌军/NPC entries history（CL-62-A）；registry_view 再生人读表。
  - **门禁**：build 0/0 · import rc=0 · selftest 80P/0F · doc gate 187 键 OK · shotgate --ref 重建 14 视点 + --check 14/14 PASS 0.0000%。
  - 注：C:\Program Files\Git 已被外部清空（本机变化），run_selftest.sh 的 bash 走 D:\SoftWare\Git\bin\bash.exe；machine PATH 残留死项不影响门禁。

- **未落/下一步**：① CL-62-B 9 角色形象重生（img2img 参照为松散构图裁剪、主体占比低，mean_abs 择优被白主导误导，需紧裁 ROM 参照重生）；② CL-62-C 序章插图小尺寸重生治模糊；③ CL-62-D 序章文字位置按 FC 实证（文本框 x153-614/y441-662 等比、文本块贴框顶排版、▼ 框内右下）复核；④ 敌军/NPC 参考原作重生队列（需 ROM battle sprite 参照帧清点）。

## 2026-12-05 · CL-59 本机工具链全量重装 D:\SoftWare（Godot/dotnet/Rust/GTK4/JDK/Python/Go/ComfyUI）+ CL-42-R6 序章版式重构（文字框与插图重合 + 换行别扭修复）【P0】

- **背景**：① 本机原工具链整体丢失（D:\SoftWare 下 Godot mono/ComfyUI-aki-v3/dotnet 均不在盘，工作区文件自他机迁移——git safe.directory SID 不符实证），用户指示「D:\SoftWare 是软件安装目录，需要的软件装这边」并逐项追加 Rust/GTK4/JDK/Python/Golang/ComfyUI/.NET；② 用户下一批指令：序章文字框与插图重合 + 换行别扭待重新设计；所有人物角色素材参考原作重生（R3 队列）。

- **CL-59 工具链重装（全部落 D:\SoftWare，User 级 PATH + DOTNET_ROOT 注册，dev_env.ps1/sh 自动注入）**：
  - Godot mono 4.7.2（GitHub release zip）：shotgate 用 D:\SoftWare\Godot\mono\Godot_v4.7.2-stable_mono_win64\…console.exe + run_selftest.sh 用 D:\SoftWare\Godot_v4.7.2\ 同名 exe（双份同内容）；
  - .NET SDK 8.0.428（dotnet-install.ps1 → D:\SoftWare\dotnet，含运行时 8.0.34）；**Godot mono 启动硬依赖 PATH 可达 dotnet**（PATH 缺 dotnet 时 `dotnet --list-sdks` fork 失败 → hostfxr 加载失败 → 0xC0000005 崩，本次实证，纪律=跑引擎必带 DOTNET_ROOT）；
  - Rust stable（rustup → D:\SoftWare\Rust，CARGO_HOME/RUSTUP_HOME 同根；MSVC 链接器未装，用户待定）；
  - GTK4 4.24.2（MSYS2 base 20261120 → D:\SoftWare\MSYS2，pacman mingw-w64-ucrt-x86_64-gtk4 + pkgconf + pkg-config + gcc 16.2.0）；
  - JDK 27.0.1.1+4（Adoptium 最新稳定 GA，LTS=25）→ D:\SoftWare\jdk；Python 3.15.2（pillow/numpy 已装）→ D:\SoftWare\Python；Golang 1.27.4 → D:\SoftWare\Go；
  - ComfyUI（GitHub master codeload tarball → D:\SoftWare\ComfyUI\ComfyUI；**Python 3.14 专用 venv**——cu130 CUDA 轮子最高支持 cp314；torch 2.14.1+cu130 + torchvision 0.29.1+cu130（阿里云 pytorch-wheels 镜像，~2GB wheel），cuda True 实证；requirements 剔除 kornia（cp315 无轮子且非必需）；模型 anything-v5-PRtRE.safetensors 2.13GB 落 models\checkpoints\，`comfy_gen.py --check` OK）；
  - **网络备注**：github.com 网页/clone 直连被重置（release 资产/codeload 可下载）；HuggingFace 直连失败，走 hf-mirror.com 镜像；PyPI 直连可用。
  - 门禁在新工具链复跑基线全绿（见下）；pathlint D7 抓到 4 条旧工具链死路径（登记表 input_dir、变更日志/经验库旧引擎路径、.godot.bak 缓存备份）一并修正/清理，doc gate 复绿。
  - **工具位置全局声明**（用户指令）：MEMORY.md §工具链位置（SSOT）+ .task-memory/工具链位置_20261205.md + dev_env.ps1/sh 自动注入 + 文档地图 §4 索引行。

- **CL-42-R6 序章版式重构**（用户报障「序章文字框与插图重合 + 换行别扭」）：
  - 根因：插图目标 rect 固定 504 高（y90-594）越过文字框顶 551（重合 43px，白框线切过插图底部）；文本行距/位置为拍脑袋常量（首行恒 y630、不分行数），单行页悬空、三行页沉底；无首行缩进（ROM 实证「每页至三行，首行缩进一格」）。
  - 版式几何**全量外置** `rules.json text.intro`（图illusTop/illusBottom/illusMaxW/padX/box/linePitch/fontSize/marker，Rules.Intro 访问器 + Validate 六项合法域）；Rules.IntroRuleDef/IntroBoxDef/IntroMarkerDef 新契约。
  - IntroSequence._Draw 重写：插图等比缩放居中于顶部插图带（840/1144/944×504 → 缩放后底边恒≤520 ≤ 框顶 551，**不重叠**）；文本块按字体度量垂直居中（公式同 RecordCodeScene.BoxListBaseline：baseline=框顶+(框高-块高)/2+ascent，CL-42 拍脑袋常量纪律复防）；首行缩进=全角槽宽字体实测；▼ 位置随 box 联动（框内右下）；仍走 Sprites.Key 加载纪律。
  - SelfTest：+1 项 CL-42-R6 渲染几何断言（不重叠/三行块居中不溢出/▼ 在框内/indent+最长行不溢宽/三组插图缩放完整落带内，字体度量实算）+ rules 值核对块扩写（intro 分区 16 值）→ 79→**80 PASS/0 FAIL**。
  - 验证：build 0/0 · import rc=0 · selftest 80P/0F · doc gate 187 键 OK · 9 页截图人工目检（p01 单行居中/p05 三行居中/p10 trio/p12 张飞/p15/p17 董卓吕布——插图与文字框分离干净、块居中、缩进正确）→ shotgate --ref 重建 14 视点 + --check **14/14 PASS 0.0000%**。

- **未落/下一步**：① R3 人物素材重生队列（characters 16×140 立绘 + npc_roles 7×60 + tiles FC 直搬残差复查 + title）——ComfyUI 已复原，ROM 参照帧清点后同 R5 管道扫射择优；② D-04 完全复刻口径仍待用户拍板；③ Rust 的 MSVC Build Tools 未装（用户待定）；④ ComfyUI 仅剔除 kornia（非必需），若后续工作流用到需补装 Rust 链接器。

## 2026-12-05 · CL-42-R5 序章插图全批重生（用户否掉 R2 全部插图后 18 候选择优）+ R4 标题宝剑动画重做（横置静止→绕轴滚转）+ shotgate 序章插图回归视点【P0】

- **背景（用户 2026-12-04 试玩后连发指令）**：⑧ R2 三张序章插图全部否掉（「不像人/构图差」的延续反馈）→「一次多生成择优」口径全面执行；⑨ 宝剑动画「横着不动 然后剑旋转」+「以剑身为轴心的原地旋转」（替代 CL-51 往复摆动）。本批为 R1/R2（a2ad779）之后的在途批，与 E-01 线相互独立。

- **CL-42-R5 序章插图全批重生**（用户否掉 R2 后全批重扫）：
  - 工具 `.workbuddy/tools/intro_regen.py`（新增，未入 .workbuddy 新文件纪律）：生成尺寸降至 640/864/720×384、steps 30、denoise **0.25/0.35/0.45** 三档 ×2 seed = 每资产 **6 变体共 18 候选**；后处理链 = 非黑 bbox 裁切 → 纵横比黑底补齐 → LANCZOS 2× 显示 → **18 色 MEDIANCUT 无抖动**量化 → NEAREST 回显示尺寸（保 FC 硬边、文件体积 437K/522K/492K → 135K/134K/147K）。
  - 择优口径延续 R2：ROM 参照帧 mean_abs 接近度排序 + 人工目检联络图——**trio_d0.25_s0（d=12.7）/ zhangFeiBattle_d0.25_s0（d=15.2）/ dongZhuoLuBu_d0.25_s50（d=12.9）**，0.25 档全数择优（0.35/0.45 自由发挥升高）。落盘 `assets/intro/{trio,zhangFeiBattle,dongZhuoLuBu}.png`，显示尺寸不变（840/1144/944×504）→ IntroSequence 矩形零改。
  - 登记表 SSOT 回填：三条 `history`（CL-42-R5）+ `post` 字段（intro_regen.py 后处理链正文）+ note/参数值（width/height/steps/denoise/seed/raw）；`registry_view.py` 再生人读表 `docs/素材生成登记表.md`（857 行）。
  - 验证：删 `.import` 重导入（Godot 导入缓存坑，CL-42-R2 纪律复防；_imp3.log rc 实证 reimport 三资产）→ `--shot=introseq{10,12,15}` 三构图截图人工核对：桃园结义三兄弟/张飞挥拳战张角/董卓吕布构图与 ROM 参照逐一吻合，像素硬边无糊面。
  - **门禁**：dotnet build 0 警告 0 错误 · mono --headless --import rc=0 · selftest 79P/0F · doc gate 187 键 DOC_GATE_OK · shotgate 14/14 PASS（见下）。

- **CL-42-R4 标题宝剑动画重做**（用户指令「横着不动 然后剑旋转」+「以剑身为轴心的原地旋转」，替代 CL-51 ±15° 往复摆动）：
  - 相位机（`TitleScene._Draw`）：period = holdSec(2s) + spinSec(2s) = 4s；**[0,2s) 横置静止**（姿态恒 -90°=水平，剑锋朝左/剑柄居右，位置恒不动）+ **[2s,4s) 绕剑身纵轴滚转**（姿态角恒 -90° 不动，贴图 X 厚度向按 0.08+0.92·|cos(2π·进度)| 收缩——满厚度→侧锋一线→满厚度（背面）→侧锋→满厚度，一周两次侧锋；0.08 保底不灭）。
  - 数据/代码：`rules.json title.layout.sword` {length 288, **holdSec 2.0, spinSec 2.0**} 替换 {cycle, swayDeg}（注释同步）；`Rules.TitleSwordDef` 换字段 + `ValidateTitleLayout` 合法域改 holdSec≥0/spinSec>0；`SelfTest` CL-47/49 断言同步（sword.length 288/holdSec 2/spinSec 2）。
  - `Main.cs`：`--shot` 第 4 参 int→**float 相位秒**（宝剑滚转相位，edge-on 在半秒处）；title 分支 `ShotTime=y>0` 冻结动画时钟（`TitleScene.ShotTime` 新增）；地图分支 y 取整不变。
  - **多帧定量验证**（CL-51 冻结相位盲区防复发：shotgate title 冻结 t=0=静止位姿，与 R4 前渲染一致，动画变更在门禁冻结帧不可见——同族盲区以多帧定量截图补证）：`_r4_hold`(t=1.0) / `_r4_edge`(t=2.5) / `_r4_back`(t=3.0) / `_r4_cycle`(t=5.0) 四相位定量——**hold vs back 剑身带（y480-600）0 差异**（满厚度恢复）；**hold vs edge 3520px**（剑身 bbox 高 18px→0px 侧锋一线）；**hold vs cycle 剑身带 0 差异**（4s 周期回环逐像素一致）；全帧带外差异区 y601-626 = PUSH START blink（pushCycle=0.8 相位差），非剑身。

- **shotgate 序章插图回归视点**（CL-42-R5 附带，回归覆盖缺口修补）：
  - `.workbuddy/tools/shotgate_cases.json` 增 `introseq10/12/15` 三视点（CL-42-R2 建的 `--shot=introseq<N>` 入口首次接入回归门禁；render 形态变更必须触发 ref 重建，CL-56 纪律）→ `--ref` 重建 **14 视点** → `--check` **14/14 PASS 0.0000%**（容差 strict 0.5%/2.0 防抖；SHOTGATE_PASS 特征串校验）。
  - title 视点冻结相位 t=0 与 R4 前逐像素一致（静止位姿未动，位置/朝向不变）——动画变更由上述多帧定量截图承担验证。

- **未落/下一步**：① R3 其余素材队列同 R5 管道排队（characters 140×140 立绘 22 张 / npc_roles 60×60 / tiles FC 直搬残差复查 / title 宝剑贴图本体 CL-49 已定，logo 版式 CL-47 三方案待用户拍板瘦身）；② F 门禁骨架（fidelity/scenes.json + fidelity_gate.py 结构层）待建；③ D-04 完全复刻口径待用户拍板（序章/文案逐字 vs CL-19 重写；人物介绍片头 S-02 补/不补）；④ 关羽入队位置差（D6/E-02）未动；⑤ W-01 三视点 ref 已随本批重建，CL-38 御座直搬端到端残差基线未随 NPC 移动重测（待重测确认）。
