# Cria (ou recria) a tarefa "Central Contábil - backup diário" para o usuário atual.
# - roda o backup-diario.bat todo dia no horário escolhido;
# - se o computador estiver desligado nesse horário, roda assim que ele for ligado (StartWhenAvailable);
# - roda só com o usuário conectado ao Windows (não guarda senha).
param([string]$Horario = '19:00')
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$nome = 'Central Contábil - backup diário'
$log = Join-Path $raiz 'logs\agendar-backup.log'
function Log($t) { Write-Host $t; Add-Content -Path $log -Value $t -Encoding UTF8 }
Set-Content -Path $log -Value "==== Agendar backup ($(Get-Date -Format 'dd/MM/yyyy HH:mm:ss')) ====" -Encoding UTF8

if ($Horario -eq 'remover') {
    Unregister-ScheduledTask -TaskName $nome -Confirm:$false -ErrorAction SilentlyContinue
    Log "✔ Agendamento removido. Os backups já feitos continuam em backups\diario."
    Log 'AGENDAMENTO_REMOVIDO'
    exit 0
}
if ($Horario -notmatch '^([01]?\d|2[0-3]):[0-5]\d$') { Log "✖ Horário inválido: $Horario (use HH:MM, ex.: 19:00)"; exit 1 }

$bat = Join-Path $raiz 'backup-diario.bat'
$acao = New-ScheduledTaskAction -Execute 'cmd.exe' -Argument "/c `"$bat`"" -WorkingDirectory $raiz
$gatilho = New-ScheduledTaskTrigger -Daily -At $Horario
$config = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Hours 3) -MultipleInstances IgnoreNew
Register-ScheduledTask -TaskName $nome -Action $acao -Trigger $gatilho -Settings $config -Force `
    -Description 'Backup diário da Central Contábil (banco + arquivos). Criado pelo agendar-backup.bat.' | Out-Null

$t = Get-ScheduledTask -TaskName $nome
$info = Get-ScheduledTaskInfo -TaskName $nome
Log "✔ Tarefa '$nome' agendada: todo dia às $Horario (estado: $($t.State))."
Log "  Próxima execução: $($info.NextRunTime)"
Log "  Se o computador estiver desligado nesse horário, o backup roda assim que ele for ligado."
$envs = Get-Content (Join-Path $raiz '.env') -ErrorAction SilentlyContinue | Where-Object { $_ -match '^\s*BACKUP_COPIA_DIR\s*=\s*(.+)$' }
if ($envs) { Log "  Cópia fora deste computador: $($Matches[1].Trim())" }
else { Log "⚠ BACKUP_COPIA_DIR não está no .env: o backup vai ficar SÓ neste computador. Veja o README (seção 7)." }
Log 'AGENDAMENTO_OK'
