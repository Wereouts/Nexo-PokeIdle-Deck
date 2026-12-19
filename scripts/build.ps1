param([switch]$Publish)
$ErrorActionPreference='Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    dotnet restore PokeIdleDeck.sln --locked-mode --packages .nuget/packages
    if ($LASTEXITCODE -ne 0) { throw 'Restore falhou' }
    dotnet build PokeIdleDeck.sln -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Build falhou' }
    dotnet run --project tests/Deck.Tests -c Release --no-build --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Testes falharam' }
    if ($Publish) { & (Join-Path $PSScriptRoot 'publish.ps1') }
} finally { Pop-Location }
