Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class WCap {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
  public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
function Shot($n) {
  $pr = Get-Process | Where-Object { $_.ProcessName -like '*godot*' -and $_.MainWindowTitle -ne '' } | Select-Object -First 1
  if (-not $pr) { Write-Output ('SHOT' + $n + ': NO_WINDOW'); return }
  [WCap]::SetForegroundWindow($pr.MainWindowHandle) | Out-Null
  Start-Sleep -Milliseconds 300
  $r = New-Object WCap+RECT
  [WCap]::GetWindowRect($pr.MainWindowHandle, [ref]$r) | Out-Null
  $w = $r.Right - $r.Left; $ht = $r.Bottom - $r.Top
  $bmp = New-Object System.Drawing.Bitmap($w, $ht)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $hdc = $g.GetHdc()
  [WCap]::PrintWindow($pr.MainWindowHandle, $hdc, 2) | Out-Null
  $g.ReleaseHdc($hdc); $g.Dispose()
  $bmp.Save(('D:/workspace/hermitix-game/rotk-myriad/screenshots/deploy_probe_' + $n + '.png'), [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
  Write-Output ('SHOT' + $n + ': ' + $w + 'x' + $ht + ' OK')
}
function Key($k) { $ws = New-Object -ComObject WScript.Shell; $ws.SendKeys($k) }
Start-Process -FilePath 'D:/SoftWare/Godot_v4.7.2/Godot_v4.7.2-stable_mono_win64.exe' -ArgumentList '--path','game' -WorkingDirectory 'D:/workspace/hermitix-game/rotk-myriad'
Start-Sleep -Seconds 14
Shot 0_title
Key '{ENTER}'; Start-Sleep -Seconds 2; Shot 1_after_confirm
Key 'z'; Start-Sleep -Seconds 2; Shot 2_z1
Key 'z'; Start-Sleep -Seconds 2; Shot 3_z2
Key 'z'; Start-Sleep -Seconds 2; Shot 4_z3
Key 'z'; Start-Sleep -Seconds 2; Shot 5_z4
Key 'z'; Start-Sleep -Seconds 2; Shot 6_z5
Key 'z'; Start-Sleep -Seconds 3; Shot 7_final
