param(
  [int]$Count = 1,
  [int]$GapMs = 400,
  [string]$Mode = 'post'
)
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class WinKey {
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
}
"@
$proc = Get-Process -Name 'Godot_v4.7.2-stable_mono_win64' -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $proc) { Write-Output "ERR no game process"; exit 2 }
$hwnd = $proc.MainWindowHandle
for ($i = 0; $i -lt $Count; $i++) {
  if ($Mode -eq 'post') {
    [WinKey]::PostMessage($hwnd, 0x0100, [IntPtr]0x5A, [IntPtr]0) | Out-Null
    Start-Sleep -Milliseconds 60
    [WinKey]::PostMessage($hwnd, 0x0101, [IntPtr]0x5A, [IntPtr]-1073741824) | Out-Null
  } else {
    [WinKey]::SetForegroundWindow($hwnd) | Out-Null
    Start-Sleep -Milliseconds 150
    [WinKey]::keybd_event(0x5A, 0x2C, 0, [IntPtr]0)
    Start-Sleep -Milliseconds 60
    [WinKey]::keybd_event(0x5A, 0x2C, 2, [IntPtr]0)
  }
  Start-Sleep -Milliseconds $GapMs
}
Write-Output ("sent=" + $Count + " mode=" + $Mode + " hwnd=" + $hwnd)
