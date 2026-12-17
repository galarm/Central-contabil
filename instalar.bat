@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
if not exist logs mkdir logs
set LOG=logs\instalar.log
echo ==== Central Contabil - instalacao (%date% %time%) ==== > %LOG%

echo [1/4] Conferindo o Node.js...
where node >> %LOG% 2>&1
if errorlevel 1 (
  echo NODE_NAO_ENCONTRADO >> %LOG%
  echo.
  echo  O Node.js nao esta instalado. Instale a versao LTS em https://nodejs.org e rode este arquivo de novo.
  goto fim
)
node -v >> %LOG% 2>&1
call npm -v >> %LOG% 2>&1

echo [2/4] Conferindo o PostgreSQL...
if exist "C:\Program Files\PostgreSQL\19\bin\psql.exe" (echo PG19_OK >> %LOG%) else (echo PG19_NAO_ENCONTRADO >> %LOG% & dir "C:\Program Files\PostgreSQL" >> %LOG% 2>&1)
sc query state= all | findstr /i "postgresql" >> %LOG% 2>&1

echo [3/4] Instalando as dependencias (pode levar alguns minutos)...
call npm install >> %LOG% 2>&1
if errorlevel 1 (echo NPM_INSTALL_FALHOU >> %LOG% & echo  Falhou. Veja logs\instalar.log & goto fim)
echo NPM_INSTALL_OK >> %LOG%

echo [4/4] Arquivo de configuracao .env...
if exist .env (
  echo ENV_JA_EXISTE >> %LOG%
  echo  O .env ja existe; nao foi alterado.
) else (
  copy .env.example .env >nul
  echo ENV_CRIADO >> %LOG%
  echo.
  echo  O .env foi criado e vai abrir no Bloco de Notas.
  echo  Preencha AS SENHAS voce mesmo ^(veja o README, secao 2.2^), salve e feche.
  start notepad .env
)
:fim
echo FIM >> %LOG%
echo.
echo Pronto. Pode fechar esta janela.
pause
