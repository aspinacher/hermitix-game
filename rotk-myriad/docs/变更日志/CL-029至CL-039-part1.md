# 变更日志档案 · CL-029至CL-039-part1（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-02 · CL-39 期二·宫墙/红毯/大理石 W/K/P 全量 FC 直搬落地（26 汉字瓦片 + group 款族字段）【P1】

- **背景**：期一「未落」项落地——W 宫墙（10 值）/K 红毯（12 值）/P 汉白玉（原估 3 值）三族共 **1,410 格**仍用手绘近似资 carpet/marble/palaceWall，且字符池余 23 vs 期二需 25 的「差 2」待决策（cb89cd3，10 文件 +343/−254）。
- **关键口径裁定**：
  - **26 汉字（非 ASCII）承载瓦片语义**：W 10（墙垣堵垛堞墀墉埵堧陛）+ K 12（锦绣绮罗绫绢缎纨缯缂绒毡）+ P 4（瑜瑾璟璞，较期一预期 P 3 多 1——CC 瓦片双色组各占一字）。字符分配外置 `.workbuddy/tools/cl39_part2_pool.json`（候选 W13/K12/P4，反硬编码）；全部 CJK BMP 单 code unit + Windows 字体完整字形；瓦片字符仅作 data key（MapScene 按字符查 tiles.json 画 PNG，字符本身从不 DrawString）→ 无渲染/字体风险。
  - **tiles.json 增 `group` 款族字段**（W 宫墙/K 红毯/P 汉白玉）：南段镜像判据由「逐字符对称」升级为**族级判对称**——族内东西异字/异色 = FC 同图异色组实证容忍（如瑾=CC_g1 vs 瑜=CC_g0），例外白名单仍=FC 实证不对称处；Assets.cs 加载 group 字段。
  - **通行守恒硬断言**：1,410 格改写前后 blocked 格数一致（W=409 阻断 / K+P=1,001 可走）；保留区（非 W/K/P 格）逐格零交（NPC/触发/出口所踩格坐标语义不变）。
- **交付**：26 张贴图（`assets/tiles/fcTile_<值>_g<色组>.png`，60×60 逐像素量化 palette.json 后 NEAREST）；tiles.json +26/−3（+group 字段；删 carpet/marble/palaceWall 三旧资登记 69→92，CL-52 后 +`虚`=93）；xuzhou_palace.json 1,410 格 W/K/P→汉字（58×30 全网）；carpet/marble/palaceWall 三 PNG+import 按「不兼容旧代码」删除（期一实测三图零引用的处置落账）；SelfTest.cs CL-28 断言扩期二（正脸 256 + 期二 1,410 格 census 网格逐格比对 + 族级镜像族内容忍）；CL-30 通行集 +26 汉字。
- **保真**：生成器 gen_cl39_part2.py 全格自检——census 1,410 格逐一渲染 vs 所字符瓦片 60×60 比对 worst mean_abs=**0.0000/255**（阈值 1.0，未过禁止交付）+ 同块异源帧 xcheck；游戏内端到端沿用 CL-38/期一模板锚点口径。
- **门禁**（cb89cd3 时点）：build 0/0 · import 码 0 · `-- --selftest` **77 PASS/0 FAIL** · doc gate 186 键 DOC_GATE_OK · shotgate **10/10**（0 差异）；当前态复核 selftest 78P/0F · doc gate 187 键 OK（CL-51/52/53/54 后数据未再动）。
- **未落**：匾额 R/台体 87 等其余近似资产批量化转码（CL-39 建议排队项）；道具图标 21 张待界面接线不变。

## 2026-12-02 · CL-38 御座/前毯 FC 实证 1:1 直搬：视觉保真定量闭环【P1】

- **背景**：CL-36 御座族（V/X/Y/Z 四切片）与条纹毯 J 为手绘近似资产；用户目视发现渲染与 FC 原作差异巨大，质询「怎么验证通过的」——既往验证链只验引擎层自洽（几何/登记/色码/75 PASS/肉眼），**从未将成品与 FC 实证原图定量比对**。联网检索确认素材处置正路=硬件色板+最近邻+参考驱动转码；用户批准方案甲=FC 1:1 直搬。
- **关键口径裁定**：
  - **八分字符**（A/E/I/L/M/N/O/Q）取代四切片：FC 御座左右半**非镜像**（逐带一致率仅 64.1%–85.9%），单字符平铺两列丢失原作细节；
  - **双层保真证据链**：生成器内嵌自检（拼回 vs **逐格**放大基准，非整块——整块 16×32→120×240 与逐格 8×8→60×60 的 PIL NEAREST 列边界采样不一致 547px）+ 游戏内端到端归一化比对（1.5× NEAREST 渲染口径 + 0.9785 窗口缩放口径，剔除 sprite 遮挡）；
  - **色源纪律**：绘制色唯一来源 palette.json；FC 取证层 REF_PAL；御座/毯所用码两表一致，配色非差异来源。
