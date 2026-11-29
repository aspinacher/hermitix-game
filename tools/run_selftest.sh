#!/usr/bin/env bash
# 回归自检一键入口：先显式 dotnet build（保证程序集新鲜），再跑 mono selftest。
# 背景：Godot 内建 msbuild 可能漏拾取 C# 改动 → selftest 跑旧程序集出假 PASS（2026-11-29 实证两起）。
# 用法：tools/run_selftest.sh   （经 dev_env 执行，临时目录落在工作区 .tmp）
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
ROOT="$(pwd)"
ENGINE="/d/SoftWare/Godot_v4.7.2/Godot_v4.7.2-stable_mono_win64_console.exe"

tools/dev_env.sh dotnet build "$ROOT/rotk-myriad/game/RotkMyriad.csproj" | tail -3
tools/dev_env.sh "$ENGINE" --headless --path "$ROOT/rotk-myriad/game" -- --selftest 2>&1 | tail -2
