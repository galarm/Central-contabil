@echo off
chcp 65001 >nul
rem Libera a porta do servidor da Central no Firewall do Windows, SÓ para a rede local.
rem Precisa de administrador: o Windows vai perguntar ("Deseja permitir...?").
net session >nul 2>&1
if errorlevel 1 (
  powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
  exit /b
)
cd /d "%~dp0"
if not exist logs mkdir logs
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0ferramentas\liberar-firewall.ps1"
pause
