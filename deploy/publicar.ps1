# Gera os pacotes de instalacao do Central TI. So ASCII (PowerShell 5.1). Executar na maquina de desenvolvimento,
# na raiz do repositorio (precisa do .NET SDK, do Node.js e dos user-secrets de desenvolvimento):
#   powershell -NoProfile -ExecutionPolicy Bypass -File deploy\publicar.ps1 -Servidor https://centralti.empresa.local
# Saida em artefatos\ (ignorada pelo git):
#   CentralTI-servidor\  servidor (autocontido: o servidor nao precisa do .NET instalado), migracoes e scripts
#   CentralTI-app\       app dos PCs (um executavel autocontido) e scripts
#   CentralTI-servidor.zip e CentralTI-app.zip
param(
    # O endereco que os PCs vao usar; vai para o centralti.json do pacote do app. Pode ser trocado na instalacao.
    [string]$Servidor = 'https://centralti.empresa.local'
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$saida = Join-Path $raiz 'artefatos'
$pacoteDoServidor = Join-Path $saida 'CentralTI-servidor'
$pacoteDoApp = Join-Path $saida 'CentralTI-app'

function Invoke-Passo([string]$descricao, [scriptblock]$comando) {
    Write-Host $descricao
    $ErrorActionPreference = 'Continue'
    $log = & $comando 2>&1
    if ($LASTEXITCODE -ne 0) { $log | Select-Object -Last 30 | ForEach-Object { "  $_" }; throw "Falhou: $descricao" }
}

if (Test-Path $saida) { Remove-Item $saida -Recurse -Force }
New-Item -ItemType Directory -Force $pacoteDoServidor, $pacoteDoApp | Out-Null
Push-Location $raiz
try {
    Push-Location (Join-Path $raiz 'src\centralti-web')
    try {
        Invoke-Passo '1/5 Painel web (tipos, testes e build)' { npm ci --no-audit --no-fund }
        Invoke-Passo '    build' { npm run build }
    }
    finally { Pop-Location }

    Invoke-Passo '2/5 Servidor (Release, win-x64, autocontido)' {
        dotnet publish src/CentralTI.Api -c Release -r win-x64 --self-contained true -p:DebugType=none -o (Join-Path $pacoteDoServidor 'servidor')
    }
    Remove-Item (Join-Path $pacoteDoServidor 'servidor\appsettings.Development.json') -ErrorAction SilentlyContinue

    Invoke-Passo '3/5 Migracoes do banco (executavel)' {
        dotnet tool run dotnet-ef migrations bundle --project src/CentralTI.Infrastructure --startup-project src/CentralTI.Api `
            --configuration Release --self-contained -r win-x64 --force -o (Join-Path $pacoteDoServidor 'migracoes\efbundle.exe')
    }

    Invoke-Passo '4/5 App Windows (Release, um executavel autocontido)' {
        dotnet publish src/CentralTI.Desktop -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true `
            -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o (Join-Path $pacoteDoApp 'app')
    }
    $endereco = ([Uri]$Servidor).GetLeftPart([UriPartial]::Authority)
    [IO.File]::WriteAllText((Join-Path $pacoteDoApp 'app\centralti.json'), '{ "servidor": "' + $endereco + '" }', (New-Object Text.UTF8Encoding($false)))

    Write-Host '5/5 Scripts, guia e arquivos .zip'
    Copy-Item (Join-Path $raiz 'deploy\servidor\*.ps1') $pacoteDoServidor
    Copy-Item (Join-Path $raiz 'deploy\app\*.ps1') $pacoteDoApp
    foreach ($pacote in $pacoteDoServidor, $pacoteDoApp) {
        Copy-Item (Join-Path $raiz 'docs\instalacao-servidor-windows.md') $pacote
        Compress-Archive -Path (Join-Path $pacote '*') -DestinationPath "$pacote.zip" -Force
    }
}
finally { Pop-Location }

''
'Pacotes prontos:'
Get-ChildItem $saida -Filter *.zip | ForEach-Object { "  $($_.FullName) ($([math]::Round($_.Length / 1MB)) MB)" }
"  endereco do servidor no app: $endereco"
