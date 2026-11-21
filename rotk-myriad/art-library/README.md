# art-library · 素材库索引 [现行 | 权威 | v1.1 | 2026-11-21]

> **定位**：不入 Godot 工程的图片素材库。当前游戏渲染 100% 程序化绘制（FcTile/FcChar/FcJob/FcFurniture/FcHd），本库**运行时零引用**；作为 AI 出图底稿、试验资产与未来风格包候选保存。接线路线见 docs/03-美术/素材体系与替换.md（P-AR1~4，评审待定）——届时按白名单键与规格迁入 game/art/packs/。
> 位置规范见 docs/04-工程/文件位置规范.md。

## 目录索引

| 目录 | 内容 | 数量 | 状态 |
|---|---|---|---|
| prompts/ | **出图工单**：prompt 批处理包（<类别>_prompts.csv/json/txt）+GENERATION_GUIDE+MASTER_INDEX（原 rotk-myriad/batch_prompts/，2026-11-21 归库） | 22 | 生产工单 |
| sprites/terrain/ | 地形贴图（草/路/山/林/水/桥等） | 99 | 未接线·候选 |
| sprites/ui/ | UI 元素图（窗口/图标/边框） | 40 | 未接线·候选 |
| sprites/buildings/ | 建筑贴图 | 17 | 未接线·候选 |
| sprites/characters/<键>/ | 职业与名将立绘/造型（archer/conscript/cavalry…+liubei/guanyu/zhugeliang 等人名目录） | ~200 | 未接线·候选 |
| sprites/props/ | 道具/物件图 | 9 | 未接线·候选 |
| sprites/effects/ | 特效帧图 | 7 | 未接线·候选 |
| sprites/.legacy-flat/ | 旧版平面风素材（v1.5 前遗留） | 15 | 遗留·仅存档 |
| sprites-pixel/ | 星露谷风职业造型试验图（版本路线图附二：保留为可选增强风格候选） | 44 | 试验·保留 |
| backgrounds/ | 战斗/过场/标题背景试验图（scenes_*） | 10 | 试验·保留 |

## 与大图分流的关系

单文件 >800KB 的大图不入 git（推送超时教训），本体在 `_releases/`（本地保留 + Gitee Release 页分发），本库存小图对照版。映射规则：art-library/<相对路径> ↔ _releases/<同相对路径>。

## 准入与命名

- 新增素材先落本库对应类别子目录，命名小写下划线（如 elite_infantry_02.png）；人名目录用拼音全小写。
- 出图工单（prompts/）与出图产物（sprites/ 等）同库分区：工单是输入、图是输出，流转见 docs/03-美术/出图Prompt工具书.md。
- 进运行时必须走素材体系方案（manifest 规格+准入校验），禁止直接往 game/assets/ 塞未接线图片（见 game/assets/README.md）。
