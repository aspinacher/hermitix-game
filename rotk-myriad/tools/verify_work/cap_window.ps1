param(
  [Parameter(Mandatory=$true)][string]$OutPath,
  [string]$ProcName = 'Godot_v4.7.2-stable_mono_win64',
  [switch]$Foreground
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class CapWin {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hwnd, out RECT r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hwnd, ref POINT p);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
}
"@
$procs = Get-Process -Name $ProcName -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 }
if (-not $procs) { Write-Output "ERR no window for $ProcName"; exit 2 }
$p = $procs | Select-Object -First 1
$hwnd = $p.MainWindowHandle
if ($Foreground) { [CapWin]::SetForegroundWindow($hwnd) | Out-Null; Start-Sleep -Milliseconds 350 }
$wr = New-Object CapWin+RECT
[CapWin]::GetWindowRect($hwnd, [ref]$wr) | Out-Null
$ww = $wr.Right - $wr.Left; $wh = $wr.Bottom - $wr.Top
$bmp = New-Object System.Drawing.Bitmap($ww, $wh)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$hdc = $g.GetHdc()
$ok = [CapWin]::PrintWindow($hwnd, $hdc, 2)
$g.ReleaseHdc($hdc); $g.Dispose()
$cr = New-Object CapWin+RECT
[CapWin]::GetClientRect($hwnd, [ref]$cr) | Out-Null
$pt = New-Object CapWin+POINT; $pt.X = 0; $pt.Y = 0
[CapWin]::ClientToScreen($hwnd, [ref]$pt) | Out-Null
$ox = $pt.X - $wr.Left; $oy = $pt.Y - $wr.Top
$cw = $cr.Right - $cr.Left; $ch = $cr.Bottom - $cr.Top
$crop = $bmp.Clone((New-Object System.Drawing.Rectangle($ox, $oy, $cw, $ch)), $bmp.PixelFormat)

# fallback: if printwindow produced an all-black image, copy from screen
$dark = 0; $checked = 0
foreach($fx in 4,64,256,512,1000){
  foreach($fy in 4,64,256,512,900){
    if($fx -lt $cw -and $fy -lt $ch){
      $c = $crop.GetPixel($fx,$fy); $checked++
      if($c.R -eq 0 -and $c.G -eq 0 -and $c.B -eq 0){ $dark++ }
    }
  }
}
if($checked -gt 0 -and $dark -eq $checked){
  [CapWin]::SetForegroundWindow($hwnd) | Out-Null
  Start-Sleep -Milliseconds 400
  $shot2 = New-Object System.Drawing.Bitmap($cw, $ch)
  $g2 = [System.Drawing.Graphics]::FromImage($shot2)
  $g2.CopyFromScreen($pt.X, $pt.Y, 0, 0, (New-Object System.Drawing.Size($cw, $ch)))
  $g2.Dispose()
  $crop.Dispose()
  $crop = $shot2
  $ok = $ok.ToString() + "+screencopy"
}
$crop.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png)
$crop.Dispose(); $bmp.Dispose()
Write-Output ("printwindow=" + $ok + " win=" + $ww + "x" + $wh + " client=" + $cw + "x" + $ch + " off=" + $ox + "," + $oy + " -> " + $OutPath)