# 变更日志档案 · CL-074至CL-098-part2（按 UTF-8 字节 ≤15,000 重拆）

## 2026-12-06 · CL-85 城内宝箱补齐：14 箱全覆盖（野外+城内，Q-16 复核结论登记）【P1】

- **Q-16 取证结论**：ROM 城内 NT 全 tile 谱审计（112 种）= 全部建筑件（墙/柱/门/毯），**FC 宝箱=事件对象不占 BG tile**（印证 CL-12 的 trigger 化设计正确）；精确定位需事件表反汇编（深水区，排 P2）。
- **城内宝箱补齐（E 标注）**：xuzhou 民居旁+道具店侧 / world2 村内 / world3 城内通路 / world5 城内——**14 箱全可走**（野外 9+城内 5），奖励梯度 70-300 金+低级装备/恢复道具。
- **踩坑**：初版 2 箱落阻断格（F 房格/# 墙）→ 数据校验脚本拦下并移可走格。
- **门禁**：build 0/0 · selftest 84P/0F · doc gate OK · shotgate **21/21 PASS**。
## 2026-12-06 · CL-84 CL-13 役所預かり所落地：存取二级菜单+存档序列化+断言【P0】

- **GameState.Storage**（寄存袋 Dictionary）+ SaveDto.Storage + Serialize/Deserialize 同步（旧存档无字段=空，向前兼容）。
- **役所菜单三段化**：`記錄冒險（CL-05 两段式）/ 寄存行李 / 取回行李 / 离开`——寄存（背包→役所袋）与取回（役所袋→背包）各带列表循环+空袋提示；仅消耗品可寄存（装备类不入袋）。
- **CL-04 联动契约**：RemoveGeneral 注释已注明「Q-05 行李处置=CL-13 寄存」——离队者装备/行李走預かり所的机制底座就位。
- **selftest +1 断言**（存取双向+计数清理+序列化往返保持）→ **84P/0F**。
- **文案 +8 键**（store.deposit/withdraw/deposited/withdrawn/nothingDeposit/storageEmpty + save.depotMenu/save.record）。
- **门禁**：build 0/0 · selftest 84P/0F · doc gate OK · shotgate **21/21 PASS**。
## 2026-12-06 · CL-83 CL-08 计策地形制约落地：数据+战斗菜单过滤+2 断言【P0】

- **数据层**：`TacticDef.TerrainNeed`（plain/water/stone 三值白名单）；tactics.json 40 计补齐——火 5 计=plain（森/水不可）、水 5 计=water（需 '~' 邻近）、落石 5 计=stone（需 '^' 邻近）、回復/特殊 25 计无制约。
- **战斗层**：`BattleScene.TacticTerrainOk` 判定（地形串按战斗触发格地形字符）+ 战术菜单不可用项标「※」+ 选中即提示「此地形無法施展此計！」不释放不耗回合（※未装备语义同 M10 注意栏）。
- **selftest +2 断言**：terrainNeed 族完整（5/5/5+其余空）+ 需求值白名单 → **83P/0F**。
- **E 标注**：判定半径=相邻格（完整地形表 Q-10）。
- **门禁**：build 0/0 · selftest 83P/0F · doc gate OK · shotgate **21/21 PASS**。
## 2026-12-06 · CL-82 CL-16 宝箱机制落地：引擎扩展+5 图 9 箱数据+查验证【P0】

- **引擎扩展**：`ChestDef`（x/y/gold/items/note）+ `MapDef.Chests` 清单；`Data.Validate` 宝箱界内+道具死链校验；`MapScene.Investigate` 面向格开箱链（一次性旗标 `chest:X:Y`，金币/道具入账+文案）。
- **数据落地**（E 标注待 Q-16 取证回填）：world1 主路 1 箱 + world2/3/4/5 各 2 箱=**9 箱**，奖励梯度 80→300 金 + 低级装备/恢复道具，位置全可走。
- **踩坑**：① 旗标 API 名 GetFlag/SetFlag → 实为 HasFlag/AddFlag；② 玩家 tile 坐标在 State.X/Y（MapScene 无缓存字段）；③ 初版 4 箱落阻断格（F/^/T/#）→ 全部移到可走格。
- **门禁**：build 0/0 · selftest 81P/0F · doc gate OK · shotgate **21/21 PASS**（一次 ref + 一次 check）。
## 2026-12-06 · CL-81 六设施全覆盖：world2/3/4/5 城内开辟通路+役所/宿屋/武器/道具/训练/编成全落位【P0】

