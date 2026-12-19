# Remove o app do Central TI do PC, para o usuario do Windows que executa. So ASCII (PowerShell 5.1).
# Apaga o programa, o atalho, o "Iniciar com o Windows" e as preferencias (inclusive a senha lembrada).
# Os dados das demandas ficam no servidor; nada se perde.
param([string]$Pasta = (Join-Path $env:LOCALAPPDATA 'Programs\CentralTI'))
$ErrorActionPreference = 'Stop'
$exe = Join-Path $Pasta 'CentralTI.Desktop.exe'
Get-Process CentralTI.Desktop -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | ForEach-Object {
    $_.Kill(); $_.WaitForExit(10000) | Out-Null
}
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name CentralTI -ErrorAction SilentlyContinue
Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) 'Central TI.lnk') -Force -ErrorAction SilentlyContinue
if (Test-Path 'HKCU:\Software\CentralTI') { Remove-Item 'HKCU:\Software\CentralTI' -Recurse -Force }
if (Test-Path $Pasta) { Remove-Item $Pasta -Recurse -Force }
Remove-Item (Join-Path $env:LOCALAPPDATA 'CentralTI') -Recurse -Force -ErrorAction SilentlyContinue # registro de erros
'Central TI removido deste PC (para este usuario).'
