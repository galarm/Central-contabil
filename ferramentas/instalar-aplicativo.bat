@echo off
chcp 65001 >nul
rem Instala a Central Contábil NESTE computador (não precisa ser administrador).
rem Rode de dentro da pasta do aplicativo publicado (CentralContabil.exe + servidor.json).
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0instalar.ps1"
pause
