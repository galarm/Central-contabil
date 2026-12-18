@echo off
chcp 65001 >nul
rem Backup do dia (chamado pelo Agendador de Tarefas; também pode ser rodado à mão).
rem Banco + pasta de arquivos em backups\diario\AAAAMMDD_HHMMSS, conferido, e uma cópia em BACKUP_COPIA_DIR (.env), se configurada.
cd /d "%~dp0"
if not exist logs mkdir logs
set LOG=logs\backup-diario.log
set SERVIDOR=src\CentralContabil.Servidor\bin\Release\net10.0\CentralContabil.Servidor.exe
echo.>> %LOG%
echo ==== Backup diário (%date% %time%) ====>> %LOG%
"%SERVIDOR%" backup-diario >> %LOG% 2>&1
set RESULTADO=%errorlevel%
if "%RESULTADO%"=="0" echo BACKUP_OK>> %LOG%
if "%RESULTADO%"=="2" echo BACKUP_LOCAL_OK_COPIA_FORA_FALHOU>> %LOG%
if not "%RESULTADO%"=="0" if not "%RESULTADO%"=="2" echo BACKUP_FALHOU>> %LOG%
exit /b %RESULTADO%
