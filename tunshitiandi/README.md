# 吞食天地·复刻版（TSTD）

用 Godot 4（.NET/C#）复刻 FC《吞食天地》（卡普空 1989，Destiny of an Emperor）的学习型项目。机制忠实复刻，图形/音频/文案全部原创，不含任何原版 ROM 素材。

- 状态：v0.2 · P1 引擎核心完成（docs/06）
- 技术栈：Godot 4.7.2 stable mono + .NET 8（Godot.NET.Sdk 4.7.2）
- 目标平台：Windows PC（最优先）→ macOS / Linux / Android / Android TV（P8 阶段）
- 操作：键盘（WASD/方向键 + Z 确认 X 取消 C 菜单 F5/F9 快存读）与手柄（十字键/A/B/Start/L1+R1/左摇杆）默认支持；游戏内「按键设置」可自定义重绑定并持久化

## 目录

    tunshitiandi/
      docs/   00 文档地图 · 01 项目规划 · 02 技术架构 · 03 系统设计 · 04 流程设计 · 05 数据规范 · 06 开发路线 · 07 调研笔记
      game/   Godot 工程（scenes / scripts / data / assets / export）

## 快速开始

    dotnet build D:/workspace/hermitix-game/tunshitiandi/game/TunShiTianDi.csproj
    D:/SoftWare/Godot_v4.7.2/Godot_v4.7.2-stable_mono_win64_console.exe --path D:/workspace/hermitix-game/tunshitiandi/game
    D:/SoftWare/Godot_v4.7.2/Godot_v4.7.2-stable_mono_win64_console.exe --headless --path D:/workspace/hermitix-game/tunshitiandi/game -- --selftest

## 工作区约定

D:/workspace/hermitix-game 为多游戏工作区，每游戏一子目录；公共要求见 ../docs/00-公共游戏开发要求.md。