- **交付**：8 张贴图（throne{Top,Back,Seat,Base}{L,R}.png 60×60）+ stripeCarpet 改 CB 直搬；tiles.json +8/−4（26 项）；xuzhou_palace.json rows6-9 cols14-15 八分；SelfTest.cs 12 处；shotgate 5 视点 ref 重拍固化。
- **保真结果**：生成器自检 throne/carpet 均 mean_abs=0.0000；游戏内端到端 excl-char mean_abs=13.197/255（御座 rect (661,221) 与相机公式推导 dx=0 dy=1 完全吻合；残差=双层缩放相位噪声+sprite 遮挡边缘，非资产差异；结构 100% 对应）。
- **门禁**：build 0/0 · import 码 0 · `-- --selftest` **75 PASS/0 FAIL** · doc gate DOC_GATE_OK · `shotgate.py --check` **SHOTGATE_PASS（5/5，0 差异）**。
- **派生修正（CL-37 沉淀）**：「headless 截图 GL 挂起 exit 124」为误判——SaveShot 有显式 headless 守卫，结构上 exit 0 静默无产物；截图必须窗口模式实跑（登记册 §4.13）。
- **未落**：匾额 R/台体 87 族/横栏杆等仍为近似资产，可按同生成器口径批量化转码（CL-39 建议）；道具图标 21 张待界面接线不变。

## 2026-12-01 · CL-32 贴图资产全量交付：50 张落盘 + 缺失报告断言改终态【P1】

- **背景**：CL-29 纪律要求素材=独立贴图文件、缺失只报清单不自绘替代；中间态 50 张贴图未落盘 → 地图/立绘/头像呈清屏灰（UI 家具层不受影响），selftest 的 CL-29 断言只能守「缺失被记录」。用户决策：**全量生成 50 张**补齐。
- **交付范围（50 张，拼图人工质检合格）**：瓦片 17（60×60 无缝可平铺： grass/road/bridge/door/wall/palaceWall/beam/eave/pillar/throne/marble/carpet/steps/gate/tree/mountain/water）；NPC 小人 7（60×60 透明： inn/weapon/item/training/depot/formation/plain）；头像 9（48×48 透明： liuBei/guanYu/zhangFei/dongZhuo/luBu/xianDi/caoCao/zhuLing/luZhao）；敌军立绘 13（140×140 透明： 9 敌将+4 贼）；序章插图 3（trio 840×500 / zhangFeiBattle 1140×500 / dongZhuoLuBu 940×500）；标题笔触 1（brush.png 904×12）。
- **生成管线（两步缩放保像素硬边）**：AI 1024×1024 原图 → LANCZOS 至 4 倍目标 → NEAREST 至精确目标尺寸 → 落盘 `res://` 清单路径；manifest 驱动（工具在 `.workbuddy/tools/`，**不入库**）。序章三图按实证帧号聚类内容取材，筆触按行扫描定真笔画范围（y103-152）裁带后用背景色抠透明。
- **双头伪影坑**：长 prompt 未强约束单主体时模型产出「镜像双生」头像（原始 1024 源图即如此）→ prompt 加 `exactly ONE single character / no duplication / no twin heads / no mirror` 重做 8 张后合格（xianDi 本就单体保留）。
- **CL-29 断言改终态（关键决策）**：原断言为「缺失非空」（中间态不变量）与资产交付后状态冲突 → 改「`Assets.Missing` 除加载链自测探针 `__probe__` 外必须为空」。**不能写「ReferencedArtPaths 全在盘」**——`Assets.cs` 175-178 行只把在盘路径收进 ReferencedArtPaths，缺失走 Missing，该判据同义反复（见红 bar ①）。
- **红 bar ×2（两次改法，第二次才命中——第一次鉴别力不足）**：
  - ① 第一版断言「ReferencedArtPaths 全在盘」：移走 water.png → **仍 74P/0F**（未命中）→ 查 Assets.cs 坐实同义反复，判据作废；
  - ② 第二版断言「Missing 除 `__probe__` 外为空」：再移走 water.png → `[FAIL] CL-29/32 贴图缺失报告`（74P→73P/1F）**命中** → 还原复跑 74P/0F。
- **截图回归（GUI 版引擎，CL-32 后状态）**：title 笔触/record/palace（瓦片+宝座+献帝/曹操头像）/world1（草地+树+城墙+城门）/battle,1 胜利帧（刘备立绘+HP 条）/introseq/chain 十帧全部点亮（50 张贴图的加载-渲染链全实证；宫殿此后构图按 CL-34 局部化）。
- **门禁**：build 0/0 · import 码 0（50 PNG 全部导入缓存）· selftest **74P/0F**（CL-29/32 终态断言；CL-34 后为 75P/0F）· doc gate OK（185 键）。
- **交付**：`rotk-myriad/assets/` 下 50 张 PNG；`scripts/Core/SelfTest.cs`（CL-29/32 断言改终态）；`docs/素材需求清单.md`（状态更新）；本文档条目。
- **未落**：道具图标 21 张（§7 预留，待界面接线）；生成管线的本机化见 CL-33（用户指令：改本机 ComfyUI）。

