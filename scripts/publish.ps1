$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    # A fresh staging directory prevents packaging profiles or diagnostic data from previous runs.
    $stage=Join-Path $PWD ('artifacts/staging/'+[guid]::NewGuid().ToString('N')+'/win-x64')
    dotnet publish src/Deck.Desktop -c Release -r win-x64 --self-contained true -p:RuntimeFrameworkVersion=10.0.16 -p:PublishSingleFile=false -p:PublishTrimmed=false -p:RestorePackagesPath="$PWD/.nuget/packages" -o $stage
    if ($LASTEXITCODE -ne 0) { throw 'Publicação falhou' }
    Copy-Item README.md,ARQUITETURA.md,REFERENCIAS.md,OTIMIZACOES.md,BENCHMARKS.md,EXTENSOES.md,TROUBLESHOOTING.md,THIRD-PARTY-NOTICES.md,VALIDACAO.md -Destination $stage
    Copy-Item licenses -Destination $stage -Recurse
    Copy-Item docs -Destination $stage -Recurse
    Copy-Item src/Deck.Desktop/Assets/Nexo.png -Destination (Join-Path $stage 'docs')
    (Get-Content README.md -Raw -Encoding UTF8).Replace('src/Deck.Desktop/Assets/Nexo.png','docs/Nexo.png') | Set-Content (Join-Path $stage 'README.md') -Encoding UTF8
    Set-Content -LiteralPath (Join-Path $stage 'portable.flag') -Value 'Dados locais em ./data. Remova antes da primeira execução para usar LocalAppData.' -Encoding UTF8
    $destination=Join-Path $PWD 'artifacts/portable'
    if(Get-Process PokeIdleDeck -ErrorAction SilentlyContinue | Where-Object Path -eq (Join-Path $destination 'PokeIdleDeck.exe')) { throw 'Encerre a versão portátil antes de atualizar.' }
    New-Item -ItemType Directory -Force $destination | Out-Null
    Copy-Item (Join-Path $stage '*') -Destination $destination -Recurse -Force
    Write-Output $destination
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath artifacts/PokeIdleDeck-win-x64.zip -Force
    Get-FileHash artifacts/PokeIdleDeck-win-x64.zip -Algorithm SHA256 | Format-List | Out-File artifacts/PokeIdleDeck-win-x64.sha256.txt -Encoding UTF8
} finally {
    if($stage -and (Test-Path -LiteralPath $stage)){
        $folder=Get-Item -LiteralPath (Split-Path $stage)
        if($folder.Parent.FullName -eq (Join-Path $PWD 'artifacts\staging') -and $folder.Name -match '^[a-f0-9]{32}$' -and !$folder.LinkType){
            Remove-Item -LiteralPath $folder.FullName -Recurse -Force
        }
    }
    Pop-Location
}
