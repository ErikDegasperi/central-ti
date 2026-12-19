# Instala ou atualiza o app do Central TI no PC, para o usuario do Windows que executa (sem precisar de
# Administrador). So ASCII (PowerShell 5.1). Executar de dentro da pasta do pacote (CentralTI-app):
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\instalar-app.ps1 -Servidor https://centralti.empresa.local
# Sem -Servidor, usa o endereco gravado no pacote pelo publicar.ps1 (centralti.json).
# Instala em %LOCALAPPDATA%\Programs\CentralTI, cria o atalho no menu Iniciar, liga o "Iniciar com o Windows"
# (CA-24: abre ja na proxima entrada no Windows; respeita quem ja desligou) e abre o app.
param(
    [string]$Servidor = '',
    [string]$Pasta = (Join-Path $env:LOCALAPPDATA 'Programs\CentralTI'),
    [switch]$NaoAbrir
)
$ErrorActionPreference = 'Stop'
$pacote = $PSScriptRoot
$origem = Join-Path $pacote 'app\CentralTI.Desktop.exe'
if (-not (Test-Path $origem)) { throw "Pacote incompleto: $origem nao existe. Use a pasta gerada pelo deploy\publicar.ps1." }

if (-not $Servidor) {
    $doPacote = Join-Path $pacote 'app\centralti.json'
    if (Test-Path $doPacote) { $Servidor = ([IO.File]::ReadAllText($doPacote) | ConvertFrom-Json).servidor }
}
$endereco = $null
if (-not [Uri]::TryCreate($Servidor, [UriKind]::Absolute, [ref]$endereco) -or $endereco.Scheme -ne 'https') {
    throw 'Informe o endereco do servidor com https (ex.: -Servidor https://centralti.empresa.local).'
}

# O app aberto trava o executavel: fecha (o usuario reabre pelo atalho, ou o script abre no fim).
$exe = Join-Path $Pasta 'CentralTI.Desktop.exe'
Get-Process CentralTI.Desktop -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | ForEach-Object {
    $_.Kill(); $_.WaitForExit(10000) | Out-Null
}

New-Item -ItemType Directory -Force $Pasta | Out-Null
Copy-Item $origem $exe -Force
$json = '{ "servidor": "' + $endereco.GetLeftPart([UriPartial]::Authority) + '" }'
[IO.File]::WriteAllText((Join-Path $Pasta 'centralti.json'), $json, (New-Object Text.UTF8Encoding($false)))

# Atalho no menu Iniciar
$atalho = Join-Path ([Environment]::GetFolderPath('Programs')) 'Central TI.lnk'
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($atalho)
$link.TargetPath = $exe
$link.WorkingDirectory = $Pasta
$link.Description = 'Central TI: alertas de demandas'
$link.Save()

# Iniciar com o Windows: o mesmo valor que o app grava (HKCU\...\Run, "CentralTI"); ligado por padrao, salvo se o
# usuario ja desligou no menu da bandeja.
$preferencia = (Get-ItemProperty 'HKCU:\Software\CentralTI\Desktop' -Name IniciarComWindows -ErrorAction SilentlyContinue).IniciarComWindows
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if ($preferencia -eq 0) {
    Remove-ItemProperty $run -Name CentralTI -ErrorAction SilentlyContinue
    $inicio = 'desligado (escolha do usuario)'
}
else {
    Set-ItemProperty $run -Name CentralTI -Value "`"$exe`""
    $inicio = 'ligado'
}

"Central TI instalado em $Pasta"
"  servidor: $($endereco.GetLeftPart([UriPartial]::Authority))"
"  atalho: $atalho"
"  iniciar com o Windows: $inicio"
if (-not $NaoAbrir) { Start-Process $exe; '  app aberto (fica na bandeja do Windows)' }
