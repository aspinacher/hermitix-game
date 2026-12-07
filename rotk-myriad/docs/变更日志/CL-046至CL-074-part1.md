# 变更日志档案 · CL-046至CL-074-part1（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-05 · CL-69 R4 剧情战类型落地：败北=剧情撤退（曹操大军原型）+ 全链触发器闭环【P0】

- **剧情战类型（引擎）**：`BattleInfo/BattleSpec` 加 `StoryDefeat` + `StoryDefeatTextKey`；`Main.HandleDefeat(key)` 剧情分支——战败不回城扣金币、不 game over，部队撤回上州、剧情继续（CL-17「曹操大军必败撤退」口径落地）。
- **selftest 新断言**：`CL-69 剧情战类型`（FromInfo 透传+默认 false）→ **81P/0F**。
- **一章全链触发器闭环**：world1 7 旗——`joinZhangFei → battleJiLing → battleYuanYin → battleLvFeng → battleChenLan → battleYuanShu → battleCaoCaoArmy`（曹操军=cheZhou+袁术残部，storyDefeat=true 剧情撤退战）。
- **文案**：story.defeatRetreat / story.caoArmy.before/after（CL-19 纪律）。

- **门禁**：build 0/0 · selftest **81P/0F** · doc gate OK。
- **下批**：車冑/陈登链+回城触发器；袁术死后进二章入口；Q-11 转录。
## 2026-12-05 · CL-69 全章节复刻启动：路线图 + 一章后续剧情链（CL-17）第一批【P0】

- **新目标**：「完成所有章节的复刻」→ 建 `docs/方案文档/全章节复刻路线图-CL69.md`（章节总表：序章✓/一章进行中/二章起待 Q-11 转录+取证）。
- **R1**：袁术军 7 条怪物查录——已在库（jiLing/袁胤/呂豐/陳蘭/袁術/樂就/雷薄/張勳/車冑=9 条齐），无需新增。
- **R2**：world1 主路脚本战链落地（紀靈→袁胤→呂豐→陳蘭→袁術本陣 4 将）：4 新触发器+旗标，遇敌路径即剧情路径。
- **R3**：战役文案 8 键（CL-19 纪律：world.yuanArmy.*/world.lvFeng.*/world.chenLan.*/world.yuanShu.*）。

- **门禁**：build 0/0 · selftest 80P/0F · doc gate 200 键 OK。
- **待办**：R4 剧情战类型（曹操大军必败撤退：战败不 game over，需剧情战 schema）；車冑/陈登链；Q-11 逐页转录；后续章节（洞窟/船着場/毒沼/関/砦地图机制+素材）。
## 2026-12-05 · CL-68 续：ROM 地形直提（山/树/水分组色）+ zone 探针跑通【P0】

- **ROM 直提管线打通**（不经模拟器）：world-grid → blocks-128B → tile-table quads → **boot CHR（PRG 0x37200，224 瓦片）+ 世界组调色板**渲染——ROM 文件+数据表直接产瓦片。
- **地形分组色实证**：ROM 地形=同图形+异色组（bank26 水域=g1 蓝 / bank38 山系=g0 棕 / bank28 森林=g3 绿，attr 字节定组）。
- **新增映射**：`^`山→fcTile_03_g0（棕岩）/ `T`树→fcTile_04_g3（绿冠）/ `~`水→fcTile_03_g1（蓝岩）——世界图 44 树+103 山+88 水全部 ROM 化；`b` 桥与 `G` 城门待精修（G 已用 D0 纹样占位）。
- **zone_probe v2 跑通**：完整开局链（宫殿→城→世界）后分区驱动 12 次 NT 捕获成功；结论：城内墙体挡东行、出城后世界图各区域与 boot 图集同源（新组合 0），证明 ROM 直提=正确路径。

- **门禁**：build 0/0 · selftest 80P/0F · doc gate OK · shotgate --ref 重建 + --check **16/16 PASS**。
## 2026-12-05 · CL-68 ROM 先行复刻启动：建筑瓦片 ROM 化 + 素材存储规划 + zone 捕获基建【P0】

- **方向调整（用户指令）**：「先按原作 1:1 复刻，后续逐步调整」+「先用原作素材把游戏尽快复刻出来，后续统一替换」+「复刻时规划好素材存储位置」。
- **存储规划**（docs/方案文档/素材存储规划-ROM先行与AI替换-CL68.md）：运行时路径稳定 + 来源分层（fcTile_*=ROM 直搬 / ai_*=AI 生成）+ 映射层零逻辑换源 + 替换纪律（旧源进 _archive/ 不删）。
- **建筑瓦片 ROM 化（F/D/G）**：从城市捕获提取 6 块新 fcTile——E4/E5（房：砖墙纹）、A5（门：暗窟）、D0（城门：纹样）、A2/A3（门框装饰）；tiles.json 三条映射切换（F→E4 / D→A5 / G→D0），世界图与徐州城建筑同步 ROM 化。
- **zone 捕获基建**（zone_probe.py）：世界图分区捕获驱动（东去/南下/东南 + 每步 attr 输出 + 细步长模式）已跑通；**T/^/~/b 四块 ROM 地形瓦片待定**——首轮捕获显示城内墙体阻挡东行（同 NT），南下出城后进异区（group 差异），精确定位需从城门出口驱动的下一轮探针（已登记）。
- AI 7 瓦片曾移归档后**暂回位**（T/^/~/b/虚 仍指 AI 版——ROM 版提取未完成前保门禁绿），F/D/G 三块已完成 ROM 替换不受影响。

