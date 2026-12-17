@echo off
chcp 65001 >nul
cd /d "%~dp0"
if not exist logs mkdir logs
rem Fecha o aplicativo e o servidor se estiverem abertos (senão o Windows não deixa substituir os arquivos).
taskkill /im CentralContabil.exe /f >nul 2>&1
taskkill /im CentralContabil.Servidor.exe /f >nul 2>&1
echo Compilando a Central Contábil (servidor, aplicativo e testes)...
dotnet build CentralContabil.slnx -c Release -nologo -v:minimal > logs\compilar.log 2>&1
if errorlevel 1 (echo COMPILAR_FALHOU>> logs\compilar.log & echo A compilação falhou. Veja logs\compilar.log) else (echo COMPILAR_OK>> logs\compilar.log & echo Compilado com sucesso.)
echo FIM>> logs\compilar.log
pause
