# Funcoes comuns dos scripts do servidor do Central TI (instalar, backup, restaurar, criar administrador).
# So ASCII (o Windows PowerShell 5.1 le arquivo sem BOM como ANSI). Nunca imprime senhas nem a conexao.

$NomeDoServico = 'CentralTI'
$ChaveDoServico = "HKLM:\SYSTEM\CurrentControlSet\Services\$NomeDoServico"

function Assert-Administrador {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Execute este script num PowerShell aberto como Administrador.'
    }
}

function Assert-NomeSql([string]$nome) {
    if ($nome -notmatch '^[a-z_][a-z0-9_]{0,62}$') { throw "Nome invalido para o banco: '$nome' (use letras minusculas, numeros e _)." }
}

# A conexao do servico fica no registro do proprio servico (variaveis de ambiente dele), que so administradores e o
# sistema leem. Nao fica em arquivo.
function Get-ConexaoDoServico {
    if (-not (Test-Path $ChaveDoServico)) { return $null }
    $ambiente = (Get-ItemProperty $ChaveDoServico -Name Environment -ErrorAction SilentlyContinue).Environment
    foreach ($linha in @($ambiente)) {
        if ($linha -like 'ConnectionStrings__CentralTI=*') { return $linha.Substring('ConnectionStrings__CentralTI='.Length) }
    }
    return $null
}

function Set-AmbienteDoServico([string]$conexao) {
    Set-ItemProperty $ChaveDoServico -Name Environment -Type MultiString -Value @(
        'ASPNETCORE_ENVIRONMENT=Production',
        "ConnectionStrings__CentralTI=$conexao")
}

function New-Conexao([string]$servidorDoBanco, [int]$porta, [string]$banco, [string]$usuario, [string]$senha) {
    return "Host=$servidorDoBanco;Port=$porta;Database=$banco;Username=$usuario;Password=$senha"
}

# "Host=...;Port=...;..." -> tabela com as partes (para o psql e o pg_dump).
function Get-PartesDaConexao([string]$conexao) {
    $partes = @{ Host = 'localhost'; Port = '5432' }
    foreach ($par in $conexao.Split(';')) {
        $i = $par.IndexOf('=')
        if ($i -gt 0) { $partes[$par.Substring(0, $i).Trim()] = $par.Substring($i + 1) }
    }
    return $partes
}

function New-Senha([int]$tamanho = 32) {
    $letras = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
    $bytes = New-Object byte[] $tamanho
    $gerador = [Security.Cryptography.RandomNumberGenerator]::Create()
    $gerador.GetBytes($bytes)
    $gerador.Dispose()
    return -join ($bytes | ForEach-Object { $letras[$_ % $letras.Length] })
}

function ConvertTo-TextoDaSenha([Security.SecureString]$segura) {
    $ponteiro = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($segura)
    try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ponteiro) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ponteiro) }
}

# Roda SQL no psql por um arquivo temporario (a senha nunca vai para a linha de comando). Devolve a saida (-t -A).
function Invoke-Psql([string]$pastaDoPostgres, [string]$servidorDoBanco, [string]$porta, [string]$usuario, [string]$senha, [string]$banco, [string]$sql) {
    $psql = Join-Path $pastaDoPostgres 'psql.exe'
    if (-not (Test-Path $psql)) { throw "psql nao encontrado em $pastaDoPostgres (informe -PastaDoPostgres)." }
    $ErrorActionPreference = 'Continue' # no PS 5.1, um aviso do psql na saida de erro viraria excecao
    $arquivo = [IO.Path]::Combine([IO.Path]::GetTempPath(), "centralti-$([Guid]::NewGuid().ToString('N')).sql")
    [IO.File]::WriteAllText($arquivo, $sql, (New-Object Text.ASCIIEncoding))
    $anterior = $env:PGPASSWORD
    try {
        $env:PGPASSWORD = $senha
        $saida = & $psql -X -q -t -A -v ON_ERROR_STOP=1 -h $servidorDoBanco -p $porta -U $usuario -d $banco -f $arquivo 2>&1
        if ($LASTEXITCODE -ne 0) { throw "psql falhou: $($saida -join ' ')" }
        return $saida
    }
    finally {
        $env:PGPASSWORD = $anterior
        Remove-Item $arquivo -Force -ErrorAction SilentlyContinue
    }
}

# Cria (ou atualiza a senha de) o usuario da aplicacao, sem CREATEDB nem outros privilegios, e o banco, dono dele.
# So o usuario da aplicacao conecta no banco.
function Initialize-Banco([string]$pastaDoPostgres, [string]$servidorDoBanco, [int]$porta, [string]$senhaDoPostgres,
    [string]$banco, [string]$usuario, [string]$senhaDoUsuario) {
    Assert-NomeSql $banco
    Assert-NomeSql $usuario
    $pg = @{ pastaDoPostgres = $pastaDoPostgres; servidorDoBanco = $servidorDoBanco; porta = $porta; usuario = 'postgres'; senha = $senhaDoPostgres; banco = 'postgres' }
    $existeUsuario = Invoke-Psql @pg -sql "select count(*) from pg_roles where rolname = '$usuario';"
    $comando = if ("$existeUsuario".Trim() -eq '1') { 'ALTER' } else { 'CREATE' }
    Invoke-Psql @pg -sql "$comando ROLE `"$usuario`" WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD '$senhaDoUsuario';" | Out-Null
    $existeBanco = Invoke-Psql @pg -sql "select count(*) from pg_database where datname = '$banco';"
    if ("$existeBanco".Trim() -ne '1') {
        Invoke-Psql @pg -sql "CREATE DATABASE `"$banco`" OWNER `"$usuario`" ENCODING 'UTF8' TEMPLATE template0;" | Out-Null
    }
    Invoke-Psql @pg -sql "REVOKE CONNECT, TEMPORARY ON DATABASE `"$banco`" FROM PUBLIC; GRANT CONNECT, TEMPORARY ON DATABASE `"$banco`" TO `"$usuario`";" | Out-Null
}

# Aplica as migracoes do banco (o executavel gerado pelo publicar.ps1). A conexao vai so pelo ambiente deste processo.
function Invoke-Migracoes([string]$executavel, [string]$conexao) {
    if (-not (Test-Path $executavel)) { throw "Migracoes nao encontradas: $executavel" }
    $ErrorActionPreference = 'Continue'
    $anterior = $env:ConnectionStrings__CentralTI
    try {
        $env:ConnectionStrings__CentralTI = $conexao
        $saida = & $executavel 2>&1
        if ($LASTEXITCODE -ne 0) { throw "As migracoes falharam: $(($saida | Select-Object -Last 15) -join [Environment]::NewLine)" }
        $saida | Where-Object { "$_" -match 'Applying|No migrations|Done' } | ForEach-Object { "  $_" }
    }
    finally { $env:ConnectionStrings__CentralTI = $anterior }
}

# Espera o /saude responder 200 (servidor e banco no ar).
function Wait-Saude([string]$endereco, [int]$segundos = 60) {
    $limite = (Get-Date).AddSeconds($segundos)
    $ultimo = ''
    while ((Get-Date) -lt $limite) {
        try {
            $r = Invoke-WebRequest -Uri "$endereco/saude" -UseBasicParsing -TimeoutSec 5
            if ($r.StatusCode -eq 200) { return $true }
        }
        catch { $ultimo = $_.Exception.Message }
        Start-Sleep -Seconds 2
    }
    Write-Warning "O servidor nao respondeu em $endereco/saude: $ultimo"
    return $false
}
