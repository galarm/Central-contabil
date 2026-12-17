@echo off
chcp 65001 >nul
cd /d "%~dp0"
if not exist logs mkdir logs
echo Auditando a acessibilidade do aplicativo aberto (so navega entre as telas)...
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0ferramentas\auditar-acessibilidade.ps1"
echo Resultado em logs\acessibilidade.log
