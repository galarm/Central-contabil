@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
if not exist logs mkdir logs
set LOG=logs\ligar-ao-github.log
set REPO=https://github.com/galarm/Central-contabil.git
echo ==== Ligar esta pasta ao GitHub (%date% %time%) ==== > %LOG%
where git >nul 2>&1 || (echo SEM_GIT>> %LOG% & echo O Git não está instalado. & goto fim)
rem Esta pasta já está ligada ao GitHub? Então não faz nada.
git remote get-url origin >nul 2>&1 && (echo JA_LIGADA>> %LOG% & echo Esta pasta já está ligada ao GitHub. & goto mostrar)
rem O histórico antigo desta pasta não é apagado: vira .git-antigo.
if exist .git (
  if exist .git-antigo (echo GIT_ANTIGO_EXISTE>> %LOG% & echo Já existe uma pasta .git-antigo. Nada foi alterado. & goto fim)
  move .git .git-antigo >> %LOG% 2>&1 || (echo FALHOU_MOVER>> %LOG% & echo Não consegui renomear o .git antigo. & goto fim)
  attrib +h .git-antigo >nul 2>&1
)
echo [1/3] Ligando a pasta ao GitHub...
git init -q -b etapa-1 >> %LOG% 2>&1
rem Os arquivos já têm o fim de linha certo; o Git não deve convertê-los.
git config core.autocrlf false
git remote add origin %REPO% >> %LOG% 2>&1
echo [2/3] Baixando o histórico (se o GitHub pedir, entre com a sua conta na janela que abrir)...
git fetch origin >> %LOG% 2>&1 || (echo FALHOU_FETCH>> %LOG% & echo Não consegui baixar do GitHub. Veja %LOG% & goto fim)
echo [3/3] Apontando para a branch etapa-1 (os arquivos da pasta NÃO são alterados)...
git reset -q origin/etapa-1 >> %LOG% 2>&1
git branch -q -u origin/etapa-1 >> %LOG% 2>&1
echo LIGAR_OK>> %LOG%
:mostrar
echo.>> %LOG%
echo ---- git remote -v>> %LOG%
git remote -v >> %LOG% 2>&1
echo ---- git log --oneline -8>> %LOG%
git log --oneline -8 >> %LOG% 2>&1
echo ---- git status>> %LOG%
git status >> %LOG% 2>&1
echo Pronto. Resultado em %LOG%
:fim
echo FIM>> %LOG%
pause
