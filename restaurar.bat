@echo off
chcp 65001 >nul
cd /d "%~dp0"
set SERVIDOR=src\CentralContabil.Servidor\bin\Release\net10.0\CentralContabil.Servidor.exe
if "%~1"=="" (echo Uso: restaurar.bat "backups\AAAAMMDD_HHMMSS" & pause & exit /b 1)
%SERVIDOR% restaurar "%~1"
pause
