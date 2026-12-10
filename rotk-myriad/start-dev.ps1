# 吞食天地2 万象书 — Godot 开发启动脚本
# 作用：设置 DOTNET_ROOT（本机 dotnet 不在 PATH），再启动 Godot 编辑器
$ErrorActionPreference = "Stop"

$DOTNET = "D:\SoftWare\dotnet"
$GODOT  = "D:\SoftWare\Godot\mono\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe"
$PROJECT = Join-Path $PSScriptRoot "game"

if (-not (Test-Path $DOTNET)) { Write-Error "未找到 .NET SDK：$DOTNET"; exit 1 }
if (-not (Test-Path $GODOT))  { Write-Error "未找到 Godot：$GODOT"; exit 1 }

$env:DOTNET_ROOT = $DOTNET
$env:PATH = "$DOTNET;$env:PATH"

Write-Host "DOTNET_ROOT = $DOTNET"
Write-Host "启动 Godot 编辑器（项目：$PROJECT）..."
& $GODOT --path $PROJECT --editor $args
