$ErrorActionPreference = 'Continue'
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class WinKey5 {
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
  [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr hwnd, bool altTab);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
}
"@
$proc = Get-Process -Name 'Godot_v4.7.2-stable_mono_win64' -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $proc) { Write-Output "ERR no game"; exit 2 }
$hwnd = $proc.MainWindowHandle
$ok = $false
for ($i = 0; $i -lt 12 -and -not $ok; $i++) {
  [WinKey5]::keybd_event(0x12, 0, 0, [IntPtr]0)   # ALT down (unlocks SetForegroundWindow)
  [WinKey5]::keybd_event(0x12, 0, 2, [IntPtr]0)   # ALT up
  Start-Sleep -Milliseconds 60
  [WinKey5]::SwitchToThisWindow($hwnd, $false)
  Start-Sleep -Milliseconds 120
  [WinKey5]::SetForegroundWindow($hwnd) | Out-Null
  Start-Sleep -Milliseconds 120
  $ok = ([WinKey5]::GetForegroundWindow() -eq $hwnd)
}
"focused=" + $ok + " attempts=" + ($i + 1)
if (-not $ok) { exit 3 }

function Tap([byte]$vk, [int]$gap = 350) {
  [WinKey5]::keybd_event($vk, 0, 0, [IntPtr]0)
  Start-Sleep -Milliseconds 70
  [WinKey5]::keybd_event($vk, 0, 2, [IntPtr]0)
  Start-Sleep -Milliseconds $gap
}
Tap 0x5A          # Z: title -> chapter1 story scene 1
Start-Sleep -Milliseconds 1200
Tap 0x78          # F9: apply crafted save (player/camera to 100,110)
Start-Sleep -Milliseconds 1500
Tap 0x74          # F5: autosave probe
Start-Sleep -Milliseconds 800
$savePath = Join-Path $env:APPDATA 'Godot\app_userdata\rotk-myriad\rotk_ch1.save'
"save content:"
Get-Content $savePath -Encoding UTF8
"fg_kept=" + ([WinKey5]::GetForegroundWindow() -eq $hwnd)
