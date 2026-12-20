param([string]$Compiler = 'artifacts\setup\compiler\ISCC.exe')
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    if (!(Test-Path -LiteralPath $Compiler)) { throw 'Informe -Compiler com o caminho de ISCC.exe do Inno Setup 7.' }
    $stage = 'artifacts\setup\app'
    if (Test-Path -LiteralPath $stage) { throw 'Use uma pasta de compilação limpa. artifacts\setup\app já existe.' }
    New-Item -ItemType Directory -Path $stage -Force | Out-Null
    $bootstrap = 'artifacts\setup\WebView2.exe'
    Invoke-WebRequest -UseBasicParsing -Uri 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $bootstrap
    $signature = Get-AuthenticodeSignature $bootstrap
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '^CN=Microsoft Corporation,') {
        throw 'Assinatura do instalador WebView2 inválida.'
    }
    dotnet publish src/Deck.Desktop -c Release -r win-x64 --self-contained true -p:RuntimeFrameworkVersion=10.0.16 -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false -p:RestoreLockedMode=true -o $stage
    if ($LASTEXITCODE) { throw 'Falha ao publicar o aplicativo.' }
    foreach ($component in 'Core','WinForms','Wpf') {
        $xml = Join-Path $stage "Microsoft.Web.WebView2.$component.xml"
        if (Test-Path -LiteralPath $xml -PathType Leaf) { Remove-Item -LiteralPath $xml }
    }
    $unexpected = Get-ChildItem -LiteralPath $stage -Recurse -File -Force | Where-Object {
        $_.Extension -notin '.dll','.exe' -and $_.Name -notin 'PokeIdleDeck.runtimeconfig.json','PokeIdleDeck.deps.json'
    }
    if ($unexpected) { throw 'Arquivos inesperados na distribuição.' }
    & $Compiler /Q scripts\Nexo.iss
    if ($LASTEXITCODE) { throw 'Falha ao gerar o instalador.' }
    Get-FileHash artifacts\Nexo-Setup-x64.exe
} finally { Pop-Location }
