@echo off
chcp 65001 >nul
setlocal
rem O git pull pode trocar este próprio arquivo enquanto ele roda; por isso ele roda de uma cópia temporária.
if /i not "%~1"=="--copia" (
  copy /y "%~f0" "%TEMP%\central-atualizar-do-github.bat" >nul
  "%TEMP%\central-atualizar-do-github.bat" --copia "%~dp0."
  exit /b
)
cd /d "%~2"
if not exist logs mkdir logs
set LOG=logs\atualizar-do-github.log
echo ==== Atualizar do GitHub (%date% %time%) ==== > %LOG%
git remote get-url origin >nul 2>&1 || (echo SEM_GITHUB>> %LOG% & echo Rode antes o ligar-ao-github.bat. & goto fim)
rem Se algum arquivo do projeto foi mudado nesta pasta, não mexe em nada.
git diff --quiet HEAD -- || (echo ALTERACOES_LOCAIS>> %LOG% & git status --short >> %LOG% & echo Há arquivos do projeto alterados nesta pasta. Nada foi atualizado. Veja %LOG% & goto fim)
echo [1/3] Baixando a versão mais nova do GitHub...
git pull -q --ff-only origin etapa-1 >> %LOG% 2>&1 || (echo FALHOU_PULL>> %LOG% & echo Não consegui atualizar. Veja %LOG% & goto fim)
git log --oneline -1 >> %LOG%
rem O aplicativo e o servidor abertos travam os arquivos da compilação: fecha os dois antes dos testes.
taskkill /im CentralContabil.exe /f >nul 2>&1
taskkill /im CentralContabil.Servidor.exe /f >nul 2>&1
echo [2/3] Rodando os testes...
dotnet test CentralContabil.slnx -c Release -nologo -v:minimal --logger "console;verbosity=normal" > logs\testar.log 2>&1
if errorlevel 1 (echo TESTES_FALHARAM>> logs\testar.log & echo TESTES_FALHARAM>> %LOG% & echo Algum teste falhou. O aplicativo não foi reaberto. Veja logs\testar.log & goto fim)
echo TESTES_OK>> logs\testar.log
echo FIM>> logs\testar.log
echo [3/3] Compilando e abrindo...
echo ATUALIZAR_DO_GITHUB_OK>> %LOG%
call atualizar-e-abrir.bat
:fim
echo FIM>> %LOG%
