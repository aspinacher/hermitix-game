$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class FocusWin {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
  [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr hwnd, bool altTab);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int cmd);
}
"@
$proc = Get-Process -Name 'Godot_v4.7.2-stable_mono_win64' -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $proc) { Write-Output "ERR no game"; exit 2 }
$hwnd = $proc.MainWindowHandle
[FocusWin]::ShowWindow($hwnd, 9) | Out-Null
Start-Sleep -Milliseconds 150
[FocusWin]::SwitchToThisWindow($hwnd, $false)
Start-Sleep -Milliseconds 350
$fg = [FocusWin]::GetForegroundWindow()
Write-Output ("hwnd=" + $hwnd + " foreground=" + ($fg -eq $hwnd))