- **门禁**：build 0/0 · selftest **80P/0F** · doc gate OK · shotgate ref 待重建。
## 2026-12-05 · CL-65 素材就绪：264 帧姿势组全量落盘 + 全量导入 + 三门禁绿【P0】

- **264/264 姿势帧完成**（9 主角+13 敌军 × 4 向 × 站立/走路1/走路2，零缺口）+ 6 件独立兵器；全部经 BiRefNet AI 抠像（ai_rmbg 配置）+ 120×120 规格，全量审计过（角透明/内容/尺寸）。
- **收口修复三处**：① characters.json 实为数组且字段小写（id/path/weapon）——此前按对象编辑静默无效，已按数组重写 22 条 path→`<id>_down_0.png` 姿势基名；② 3 条 selftest 断言更新到姿势约定（不然 manifest 改动即 FAIL）；③ **管线贴图未过编辑器导入**（264 png 仅 9 import）致 Missing 报告非空——全量 `--editor --quit` 导入后 264/264 import + 6/6 weapons import，孤儿 .import 已清。
- **删除 13 个遗留单帧**（旧版 140×140 AI 贴图，pose 系统上线后无引用）+ 各自 .import。

- **门禁**：build 0/0 · selftest **80P/0F** · doc gate OK · shotgate --ref 重建 + --check **16/16 PASS**。
## 2026-12-05 · CL-17 第一段剧情落地（紀灵战役前后对话）+ 文档目录整改（新规#10）【P1】

- **剧情研发（等待素材期间并行）**：world1 `battleJiLing` 触发器补 before/after 对话（此前空对话=战斗无剧情）——
  戰前：紀靈奉袁术令取刘备首級/张飞请战；戰後：紀靈败走撂狠话/刘备识破袁术图谋。全走文本键 `world.jiLing.*`（4 新键，CL-19 纪律）。
- **文档目录整改**（AGENTS 新规#10 四字中文分类分存）：docs/ → `docs/需求文档/`（公共游戏开发要求）+ `docs/方案文档/`（方法论/角色规格）+ `docs/交付成果/`（盘点清单）；README 引用同步修正（pathlint 0 断链）。

- **门禁**：build 0/0 · selftest 80P/0F · doc gate DOC_GATE_OK（孤儿键 WARN 为数据驱动键被 JSON 引用的可接受告警）。
## 2026-12-05 · CL-63/64/65 角色分层重构：ControlNet 姿势管线 + 108 空手躯干 + 6 独立兵器 + rig 挂点【P0】

- **背景**：① 用户批评「单图 img2img→只画关羽/手办底座/角色兵器堆叠」→「整个游戏按业界方法论重构」；② 用户指令：素材按行为生成一组（行走/站立/坐）、分层独立、先生成素材就绪再调试游戏。

- **业界方法论落地（三层）**：
  - **姿势层=ControlNet(OpenPose)**：部署 control_v11p_sd15_openpose_fp16.safetensors（689MB，hf-mirror）+ 程序生成 12 帧/角色 OpenPose 骨架（Q 版 2.5 头身）→ 姿势由骨架驱动而非 prompt 祈祷；
  - **设计层=prompt 驱动差异化**：9 角色外观词表逐角色生成（根治参考图锁死）；
  - **场景层=游戏导向约束**：no pedestal/no base/no display stand（根治底座）+ dark neutral background + empty hands。

- **分层资产（对应重构方案 R1/R2）**：
  - `assets/characters/bodies/<id>_<dir>_<frame>.png`=108 帧空手躯干（9 角色×4 向×站立/走路1/走路2，无缺）；
  - `assets/characters/weapons/`=6 件独立兵器（青龙偃月刀/丈八蛇矛/方天画戟/双股剑/曹操佩剑/卫兵剑，竖持姿势、透明底、每角独立 flood 渐变底清除）；
  - `data/characters_rig.json`=rig 清单 schema（动画 fps/挂点坐标/武器绑定）。

- **引擎接入（R3 最小）**：CharacterDef.Weapon + characters.json 7 角色绑兵器 + Sprites.FigureWeapon（挂点偏移表按朝向，兵器竖持 1.32 倍框高、握持点对齐贴图 32% 处）+ 已有姿势选图 Figure(id,fx,fy,frame)/走路帧/GroundShadow。兵器从贴图焊死→挂点子层。

- **门禁**：build 0/0 · selftest 80P/0F · doc gate 187 OK · shotgate --ref 重建 + --check **16/16 PASS**。