- **六设施 NPC 补齐**（CL-06 设施标准）：world2 补 weapon/item/training（村庄小铺）；world3 补全 4 类+城内通路开辟；world4 哨站补 4 类；world5 补 weapon；**xuzhou 补 formation（编成所老兵@16,12）**。
- **城内通路开辟**：world3 城 row16-17 x20-24+row18 x22-23（D 门向南）；world4 哨站 row7/9 x2-4——NPC/玩家可走进城。
- **覆盖验证**：world2/3/4/5 各 6-7 设施 NPC（六类全覆盖）+ xuzhou 6 类全+1 face NPC（关羽）。
- **对话文案**：设施对白按地域差异化（村庄铁匠铺/哨所旧兵/河北兵劣势）。
- **门禁**：build 0/0 · selftest 81P/0F · doc gate OK · shotgate **21/21 PASS**。
## 2026-12-06 · CL-80 五章开工：world5 黄河故道（ROM zone5 直提）+ 5 章全线闭环【P0】

- **zone5 实证**（grid col48-63）：bank36 山系西+28 林中+26 河东+24 城镇东南（与 zone3 同构镜像）→ 黄河故道。
- **world5.json**：32×20=西山系+中林带+东河独桥+东南城镇（含城内通路开辟）+ 道路网；NPC 3（流民/史書官/老板娘）+ 触发器 3（chapter5Start/battleBandit5 黄泽賊/world5Finish 犒军 600）+ 遭遇战（T~ rate6）。
- **链路**：world4 (28,10) ⇄ world5 (1,10)/(30,10)——**一章→二→三→四→五全线 warp 闭环**。
- **踩坑修复**：① NPC 初版站围墙/房格（史書官/老板娘）→ 开辟城内通路 x20-24 row16-17 + 南出口 → NPC 落可走格；② 敵将死链 shuiZei（monsters 无此 id）→ 换 shanZei/touMu；③ world5Finish 触发器初版在 D 门上 → 移城内通路。
- **chapters.json 注册 ch5**——**章节账目 5 章**。
- **shotgate +world5 视点：21/21 PASS**。
- **门禁**：build 0/0 · selftest 81P/0F · doc gate OK · shotgate 21/21。
## 2026-12-06 · CL-79 四章开工：world4 大山北麓（ROM zone4 全山系直提）+ 章节注册【P0】

- **坐标系修正**：world-grid 的 col= overview col/2（此前 zone3 分析多乘 2）。zone4 实证= overview col64-95 = bank38 主(64)+36 特例(48)+4 平原(15) = **纯山系世界**（无城镇/水/林）。
- **world4.json**：32×20 大山北麓=满幅山系+南北主谷道(=)+东横路+西哨站(F/D/G)+东缘林；spawn (12,10)；NPC 2（守兵/哨長depot）+ 触发器 3（chapter4Start/battleBandit4 山隘伏兵 3 敵/world4Finish 犒军 500）+ 遭遇战（^T rate7）。
- **链路**：world3 (30,10) ⇄ world4 (12,10)/出口 (30,10) 回 world3—— 一章→二→三→四全线 warp 闭环。
- **chapters.json 注册 ch4**——**章节账目 4 章**（序章+一二三四章）。
- **shotgate +world4 视点：20/20 PASS**（一次 ref + 一次 check）。
- **门禁**：build 0/0 · selftest 81P/0F · doc gate OK · shotgate 20/20。
## 2026-12-06 · CL-78 三章开工：world3 江北地界（ROM zone3 直提布局）+ 章节注册【P0】

- **ROM zone3 布局直提**（world-grid.csv 反推）：zone3 = 山系(bank36 特例改读 0x38)西 + 林带(bank28)中 + 淮河(bank26)东 + 城镇(bank24)东南 → 1:1 转译为我方 tile 字符布局。
- **world3.json**：32×20 江北地界=西北山系+中央林带+东河独桥+东南城镇（F/D/G）+ 道路网；spawn (2,10) 朝西；NPC 3（猎户/史書官/老板娘）+ 触发器 3（chapter3Start/battleBandit3 江北山賊脚本战/world3Finish 犒军 400）+ 遭遇战 1（江北野賊 T^）。
- **链路打通**：world2 山道 (30,8) → world3 (1,10)；world3 出口回 world2 (28,10)——一章→二章→三章全线 warp 闭环。
- **chapters.json 注册 ch3**（title=第三章/intro=story.ch3.enter/startMap=world3）——章节账目 3 章。
- **shotgate +3 视点**（world1/world2/world3 各一）：**19/19 PASS**（一次 ref + 一次 check）。
- **门禁**：build 0/0 · selftest 81P/0F · doc gate OK · shotgate 19/19。
## 2026-12-06 · CL-77 张飞/敌军捕获止损：8 次尝试终局登记（FC 机制实证+解锁路径）【P0】

