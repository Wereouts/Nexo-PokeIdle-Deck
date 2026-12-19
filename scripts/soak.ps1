param([int]$Hours=24,[int]$IntervalSeconds=30)
$ErrorActionPreference='Stop'
if($Hours -lt 1 -or $IntervalSeconds -lt 5) { throw 'Use pelo menos uma hora e intervalo de cinco segundos.' }
$root=Split-Path $PSScriptRoot
$out=Join-Path $root ('artifacts/soak-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'.csv')
New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
$apps=@(Get-Process PokeIdleDeck -ErrorAction SilentlyContinue)
if($apps.Count -ne 1) { throw 'Abra exatamente um deck, autentique as contas e inicie a atividade antes do ensaio.' }
$deckPid=$apps[0].Id
$startedAt=$apps[0].StartTime
$until=[DateTime]::UtcNow.AddHours($Hours)
$previous=[DateTime]::UtcNow
'utc,processes,private_mb,working_set_mb,threads,handles' | Set-Content -LiteralPath $out
while($true) {
    $now=[DateTime]::UtcNow
    if(($now-$previous).TotalSeconds -gt 2*$IntervalSeconds+10) { throw 'Coleta interrompida. Ensaio incompleto.' }
    $previous=$now
    if((Get-Process -Id $deckPid -ErrorAction SilentlyContinue).StartTime -ne $startedAt) { throw 'Deck encerrou durante o ensaio.' }
    $tree=Get-CimInstance Win32_Process | Select-Object ProcessId,ParentProcessId
    $ids=[System.Collections.Generic.HashSet[int]]::new(); [void]$ids.Add($deckPid)
    do { $before=$ids.Count; foreach($p in $tree) { if($ids.Contains([int]$p.ParentProcessId)) { [void]$ids.Add([int]$p.ProcessId) } } } while($ids.Count -gt $before)
    $procs=@(Get-Process -Id @($ids) -ErrorAction SilentlyContinue)
    if(!($procs | Where-Object ProcessName -eq 'msedgewebview2')) { throw 'Nenhum WebView2 ativo no deck. Ensaio interrompido.' }
    $private=($procs | Measure-Object PrivateMemorySize64 -Sum).Sum/1MB
    $working=($procs | Measure-Object WorkingSet64 -Sum).Sum/1MB
    $threads=($procs | ForEach-Object {$_.Threads.Count} | Measure-Object -Sum).Sum
    $handles=($procs | Measure-Object HandleCount -Sum).Sum
    [string]::Join(',',(Get-Date).ToUniversalTime().ToString('O'),$procs.Count,$private.ToString('F2',[cultureinfo]::InvariantCulture),$working.ToString('F2',[cultureinfo]::InvariantCulture),$threads,$handles) | Add-Content -LiteralPath $out
    if($now -ge $until) { break }
    Start-Sleep -Seconds $IntervalSeconds
}
Write-Output "Ensaio concluído: $out. Verifique manualmente o progresso do jogo; a coleta não o comprova."
