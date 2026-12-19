# Cria um administrador do Central TI (o primeiro, ou outro se todos perderam o acesso). So ASCII (PowerShell 5.1).
# Executar como Administrador no servidor. Pergunta nome, login e senha (a senha nao aparece na tela).
param([string]$Pasta = 'C:\CentralTI')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'comum.ps1')
Assert-Administrador

$conexao = Get-ConexaoDoServico
if (-not $conexao) { throw 'O servico CentralTI nao esta instalado (sem conexao configurada). Rode o instalar-servidor.ps1 antes.' }
$pastaDoServidor = Join-Path $Pasta 'servidor'

$anteriores = $env:ConnectionStrings__CentralTI, $env:ASPNETCORE_ENVIRONMENT
Push-Location $pastaDoServidor # a configuracao de producao (appsettings.Production.json) e lida da pasta atual
try {
    $env:ConnectionStrings__CentralTI = $conexao
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    & (Join-Path $pastaDoServidor 'CentralTI.Api.exe') criar-administrador
    if ($LASTEXITCODE -ne 0) { throw "O administrador nao foi criado (codigo $LASTEXITCODE)." }
}
finally {
    Pop-Location
    $env:ConnectionStrings__CentralTI, $env:ASPNETCORE_ENVIRONMENT = $anteriores
}
