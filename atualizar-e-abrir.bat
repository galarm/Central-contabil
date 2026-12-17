@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
if not exist logs mkdir logs
set LOG=logs\atualizar.log
set SERVIDOR=src\CentralContabil.Servidor\bin\Release\net10.0\CentralContabil.Servidor.exe
echo ==== Atualizar e abrir (%date% %time%) ==== > %LOG%
echo Fechando o aplicativo e o servidor (se estiverem abertos)...
taskkill /im CentralContabil.exe /f >nul 2>&1
taskkill /im CentralContabil.Servidor.exe /f >nul 2>&1
echo Compilando...
dotnet build CentralContabil.slnx -c Release -nologo -v:minimal >> %LOG% 2>&1 || (echo COMPILAR_FALHOU>> %LOG% & echo A compilação falhou. Veja %LOG% & pause & exit /b 1)
echo Atualizando o banco...
%SERVIDOR% migrar >> %LOG% 2>&1 || (echo MIGRAR_FALHOU>> %LOG% & echo Falhou. Veja %LOG% & pause & exit /b 1)
%SERVIDOR% seed >> %LOG% 2>&1 || (echo SEED_FALHOU>> %LOG% & echo Falhou. Veja %LOG% & pause & exit /b 1)
echo ATUALIZAR_OK>> %LOG%
call iniciar-servidor.bat
timeout /t 3 >nul
call iniciar-aplicativo.bat
