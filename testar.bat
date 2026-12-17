@echo off
chcp 65001 >nul
cd /d "%~dp0"
if not exist logs mkdir logs
echo Rodando os testes automaticos...
call npm test > logs\testar.log 2>&1
if errorlevel 1 (echo TESTES_FALHARAM >> logs\testar.log & echo Algum teste falhou. Veja logs\testar.log) else (echo TESTES_OK >> logs\testar.log & echo Todos os testes passaram.)
echo FIM >> logs\testar.log
pause