- **止损升级执行**：累计 8 次驱动尝试（zf/zf2/zf3 桥北、jl 紀灵战、sweep 网格、tp/tp2 WRAM 传送、enc 遇敌 150 步）全部未能进入战斗场景 → 按纪律停止盲试，登记终态。
- **技术收获**：WRAM 传送法打通（玩家 tile 坐标 X=$0033/Y=$041F，base(49,32) 可任意传送）——这是可复用的取证基建。
- **FC 机制实证（重要）**：大地图只绘队长精灵（无尾随精灵）——张飞不存在「行走帧」，其形象仅在战斗/剧情/菜单；「敌军 13 帧 ROM 化」必须从战斗场景 CHR 提取。
- **解锁路径**：① 人工试玩到首战并存档→战斗 CHR 直提（最优）；② 反汇编战斗触发条件；③ 接受现状标注 E。
- **清理**：清理 6900+ 中间捕获文件（保留结论性 5 帧+hunt.txt）。
- **门禁**：未启动游戏；docs 更新。
## 2026-12-06 · CL-76 用户授权一次批量捕获：序章插图 ROM 化 + 宫殿-城-世界-桥-战全链数据入账【P0】

- **用户授权**：「一次批量捕获所有需要的数据」→ 单进程总探针（插图→宫殿→徐州→世界→桥北事件→紀灵战 6 相）。
- **序章插图 ROM 化**：捕获 p0_f2600/f4200/f5800 三插图帧（NES BG 立绘+文字）→ 256×240 全帧渲染 → 裁文字框（上 61%）→ 2× NEAREST=512×294 落 trio/zhangFeiBattle/dongZhuoLuBu（替换 ComfyUI 864×480）——**序章插图全部 FC 原作像素**。
- **侦错记录**：初版探针 PH0 与 PH1 帧序列冲突（PH0 推进序章后 PH1 的绝对帧 800-1900 已过→开局失效全军 vis=0）→ 改相对帧 base 修正；又发现 shotgate ref 库尺寸腐烂（历史遗留混合 804×502/1409×881）→ 全量重建 ref + check 一次计。
- **门禁**：build 0/0 · selftest 81P/0F · doc gate OK · shotgate **16/16 PASS**（一次 ref + 一次 check）。
- **缺口清单更新**：插图×3 ✅ 已 ROM 化；剩余=张飞事件帧（p4 全 vis=0=序章文字期 OAM 清空，需战斗后剧情节点的后续轮次）+ 13 敌军战斗帧（p5 58 帧=文字演出 NT 循环，战斗精灵帧未达）。
## 2026-12-05 · CL-75 续：world2 出入闭环（村口出口）+ 路线图章节账目更新【P1】

- **world2 三出口闭环**：(1,4) 东 inbound / (29,8) 山道 outbound / **(7,7) 村口门→world1**（打完残部可从村口直接回一章地图）。
- **路线图章节账目**（docs/方案文档/全章节复刻路线图-CL69.md）：序章✓ / 一章主线闭环 / 二章主链闭环+已注册 / 三章起未开工；素材状态同步（宫殿+城市 100% ROM，缺口=插图×3/张飞/敌军）。
- **门禁**：build 0/0 · selftest 81P/0F · doc gate OK（未启动游戏）。
## 2026-12-05 · CL-75 第二章注册入章节体系 + 序章插图取证结论【P0】

- **chapters.json 注册 ch2**（title=第二章/intro=story.ch2.enter/startMap=world2/-1 spawn）——「所有章节复刻」的账目从 1 章→2 章，二章事件链（chapter2Start→殘部×2→world2Finish）纳入章节框架。
- **序章插图取证结论（E 标注）**：replica_flow6/flow5 全扫=只有对话文字帧与宫殿 BG，**FC 序章插图为独立插图场景（mirror_v 切换）从未被捕获** → 插图 ROM 化必须插图场景捕获（禁测令下暂停，不偷跑）。
- **门禁**：build 0/0 · selftest 81P/0F · doc gate OK（均未启动游戏）。
- **剩余捕获缺口（不变）**：序章插图×3、张飞事件帧、13 敌军战斗帧——皆需一次授权批量捕获。
## 2026-12-05 · CL-74 续：城内 7 类设施 NPC 全部 ROM 化（补 inn/weapon/item/training/formation）【P0】

- ** continuity**：depot/plain（上批）之后，本轮补 inn/weapon/item/training/formation 5 个（徐州城/world2 实际使用的全部 role）。
- **素材来源**：徐州城捕获 OAM 的两组 NPC 瓦片（A=98-9b、B=B0-B3）+ flip 变体朝向（NES attr 位 hflip/vflip/pal）→ 64→60 缩放。7 个 md5 全异。
- **覆盖**：xuzhou 5 店铺（宿屋/武器/道具/训练/役所）+ world2 3 设施 + world1 守门兵/行脚商 = 城内 NPC 100% ROM。
- **诚实标注**：FC 原作各店铺老板本有不同立绘；本轮用同组瓦片 different-flip 复现「角色全部 ROM 像素」的统一画风（消除程序化矢量风），**不同店铺的个体差异=后续精修项**（E 标注）。
- **门禁**：build 0/0 · selftest 81P/0F · doc gate OK（未启动游戏）。