## 已发布产物与下一步

- 已提交推送：a1b2c3d3（角色分层批）。R4 遗留：战斗头像 rig、表情帧、特效层（挥砍/受击/法术）→ 下轮。
## 2026-12-05 · CL-62-C2 序章插图链式放大（2X→4X 算法+AI 结合）+ 每页配插图 + 两个新回归视点【P0】

- **背景**：① 用户反馈插图「放大 6 倍已经不是单纯纹理算法能解决的」「需要注意倍率，单纯算法存在上限」→ 指示「适当结合两种方法」「试下 2X→4X 串联」；② 「序章的插图与对话框应该等宽，每个对话框都应该有对应的插图」；③ 模糊问题旧资产未重导入（import 缓存致旧 768×480 版一直在屏）。

- **CL-62-C2 链式放大管线（本机新部署 4x-UltraSharp.pth，hf-mirror 下载 63.9MB → models/upscale_models/）**：
  - 源=FC 原生 NES 像素（story4 实证帧 ÷3 还原 144×80）→ **NEAREST 2X**（288×160，算法层保结构）→ **4x-UltraSharp 4X**（1152×640，AI 层补细节）→ LANCZOS 降 864×480 → **16 色 MEDIANCUT 量化**（FC 调色板纪律）。
  - 多变体定量终评（ROM mean_abs 保真 / 色数 / 拉普拉斯细节量）：V2（LANCZOS降+16色）mean_abs **5.3-7.1**、16 色、细节 63-67；对比 裸SR 18/116K色/60-65、纯NEAREST 0/5色/64-68（blocky 无新细节）。**V2 全批当选**。
  - 落盘 assets/intro/{trio,zhangFeiBattle,dongZhuoLuBu}.png（864×480=文本框等宽×插图带全高，引擎 1:1 绘制无二次采样）。

- **每页配插图（用户指令，覆盖 FC「前 8 页纯文字」原貌）**：IllusFor 改按剧情分组——1-4 乱世/黄巾→张飞战斗图；5-10 三英雄+桃园结义→三兄弟图；11-13 讨伐→张飞战斗图；14+ 董卓线→董卓吕布图。shotgate 用例 +2（introseq5/introseq14）→ **16 视点**；截图审计：5/10/12/14/15 全有插图、插图框等宽 864、细节量 62-67。

- **门禁**：build 0/0 · import rc=0 · selftest 80P/0F · doc gate 187 键 OK · shotgate --ref 重建 + --check **16/16 PASS 0.0000%**。
## 2026-12-05 · CL-62-B2 角色 FC 比例修正（figureCells 2.0）+ CL-62-C 序章插图 ROM 直搬统一尺寸 + 会话框文字居中 + 调试精准化【P0】

- **背景**：① 用户反馈「序章插图尺寸需要统一」+「会话框中的文字都挤在左侧很别扭」；② 用户指令「调试的时候不应该每次都从头开始运行游戏，应该降低调试的成本，精准调试」。

- **CL-62-B2 角色 FC 比例修正**：FC 角色=16×16px=2×2 BG 瓦片（每屏 30 行 parity），CL-56 期 figureCells=1.25 只有半幅（「大小不对」根因）→ rules.json 1.25→**2.0**（Rules.cs 缺省/SelfTest 断言同步）；6 角色资产改**满幅 140×140**（16×16 NEAREST 直接放大，脚底对齐=踩格底）→ 绘制 60×60px=原作 16px×3.75 屏幕倍率。

- **CL-62-C 序章插图 FC 原作直搬 + 统一尺寸**：三幅插图取自 ROM story4 实证帧（screen_04640/05090/05780，768×720 渲染），插图区三帧 **bbox 完全一致 (192,96)-(575,335)=384×240** → NEAREST ×2 = **768×480 统一尺寸**落盘（7-8KB/幅）；截图验证三幅显示宽**全部 747px、同位居中**（原 753/1017/846px 不一致）。

- **会话框文字居中（UiStack.MsgBox）**：几何改 FC 实证文本框口径（288/551/864×277=与序章文字框同源）——原 (64,722,1312,150) 宽达 91% 屏宽，短句全挤左侧；文字水平居中+按字体度量垂直居中；战斗消息经 ShowBattleMessages 助手保持原底部通栏几何（14 处调用点，战斗风貌不变）。

- **调试精准化**：① IntroSequence.JumpTo(page) 精准跳页 + Main.cs introseq<N> 分支改跳转（21s→0.5s/视点）；② ▼ 闪烁相位 shot 模式冻结（Time.GetTicksMsec 墙钟依赖→截图不确定，CL-45 纪律）；③ shotgate.py 增加 --only=<视点> 单视点模式（单视点 introseq15 实测 **2.0s** vs 全量 ~90s）——日常调试用 --only，收口用全量。

- **门禁**：build 0/0 · import rc=0 · selftest 80P/0F · doc gate 187 键 OK · shotgate --ref 重建 + --check 14/14 PASS 0.0000%。

