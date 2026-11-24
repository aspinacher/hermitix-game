# screenshots · 验收截图索引 [现行 | 权威 | v1.10 | 2026-11-24]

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
| shot_ch1_introseq_s2.png | 序章三卡轮播链路 | t=2s 轮播推进验证（第二卡时序） | 现行 |
| shot_ch1_introseq_s5.png | 序章三卡轮播链路 | t=5s 轮播推进验证（第三卡时序） | 现行 |
| shot_ch1_introseq_s10_liuBei.png | 序章三卡轮播链路 | t=10s 轮播收敛验证（回第一卡） | 现行 |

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
| shot_gen_town.png | 城镇 gen_tw_0001 新丰集（出生=南门格 11,15） | G4 城镇布局生成：官署/店铺×3/客栈/铁匠铺/民居×3/岗楼×2+井灯树+掌柜/商人/居民 NPC+64px 近景瓦片+上下遮幅带+城门格落点 | **现行**（G4 目验通过） |
| shot_gen_town_entry.png | world1 城镇入口区 | 官府路牌 NPC+城镇入口格（14,2）+目的地名「新丰集」 | **现行**（G4 目验通过） |
| menu_workshop_v1.png | 天工阁主菜单（字段菜单入口） | FC 白框蓝底菜单链（字段菜单→天工阁） | **现行**（G3/G4 目验通过） |
| menu_fieldmenu_v1.png | 字段菜单（宿屋/编成/天工阁） | 字段菜单链含天工阁入口 | **现行**（G4 目验通过） |
| menu_fieldmenu_v2.png | 字段菜单（v2 微调） | 菜单定位/尺寸回归 | 现行 |
| shot_gen_smoke_workshop_menu.png | 天工阁冒烟（gen_smoke.py 驱动） | 标题→新游戏→徐州→掌柜→菜单链链路 | **现行**（G4 e2e 冒烟） |
| shot_gen_smoke_workshop_after.png | 天工阁冒烟·生成后 | 召募生成将后菜单态 | **现行**（G4 e2e 冒烟） |
| e2e_1_fieldmenu.png | e2e ①字段菜单 | 万相工坊 e2e 起点：字段菜单 | **现行**（G4 e2e） |
| e2e_2_workshop.png | e2e ②万相工坊主菜单 | 五类生成+万相图鉴+返回标题 | **现行**（G4 e2e） |
| e2e_3_build.png | e2e ③建筑与陈设 | 8 类形制+7 种陈设生成菜单 | **现行**（G4 e2e） |
| e2e_4_realm_msg.png | e2e ④秘境生成反馈 | 生成即注入世界图入口提示 | **现行**（G4 e2e） |
| e2e_5_maps_catalog.png | e2e ⑤地图图鉴 | 已生成地图清单（秘境+城镇） | **现行**（G4 e2e） |
| e2e_T1_tool.png | 万相工坊主菜单 | 五类生成计数（角色 26/地图 5/物品 32/坐骑 8/建筑陈设 2）+万相图鉴+返回标题 | **现行**（G4 e2e） |
| e2e_T2_char.png | 角色生成 | 5 架型×3 强度带选择 | **现行**（G4 e2e） |
| e2e_T3_gen.png | 角色生成结果 | 生成军师生平卡+聘金 | **现行**（G4 e2e） |
| e2e_T4_catalog.png | 万相图鉴 | 已生成角色清单 | **现行**（G4 e2e） |
| e2e_T5_list.png | 图鉴删除确认 | 单条删除菜单 | **现行**（G4 e2e） |
| e2e_T6_deleted.png | 删除后返回 | 删除即落盘反馈 | **现行**（G4 e2e） |
| e2e_T7_title.png | 返回标题 | 工具闭环回标题画面 | **现行**（G4 e2e） |
| e2e_D1_list.png | 图鉴清单 | 生成物一览（管理页） | **现行**（G4 e2e） |
| e2e_D2_entry.png | 进入图鉴 | 分类清单页 | **现行**（G4 e2e） |
| e2e_D3_deleted.png | 删除后清单 | 删除生效（清单计数减一） | **现行**（G4 e2e） |
| shot_facegen_seed.png | 捏脸渲染器·名家种子宫格（portraitgrid,0） | FaceParam 六种子（刘备/关羽/张飞/赵云/诸葛亮/黄忠）3×2 宫格：金箍冠垂带/重枣脸丹凤眼五绺长髯/黑缨盔环眼络腮/银盔亮银枪/纶巾羽扇鹤氅/苍巾苍髯大刀——眉/眼/鼻/口/须/须发冠全部分支渲染正确 | **现行**（F2 目验通过） |
| shot_facegen_random.png | 捏脸渲染器·随机 DNA 宫格（portraitgrid,1） | 种子 1717+i 随机配方 6 张：各参数组合同管线渲染无异常（v1 像素风，细节待用户目验精修） | **现行**（F2 目验通过） |
| shot_facemaker_guanYu.png | 捏颜台 UI·关羽种子面板（portraitmaker,0） | F3 捏脸 UI：左实时预览（重枣脸/丹凤眼/绿巾/五绺长髯/绿袍甲）+右参数 6 分页（脸型页 FaceW:52/FaceLen:60/Chin:40）+标题键位提示 | **现行**（F3 目验通过） |
| shot_facemaker_random.png | 捏颜台 UI·随机配方面板（portraitmaker,1） | 随机 DNA（巾帼+绿巾+长髯+长枪）：预览与参数行渲染正确，调参/翻页/随机链路就绪 | **现行**（F3 目验通过） |
| shot_assetedit_item.png | 素材编辑台·装备字段面板（assetedit,0） | GenWorkshopUi.OpenEditDemo 直开：名称/类别/攻/防/特效值/特效/售价/品级/专武绑定/描述十字段可调可改字 | **现行**（素材编辑台 v1 目验通过） |
| ui_title_v2.png | 标题画面（更名前留档） | 旧 LOGO「万相书」版标题（更名万象书+菜单流修复后待重拍） | 历史 |
| ui_studio_open.png | 角色工坊首版留档 | 早期工坊面板（合并迭代后待重拍） | 历史 |
| ui_studio_back.png | 角色工坊返回留档 | 早期工坊关闭路径（菜单流修复后待重拍） | 历史 |
| shot_mapedit.png | 地图编辑器·手绘秘境布景（mapedit,0） | 24×16 非世界图网格：双房+走廊+灯 'r'（金）+井 'W'（蓝）+出口红角标+白框光标+右调色板 22 瓦全列+元信息（图名/尺寸/光标） | **现行**（地图编辑器 v1 目验通过） |
| shot_mapedit_poi.png | 地图编辑器·POI 布景（mapedit,0） | POI 四类标牌实战位：青 NPC(4,4)/金宝箱(7,3)/红固定战(12,3)/蓝告示(15,5)+出口红角标+灯井；元信息「POI 4 处」 | **现行**（POI 编辑模式目验通过） |
| shot_poi_detail.png | POI 精修面板·NPC 字段检查器（mapedit,1） | NPC「邑中长老」(4,4) 六字段：姓名[Z改字]/职司客栈[←→选]/对话两句/赠金/赠粮+键位提示；叠于地图编辑器之上 | **现行**（POI 精修目验通过） |
| shot_encounter_detail.png | 遭遇区精修·格符 '.'（mapedit,2） | 六字段：触发字符集［←→切符］/敌将 Id 串 huangJinBing,shanYu［Z改字］/概率 10%/经验 30/赏金 20/遭遇名窟外游兵；整片地板红 tint（连片遭遇区） | **现行**（遭遇区编辑目验通过） |
| shot_mapedit_draft.png | 原版图底稿仿绘·world1（mapedit,3） | 世界图 40×28 深拷贝入编辑器：世界 8 瓦调色板（平地/草地/树林/山/水/路/桥/城）+标题「底稿仿绘·保存即另存为」+元信息出口 6/POI 11/遭遇 2 | **现行**（底稿仿绘目验通过） |

