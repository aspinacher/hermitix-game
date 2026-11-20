# 三国演义·万相书（rotk-myriad）

用 Godot 4（.NET/C#）复刻 FC《吞食天地2 诸葛孔明传》的学习型项目。机制忠实复刻，图形/音频/文案全部原创，不含任何原版 ROM 素材；原版 ROM 仅作本地合规研究对照（不入库、不分发，见 docs/07 §7）。

- 状态：v1.7（2026-11-20）——FC 复刻 P1 纹理 / P2 战斗 / P3 UI / P4 标题完成；星露谷 P-SD1/2/2c 职业造型与家具落地；方案组 docs/18-22（素材替换/更新联机/捏脸/多周目/排期）；一手 ROM 合规研究启动（docs/07 §7）
- 周目口径：一周目 = FC 内容完全复刻 + 高清渲染；二周目及以后 = 3D（docs/22）
- 技术栈：Godot 4.7.2 stable mono + .NET 8（Godot.NET.Sdk 4.7.2，程序集 RotkMyriad）
- 目标平台：Windows PC（最优先）→ macOS / Linux / Android / Android TV（P8 阶段）
- 操作：键盘默认（WASD/方向键 + Z 确认 X 取消 C 菜单 F5/F9 快存读），手柄即插即用，游戏内「按键设置」可重绑并持久化

## 目录

    rotk-myriad/
      docs/   00 文档地图 · 01 规划 · 02 架构 · 03 系统 · 04 流程 · 05 数据 · 06 路线 · 07 调研 · 11 美术 · 15 版本路线 · 16 流程机制 · 17 高清3D · 18-22 方案组
      game/   Godot 工程（RotkMyriad.csproj；scenes / scripts / data / assets）

## 快速开始（rotk-myriad 目录内执行）

    dotnet build game/RotkMyriad.csproj
    godot --path game
    godot --headless --path game -- --selftest

（godot 指本机 Godot 4.7.2 mono 可执行文件）

## 工作区约定

- 多游戏工作区，公共要求见 ../docs/00-公共游戏开发要求.md
- 开发流程硬约束（需求→方案→评审→实施→即时提交）见 docs/16-开发流程机制.md
- 每个可运行节点：git add -A && git commit && git push gitee main
