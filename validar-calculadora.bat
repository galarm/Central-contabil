@echo off
chcp 65001 >nul
cd /d "%~dp0"
if not exist logs mkdir logs
echo Validando a calculadora da Receita ligada neste PC...
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0ferramentas\validar-calculadora.ps1" > logs\validacao-calculadora.log 2>&1
type logs\validacao-calculadora.log
timeout /t 5 >nul
