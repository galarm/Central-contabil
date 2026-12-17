@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
if not exist logs mkdir logs
set LOG=logs\limpar-versao-antiga.log
set SERVIDOR=src\CentralContabil.Servidor\bin\Release\net10.0\CentralContabil.Servidor.exe
echo ==== Limpar versão antiga (%date% %time%) ==== > %LOG%
echo Remove a versão antiga (Next.js): as tabelas dela no banco (só dados fictícios) e os arquivos dela nesta pasta.
if not exist %SERVIDOR% (echo SEM_COMPILAR>> %LOG% & echo Rode o compilar.bat antes. & goto fim)
%SERVIDOR% remover-versao-antiga >> %LOG% 2>&1
for %%D in (node_modules .next drizzle scripts src\app src\componentes src\db src\lib src\modulos testes) do if exist "%%D" rmdir /s /q "%%D" >> %LOG% 2>&1
for %%F in (package.json package-lock.json next.config.ts next-env.d.ts drizzle.config.ts vitest.config.mts tsconfig.json tsconfig.tsbuildinfo AGENTS.md verificar-dotnet.bat instalar.bat iniciar.bat) do if exist "%%F" del /q "%%F" >> %LOG% 2>&1
echo LIMPAR_OK>> %LOG%
echo Pronto.
:fim
echo FIM>> %LOG%
