$ErrorActionPreference='Continue'
Set-Location 'D:\WorkSpace\hermitix-game'
$localMain = git rev-parse HEAD
Write-Output ('local HEAD = ' + $localMain)
# 1) 探 github 可达性 + 取远端 main
$lr = git ls-remote github refs/heads/main 2>&1 | Select-Object -First 2
if($LASTEXITCODE -ne 0){ Write-Output 'WINDOW-CLOSED: github 不可达，稍后再试'; exit 1 }
$remoteSha = if("$lr" -match '^([0-9a-f]{40})'){ $Matches[1] } else { '' }
Write-Output ('github main = ' + $(if($remoteSha){$remoteSha.Substring(0,10)}else{'(空仓)'}))
# 2) 计算待推提交列表（基准=github 自己，不是 gitee）
$list = @()
if($remoteSha){ $list = @(git rev-list --reverse $remoteSha..HEAD) }
else { $list = @(git rev-list --reverse HEAD) }   # 空仓=全量历史分段
$total = $list.Count
Write-Output ('待推提交 ' + $total + ' 个（按 30/段 分 ' + [int][Math]::Ceiling($total/30) + ' 段）')
if($total -eq 0){ Write-Output 'ALREADY-SYNCED'; exit 0 }
# 3) 分段推 + 每段 ls-remote 对 SHA 实证
$chunkSize = 30
$allOk = $true
for($s = 0; $s -lt $total; $s += $chunkSize){
  $n = [Math]::Min($s + $chunkSize, $total)
  $c = $list[$n - 1]
  $short = git log -1 --format='%h' $c
  $ok = $false
  for($i = 1; $i -le 3; $i++){
    $null = git push github ($c + ':refs/heads/main') 2>&1
    if($LASTEXITCODE -eq 0){ $ok = $true; break }
    Start-Sleep -Seconds 10
  }
  if(-not $ok){ Write-Output ('FAILED at ' + $n + '/' + $total + ' (' + $short + ')'); $allOk = $false; break }
  $chk = git ls-remote github refs/heads/main 2>$null
  $chkSha = if("$chk" -match '^([0-9a-f]{40})'){ $Matches[1] } else { '' }
  if($chkSha -ne $c){ Write-Output ('MISMATCH after chunk ending ' + $short); $allOk = $false; break }
  Write-Output ('chunk ' + $n + '/' + $total + ' OK -> ' + $short)
}
# 4) 终判：远端 main == 本地 HEAD
$fin = git ls-remote github refs/heads/main 2>$null
$finSha = if("$fin" -match '^([0-9a-f]{40})'){ $Matches[1] } else { '' }
Write-Output ('VERDICT: ' + $(if($finSha -eq $localMain){'PUSH-VERIFIED'}elseif(-not $allOk){'PUSH-STOPPED（重跑本脚本可续传，已推段不重传）'}else{'PUSH-MISMATCH'}))