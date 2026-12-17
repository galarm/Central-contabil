@echo off
chcp 65001 >nul
cd /d "%~dp0"
set APP=src\CentralContabil.App\bin\Release\net10.0-windows
if not exist %APP%\CentralContabil.exe (echo Rode o compilar.bat antes. & pause & exit /b 1)
rem O servidor gera o arquivo de conexão do aplicativo; copiamos para junto do programa.
if exist dados-servidor\aplicativo\servidor.json copy /y dados-servidor\aplicativo\servidor.json %APP%\servidor.json >nul
start "" "%APP%\CentralContabil.exe"
