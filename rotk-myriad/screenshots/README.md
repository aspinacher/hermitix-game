# screenshots · 验收截图索引 [现行 | 权威 | v1.1 | 2026-11-22]

> **定位**：版本路线图各节点验收截图（git 跟踪，按章分目录）。产出方式：Main.cs ShotFlow（`--shot` 模式显式传 pngPath），输出约定落到本目录。
> 位置规范见 docs/04-工程/文件位置规范.md。

## ch1 · 第一章徐州沉浮

| 文件 | 场景 | 验收点 | 状态 |
|---|---|---|---|
| shot_ch1_title.png | 标题画面 | FC 三层山水+LOGO+菜单质感 | 历史（系统字体版） |
| shot_ch1_title_v2.png | 标题画面（M1 字体后） | **缝合像素字体渲染**（LOGO/菜单/底注）——M1-F4 收口证据 | **现行** |
| shot_ch1_world.png | world1 大地图 | 野外 tile（草/路/山/林/水）+角色比例 1.5 格 | 现行 |
| shot_ch1_xuzhou_hd.png | 徐州城（高清块 v1） | FcHd 建筑立体/石墙/宫殿/树/灯 | 历史（商店块深灰问题版） |
| shot_ch1_xuzhou_hd_v2.png | 徐州城（高清块 v2） | 商店 3 格高（黑匾/双窗/砖基座）+角色 1.5 格+树 2 格修正后 | **现行·终验用** |
| shot_ch1_xuzhou_v2.png | 徐州城（FC 口径对照） | 与原版城内布局对照 | 现行 |
| shot_ch1_battle_arena.png | 遇敌决斗擂台 | 格线战斗区+木桩围栏+观众席+立绘/横排小兵/伤害数字 | 现行 |
| shot_ch1_intro_liubei_v1.png | 开场人物介绍卡（序章第一卡） | FcFace 刘备 48x48 原版像素复刻（44 号字初版布局） | 历史 |
| shot_ch1_intro_liubei_v2.png | 开场人物介绍卡（序章第一卡·像素锚点版） | FcFace 刘备 48x48 像素复刻 0/2304（高清化前的锚点数据版） | 历史 |
| shot_ch1_intro_guanyu_v1.png | 开场人物介绍卡（序章第二卡·像素锚点版） | FcFace 关羽 48x48 像素复刻 0/2304+原版文左头像右构图 | 历史 |
| shot_ch1_intro_zhangfei_v1.png | 开场人物介绍卡（序章第三卡·像素锚点版） | FcFace 张飞 48x48 像素复刻 0/2304（文案暂拟待校对） | 历史 |
| shot_ch1_intro_liuBei_v4.png | 开场人物介绍卡（序章第一卡·高清 v1） | FcFaceHd v1 初版（卡通化，被 v2 取代） | 历史 |
| shot_ch1_intro_guanYu_v4.png | 开场人物介绍卡（序章第二卡·高清 v1） | FcFaceHd v1 初版（卡通化，被 v2 取代） | 历史 |
| shot_ch1_intro_zhangFei_v4.png | 开场人物介绍卡（序章第三卡·高清 v1） | FcFaceHd v1 初版（卡通化，被 v2 取代） | 历史 |
| shot_ch1_intro_liuBei_v5.png | 开场人物介绍卡（序章第一卡·演义造型） | **FcFaceHd v2**：面如冠玉+两耳垂肩+浓眉温和眼+冠金箍垂带+白锦甲（原著/央视版口径） | **现行·终验用** |
| shot_ch1_intro_guanYu_v5.png | 开场人物介绍卡（序章第二卡·演义造型） | **FcFaceHd v2**：绿巾覆额巾结+面如重枣+卧蚕眉+丹凤眼+五绺长髯铺胸+绿袍金线甲 | **现行·终验用** |
| shot_ch1_intro_zhangFei_v5.png | 开场人物介绍卡（序章第三卡·演义造型） | **FcFaceHd v2**：黑缨盔+豹头宽额+环眼虹膜分色+怒眉额纹+燕颔虎须实心团 | **现行·终验用** |
| shot_ch1_introseq_s12.png | 序章三卡轮播链路 | NewGame→FcIntroSequence→第一卡（v2 造型）时序验证（introseq 模式 t=1s） | 现行 |

## ch2 · 第二章官渡之战

| 文件 | 场景 | 验收点 | 状态 |
|---|---|---|---|
| shot_ch2_jizhou.png | 冀州城 | 第二章渲染核对（复用全局口径） | 现行 |
| shot_ch2_baimapo.png | 白马坡 | 野战场景核对 | 现行 |
| shot_ch2_guanyu_road.png | 千里走单骑 | 长途路线场景核对 | 现行 |

## 命名与产出

- 命名：`shot_ch{N}_{场景}[_v{序}].png`；v 序仅用于同场景迭代（最新者标「现行」）。
- 产出：`dotnet run -- --shot <pngPath> [mapId x y]`，pngPath 写 `../screenshots/ch{N}/...`（cwd=game/）。
- 新章节建 ch{N}/ 子目录并在本 README 登记；废弃截图不删除，改标「历史」。

## gen · 生成系统验收（G2 起）

| 文件 | 场景 | 验收点 | 状态 |
|---|---|---|---|
| shot_gen_realm1.png | 秘境 gen_mp_0001（出生=出口格 13,27） | 程序生成洞窟：墙/地/井/灯/树/游方商人（紫标记）全渲染正确；出口落点标签「徐州·淮南」机制正确 | **现行**（G2 目验通过） |
| shot_gen_realm2.png | 秘境 gen_mp_0002（43,25） | Difficulty2 带同构渲染 | 现行 |
| shot_gen_realm3.png | 秘境 gen_mp_0003（27,13） | Difficulty3 带同构渲染 | 现行 |
| shot_gen_world_entry.png | world1 入口区（出生 5,3） | 三座秘境石碑 NPC+三个入口目的地名（秘境·试炼窟1/2/3）清晰可见 | **现行**（G2 目验通过） |
| shot_gen_workshop.png | 天工阁主菜单（ShotFlow workshop 分支） | FC 白框蓝底+金字标题+四项菜单高亮（召募新将/锻造神兵/选取名驹/离开） | **现行**（G3 目验通过） |

- 产出命令：godot(mono 窗口化) --path game -- --shot=<绝对png>,<mapId>,<x>,<y>（G2 起 gen 地图已并入 Db，ShotFlow 直达）。
