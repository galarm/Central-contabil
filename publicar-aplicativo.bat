@echo off
chcp 65001 >nul
cd /d "%~dp0"
if not exist logs mkdir logs
echo Gerando o aplicativo para instalar nos outros computadores (pode levar alguns minutos)...
dotnet publish src\CentralContabil.App\CentralContabil.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publicado\aplicativo > logs\publicar.log 2>&1
if errorlevel 1 (echo PUBLICAR_FALHOU>> logs\publicar.log & echo Falhou. Veja logs\publicar.log & pause & exit /b 1)
if exist dados-servidor\aplicativo\servidor.json copy /y dados-servidor\aplicativo\servidor.json publicado\aplicativo\servidor.json >nul
echo PUBLICAR_OK>> logs\publicar.log
echo.
echo Pronto: a pasta publicado\aplicativo tem o CentralContabil.exe e o servidor.json.
echo Copie essa pasta inteira para cada computador do escritório.
pause
