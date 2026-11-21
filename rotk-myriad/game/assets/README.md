# game/assets · 运行时资产准入 [现行 | 权威 | v1.0 | 2026-11-21]

> **准入规则**：进本目录的文件必须被运行时代码以 `res://assets/...` 引用。**禁止**把素材库底稿、验收截图、试验图放进这里（它们分别在 art-library/ 与 screenshots/，见 docs/04-工程/文件位置规范.md）。

## 当前状态（2026-11-21）

- 运行时图片引用：**零**（渲染全程序化绘制；project.godot 引用的 icon.svg 位于 game/ 根）。
- audio/、fonts/、tilesets/ 为 P6/P7 预留占位（公共开发要求 §1：fonts 必须内置开源 CJK 字体）。
- 运行时贴图未来按 docs/03-美术/素材体系与替换.md（P-AR1~4）落 `game/art/packs/<style>/`（manifest+准入校验），不经本目录。