- 产出命令：godot(mono 窗口化) --path game -- --shot=<绝对png>,<mapId>,<x>,<y>（G2 起 gen 地图已并入 Db，ShotFlow 直达；F3 捏颜台用 mapId=portraitmaker，x=0 关羽/1 随机/2 张飞）。


## 过检/调查序列登记（2026-11-24 过检批次补登·R-IMG-1）

- deploy_probe_0~7_*.png — 部署探针序列（导出包启动验证 8 帧）
- probe2_0~9_*.png — 二轮探针（语言→菜单→新游戏→序章→章节卡→地图 10 帧·灰屏排查）
- towncam/ — 城内摄像机呈现目验 4 帧（world1/yingling/xuzhou_mid/xuzhou_gate）
- orig_hero_sprite_8x.png / orig_palace_2x.png — 原版比例对照采样（8×/2× 放大）
- user_report_current.png — 用户报告现状截图（城内呈现反馈附件）
- gen/ui_title_v2.png、gen/ui_studio_open.png、gen/ui_studio_back.png — 角色工坊入口流目验
- gen/shot_assetedit_item.png — 素材编辑台物品页目验
- gen/menu_fieldmenu_v1/v2.png、gen/menu_workshop_v1.png — 菜单流目验（v1/v2 迭代）
