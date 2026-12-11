$ErrorActionPreference = 'Continue'
$VW = 'D:\WorkSpace\hermitix-game\tools\verify_work'

# 0) clean slate
Stop-Process -Name 'Godot_v4.7.2-stable_mono_win64' -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1

# 1) crafted save: player near map origin so the story box (49,145)-(207,223) enters the 256x240 view
$savePath = Join-Path $env:APPDATA 'Godot\app_userdata\rotk-myriad\rotk_ch1.save'
'{"storyFinished":false,"battleWon":false,"battleStage":0,"playerX":100,"playerY":110,"liubeiHp":120}' | Out-File -FilePath $savePath -Encoding ascii -NoNewline
"save crafted: " + (Test-Path $savePath)

# 2) launch
$env:DOTNET_ROOT = 'D:/SoftWare/dotnet'
$env:PATH = 'D:/SoftWare/dotnet;' + $env:PATH
Start-Process -FilePath 'D:\SoftWare\Godot\mono\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe' -ArgumentList '--path','D:\WorkSpace\hermitix-game\rotk-myriad\game'
Start-Sleep -Seconds 8
$p = Get-Process -Name 'Godot_v4.7.2-stable_mono_win64' -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $p) { "ERR no window"; exit 2 }
$hwnd = $p.MainWindowHandle
"hwnd=$hwnd"

# 3) focus + Z (start story) + F9 (load crafted save -> camera to origin) + F5 (save probe)
[WinKey4]::SwitchToThisWindow($hwnd, $false) 2>$null
if (-not ('WinKey4' -as [type])) {
  Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class WinKey4 {
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
  [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr hwnd, bool altTab);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
}
"@
}
[WinKey4]::SwitchToThisWindow($hwnd, $false)
Start-Sleep -Milliseconds 250
$fg = ([WinKey4]::GetForegroundWindow() -eq $hwnd)
"focused=" + $fg
if (-not $fg) { "ABORT not focused"; exit 3 }

function Tap([byte]$vk, [int]$gap = 350) {
  [WinKey4]::keybd_event($vk, 0, 0, [IntPtr]0)
  Start-Sleep -Milliseconds 70
  [WinKey4]::keybd_event($vk, 0, 2, [IntPtr]0)
  Start-Sleep -Milliseconds $gap
}
Tap 0x5A          # Z: title -> chapter1, story scene 1 starts
Start-Sleep -Milliseconds 1200
Tap 0x74          # F9?? no - F5=0x74; F9=0x78
Start-Sleep -Milliseconds 600
Tap 0x78          # F9: apply crafted save (camera to 100,110)
Start-Sleep -Milliseconds 1500
Tap 0x74          # F5: autosave probe (should now write playerX=100)
Start-Sleep -Milliseconds 800
"save content:"
Get-Content $savePath -Encoding UTF8
"fg_kept=" + ([WinKey4]::GetForegroundWindow() -eq $hwnd)
