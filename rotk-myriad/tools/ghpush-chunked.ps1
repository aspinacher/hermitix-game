$ErrorActionPreference='Continue'
Set-Location 'D:\WorkSpace\hermitix-game'
$localMain = git rev-parse HEAD
Write-Output ('local main = ' + $localMain)
$commits = @(git rev-list --reverse gitee/main..HEAD)
$total = $commits.Count
Write-Output ('ahead commits: ' + $total)
if($total -eq 0){ Write-Output 'NOTHING-TO-PUSH'; exit 0 }
# 里程碑索引：26/53/79/106（第 N 个提交，1-based）
$idx = @(26, 53, 79, $total)
function RealPushOk($c){
  for($i=1; $i -le 3; $i++){
    $null = git push github ($c + ':refs/heads/main') 2>&1
    if($LASTEXITCODE -eq 0){ return $true }
    Start-Sleep -Seconds 15
  }
  return $false
}
$allOk = $true
foreach($n in $idx){
  $c = $commits[$n - 1]
  $short = git log -1 --format='%h %s' $c
  Write-Output ('--- chunk at ' + $n + '/' + $total + ': ' + $short)
  if(-not (RealPushOk $c)){ Write-Output ('FAILED at chunk ' + $n); $allOk = $false; break }
  # 实证：远端 main 必须等于刚推的 c
  $remote = git ls-remote github refs/heads/main 2>$null
  $remoteSha = if($remote){ ($remote -split "\t")[0] } else { '' }
  Write-Output ('  pushed ' + $c.Substring(0,10) + ' remote-now ' + $remoteSha.Substring(0,[Math]::Min(10,$remoteSha.Length)) + ' match=' + ($remoteSha -eq $c))
  if($remoteSha -ne $c){ Write-Output 'REMOTE-MISMATCH'; $allOk = $false; break }
}
$final = git ls-remote github refs/heads/main 2>$null
$finalSha = if($final){ ($final -split "\t")[0] } else { '' }
Write-Output ('FINAL: remote-main=' + $finalSha.Substring(0,[Math]::Min(12,$finalSha.Length)) + ' local-main=' + $localMain.Substring(0,12) + ' equal=' + ($finalSha -eq $localMain))
Write-Output ('VERDICT: ' + $(if($finalSha -eq $localMain){'PUSH-VERIFIED'}else{'PUSH-INCOMPLETE'}))