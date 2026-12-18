@echo off
chcp 65001 >nul
rem Agenda o backup diário no Agendador de Tarefas do Windows (não precisa ser administrador).
rem Uso: agendar-backup.bat           (todo dia às 19:00)
rem      agendar-backup.bat 20:30     (outro horário)
rem      agendar-backup.bat remover   (tira o agendamento)
cd /d "%~dp0"
if not exist logs mkdir logs
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0ferramentas\agendar-backup.ps1" %1
pause
