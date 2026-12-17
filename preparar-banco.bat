@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
if not exist logs mkdir logs
set LOG=logs\preparar-banco.log
set SERVIDOR=src\CentralContabil.Servidor\bin\Release\net10.0\CentralContabil.Servidor.exe
echo ==== Preparar banco (%date% %time%) ==== > %LOG%
if not exist .env (echo SEM_ENV>> %LOG% & echo Copie o .env.example para .env e preencha antes. & goto fim)
if not exist %SERVIDOR% (echo SEM_COMPILAR>> %LOG% & echo Rode o compilar.bat antes. & goto fim)
echo [1/3] Criando os bancos (se ainda não existirem)...
%SERVIDOR% criar-banco >> %LOG% 2>&1 || (echo FALHOU>> %LOG% & echo Falhou. Veja %LOG% & goto fim)
echo [2/3] Criando as tabelas...
%SERVIDOR% migrar >> %LOG% 2>&1 || (echo FALHOU>> %LOG% & echo Falhou. Veja %LOG% & goto fim)
echo [3/3] Criando o administrador e os dados fictícios...
%SERVIDOR% seed >> %LOG% 2>&1 || (echo FALHOU>> %LOG% & echo Falhou. Veja %LOG% & goto fim)
echo PREPARAR_OK>> %LOG%
echo Pronto.
:fim
echo FIM>> %LOG%
pause
