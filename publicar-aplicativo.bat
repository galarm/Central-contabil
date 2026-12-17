@echo off
chcp 65001 >nul
cd /d "%~dp0"
if not exist logs mkdir logs
if not exist dados-servidor\aplicativo\servidor.json (
  echo Falta dados-servidor\aplicativo\servidor.json: ligue o servidor uma vez ^(iniciar-servidor.bat^) e rode de novo.
  echo SEM_SERVIDOR_JSON> logs\publicar.log
  pause & exit /b 1
)
echo Gerando o aplicativo para instalar nos outros computadores (pode levar alguns minutos)...
if exist publicado\aplicativo rmdir /s /q publicado\aplicativo
dotnet publish src\CentralContabil.App\CentralContabil.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publicado\aplicativo > logs\publicar.log 2>&1
if errorlevel 1 (echo PUBLICAR_FALHOU>> logs\publicar.log & echo Falhou. Veja logs\publicar.log & pause & exit /b 1)
rem Só o que o outro PC precisa: o programa, o servidor.json (endereço + impressão do certificado, SEM chave) e o instalador.
copy /y dados-servidor\aplicativo\servidor.json publicado\aplicativo\servidor.json >nul
copy /y ferramentas\instalar-aplicativo.bat publicado\aplicativo\instalar.bat >nul
copy /y ferramentas\instalar-aplicativo.ps1 publicado\aplicativo\instalar.ps1 >nul
if exist publicado\CentralContabil-aplicativo.zip del publicado\CentralContabil-aplicativo.zip
powershell -NoProfile -Command "Compress-Archive -Path 'publicado\aplicativo\*' -DestinationPath 'publicado\CentralContabil-aplicativo.zip'" >> logs\publicar.log 2>&1
echo PUBLICAR_OK>> logs\publicar.log
echo.
echo Pronto: publicado\CentralContabil-aplicativo.zip
echo Em cada PC do escritório: copie o .zip, extraia e dê dois cliques em instalar.bat.
pause
