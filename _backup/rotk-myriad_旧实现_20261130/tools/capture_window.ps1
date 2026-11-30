
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class Win32Cap {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
  public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
$procs = Get-Process | Where-Object { $_.MainWindowTitle -ne '' -and $_.ProcessName -like 'godot*' }
if (-not $procs) { Write-Output 'NO_WINDOW'; exit }
foreach ($pr in $procs) {
  $h = $pr.MainWindowHandle
  $r = New-Object Win32Cap+RECT
  [Win32Cap]::GetWindowRect($h, [ref]$r) | Out-Null
  $w = $r.Right - $r.Left; $ht = $r.Bottom - $r.Top
  if ($w -le 0 -or $ht -le 0) { Write-Output 'BAD_RECT'; continue }
  $bmp = New-Object System.Drawing.Bitmap($w, $ht)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $hdc = $g.GetHdc()
  [Win32Cap]::PrintWindow($h, $hdc, 2) | Out-Null
  $g.ReleaseHdc($hdc); $g.Dispose()
  $bmp.Save('D:/workspace/hermitix-game/rotk-myriad/screenshots/user_report_current.png', [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
  Write-Output ('SAVED ' + $w + 'x' + $ht + ' title=[' + $pr.MainWindowTitle + ']')
}
