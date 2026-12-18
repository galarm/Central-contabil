@echo off
chcp 65001 >nul
setlocal
rem ============================================================================
rem Atualiza a Central a partir do GitHub SEM deixar o escritório sem servidor:
rem  1. testa a versão nova numa pasta separada (.verificacao), com o servidor atual LIGADO;
rem  2. só se todos os testes passarem, troca a versão, compila e atualiza o banco;
rem  3. faz uma cópia do banco antes de atualizá-lo;
rem  4. se a compilação ou o banco falharem, volta para a versão anterior, volta o banco para a cópia e religa tudo.
rem Uso: atualizar-do-github.bat            (branch etapa-1)
rem      atualizar-do-github.bat OUTRA      (outra branch, para testes)
rem ============================================================================
rem O "git merge" pode trocar este próprio arquivo enquanto ele roda; por isso ele roda de uma cópia temporária.
if /i not "%~1"=="--copia" (
  copy /y "%~f0" "%TEMP%\central-atualizar-do-github.bat" >nul
  rem call: assim quem chamou este .bat continua depois; o bloco inteiro já foi lido, então o exit /b abaixo é seguro.
  call "%TEMP%\central-atualizar-do-github.bat" --copia "%~dp0." %1
  exit /b
)
cd /d "%~2"
set RAMO=%~3
if "%RAMO%"=="" set RAMO=etapa-1
if not exist logs mkdir logs
set LOG=logs\atualizar-do-github.log
set SERVIDOR=src\CentralContabil.Servidor\bin\Release\net10.0\CentralContabil.Servidor.exe
set VERIF=.verificacao
set MOTIVO=
set VOLTAR_BANCO=
set COPIA_BANCO=
echo ==== Atualizar do GitHub (%date% %time%) - branch %RAMO% ==== > %LOG%

git remote get-url origin >nul 2>&1
if errorlevel 1 (set "MOTIVO=esta pasta não está ligada ao GitHub. Rode o ligar-ao-github.bat." & goto falhou_sem_mexer)
rem Se algum arquivo do projeto foi mudado nesta pasta, não mexe em nada.
git diff --quiet HEAD --
if errorlevel 1 (git status --short >> %LOG% & set "MOTIVO=há arquivos do projeto alterados nesta pasta (veja o log)." & goto falhou_sem_mexer)

rem Como estava antes: o aplicativo estava aberto?
set APP_ABERTO=0
tasklist /fi "imagename eq CentralContabil.exe" /fo csv /nh 2>nul | find /i "CentralContabil.exe" >nul && set APP_ABERTO=1
for /f %%c in ('git rev-parse HEAD') do set ANTIGA=%%c
echo Versão atual: %ANTIGA%>> %LOG%

echo [1/5] Procurando versão nova no GitHub...
git fetch -q origin %RAMO% >> %LOG% 2>&1
if errorlevel 1 (set "MOTIVO=não consegui falar com o GitHub (internet ou login)." & goto falhou_sem_mexer)
for /f %%c in ('git rev-parse FETCH_HEAD') do set NOVA=%%c
echo Versão no GitHub: %NOVA%>> %LOG%
if "%NOVA%"=="%ANTIGA%" (
  echo JA_ATUALIZADA>> %LOG%
  echo Já está na versão mais nova.
  call :ligar %APP_ABERTO%
  goto fim
)
git merge-base --is-ancestor HEAD %NOVA%
if errorlevel 1 (set "MOTIVO=a versão do GitHub não continua a desta pasta (histórico diferente)." & goto falhou_sem_mexer)

echo [2/5] Testando a versão nova numa pasta separada (o servidor continua ligado)...
call :limpar_verificacao
git worktree add -q --detach %VERIF% %NOVA% >> %LOG% 2>&1
if errorlevel 1 (set "MOTIVO=não consegui preparar a pasta de teste." & goto falhou_sem_mexer)
copy /y .env %VERIF%\.env >nul
rem Compila TUDO (servidor, aplicativo e testes) e depois roda os testes.
dotnet build %VERIF%\CentralContabil.slnx -c Release -nologo -v:minimal > logs\testar.log 2>&1
set RESULTADO_TESTES=%errorlevel%
if "%RESULTADO_TESTES%"=="0" dotnet test %VERIF%\CentralContabil.slnx -c Release --no-build -nologo -v:minimal --logger "console;verbosity=normal" >> logs\testar.log 2>&1
if "%RESULTADO_TESTES%"=="0" set RESULTADO_TESTES=%errorlevel%
call :limpar_verificacao
if not "%RESULTADO_TESTES%"=="0" (
  echo TESTES_FALHARAM>> logs\testar.log
  set "MOTIVO=a versão nova não compilou ou não passou nos testes (veja logs\testar.log)."
  goto falhou_sem_mexer
)
echo TESTES_OK>> logs\testar.log
echo FIM>> logs\testar.log

