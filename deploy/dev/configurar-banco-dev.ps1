# Central TI - configura o PostgreSQL local de DESENVOLVIMENTO.
#
# O que faz (pode ser executado de novo; e idempotente):
#   1. Cria (ou atualiza a senha de) o usuario de banco da aplicacao: centralti_app
#      - LOGIN e CREATEDB. CREATEDB existe so em desenvolvimento, para os testes de
#        integracao criarem bancos temporarios. No servidor, o usuario NAO tera CREATEDB.
#   2. Cria o banco "centralti" (dono: centralti_app), se ainda nao existir.
#   3. Grava as strings de conexao nos user-secrets do .NET (perfil do usuario do Windows,
#      fora do repositorio):
#      - API ............ ConnectionStrings:CentralTI   (projeto src/CentralTI.Api)
#      - testes ......... Testes:ConexaoBase            (id "centralti-testes")
#
# Senhas nunca vao para a linha de comando: SQL e JSON sao enviados pela entrada padrao.
# Requer: PostgreSQL 18 instalado e a senha do superusuario em
#         %USERPROFILE%\.centralti\postgres-dev-superusuario.txt
# Arquivo mantido somente em ASCII (Windows PowerShell 5.1 le .ps1 sem BOM como ANSI).

param(
    [string]$Psql = 'C:\Program Files\PostgreSQL\18\bin\psql.exe',
    [string]$ArquivoSenhaSuperusuario = (Join-Path $env:USERPROFILE '.centralti\postgres-dev-superusuario.txt')
)
$ErrorActionPreference = 'Stop'
$raiz = Resolve-Path (Join-Path $PSScriptRoot '..\..')

if (-not (Test-Path $Psql)) { throw "psql nao encontrado em: $Psql" }
if (-not (Test-Path $ArquivoSenhaSuperusuario)) { throw "Senha do superusuario nao encontrada em: $ArquivoSenhaSuperusuario" }

function Invoke-Psql([string]$Sql, [string]$Banco = 'postgres') {
    $saida = $Sql | & $Psql -h localhost -p 5432 -U postgres -d $Banco -X -q -t -A -v ON_ERROR_STOP=1
    if ($LASTEXITCODE -ne 0) { throw "psql falhou (codigo $LASTEXITCODE)." }
    return $saida
}

# Senha nova e aleatoria para o usuario da aplicacao (somente letras e digitos).
$caracteres = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
$bytes = New-Object byte[] 32
(New-Object System.Security.Cryptography.RNGCryptoServiceProvider).GetBytes($bytes)
$senhaApp = -join ($bytes | ForEach-Object { $caracteres[$_ % $caracteres.Length] })

$env:PGPASSWORD = (Get-Content -Path $ArquivoSenhaSuperusuario -Raw)
try {
    Write-Output '== Usuario centralti_app =='
    $sqlUsuario = @'
DO $bloco$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'centralti_app') THEN
    CREATE ROLE centralti_app LOGIN CREATEDB PASSWORD '__SENHA__';
  ELSE
    ALTER ROLE centralti_app WITH LOGIN CREATEDB PASSWORD '__SENHA__';
  END IF;
END
$bloco$;
'@.Replace('__SENHA__', $senhaApp)
    Invoke-Psql $sqlUsuario | Out-Null
    Write-Output 'ok'

    Write-Output '== Banco centralti =='
    $existe = Invoke-Psql "SELECT 1 FROM pg_database WHERE datname = 'centralti';"
    if ($existe -ne '1') {
        Invoke-Psql 'CREATE DATABASE centralti OWNER centralti_app;' | Out-Null
        Write-Output 'criado'
    } else {
        Write-Output 'ja existia'
    }
} finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}

Write-Output '== User-secrets =='
$conexaoApi    = "Host=localhost;Port=5432;Database=centralti;Username=centralti_app;Password=$senhaApp"
$conexaoTestes = "Host=localhost;Port=5432;Database=postgres;Username=centralti_app;Password=$senhaApp"

# Grava direto no arquivo usado pelo "dotnet user-secrets" (%APPDATA%\Microsoft\UserSecrets\<id>\secrets.json).
# Motivo: no Windows PowerShell 5.1 o "dotnet user-secrets set" nao consegue ler JSON pela entrada padrao,
# e passar a senha como argumento a exporia na linha de comando.
function Set-UserSecrets([string]$Id, [hashtable]$Valores) {
    $pasta = Join-Path $env:APPDATA "Microsoft\UserSecrets\$Id"
    New-Item -ItemType Directory -Force -Path $pasta | Out-Null
    $arquivo = Join-Path $pasta 'secrets.json'
    $atual = [ordered]@{}
    if (Test-Path $arquivo) {
        $existente = Get-Content -Path $arquivo -Raw
        if ($existente.Trim()) {
            ($existente | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $atual[$_.Name] = $_.Value }
        }
    }
    foreach ($chave in $Valores.Keys) { $atual[$chave] = $Valores[$chave] }
    [System.IO.File]::WriteAllText($arquivo, ($atual | ConvertTo-Json), (New-Object System.Text.UTF8Encoding($false)))
}

Set-UserSecrets 'centralti-api'    @{ 'ConnectionStrings:CentralTI' = $conexaoApi }
Set-UserSecrets 'centralti-testes' @{ 'Testes:ConexaoBase' = $conexaoTestes }

Write-Output 'ok (API: ConnectionStrings:CentralTI; testes: Testes:ConexaoBase)'
