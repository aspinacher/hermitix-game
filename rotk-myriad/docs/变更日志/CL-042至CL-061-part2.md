# 变更日志档案 · CL-042至CL-061-part2（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-04 · CL-42-R1 开局链路复刻纠偏（序章终即御前/献帝曹操回御座带/宫殿镜头调高 0.5）+ R2 序章插图参考原作重生（本地 ComfyUI img2img）【P0】

- **背景（用户 2026-12-04 连发指令）**：① 试玩目击「开局的位置不是曹操，剧情都错了这种问题检查不出来吗？」；②「我要求的完全复刻，需要有完整合理，严谨的方案能够确保复刻不会出现偏差」；③「我要求的镜头调高也没有处理」；④「所有的素材贴图都有问题从序章开始参考原作重新生成」；⑤「生成素材用你本地的comfyui」；⑥「现在生成的还是差了一点，可以一次生成更多 择优选择」；⑦「人物角色有点不太像人了 现在生成的」。方案先行文档：《交接_复刻零偏差保证方案_20261204.md》（.workbuddy）。
- **CL-42-R1 开局链路纠偏**（数据先行，四门禁+F 结构口径）：
  - `data/maps/xuzhou_palace.json`：spawn (14,56)门口 → **(14,11) 御前**（ROM 复刻实证：序章终即置玩家于御前 M13 c14-15 面北；引擎御座基座 O/Q row9，玩家贴基座南二阁）；spawn 新增 **fx/fy 朝向配置**（(0,-1) 朝北=正对献帝，`SpawnDef` 加 `Fx/Fy`+Validate 四向单位向量校验，缺省 (0,1) 面南=既有行为不变）。
  - `data/chapters.json`：startX/Y (14,55) → **-1/-1 哨兵**（=本图 spawn，SSOT 唯一；与 ExitDef ToX/ToY=-1 同语义；Data.Validate 章节校验放行 -1）。
  - **W-01 御前 NPC 落位修复**（用户目击项「位置不是曹操」）：献帝 (13,17)→**(14,10)**、曹操 (14,17)→**(16,10)**——ROM 首帧献帝 sprite 5C-5F c14-15 M9.5-11.5 坐御座、曹操（推定）74-77 c16-17 御座东侧；NPC 贴基座南一阁（row10 御道红毯可走），1.25 格立绘上探 row8-9 与基座叠合=坐御座构图；侧侍朱灵(18,16)/路昭(18,17) 东列维持（引擎 zywx 帘幕带 rows12-15 阻断，cols18-19 仅 rows16-17 可走=ROM 侧侍带最近可走近似）。
  - **镜头调高（用户指令③落实）**：view.zoom 1.4→**0.5**（CL-40 一档步进废止）——FC 屏幕 256×240=32×30 瓦片/屏、玩家恒居屏内 13-15 行（复刻实证 §2.3 相机模型），引擎每屏 48×30 格=**FC 每屏 30 行 parity**；堂宽 30<48 → 横向整堂恒显。
  - **相机横向居中**：`MapScene.CameraOffset` 图幅窄于视口时（mx=0）偏移取负 half-gap（大堂居中，ROM scroll_x 恒定构图；城池 1440=视口仍恒 0、大地图滚动不变）；CL-41 运行时 [ ] 热键盘域 [0.5,4] 不变（0.5 即域底=默认值）。
  - **SelfTest 断言同步重写**（78→**79 PASS/0 FAIL**）：新增「CL-42-R1 开局落点=御前」断言（spawn 坐标/朝北/-1 哨兵/解析落点）；CL-03 宫殿站位改 (14,10)/(16,10) 并注 ROM 依据；CL-28 宫殿入口断言改御前出生+朝北；CL-34/40 相机断言重写为 0.5 parity（cell=30/48×30 格/相机 (270,0)/(270,840)）；CL-41 ⑤ offCfg (270,0) 与 ③ 步进链起点改 1.0（0.5=域底减步被钳回，域端粘滞断言替代）。
  - **验证**：dotnet build 0/0 · mono --import rc=0 · selftest 79P/0F · doc gate 187 键 DOC_GATE_OK · shotgate --ref 重建 11 张 + --check **11/11 PASS 0 差异**（5 宫殿视点全重建）· chain 全链走查（标题→…→序章 21 页→御前出生）· 御前构图 vs ROM 参照帧 clean00_ref_labeled 人工核对一致（献帝坐御座/曹操东侧/刘备面北在前/侧侍东列）· 导出新构建实跑（用户试玩中：御前出生→出宫→徐州城全图正常）。
