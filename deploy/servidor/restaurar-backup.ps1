# Restaura um backup do banco do Central TI. So ASCII (PowerShell 5.1). Executar como Administrador no servidor.
# APAGA o banco atual e o substitui pelo do arquivo; antes, faz um backup do atual em <pasta do arquivo>\antes-da-restauracao.
# Para o servico durante a restauracao e o inicia de novo. Pede a senha do usuario postgres.
#   .\restaurar-backup.ps1 -Arquivo D:\Backups\CentralTI\centralti-20261026-230000.dump
param(
    [Parameter(Mandatory = $true)][string]$Arquivo,
    [string]$PastaDoPostgres = 'C:\Program Files\PostgreSQL\18\bin',
    [Security.SecureString]$SenhaDoPostgres,
    [string]$EnderecoDoServidor = '',
    # So para testes: restaurar em outro banco, sem o servico. A conexao no formato do servico.
    [string]$Conexao = '',
    [switch]$SemServico
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'comum.ps1')
if (-not $SemServico) { Assert-Administrador }
if (-not (Test-Path $Arquivo)) { throw "Arquivo nao encontrado: $Arquivo" }

if (-not $Conexao) { $Conexao = Get-ConexaoDoServico }
if (-not $Conexao) { throw 'Sem conexao: o servico CentralTI nao esta configurado.' }
$partes = Get-PartesDaConexao $Conexao
Assert-NomeSql $partes.Database
Assert-NomeSql $partes.Username
if (-not $SenhaDoPostgres) { $SenhaDoPostgres = Read-Host 'Senha do usuario postgres do PostgreSQL' -AsSecureString }
# Nome diferente do parametro: o PowerShell nao diferencia maiusculas, e a mesma variavel tipada recusaria o texto.
$textoDaSenhaDoPostgres = ConvertTo-TextoDaSenha $SenhaDoPostgres

$resposta = if ($SemServico) { 'RESTAURAR' } else { Read-Host "O banco '$($partes.Database)' sera APAGADO e substituido pelo backup. Digite RESTAURAR para continuar" }
if ($resposta -ne 'RESTAURAR') { 'Cancelado.'; exit 1 }

Write-Host '1/4 Backup do banco atual'
$antes = Join-Path (Split-Path $Arquivo -Parent) 'antes-da-restauracao'
& (Join-Path $PSScriptRoot 'backup.ps1') -Destino $antes -Dias 3650 -PastaDoPostgres $PastaDoPostgres -Conexao $Conexao
if ($LASTEXITCODE -ne 0) { throw "O backup do banco atual falhou; nada foi alterado. Veja $antes\backup.log." }

Write-Host '2/4 Parando o servico'
if (-not $SemServico) { Stop-Service $NomeDoServico; (Get-Service $NomeDoServico).WaitForStatus('Stopped', '00:01:00') }

Write-Host '3/4 Restaurando'
$pg = @{ pastaDoPostgres = $PastaDoPostgres; servidorDoBanco = $partes.Host; porta = $partes.Port; usuario = 'postgres'; senha = $textoDaSenhaDoPostgres; banco = 'postgres' }
Invoke-Psql @pg -sql "DROP DATABASE IF EXISTS `"$($partes.Database)`" WITH (FORCE);" | Out-Null
Invoke-Psql @pg -sql "CREATE DATABASE `"$($partes.Database)`" OWNER `"$($partes.Username)`" ENCODING 'UTF8' TEMPLATE template0;" | Out-Null
Invoke-Psql @pg -sql "REVOKE CONNECT, TEMPORARY ON DATABASE `"$($partes.Database)`" FROM PUBLIC; GRANT CONNECT, TEMPORARY ON DATABASE `"$($partes.Database)`" TO `"$($partes.Username)`";" | Out-Null
$ErrorActionPreference = 'Continue'
$anterior = $env:PGPASSWORD
try {
    # Como o usuario da aplicacao: os objetos restaurados ficam dele, como os criados pelas migracoes.
    $env:PGPASSWORD = $partes.Password
    $saida = & (Join-Path $PastaDoPostgres 'pg_restore.exe') -h $partes.Host -p $partes.Port -U $partes.Username -d $partes.Database `
        --no-owner --no-privileges --exit-on-error --no-password $Arquivo 2>&1
    if ($LASTEXITCODE -ne 0) { throw "pg_restore falhou: $($saida -join ' '). O backup anterior a restauracao esta em $antes." }
}
finally { $env:PGPASSWORD = $anterior }
$ErrorActionPreference = 'Stop'
$noBanco = $pg.Clone()
$noBanco.banco = $partes.Database
$contagem = Invoke-Psql @noBanco -sql 'select (select count(*) from demandas) || '' demandas, '' || (select count(*) from historico_eventos) || '' eventos'';'
"  restaurado: $contagem"

Write-Host '4/4 Iniciando o servico'
if (-not $SemServico) {
    Start-Service $NomeDoServico
    if ($EnderecoDoServidor -and (Wait-Saude $EnderecoDoServidor 90)) { "  no ar: $EnderecoDoServidor" }
}
'Pronto.'
