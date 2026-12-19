# Instala ou atualiza o servidor do Central TI como servico do Windows. So ASCII (PowerShell 5.1).
# Executar como Administrador, de dentro da pasta do pacote (CentralTI-servidor), depois de ler
# docs\instalacao-servidor-windows.md. Pode ser executado de novo para atualizar: o banco, as chaves das sessoes e a
# conexao ficam como estao.
#
# Primeira instalacao (cria o usuario e o banco no PostgreSQL; pede a senha do usuario postgres):
#   .\instalar-servidor.ps1 -NomeDoServidor centralti.empresa.local -PrepararBanco -PastaDeBackup D:\Backups\CentralTI
# Atualizacao (pacote novo):
#   .\instalar-servidor.ps1 -NomeDoServidor centralti.empresa.local
param(
    # O nome que os PCs usam para chegar ao servidor; o mesmo do certificado (ex.: centralti.empresa.local).
    [Parameter(Mandatory = $true)][string]$NomeDoServidor,
    [int]$Porta = 443,
    [string]$Pasta = 'C:\CentralTI',
    # Quem pode acessar a porta (regra do Firewall do Windows): a sub-rede local, ou as redes internas, ex.: '10.0.0.0/8'.
    [string[]]$RedesPermitidas = @('LocalSubnet'),
    [string]$ServidorDoBanco = 'localhost',
    [int]$PortaDoBanco = 5432,
    [string]$Banco = 'centralti',
    [string]$UsuarioDoBanco = 'centralti_app',
    # Cria o usuario e o banco (ou troca a senha do usuario, se ja existe). Pede a senha do postgres.
    [switch]$PrepararBanco,
    [Security.SecureString]$SenhaDoPostgres,
    [string]$PastaDoPostgres = 'C:\Program Files\PostgreSQL\18\bin',
    # Com esta pasta, agenda o backup diario do banco (tarefa do Windows, como SYSTEM).
    [string]$PastaDeBackup = '',
    [string]$HorarioDoBackup = '23:00',
    [int]$DiasDeBackup = 30,
    # Copia cada backup tambem para esta pasta fora do servidor (rede ou outro disco). Veja docs\instalacao-servidor-windows.md.
    [string]$CopiarBackupPara = ''
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'comum.ps1')
Assert-Administrador

$pacote = $PSScriptRoot
$executavelNoPacote = Join-Path $pacote 'servidor\CentralTI.Api.exe'
$migracoes = Join-Path $pacote 'migracoes\efbundle.exe'
if (-not (Test-Path $executavelNoPacote)) { throw "Pacote incompleto: $executavelNoPacote nao existe. Use a pasta gerada pelo deploy\publicar.ps1." }
$pastaDoServidor = Join-Path $Pasta 'servidor'
$pastaDasChaves = Join-Path $Pasta 'chaves'
$pastaDeFerramentas = Join-Path $Pasta 'ferramentas'
$contaDoServico = "NT SERVICE\$NomeDoServico"
$endereco = if ($Porta -eq 443) { "https://$NomeDoServidor" } else { "https://${NomeDoServidor}:$Porta" }

Write-Host '1/9 Certificado'
$certificado = Get-ChildItem Cert:\LocalMachine\My |
    Where-Object { $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) -and ($_.Subject -match "CN=$([regex]::Escape($NomeDoServidor))(,|$)" -or $_.DnsNameList.Unicode -contains $NomeDoServidor) } |
    Sort-Object NotAfter -Descending | Select-Object -First 1
if (-not $certificado) {
    throw "Nenhum certificado valido para '$NomeDoServidor' com chave privada em Certificados (Computador local) > Pessoal. Importe o certificado da empresa (.pfx) ali e execute de novo."
}
"  $($certificado.Subject), valido ate $($certificado.NotAfter.ToString('dd/MM/yyyy'))"

