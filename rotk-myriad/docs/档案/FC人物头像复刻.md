# 50-05 · FC 人物头像复刻 · 原版像素级 + 高清重绘 [现行 | 权威 | v1.3 | 2026-11-22]

> **目标**：一周目 FC 开场人物介绍卡（吞食天地开场式样）头像 100% 复刻 + 高清化。**高清口径（2026-11-22 用户定谳）**：高清=在原作基础上让角色形象展示更多细节——不是把 48x48 四色抖动原型放大（放大=抖动噪音块「一坨」），而是加料重绘：更高逻辑分辨率（120x120）、多阶调色、连贯 shading（去抖动）、细节笔触。**造型口径（2026-11-22 用户第二轮定谳）**：以《三国演义》原著外貌描写 + 94 版央视三国经典造型为基准——刘备「身长七尺五寸，两耳垂肩，双手过膝，目能自顾其耳，面如冠玉，唇若涂脂」· 关羽「身长九尺，髯长二尺，面如重枣，唇若涂脂，丹凤眼，卧蚕眉」· 张飞「身长八尺，豹头环眼，燕颔虎须，声若巨雷，势如奔马」。禁卡通化（v1 初版判「太丑」：须发线条化、眼型卡通、脸谱漂移）。

## 1. 数据来源与框位

- 原版截图：`screenshots/orig_intro_3brothers.png`（256x240，用户提供的原版开场画面，**全图仅 4 色**：底黑/白/肤/红）
- 头像框位（48x48）：

| 武将 | 框位 (x,y) | 状态 |
|---|---|---|
| 刘备 liuBei | (16,16) | ✅ v1 已入库（FcFace.cs） |
| 关羽 guanYu | (192,96) | ✅ v1.1 已入库（FcFace.cs） |
| 张飞 zhangFei | (16,176) | ✅ v1.1 已入库（FcFace.cs，文案暂拟待校对） |

- 刘备像素基准：`screenshots/orig_face_liubei_48.png`（48x48 原生像素裁切）

## 2. 调色板（NesPal 注册）

原版开场头像 4 色组（fceumm 实测，2026-11-22）：`FaceBg #101010`（底/描边黑）· `FaceWhite #f8fcf8`（白/高光）· `FaceSkin #f8d4a8`（肤色）· `FaceRed #f87878`（红/冠缨袍）。FcFace 字符即索引：`'0'底 '1'白 '2'肤 '3'红`，'0' 透底不画。

## 3. 组件与管线

- `game/scripts/Scenes/FcFace.cs`：`FcFace`（48 行 x 48 字符像素数据 + 逐行 run-length DrawRect，原版 4 色抖动原型锚点数据）+ `FcIntroCard`（黑底开场介绍卡：高清槽位 u=3 → 360x360，右列三行介绍词，文案 LinesFor(id)，构图 PortraitLeftFor）
- **`game/scripts/Scenes/FcFaceHd.cs`（v1.2 高清重绘组件）**：120x120 逻辑像素程序化绘制（R/C/E/A/L/Strand 基元），FcFaceHd.Draw(d, cell, u, id)；已收录 liuBei/guanYu/zhangFei；绘制色全部注册于 NesPal 高清头像色阶（Ink/SkinLit~Deep/RedLit~Deep/Hair*/Gold*/Green*/Armor*/Steel*/Mouth*/Leather）
- 提取：`python tools/fcface_extract.py <src.png> <x> <y> [--cs]` → 48 行索引串（直接生成 C# 数据，零人工转抄）
- 验收：`python tools/fcface_compare.py <shot.png> <ref48.png> <shot_x> <shot_y> <u>` → 0 不一致=完全复刻
- 截图模式：`godot --path game -- --shot=<png>,face[:liuBei],0,0`（ShotFlow face 分支）
- selftest 锚点：FcFace 数据完整性（48x48·色域 0-3）+ 刘备抄写保真（肤 644/红 471）+ 关/张抄写保真 + **FcFaceHd id 白名单 + Grid==120**（v1.2）
- 验收口径分层（v1.2 起）：4 色原型锚点仍用 fcface_compare 判 0/2304；**高清重绘不适用逐像素一致**（信息量已超原版），验收=selftest 锚点+shot 目验+原版形制对照（双翼盔/绿巾长须/环眼吼口等身份特征保留）

## 4. 验收记录

- **v1.3（2026-11-22·演义造型重绘节点）**：v2 设计判「太丑」→按原著外貌描写+94 央视版造型（孙彦军/陆树铭/李靖飞）重绘三头像：刘备=冠玉面+**两耳垂肩**（长耳叶垂至颌）+金箍冠垂带+浓眉温和眼+白锦甲红里；关羽=绿巾覆额巾结飘带+**面如重枣**（RedJujube 基色）+**卧蚕眉**（粗圆深褐）+**丹凤眼**（细长半阖威仪）+**五绺长髯铺胸**（5 束实体粗须丝+HairHi 提丝）+绿袍金线甲；张飞=黑缨盔红缨+豹头宽额+**环眼**（虹膜 IrisBrown 分色+高光）+怒眉额纹+**燕颔**（收颌成形）+**虎须**（实心虬须团盖颌+须卷弧）。去卡通化要点：须发盔缨一律实体团块/粗须丝；眼型按身份分化（温和/威仪/暴睁）；脸型三分法定位五官；新增 NesPal 三色（RedJujube/BrowDeep/IrisBrown）。selftest 89 PASS；截图 _v5；introseq t=1s 链路验证通过（NewGame→轮播→第一卡 v2）。
- v1.0（2026-11-22，刘备）：build 0 警 0 错 / import 0 / selftest 85 PASS；像素比对 0/2304；截图 shot_ch1_intro_liubei_v1（v2 起统一 40 号字/84 行距布局）

## 5. 后续节点

- [x] guanYu / zhangFei 同源提取入 FcFace（v1.1 ✅，比对 0/2304）
- [x] 开场三卡串联（FcIntroSequence 轮播+NewGame 接线，随 v1.2 节点落盘；introseq 截图模式可用 `--shot=<png>,introseq,<秒>,0`）
- [ ] 对话/单挑场景头像位（FcWindow 内高清头像缩放位）候选
- [ ] 高清头像细节轮迭代（用户目验反馈驱动）
