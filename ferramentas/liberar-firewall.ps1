# Cria (ou recria) UMA regra de entrada no Firewall do Windows para a porta do servidor da Central:
# - só TCP, só a porta SERVIDOR_PORTA do .env (padrão 5443);
# - só redes Privada e de Domínio (nunca rede Pública);
# - só computadores da mesma rede local (LocalSubnet).
# O banco (5432) e a calculadora (8082) NÃO são abertos: só o próprio servidor fala com eles.
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$log  = Join-Path $raiz 'logs\firewall.log'
function Log($t) { Write-Host $t; Add-Content -Path $log -Value $t -Encoding UTF8 }
Set-Content -Path $log -Value "==== Liberar firewall ($(Get-Date -Format 'dd/MM/yyyy HH:mm:ss')) ====" -Encoding UTF8

$porta = 5443
$arqEnv = Join-Path $raiz '.env'
if (Test-Path $arqEnv) {
    $linha = Get-Content $arqEnv | Where-Object { $_ -match '^\s*SERVIDOR_PORTA\s*=\s*(\d+)\s*$' } | Select-Object -First 1
    if ($linha -match '=\s*(\d+)') { $porta = [int]$Matches[1] }
}
$nome = "Central Contábil - servidor (TCP $porta)"

Get-NetFirewallRule -DisplayName 'Central Contábil - servidor*' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
New-NetFirewallRule -DisplayName $nome -Direction Inbound -Action Allow -Protocol TCP -LocalPort $porta `
    -Profile Domain,Private -RemoteAddress LocalSubnet `
    -Description 'Aplicativo da Central Contábil nos PCs do escritório. Criada pelo liberar-firewall.bat.' | Out-Null
Log "✔ Regra criada: $nome (redes Privada/Domínio, só a rede local)"

$perfis = Get-NetConnectionProfile
foreach ($p in $perfis) {
    Log "  Rede '$($p.Name)' ($($p.InterfaceAlias)): $($p.NetworkCategory)"
    if ($p.NetworkCategory -eq 'Public') {
        Log "⚠ Esta rede está como PÚBLICA: a regra não vale nela. Em Configurações > Rede e Internet > (sua rede) > Propriedades, marque 'Rede privada'."
    }
}
$ips = Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } | Select-Object -ExpandProperty IPAddress
Log "  Nome deste PC: $env:COMPUTERNAME"
Log "  IPs deste PC: $($ips -join ', ')"
Log "  Endereço para os outros PCs: https://$($env:COMPUTERNAME):$porta"
Log 'FIREWALL_OK'