Write-Host '2/9 Banco de dados'
$conexao = Get-ConexaoDoServico
if ($PrepararBanco) {
    if (-not $SenhaDoPostgres) { $SenhaDoPostgres = Read-Host 'Senha do usuario postgres do PostgreSQL' -AsSecureString }
    $senhaDoUsuario = New-Senha
    Initialize-Banco -pastaDoPostgres $PastaDoPostgres -servidorDoBanco $ServidorDoBanco -porta $PortaDoBanco `
        -senhaDoPostgres (ConvertTo-TextoDaSenha $SenhaDoPostgres) -banco $Banco -usuario $UsuarioDoBanco -senhaDoUsuario $senhaDoUsuario
    $conexao = New-Conexao $ServidorDoBanco $PortaDoBanco $Banco $UsuarioDoBanco $senhaDoUsuario
    "  usuario '$UsuarioDoBanco' (sem CREATEDB) e banco '$Banco' prontos; a senha foi gerada e fica so na configuracao do servico"
}
elseif (-not $conexao) {
    throw 'O servico ainda nao tem a conexao com o banco. Na primeira instalacao, use -PrepararBanco.'
}
else { '  conexao do servico mantida' }

Write-Host '3/9 Migracoes do banco'
Invoke-Migracoes $migracoes $conexao

Write-Host '4/9 Arquivos'
$servico = Get-Service $NomeDoServico -ErrorAction SilentlyContinue
if ($servico -and $servico.Status -ne 'Stopped') { Stop-Service $NomeDoServico; $servico.WaitForStatus('Stopped', '00:01:00') }
New-Item -ItemType Directory -Force $pastaDoServidor, $pastaDasChaves, $pastaDeFerramentas | Out-Null
& robocopy (Join-Path $pacote 'servidor') $pastaDoServidor /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Falha ao copiar os arquivos (robocopy $LASTEXITCODE)." }
foreach ($ferramenta in 'comum.ps1', 'backup.ps1', 'restaurar-backup.ps1', 'criar-administrador.ps1') {
    Copy-Item (Join-Path $pacote $ferramenta) $pastaDeFerramentas -Force
}
# Configuracao de producao: HTTPS com o certificado da empresa e a pasta das chaves das sessoes. Sem segredos.
$configuracao = [ordered]@{
    Kestrel = @{ Endpoints = @{ Https = @{
        Url = "https://*:$Porta"
        Certificate = @{ Subject = $NomeDoServidor; Store = 'My'; Location = 'LocalMachine'; AllowInvalid = $false }
    } } }
    ProtecaoDeDados = @{ Pasta = $pastaDasChaves }
}
[IO.File]::WriteAllText((Join-Path $pastaDoServidor 'appsettings.Production.json'), ($configuracao | ConvertTo-Json -Depth 6), (New-Object Text.UTF8Encoding($false)))
"  $pastaDoServidor"

Write-Host '5/9 Servico do Windows'
if (-not $servico) {
    New-Service -Name $NomeDoServico -DisplayName 'Central TI' -StartupType Automatic `
        -BinaryPathName "`"$(Join-Path $pastaDoServidor 'CentralTI.Api.exe')`"" `
        -Description 'Central TI: demandas internas de TI (painel web, alertas e API).' | Out-Null
    # Conta virtual propria do servico (sem senha; so o que for concedido a ela).
    & sc.exe config $NomeDoServico obj= $contaDoServico | Out-Null
    # Se cair, o Windows reinicia o servico depois de 1 minuto.
    & sc.exe failure $NomeDoServico reset= 86400 actions= restart/60000/restart/60000/restart/60000 | Out-Null
}
Set-AmbienteDoServico $conexao
"  servico '$NomeDoServico' na conta '$contaDoServico'"

