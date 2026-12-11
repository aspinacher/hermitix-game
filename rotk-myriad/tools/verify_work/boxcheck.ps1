param([string]$Path)
Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap($Path)
$crop = $bmp.Clone((New-Object System.Drawing.Rectangle(294, 546, 436, 216)), $bmp.PixelFormat)
$bright = 0
for($y=0;$y -lt 216;$y+=2){ for($x=0;$x -lt 436;$x+=2){ $c=$crop.GetPixel($x,$y); if(($c.R+$c.G+$c.B) -gt 300){ $bright++ } } }
$crop.Dispose(); $bmp.Dispose()
Write-Output ("bright_samples=" + $bright)