- **CL-42-R2 序章插图参考原作重生**（用户指令④⑤⑥⑦；本地 ComfyUI anything-v5-PrtRE img2img）：
  - ROM 参照帧提取：story4 帧 screen_04640（桃园三兄弟：左张飞/中刘备/右关羽）/ screen_05090（张飞蓝袍挥拳+士兵旗帜）/ screen_05780（左董卓虬髯+右吕布束发盔）→ 裁切非黑bbox 存 `.workbuddy/tools/out/rom_refs/intro_*_rom.png`（399×255）并送入 ComfyUI input。
  - 工具：`.workbuddy/tools/comfy_sweep.py`（新增，通用种子变体扫射，参数仍取登记表 SSOT）；`comfy_gen.py` prepare_ref 增 **ref_mode=stretch**（宽幅参照不方裁、按生成尺寸放缩；像素参照改 **NEAREST** 保硬边——LANCZOS 平滑会糊面熔脸）。
  - 登记表 SSOT 修订：trio/zhangFeiBattle/dongZhuoLuBu 三条目 imagegen_cloud → **comfyui_local**（img2img ref=ROM 裁切、denoise 0.55→**0.40**、负面词重拟=去「solo/background/multiple boys」类禁令只留质量禁令）。
  - 两轮扫射择优（每资产 6 变体）：第一轮 denoise0.55+LANCZOS 被用户否决「不像人」；第二轮 NEAREST+0.40——ROM 参照 mean_abs 接近度 trio 27.8→12.4 / zhangfei 23.1→8.3 / dongzhuo 29.0→11.6，人工目检联络图择优：**trio_v00 / zhangFeiBattle_v01 / dongZhuoLuBu_v01**（seed 回填登记表 history）。
  - 资产落盘：`assets/intro/{trio,zhangFeiBattle,dongZhuoLuBu}.png`（840×504/1144×504/944×504）；IntroSequence 显示矩形同步新尺寸；Main.cs 增 `--shot=introseq<N>` 翻页视点（插图页实拍验证：页10/12/15 三构图与 ROM 一致）。
  - 工程坑（新，登记）：**Godot 导入缓存**——直接覆盖 assets/*.png 后不删 `.import` 重导，引擎仍渲染旧贴图（本次 _pg10 截图暴露）；纪律=替换贴图后必须删 *.import` 并跑一次 `--headless --editor --quit` 重导入再截图。
- **未落/下一步**：① 其余素材类（characters 140×140 立绘 22 张 / npc_roles / tiles 已 FC 直搬但需复查 / title 宝剑 logo）按 CL-42-R2 同管道排队重生（参照源=ROM 实证帧）；② F 门禁骨架（fidelity/scenes.json + fidelity_gate.py 结构层）待建；③ W-01 修复后 palace_throne/front/stripe 三视点 ref 已重建，CL-38 直搬残差基线未重测；④ doc gate 在 pathlint 输出含中文（broken 行）时有 UnicodeDecodeError 假崩（读子进程 stdout utf-8 硬解码）——0 broken 时不触发，待修（经验库候选）。

## 2026-12-04 · E-01 方案③执行（侧侍路人 NPC）+ 复刻保真比对模式改制（用户指令）+ 门禁假绿根因登记【P1】

- **背景**：E-01 按用户拍板 ②→③ 两步走，方案②（删除御前入队）完成后本批执行③。同会话用户连发四指令质疑复刻保真判定：「直接对比原作和当前复刻差异度，不要睁眼说瞎话」「差那么多为什么给pass」「后续按各个纬度比对列出差异度+评分」「分析为什么会把毫不相关的判定为复刻通过」→ 本批除③落地外，产出《原版vs引擎差异度比对_20261204.md》8 维度量化比对 + 根因分析，并登记 C-16/D-11。
- **方案③改动**（侧侍路人 NPC）：
  - `data/maps/xuzhou_palace.json`：新增 2 个 plain 路人 NPC——朱灵 (18,16)（face=zhuLing）+ 路昭 (18,17)（face=luZhao），落位于东侧可走毯带 cols 18-19 rows 16-17（FC 复刻版首帧侧侍 sprite 9C-9F/B4-B7 c18-19 M13.5-17.5 换算：MapScene 约定 NPC(X,Y)=脚踩格；两格均为可走织物格，NPC 不挡路）；对话=前置描写行 + 自报名——路昭台词取实测异写「我是露昭」verbatim，朱灵侧复刻版无直接取证 → 按 CL-19 文案纪律新拟路人寒暄级（「朱灵：我乃朱灵，陪侍圣驾。」）；NPC 不入队、不参与 join 链（E-01 方案②：triggers 维持 []）。
  - `scripts/Core/SelfTest.cs`：「CL-03 宫殿站位」断言扩写（非新增，断言总数仍 78）——覆盖 zhuLing(18,16)/luZhao(18,17) 坐标与 face 命中 characters.json、luZhao.Dialog 含「露昭」、zhuLing.Dialog 含「朱灵」、走查格扩 (18,16)/(18,17)；CL-29 死链门禁（NPC 头像命中贴图清单）同步覆盖新 NPC。
- **门禁假绿根因（本次实证，登记 C-16/D-11）**：① 四门禁语义全为「自指」——selftest=手写断言验我方约定、shotgate=当前渲染 vs 引擎自身 ref、doc gate=文档键；**无一测原作保真度**（D-11）；② 保真结论范围泛化（CL-38 子区 rect 一致→「结构100%对应」的过度外推）；③ 退出码假绿复犯（C-3→C-16）：当时误用的 standard 引擎（现 canonical mono console 引擎 = D:/SoftWare/Godot_v4.7.2/Godot_v4.7.2-stable_mono_win64_console.exe）为 standard 非 mono 构建，mono 项目场景加载全失败、游戏未启动而 rc 仍=0——本次受控实验实证，纪律=门禁固定 mono console 引擎 + rc 之外校验输出特征串。
- **比对模式改制（用户指令固化）**：《原版vs引擎差异度比对_20261204.md》按 8 维度（D1 几何/D2 瓦片/D3 御前 NPC 构图/D4 对话/D5 队伍/D6 门口事件/D7 序章文案/D8 UI）量化差异度 + 评分：**vs 原版总分 6.1 / vs 复刻参照版 6.5**；D3 御前 NPC 构图仅 4 分——W-01：引擎献帝/曹操落位 (13,17)/(14,17) 在御座基座以南 8 行（占御前区高 57%），与 FC 首帧 M11 坐御座构图不符，三修复方案已评分（推荐②上移御座带 ~8.4）**待用户拍板，确认前不动引擎**。比对纪律 6 条入档：分维度+量化+评分+双源证据；<7 必须修复或有意注记；门禁 PASS 只能称「自一致性 PASS」；双源自证无效；防假绿；滚动更新。
- **CL-56 ref 过期实证**：shotgate 今日首跑即暴露——CL-56 全身立绘升级（12-04 01:39 f8c3597）后 ref 拍于 12-03 18:46 已过期，5 个 map 视点 ~0.85% FAIL（diff 区 103×103=单立绘）→ `--ref` 重建 11 张 + 方案③ palace_stripe 4.1052%（新 NPC）一并固化；重跑 `--check` **11/11 PASS（changed=0.0000%）**。流程缺口登记：渲染形态变更必须触发 ref 重建。
- **验证**：dotnet build 0 警告 0 错误 · mono --headless --import rc=0 · **selftest 78 PASS / 0 FAIL**（扩写断言逐条核验 PASS，含 CL-29 新 NPC 头像死链校验）· doc gate 187 键 DOC_GATE_OK · shotgate 11/11 PASS。经验库新增 C-16（standard 引擎误用+rc=0 假绿）与 D-11（在案：御前 NPC 落位 8 格偏差三门禁全绿，自指判定无原作侧 oracle；修复=多维度差异度评分 + W-01 登记）。
- **未落**：W-01 御前 NPC 落位待用户决策（三方案已评分）；E-02 挂起项不变。


