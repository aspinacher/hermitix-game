param(
  [Parameter(Mandatory=$true)][int]$Vk,
  [int]$Count = 1,
  [int]$GapMs = 300,
  [int]$HoldMs = 0
)
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class WinKey4 {
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
  [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr hwnd, bool altTab);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
}
"@
$proc = Get-Process -Name 'Godot_v4.7.2-stable_mono_win64' -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $proc) { Write-Output "ERR no game process"; exit 2 }
$hwnd = $proc.MainWindowHandle
[WinKey4]::SwitchToThisWindow($hwnd, $false)
Start-Sleep -Milliseconds 200
$fg1 = ([WinKey4]::GetForegroundWindow() -eq $hwnd)
if (-not $fg1) { Write-Output "ABORT: game not foreground, nothing sent"; exit 3 }
for ($i = 0; $i -lt $Count; $i++) {
  [WinKey4]::keybd_event([byte]$Vk, 0, 0, [IntPtr]0)
  if ($HoldMs -gt 0) { Start-Sleep -Milliseconds $HoldMs }
  [WinKey4]::keybd_event([byte]$Vk, 0, 2, [IntPtr]0)
  Start-Sleep -Milliseconds $GapMs
}
$fg2 = ([WinKey4]::GetForegroundWindow() -eq $hwnd)
Write-Output ("keybd_event vk=0x" + $Vk.ToString("X") + " count=" + $Count + " fg_ok=" + $fg1 + " fg_kept=" + $fg2)
