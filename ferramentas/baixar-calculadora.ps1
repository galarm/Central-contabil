# Baixa a calculadora de CBS/IBS do Simples Nacional da Receita Federal (repositório oficial no GitHub)
# numa pasta SEPARADA da Central, e junta a pasta flyway/ do repositório calculadora-rtc-regime-regular,
# como manda o README da calculadora. Versões fixas (commits conferidos), para não mudar sem aviso.
param([Parameter(Mandatory)][string]$Destino, [Parameter(Mandatory)][string]$CommitCalc, [Parameter(Mandatory)][string]$CommitRR)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$tmp = Join-Path $env:TEMP ("calc-rtc-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    function Baixar($repo, $commit) {
        $zip = Join-Path $tmp "$repo.zip"
        $url = "https://codeload.github.com/ReceitaFederal/$repo/zip/$commit"
        Write-Host "Baixando $repo ($commit)..."
        Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing
        $pasta = Join-Path $tmp $repo
        Expand-Archive -LiteralPath $zip -DestinationPath $pasta -Force
        return (Get-ChildItem $pasta -Directory | Select-Object -First 1).FullName
    }
    $calc = Baixar 'calculadora-rtc-simples-nacional' $CommitCalc
    $rr = Baixar 'calculadora-rtc-regime-regular' $CommitRR
    if (-not (Test-Path (Join-Path $calc 'pom.xml'))) { throw 'O pacote da calculadora veio sem pom.xml.' }
    if (-not (Test-Path (Join-Path $rr 'flyway\flyway-pro.conf'))) { throw 'O repositório regime-regular veio sem flyway\flyway-pro.conf.' }
    New-Item -ItemType Directory -Path $Destino -Force | Out-Null
    Copy-Item -Path (Join-Path $calc '*') -Destination $Destino -Recurse -Force
    Copy-Item -Path (Join-Path $rr 'flyway') -Destination $Destino -Recurse -Force
    Set-Content -Path (Join-Path $Destino 'VERSAO-CENTRAL.txt') -Encoding UTF8 -Value @(
        "Baixada pela Central Contábil em $(Get-Date -Format 'dd/MM/yyyy HH:mm')",
        "calculadora-rtc-simples-nacional: $CommitCalc",
        "calculadora-rtc-regime-regular (flyway): $CommitRR")
    Write-Host "OK: calculadora em $Destino"
}
finally { Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue }
