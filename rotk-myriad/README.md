# 三国演义·万象书（rotk-myriad）

用 Godot 4（.NET/C#）复刻 FC《吞食天地2 诸葛孔明传》的学习型项目。机制忠实复刻，图形/音频/文案全部原创，不含任何原版 ROM 素材；原版 ROM 仅作本地合规研究对照（不入库、不分发，见 docs/01-总览/调研/ROM解析.md）。

- 状态：v1.7（2026-11-21）——FC 复刻 P1-P4 完成；序章 framebuffer 基准实证；复刻机制 M1 工具链（libretro_runner/live）；设置菜单+配音方案待评审；文件落位治理完成（docs/04-工程/规范/文件位置规范.md）
- 周目口径：一周目 = FC 内容完全复刻 + 高清渲染；二周目及以后 = 3D（docs/02-设计/机制/多周目世界观.md，冻结）
- 技术栈：Godot 4.7.2 stable mono + .NET 8（Godot.NET.Sdk 4.7.2，程序集 RotkMyriad）
- 目标平台：Windows PC（最优先）→ macOS / Linux / Android / Android TV（P8 阶段）
- 操作：键盘默认（WASD/方向键 + Z 确认 X 取消 C 菜单 F5/F9 快存读），手柄即插即用，游戏内「按键设置」可重绑并持久化

## 目录

    rotk-myriad/
      docs/          01-总览 · 02-设计 · 03-美术 · 04-工程 · 05-方案 · 99-归档（入口 docs/README.md 文档地图）
      game/          Godot 工程（RotkMyriad.csproj；scenes / scripts / data / assets）
      art-library/   素材库（含 prompts/ 出图工单；运行时零引用）
      screenshots/   验收截图（ch{N}/ 按章）
      tools/         研究与构建工具链（python + .gd，见 tools/README.md）
      _releases/     大图分流（gitignore，走 Gitee Release 页）

## 快速开始（rotk-myriad 目录内执行）

    dotnet build game/RotkMyriad.csproj
    godot --path game
    godot --headless --path game -- --selftest

（godot 指本机 Godot 4.7.2 mono 可执行文件）

## 工作区约定

- 多游戏工作区，公共要求见 ../docs/00-公共游戏开发要求.md
- 开发流程硬约束（需求→方案→评审→实施→即时提交）见 docs/04-工程/规范/开发流程.md
- 会话续接：开场两读（git log -1 + docs/04-工程/状态/工位状态.md），续接真源=工位状态.md
- 每个可运行节点：git add -A && git commit && git push gitee main