Write-Host '6/9 Permissoes'
# Pasta da instalacao sem heranca: criada em C:\, ela herdaria "Modificar" para os usuarios autenticados, e qualquer
# um que entrasse no servidor poderia trocar o executavel do servico ou o backup.ps1 (executado como SYSTEM).
# Fica: sistema e administradores (total) e o servico (leitura e execucao). Os arquivos copiados herdam isso.
& icacls $Pasta /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' "${contaDoServico}:(OI)(CI)RX" | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Falha ao proteger a pasta da instalacao.' }
# Chaves das sessoes: so o servico, o sistema e os administradores.
& icacls $pastaDasChaves /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' "${contaDoServico}:(OI)(CI)M" | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Falha ao proteger a pasta das chaves.' }
# Chave privada do certificado: leitura para o servico.
try {
    $rsa = [Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($certificado)
    $arquivoDaChave = if ($rsa -is [Security.Cryptography.RSACng]) {
        Join-Path $env:ProgramData "Microsoft\Crypto\Keys\$($rsa.Key.UniqueName)"
    } else {
        Join-Path $env:ProgramData "Microsoft\Crypto\RSA\MachineKeys\$($rsa.CspKeyContainerInfo.UniqueKeyContainerName)"
    }
    & icacls $arquivoDaChave /grant "${contaDoServico}:R" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "icacls $LASTEXITCODE" }
    '  chave privada do certificado: leitura para o servico'
}
catch {
    Write-Warning "Nao foi possivel liberar a chave privada do certificado ($($_.Exception.Message)). Faca a mao: certlm.msc > Pessoal > Certificados > o certificado > Todas as Tarefas > Gerenciar Chaves Privadas > Adicionar '$contaDoServico' com Leitura."
}
# Origem dos avisos e erros no Visualizador de Eventos (Logs do Windows > Aplicativo).
if (-not [Diagnostics.EventLog]::SourceExists($NomeDoServico)) { New-EventLog -LogName Application -Source $NomeDoServico }

Write-Host '7/9 Firewall'
Get-NetFirewallRule -Name 'CentralTI-HTTPS' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
New-NetFirewallRule -Name 'CentralTI-HTTPS' -DisplayName 'Central TI (HTTPS)' -Direction Inbound -Action Allow `
    -Protocol TCP -LocalPort $Porta -RemoteAddress $RedesPermitidas -Profile Domain, Private | Out-Null
"  porta $Porta liberada para: $($RedesPermitidas -join ', ')"

Write-Host '8/9 Backup diario'
if ($PastaDeBackup) {
    New-Item -ItemType Directory -Force $PastaDeBackup | Out-Null
    & icacls $PastaDeBackup /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' | Out-Null
    $acao = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument (
        "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $pastaDeFerramentas 'backup.ps1')`" -Destino `"$PastaDeBackup`" -Dias $DiasDeBackup -PastaDoPostgres `"$PastaDoPostgres`"" + $(if ($CopiarBackupPara) { " -CopiarPara `"$CopiarBackupPara`"" } else { '' }))
    $gatilho = New-ScheduledTaskTrigger -Daily -At $HorarioDoBackup
    $conta = New-ScheduledTaskPrincipal -UserId 'SYSTEM' -LogonType ServiceAccount -RunLevel Highest
    Register-ScheduledTask -TaskName 'Central TI - backup do banco' -Action $acao -Trigger $gatilho -Principal $conta -Force | Out-Null
    "  todo dia as $HorarioDoBackup em $PastaDeBackup (guarda $DiasDeBackup dias)"
    if ($CopiarBackupPara) { "  com copia em $CopiarBackupPara" }
    else { Write-Warning 'Os backups ficam so neste servidor. Use -CopiarBackupPara (pasta de rede ou outro disco) ou copie a pasta para fora regularmente.' }
}
else { '  nao agendado (use -PastaDeBackup)' }

Write-Host '9/9 Iniciando'
Start-Service $NomeDoServico
if (Wait-Saude $endereco 90) {
    "  no ar: $endereco"
}
else {
    Write-Warning 'Confira: o nome resolve neste servidor? O certificado e a chave privada estao ok? Veja o Visualizador de Eventos > Aplicativo, origem CentralTI.'
}

''
'Pronto. Na primeira instalacao, crie o primeiro administrador:'
"  & '$(Join-Path $pastaDeFerramentas 'criar-administrador.ps1')'"
"Depois, entre em $endereco e cadastre os usuarios."
