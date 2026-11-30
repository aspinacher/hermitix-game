$godot = 'D:/SoftWare/Godot_v4.7.2/Godot_v4.7.2-stable_mono_win64.exe'
$wd = 'D:/workspace/hermitix-game/rotk-myriad'
$p = Start-Process -FilePath $godot -ArgumentList '--path', 'game' -WorkingDirectory $wd -PassThru
Start-Sleep -Seconds 7
$alive = -not $p.HasExited
Write-Output ("ALIVE=" + $alive)
if ($alive) { Stop-Process -Id $p.Id -Force; Write-Output "KILLED_OK" } else { Write-Output ("EXITED_CODE=" + $p.ExitCode) }
