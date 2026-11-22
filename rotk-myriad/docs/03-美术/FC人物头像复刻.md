# FC 人物头像复刻 · 原版像素级 [现行 | 权威 | v1.0 | 2026-11-22]

> **目标**：一周目 FC 开场人物介绍卡（吞食天地开场式样）头像 100% 复刻。数据自原版开场截图逐像素提取，非人工临摹；提取/验收全管线入库可复现。

## 1. 数据来源与框位

- 原版截图：`screenshots/orig_intro_3brothers.png`（256x240，用户提供的原版开场画面，**全图仅 4 色**：底黑/白/肤/红）
- 头像框位（48x48）：

| 武将 | 框位 (x,y) | 状态 |
|---|---|---|
| 刘备 liuBei | (16,16) | ✅ v1 已入库（FcFace.cs） |
| 关羽 guanYu | (192,96) | 待提取 |
| 张飞 zhangFei | (16,176) | 待提取 |

- 刘备像素基准：`screenshots/orig_face_liubei_48.png`（48x48 原生像素裁切）

## 2. 调色板（NesPal 注册）

原版开场头像 4 色组（fceumm 实测，2026-11-22）：`FaceBg #101010`（底/描边黑）· `FaceWhite #f8fcf8`（白/高光）· `FaceSkin #f8d4a8`（肤色）· `FaceRed #f87878`（红/冠缨袍）。FcFace 字符即索引：`'0'底 '1'白 '2'肤 '3'红`，'0' 透底不画。

## 3. 组件与管线

- `game/scripts/Scenes/FcFace.cs`：`FcFace`（48 行 x 48 字符像素数据 + 逐行 run-length DrawRect）+ `FcIntroCard`（黑底开场介绍卡：头像 u=8 锚定 (64,64)，右列三行介绍词，文案 LinesFor(id)）
- 提取：`python tools/fcface_extract.py <src.png> <x> <y> [--cs]` → 48 行索引串（直接生成 C# 数据，零人工转抄）
- 验收：`python tools/fcface_compare.py <shot.png> <ref48.png> <shot_x> <shot_y> <u>` → 0 不一致=完全复刻
- 截图模式：`godot --path game -- --shot=<png>,face[:liuBei],0,0`（ShotFlow face 分支）
- selftest 锚点：FcFace 数据完整性（48x48·色域 0-3）+ 刘备抄写保真（肤 644/红 471）

## 4. 验收记录（v1.0 已过）

- build 0 警 0 错 / mono import exit 0（清 .godot 缓存后，R-BUILD-4 顺序）/ selftest 85 PASS
- 截图：`screenshots/ch1/shot_ch1_intro_liubei_v1.png`
- 像素比对：**0/2304 不一致（像素级完全复刻）**

## 5. 后续节点

- [ ] guanYu / zhangFei 同源提取入 FcFace（框位见 §1，管线同 §3）
- [ ] 开场三卡串联（原版时序：刘备→关羽→张飞+过场文本）接入 NewGame 序章演出
- [ ] 对话/单挑场景头像位（FcWindow 内 48x48 缩放位）候选
