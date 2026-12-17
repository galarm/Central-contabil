@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
if not exist logs mkdir logs
rem Pasta da calculadora (FORA do projeto): CALCULADORA_DIR do .env; padrão ..\calculadora-rtc-simples-nacional
set "CALC_DIR=..\calculadora-rtc-simples-nacional"
if exist .env for /f "usebackq eol=# tokens=1,* delims==" %%a in (".env") do if /i "%%a"=="CALCULADORA_DIR" set "CALC_DIR=%%b"
for %%i in ("%CALC_DIR%") do set "CALC_DIR=%%~fi"
set "LOG=%~dp0logs\calculadora-iniciar.log"
echo ==== Iniciar calculadora (%date% %time%) ==== > "%LOG%"
set "JDK="
for /f "usebackq delims=" %%j in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0ferramentas\achar-java25.ps1" 2^>^> "%LOG%"`) do set "JDK=%%j"
if not defined JDK (echo Não achei o Java 25 neste PC. Instale o Temurin 25 ^(adoptium.net^). & pause & exit /b 1)
if not exist "%CALC_DIR%\target\api-simples-nacional.jar" (echo A calculadora ainda não foi preparada. Rode preparar-calculadora.bat antes. & pause & exit /b 1)
rem Abre a calculadora numa janela minimizada. Perfil "offline" (porta 8082), ouvindo SÓ neste PC (127.0.0.1):
rem a calculadora não tem senha, então ninguém de fora deve alcançá-la; só o servidor da Central fala com ela.
rem -XX:-UseBASE64Intrinsics: mitigação de segurança do OpenJDK citada no CHANGELOG 1.0.1 da calculadora.
start "Calculadora da Receita (CBS/IBS)" /min cmd /c "cd /d "%CALC_DIR%" && "%JDK%\bin\java.exe" -XX:-UseBASE64Intrinsics -Dspring.profiles.active=offline -Dserver.address=127.0.0.1 -Dmanagement.server.address=127.0.0.1 -jar target\api-simples-nacional.jar > "%~dp0logs\calculadora.log" 2>&1"
echo Calculadora iniciando (janela minimizada "Calculadora da Receita (CBS/IBS)").
echo Ela leva uns 20 segundos para ficar pronta. Endereço: http://127.0.0.1:8082/api
echo Para desligar, feche essa janela. O que ela escreve fica em logs\calculadora.log.
timeout /t 5 >nul
