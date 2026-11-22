# FC 人物头像复刻 · 原版像素级 [现行 | 权威 | v1.1 | 2026-11-22]

> **目标**：一周目 FC 开场人物介绍卡（吞食天地开场式样）头像 100% 复刻。数据自原版开场截图逐像素提取，非人工临摹；提取/验收全管线入库可复现。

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

- `game/scripts/Scenes/FcFace.cs`：`FcFace`（48 行 x 48 字符像素数据 + 逐行 run-length DrawRect）+ `FcIntroCard`（黑底开场介绍卡：头像 u=8 锚定 (64,64)，右列三行介绍词，文案 LinesFor(id)）
- 提取：`python tools/fcface_extract.py <src.png> <x> <y> [--cs]` → 48 行索引串（直接生成 C# 数据，零人工转抄）
- 验收：`python tools/fcface_compare.py <shot.png> <ref48.png> <shot_x> <shot_y> <u>` → 0 不一致=完全复刻
- 截图模式：`godot --path game -- --shot=<png>,face[:liuBei],0,0`（ShotFlow face 分支）
- selftest 锚点：FcFace 数据完整性（48x48·色域 0-3）+ 刘备抄写保真（肤 644/红 471）

## 4. 验收记录

- **v1.1（2026-11-22）**：关羽/张飞同源提取入库（抄写锚点：关羽肤 252/红 293，张飞肤 302/红 353）；build 0 警 0 错+import exit 0+selftest **87 PASS**（+2 关张锚点）；三头像像素比对全部 **0/2304 完全一致**；关羽卡=原版文左头像右构图（FcIntroCard.PortraitLeftFor）；截图 shot_ch1_intro_liubei_v2 / guanyu_v1 / zhangfei_v1。**张飞卡文案原截图未含，按《三国演义》口径暂拟（豹头环眼 燕颔虎须/声若巨雷 势如奔马），待原版实拍校对。**
- v1.0（2026-11-22，刘备）：build 0 警 0 错 / import 0 / selftest 85 PASS；像素比对 0/2304；截图 shot_ch1_intro_liubei_v1（v2 起统一 40 号字/84 行距布局）

## 5. 后续节点

- [x] guanYu / zhangFei 同源提取入 FcFace（v1.1 ✅，比对 0/2304）
- [ ] 开场三卡串联（原版时序：刘备→关羽→张飞+过场文本）接入 NewGame 序章演出
- [ ] 对话/单挑场景头像位（FcWindow 内 48x48 缩放位）候选
