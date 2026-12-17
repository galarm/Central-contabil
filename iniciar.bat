@echo off
chcp 65001 >nul
cd /d "%~dp0"
if not exist logs mkdir logs
echo Compilando o app (leva 1 ou 2 minutos)...
call npm run build > logs\build.log 2>&1
if errorlevel 1 (echo BUILD_FALHOU >> logs\build.log & echo A compilacao falhou. Veja logs\build.log & pause & exit /b 1)
echo BUILD_OK >> logs\build.log
echo.
echo ================================================================
echo  Central Contabil rodando em  http://localhost:3000
echo  Deixe esta janela aberta. Para desligar: feche a janela ou Ctrl+C
echo ================================================================
start "" http://localhost:3000
call npm start
