# Backup do banco do Central TI (pg_dump, formato custom). So ASCII (PowerShell 5.1).
# Agendado pelo instalar-servidor.ps1 (-PastaDeBackup) para rodar todo dia como SYSTEM; pode ser executado a mao
# como Administrador. Le a conexao da configuracao do servico; confere o arquivo gerado e apaga os mais velhos que
# -Dias. Registra cada execucao em <Destino>\backup.log.
param(
    [Parameter(Mandatory = $true)][string]$Destino,
    [int]$Dias = 30,
    [string]$PastaDoPostgres = 'C:\Program Files\PostgreSQL\18\bin',
    # Copia cada backup conferido tambem para fora do servidor (ex.: \\nas\backups\centralti ou outro disco), com a
    # mesma regra de -Dias. Numa pasta de rede, a tarefa (SYSTEM) entra com a conta do computador (DOMINIO\SERVIDOR$).
    [string]$CopiarPara = '',
    # So para testes ou para outro banco: a conexao no formato do servico. Sem ela, a do servico.
    [string]$Conexao = ''
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'comum.ps1')

New-Item -ItemType Directory -Force $Destino | Out-Null
$registro = Join-Path $Destino 'backup.log'
function Write-Registro([string]$texto) {
    $linha = "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') $texto"
    Add-Content -Path $registro -Value $linha -Encoding ASCII
    $linha
}

$arquivo = $null
$conferido = $false
try {
    if (-not $Conexao) { $Conexao = Get-ConexaoDoServico }
    if (-not $Conexao) { throw 'Sem conexao: o servico CentralTI nao esta configurado.' }
    $partes = Get-PartesDaConexao $Conexao
    $arquivo = Join-Path $Destino "centralti-$(Get-Date -Format 'yyyyMMdd-HHmmss').dump"

    $ErrorActionPreference = 'Continue' # avisos do pg_dump na saida de erro nao sao falhas no PS 5.1
    $anterior = $env:PGPASSWORD
    try {
        $env:PGPASSWORD = $partes.Password
        $saida = & (Join-Path $PastaDoPostgres 'pg_dump.exe') -h $partes.Host -p $partes.Port -U $partes.Username -d $partes.Database `
            --format=custom --no-password --file $arquivo 2>&1
        if ($LASTEXITCODE -ne 0) { throw "pg_dump falhou: $($saida -join ' ')" }
        # Conferencia: o arquivo tem o indice do conteudo e as tabelas principais.
        $indice = & (Join-Path $PastaDoPostgres 'pg_restore.exe') --list $arquivo 2>&1
        if ($LASTEXITCODE -ne 0 -or -not ($indice -match 'TABLE DATA .* demandas ') -or -not ($indice -match 'TABLE DATA .* historico_eventos ')) {
            throw 'O arquivo gerado nao passou na conferencia (pg_restore --list).'
        }
    }
    finally { $env:PGPASSWORD = $anterior }
    $ErrorActionPreference = 'Stop'
    $conferido = $true

    $tamanho = [math]::Round((Get-Item $arquivo).Length / 1KB)
    Write-Registro "OK $arquivo ($tamanho KB)"

    if ($CopiarPara) {
        # Uma falha aqui fica no registro como FALHA, mas o backup local (ja conferido) e mantido.
        New-Item -ItemType Directory -Force $CopiarPara | Out-Null
        $copia = Join-Path $CopiarPara (Split-Path $arquivo -Leaf)
        Copy-Item $arquivo $copia -Force
        if ((Get-Item $copia).Length -ne (Get-Item $arquivo).Length) { throw "A copia em $copia ficou diferente do original." }
        Write-Registro "copiado para $copia"
        $antigosDaCopia = Get-ChildItem $CopiarPara -Filter 'centralti-*.dump' | Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$Dias) }
        foreach ($velho in $antigosDaCopia) {
            Remove-Item $velho.FullName -Force
            Write-Registro "apagado da copia (mais de $Dias dias): $($velho.Name)"
        }
    }

    $antigos = Get-ChildItem $Destino -Filter 'centralti-*.dump' | Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$Dias) }
    foreach ($velho in $antigos) {
        Remove-Item $velho.FullName -Force
        Write-Registro "apagado (mais de $Dias dias): $($velho.Name)"
    }
}
catch {
    Write-Registro "FALHA $($_.Exception.Message)"
    # Um dump incompleto ou que nao passou na conferencia nao fica na pasta, com cara de backup valido.
    if (-not $conferido -and $arquivo -and (Test-Path $arquivo)) {
        Remove-Item $arquivo -Force -ErrorAction SilentlyContinue
        Write-Registro "apagado (nao conferido): $arquivo"
    }
    exit 1
}