## 2026-12-01 · CL-34 相机视野配置化：宫殿局部呈现（view.zoom），比例对齐原作【P1】

- **背景（用户指令，连发四条收口）**：「调整相机位置、视野范围和地图/场景显示方式，使宫殿以局部可见的形式呈现……而不是直接渲染整个宫殿」（CL-34）→「视角内直接看到整个宫殿不合理，参考原作的做法」→「原作并没有展示大部分宫殿」→「完全参考原作的比例」。
- **勘查结论（改前）**：宫殿 24×15 格 ×60px=1440×900 **恰等于视口** → `CamOffset` 钳位上下限均为 0 → 相机恒 0 → 整殿平铺一屏：细节压缩丢失、构图怪异（外墙-檐带-殿堂全景挤压同帧）。相机滚动机制本身 CL-30 已存在，缺的是「图幅必须大于视口」的视野配置。
- **倍率口径裁定（实证）**：界面取证_20261201 §3 坐实原作画面=**32×30 NT 网格（256×240 合成屏）、瓦片 16×16 → 每屏横向 16 格**。1440 视口 ÷16 = **90px 有效格 = zoom 1.5**（瓦片/屏宽=1/16，与原作精确同比例）；zoom 1.5 下宫殿视口容纳 16×10/24×15 = **44% 面积**——不见整个宫殿、更不见大部分（满足「原作不展示大部分宫殿」）。曾按「更局部」试 2.0（12×7.5），但瓦片占比 8.3% 偏离原作 6.25%——**违反「完全参考原作的比例」**，回退 1.5。
- **变更点（工程）**：
  - `data/maps/*.json`：三图各加 `view.zoom`（**宫殿 1.5=局部可见**；徐州/大地图 1.0=CL-30 行为逐值不变）。
  - `Data.cs`：`MapViewDef{Zoom}` + `MapDef.View/ViewZoom`（未配置=1.0）；`Validate` 增 zoom 边界校验（**有限且 ∈[0.5,4]，NaN/∞ 显式拦**）。
  - `MapScene.cs`：相机数学提取静态纯函数 `CameraOffset(MapDef,playerWorldPx)`（selftest 与 _Draw 共用）；有效格=Cell×zoom；`_Ready` 设 `TextureFilter=Nearest`（放大像素贴图保硬边，FC 风貌）。
  - `Sprites.cs`：`Tile/Role` 绘制尺寸**改必填参数**（调用方传有效格；删除固定尺寸常量 NpcSize/TileSize，按不兼容旧代码纪律强制更新调用方）。
- **截图实证（GUI 版引擎，CL-34 终构建重拍全套）**：宫门出生点视角=刘备立于宫门前、红毯甬道向北、御座墙带与献帝/曹操在上方（左右建筑裁切出画=局部）；北上御座前（11,8）相机随之上移（450→315）=聚焦跟随；title/record/world1/battle,introseq/chain 十帧回归正常。
- **工程坑（探针缺陷，CL-34 顺手修）**：`--shot` 地图类 x/y 缺省传 **0**（非 -1）→ `EnterMap(palace,0,0)` 把玩家钉死在 (0,0) 墙格——历次宫殿截图中那个「贴住左上角的小头像」一直是玩家而非 HUD！改缺省 **-1**（落本图 spawn，复现真实进入；introseq/battle 的 x 语义按 `x>0` 判断不受影响）。
- **自检（74→75P/0F）**：+1 断言（CL-34）：zoom 解析三图值 / 宫殿有效格 90 与视口 16×10 / 44%<大部分 / 相机出生点钳位 (315,450) 与北上跟随 (315,315) / 城池 zoom1.0 相机恒 0 / 大地图滚动 (0,60) 不变 / zoom 0.2·8·NaN·∞ 逐一被 Validate 拦 / 1.5 放行 / null View=1.0。
- **红 bar ×1**：palace JSON zoom 1.5→1.0（模拟「整体渲染」回归）→ `[FAIL] CL-34 …`（74P/1F）命中，还原复跑 75P/0F。
- **门禁**：build 0/0 · import 码 0 · selftest **75P/0F** · doc gate（见当次提交记录）。
- **未落**：CL-08 地形语义表；Q-12（宫殿第一帧原作实证）仍挂起（倍率口径以 §3 屏幕/瓦片实证为据，非宫殿截图）。

