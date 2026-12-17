@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
if not exist logs mkdir logs
set "LOG=%~dp0logs\calculadora-preparar.log"
echo ==== Preparar a calculadora da Receita (%date% %time%) ==== > "%LOG%"
rem Versões conferidas pela Central em 17/12/2026 (calculadora 1.0.2).
set CALC_COMMIT=a926d5a76095ac0295a6612a9a54db7ffead2396
set RR_COMMIT=0d4b073da96db8d015e50736d1552bbc7623224e
rem Pasta da calculadora (FORA do projeto): CALCULADORA_DIR do .env; padrão ..\calculadora-rtc-simples-nacional
set "CALC_DIR=..\calculadora-rtc-simples-nacional"
if exist .env for /f "usebackq eol=# tokens=1,* delims==" %%a in (".env") do if /i "%%a"=="CALCULADORA_DIR" set "CALC_DIR=%%b"
for %%i in ("%CALC_DIR%") do set "CALC_DIR=%%~fi"
echo Pasta da calculadora: %CALC_DIR%>> "%LOG%"

echo [1/5] Conferindo o Java 25...
where java >nul 2>&1 || (echo JAVA_AUSENTE>> "%LOG%" & echo O Java não foi encontrado. Instale o Temurin 25 ^(adoptium.net^) marcando "Add to PATH" e "Set JAVA_HOME". & pause & exit /b 1)
powershell -NoProfile -Command "$l = (& java -XshowSettings:properties -version 2>&1 | Out-String); if ($l -match 'java\.specification\.version = ([\d.]+)') { $p = $Matches[1].Split('.'); $v = [int]$p[0]; if ($v -eq 1 -and $p.Length -gt 1) { $v = [int]$p[1] }; Write-Host ('Java encontrado: ' + $v); if ($v -lt 25) { exit 1 } } else { exit 1 }" >> "%LOG%" 2>&1 || (echo JAVA_ANTIGO>> "%LOG%" & echo O Java deste PC é antigo. A calculadora precisa do Java 25: instale o Temurin 25 e abra este arquivo de novo. & pause & exit /b 1)
if "%JAVA_HOME%"=="" (echo JAVA_HOME_AUSENTE>> "%LOG%" & echo Falta a variável JAVA_HOME. Reinstale o Temurin 25 marcando "Set JAVA_HOME variable". & pause & exit /b 1)

echo [2/5] Configurando o endereço da calculadora no .env (se ainda não estiver)...
if exist .env findstr /b /c:"CALCULADORA_URL=" .env >nul 2>&1 || (
  >> .env echo.
  >> .env echo # Simulação CBS/IBS: calculadora da Receita, só o servidor fala com ela
  >> .env echo CALCULADORA_URL=http://127.0.0.1:8082/api
  echo ADICIONADO_CALCULADORA_URL>> "%LOG%"
)

echo [3/5] Baixando a calculadora e os scripts do banco (só na primeira vez; precisa de internet)...
if exist "%CALC_DIR%\pom.xml" (echo - Já baixada.>> "%LOG%") else (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0ferramentas\baixar-calculadora.ps1" -Destino "%CALC_DIR%" -CommitCalc %CALC_COMMIT% -CommitRR %RR_COMMIT% >> "%LOG%" 2>&1 || (echo BAIXAR_FALHOU>> "%LOG%" & echo Falhou o download. Veja logs\calculadora-preparar.log & pause & exit /b 1)
)

cd /d "%CALC_DIR%"
echo [4/5] Gerando o banco da calculadora (README, passo 3)...
if not exist calculadora\db mkdir calculadora\db
if exist calculadora\db\calculadora-pro.db (echo - Banco já existe.>> "%LOG%") else (
  call mvnw.cmd flyway:migrate -Dflyway.configFiles=flyway\flyway-pro.conf --batch-mode --errors >> "%LOG%" 2>&1 || (echo BANCO_FALHOU>> "%LOG%" & echo Falhou a geração do banco. Veja logs\calculadora-preparar.log & pause & exit /b 1)
)
if not exist calculadora\db\calculadora-pro.db (echo BANCO_AUSENTE>> "%LOG%" & echo O banco não foi criado. Veja logs\calculadora-preparar.log & pause & exit /b 1)

echo [5/5] Gerando o programa da calculadora (README, passo 6)...
call mvnw.cmd clean package -DskipTests --batch-mode >> "%LOG%" 2>&1 || (echo PACOTE_FALHOU>> "%LOG%" & echo Falhou. Veja logs\calculadora-preparar.log & pause & exit /b 1)
if not exist target\api-simples-nacional.jar (echo JAR_AUSENTE>> "%LOG%" & echo Não gerou target\api-simples-nacional.jar. & pause & exit /b 1)

echo PREPARAR_OK>> "%LOG%"
echo.
echo Pronto. Agora rode iniciar-calculadora.bat (e reinicie o servidor da Central se ele já estava aberto).
pause