echo [3/5] Trocando para a versão nova...
taskkill /im CentralContabil.exe /f >nul 2>&1
taskkill /im CentralContabil.Servidor.exe /f >nul 2>&1
git merge -q --ff-only %NOVA% >> %LOG% 2>&1
if errorlevel 1 (set "MOTIVO=não consegui trocar os arquivos para a versão nova." & goto voltar)

echo [4/5] Compilando e atualizando o banco...
dotnet build CentralContabil.slnx -c Release -nologo -v:minimal >> %LOG% 2>&1
if errorlevel 1 (set "MOTIVO=a compilação da versão nova falhou nesta pasta." & goto voltar)
rem Cópia do banco ANTES de mexer nele: se a atualização do banco falhar, ele volta para esta cópia.
for /f %%t in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd_HHmmss"') do set CARIMBO=%%t
set COPIA_BANCO=backups\antes-de-atualizar\%CARIMBO%_%ANTIGA:~0,7%.dump
"%SERVIDOR%" copiar-banco "%COPIA_BANCO%" >> %LOG% 2>&1
if errorlevel 1 (set "MOTIVO=não consegui fazer a cópia do banco antes de atualizar; o banco não foi mexido." & goto voltar)
"%SERVIDOR%" migrar >> %LOG% 2>&1
if errorlevel 1 (set "MOTIVO=a atualização do banco de dados falhou." & set "VOLTAR_BANCO=1" & goto voltar)

rem Guarda só as 10 cópias mais recentes de antes-de-atualizar e os 3 bancos de atualização que falhou mais recentes.
"%SERVIDOR%" limpar-copias >> %LOG% 2>&1
echo [5/5] Ligando o servidor e o aplicativo...
echo ATUALIZAR_DO_GITHUB_OK>> %LOG%
call :ligar 1
echo.
echo Atualizado para a versão %NOVA:~0,7%.
goto fim

:voltar
rem Volta os arquivos para a versão anterior (só arquivos do Git; .env, dados e logs não são tocados) e recompila.
echo VOLTANDO_PARA %ANTIGA%>> %LOG%
echo Algo falhou. Voltando para a versão anterior...
if "%VOLTAR_BANCO%"=="1" (
  echo Voltando o banco para a cópia de antes da atualização...
  "%SERVIDOR%" voltar-banco "%COPIA_BANCO%" >> %LOG% 2>&1
  if errorlevel 1 (echo BANCO_NAO_VOLTOU>> %LOG% & set "MOTIVO=%MOTIVO% ATENÇÃO: o banco NÃO voltou sozinho; a cópia está em %COPIA_BANCO%.") else (echo BANCO_VOLTOU>> %LOG%)
)
rem Retenção das cópias, com a versão nova (que tem o comando); o banco que falhou acabou de virar uma cópia guardada.
if "%VOLTAR_BANCO%"=="1" "%SERVIDOR%" limpar-copias >> %LOG% 2>&1
git reset -q --hard %ANTIGA% >> %LOG% 2>&1
dotnet build CentralContabil.slnx -c Release -nologo -v:minimal >> %LOG% 2>&1
if errorlevel 1 echo VERSAO_ANTERIOR_NAO_COMPILOU>> %LOG%
goto falhou

:falhou_sem_mexer
:falhou
echo FALHOU: %MOTIVO%>> %LOG%
rem Religa o servidor (e o aplicativo, se estava aberto) na versão que estava rodando antes.
call :ligar %APP_ABERTO%
echo ATUALIZACAO_NAO_FEITA>> %LOG%
echo.
echo ==================================================================
echo  ATUALIZAÇÃO NÃO FEITA: %MOTIVO%
echo  A versão anterior continua funcionando: o servidor está ligado.
echo  Detalhes em %LOG%
echo ==================================================================
pause
goto fim

rem ---------------------------------------------------------------------------
:ligar
rem %1 = 1 para abrir também o aplicativo. Só liga o que estiver desligado.
rem (/fo csv: no formato normal o tasklist corta nomes longos como CentralContabil.Servidor.exe)
tasklist /fi "imagename eq CentralContabil.Servidor.exe" /fo csv /nh 2>nul | find /i "CentralContabil.Servidor.exe" >nul
if errorlevel 1 (
  if exist "%SERVIDOR%" (call iniciar-servidor.bat & echo SERVIDOR_RELIGADO>> %LOG%) else (echo SERVIDOR_NAO_COMPILADO>> %LOG%)
) else (echo SERVIDOR_JA_LIGADO>> %LOG%)
if "%~1"=="1" (
  tasklist /fi "imagename eq CentralContabil.exe" /fo csv /nh 2>nul | find /i "CentralContabil.exe" >nul || call iniciar-aplicativo.bat
)
exit /b 0

:limpar_verificacao
if exist %VERIF%\.env del /q %VERIF%\.env
git worktree remove --force %VERIF% >nul 2>&1
if exist %VERIF% rmdir /s /q %VERIF% >nul 2>&1
git worktree prune >nul 2>&1
exit /b 0

:fim
echo FIM>> %LOG%
