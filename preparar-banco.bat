@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
if not exist logs mkdir logs
set LOG=logs\preparar-banco.log
echo ==== Preparar banco (%date% %time%) ==== > %LOG%
if not exist .env (echo SEM_ENV >> %LOG% & echo Rode o instalar.bat primeiro. & goto fim)
findstr /c:"TROQUE_PELA_SUA_SENHA" .env >nul && (echo SENHA_DO_BANCO_NAO_PREENCHIDA >> %LOG% & echo Preencha a senha do PostgreSQL no .env antes. & goto fim)

echo [1/3] Criando os bancos...
call npm run db:criar >> %LOG% 2>&1 || (echo DB_CRIAR_FALHOU >> %LOG% & echo Falhou. Veja logs\preparar-banco.log & goto fim)
echo [2/3] Criando as tabelas...
call npm run db:migrar >> %LOG% 2>&1 || (echo MIGRAR_FALHOU >> %LOG% & echo Falhou. Veja logs\preparar-banco.log & goto fim)
echo [3/3] Criando o administrador e os dados ficticios...
call npm run seed >> %LOG% 2>&1 || (echo SEED_FALHOU >> %LOG% & echo Falhou. Veja logs\preparar-banco.log & goto fim)
echo PREPARAR_OK >> %LOG%
:fim
echo FIM >> %LOG%
echo.
echo Pronto. Pode fechar esta janela.
pause
