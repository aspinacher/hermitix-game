Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class WCap2 {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
  public struct RECT { public int Left, Top, Right, Bottom; }
}
'@
function Shot($n) {
  $pr = Get-Process | Where-Object { $_.ProcessName -like '*godot*' -and $_.MainWindowTitle -ne '' } | Select-Object -First 1
  if (-not $pr) { Write-Output ('F' + $n + ': NO_WINDOW'); return }
  [WCap2]::SetForegroundWindow($pr.MainWindowHandle) | Out-Null
  Start-Sleep -Milliseconds 250
  $r = New-Object WCap2+RECT
  [WCap2]::GetWindowRect($pr.MainWindowHandle, [ref]$r) | Out-Null
  $w = $r.Right - $r.Left; $ht = $r.Bottom - $r.Top
  $bmp = New-Object System.Drawing.Bitmap($w, $ht)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $hdc = $g.GetHdc()
  [WCap2]::PrintWindow($pr.MainWindowHandle, $hdc, 2) | Out-Null
  $g.ReleaseHdc($hdc); $g.Dispose()
  $bmp.Save(('D:/workspace/hermitix-game/rotk-myriad/screenshots/probe2_' + $n + '.png'), [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
  Write-Output ('F' + $n + ': OK')
}
function Key($k) { $ws = New-Object -ComObject WScript.Shell; $ws.SendKeys($k) }
# console 版启动（stderr 可捕获）
$p = Start-Process -FilePath 'D:/SoftWare/Godot_v4.7.2/Godot_v4.7.2-stable_mono_win64_console.exe' -ArgumentList '--path','game' -WorkingDirectory 'D:/workspace/hermitix-game/rotk-myriad' -RedirectStandardError 'D:/workspace/hermitix-game/_stderr_capture.txt' -RedirectStandardOutput 'D:/workspace/hermitix-game/_stdout_capture.txt' -PassThru
Start-Sleep -Seconds 14
Shot 0_lang
Key '{ENTER}'; Start-Sleep -Seconds 2; Shot 1_menu
Key '{UP}'; Start-Sleep -Milliseconds 600; Shot 2_menu_new
Key '{ENTER}'; Start-Sleep -Seconds 3; Shot 3_intro1
Key 'z'; Start-Sleep -Seconds 2; Shot 4_intro2
Key 'z'; Start-Sleep -Seconds 2; Shot 5_intro3
Key 'z'; Start-Sleep -Seconds 2; Shot 6_chaptercard
Key '{ENTER}'; Start-Sleep -Seconds 3; Shot 7_after_chapter
Key '{ENTER}'; Start-Sleep -Seconds 2; Shot 8_map_or_gray
Key '{ENTER}'; Start-Sleep -Seconds 2; Shot 9_final
