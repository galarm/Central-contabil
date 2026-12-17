@echo off
chcp 65001 >nul
cd /d "%~dp0"
if not exist logs mkdir logs
set SERVIDOR=src\CentralContabil.Servidor\bin\Release\net10.0\CentralContabil.Servidor.exe
if not exist %SERVIDOR% (echo Rode o compilar.bat antes. & pause & exit /b 1)
rem Abre o servidor numa janela minimizada chamada "Central Contábil — servidor".
rem Fechar essa janela desliga o servidor. O que ele escreve fica em logs\servidor.log.
start "Central Contábil — servidor" /min cmd /c ""%SERVIDOR%" > logs\servidor.log 2>&1"
echo Servidor iniciado (janela minimizada "Central Contábil — servidor").
echo Na primeira vez, o Windows pode perguntar se o programa pode usar a rede: clique em Permitir.
timeout /t 4 >nul
