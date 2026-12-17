@echo off
chcp 65001 >nul
cd /d "%~dp0"
set SERVIDOR=src\CentralContabil.Servidor\bin\Release\net10.0\CentralContabil.Servidor.exe
rem Uso: backup.bat            (salva em .\backups)
rem      backup.bat D:\Backups (salva em outra pasta/disco)
%SERVIDOR% backup %1
pause
