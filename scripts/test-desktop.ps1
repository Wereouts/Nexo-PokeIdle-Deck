param([switch]$Benchmark,[string]$Executable)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$exe=if($Executable) { (Resolve-Path -LiteralPath $Executable).Path } else { Join-Path $root 'src/Deck.Desktop/bin/Release/net10.0-windows/PokeIdleDeck.exe' }
if (!(Test-Path -LiteralPath $exe)) { throw 'Execute scripts/build.ps1 primeiro.' }
if($Benchmark) {
    $process=Start-Process -FilePath $exe -ArgumentList '--benchmark-local' -PassThru
    if(!$process.WaitForExit(600000)) { throw 'Benchmark excedeu dez minutos. Consulte a janela e os logs.' }
    Write-Output "Resultados: $(Split-Path $exe)/benchmarks"
} else {
    # Two independent processes verify on-disk browser cookie persistence.
    foreach($run in 1..2) {
        $started=[DateTime]::UtcNow
        $process=Start-Process -FilePath $exe -ArgumentList '--self-test' -PassThru
        if(!$process.WaitForExit(180000)) { throw 'Autoteste excedeu três minutos. Consulte selftest-progress.json.' }
        $resultPath=Join-Path (Split-Path $exe) 'selftest-results.json'
        if((Get-Item -LiteralPath $resultPath).LastWriteTimeUtc -lt $started) { throw 'Nenhum resultado novo foi gerado; não aceitar relatório de execução anterior.' }
        $report=Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json
        if(@($report.results | Where-Object status -ne 'PASS').Count -gt 0) { throw 'Autoteste reportou falhas.' }
        Start-Sleep -Seconds 2
    }
    New-Item -ItemType Directory -Force (Join-Path $root 'artifacts') | Out-Null
    Copy-Item -LiteralPath (Join-Path (Split-Path $exe) 'selftest-results.json') -Destination (Join-Path $root 'artifacts/selftest-results.json')
    Write-Output 'Autotestes passaram em duas execuções independentes.'
}
