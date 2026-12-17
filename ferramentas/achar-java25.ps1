# Procura um Java 25 (ou mais novo) neste PC e escreve a pasta dele (java.home). Não depende da ordem do
# PATH: um Java antigo instalado antes (ex.: Java 8) não atrapalha. O diagnóstico vai para o erro padrão.
$ErrorActionPreference = 'SilentlyContinue'
$exes = New-Object System.Collections.Generic.List[string]
if ($env:JAVA_HOME) { $exes.Add((Join-Path $env:JAVA_HOME 'bin\java.exe')) }
foreach ($base in @("$env:ProgramFiles\Eclipse Adoptium", "$env:ProgramFiles\Java", "$env:ProgramFiles\Microsoft", "$env:ProgramFiles\Zulu", "$env:ProgramFiles\Amazon Corretto")) {
    if (Test-Path $base) { Get-ChildItem $base -Directory | Sort-Object Name -Descending | ForEach-Object { $exes.Add((Join-Path $_.FullName 'bin\java.exe')) } }
}
Get-Command java.exe -All -ErrorAction SilentlyContinue | ForEach-Object { $exes.Add($_.Source) }
$achou = $false
foreach ($java in ($exes | Select-Object -Unique)) {
    if (-not (Test-Path $java)) { continue }
    $achou = $true
    $saida = (& cmd /c "`"$java`" -XshowSettings:properties -version 2>&1" | Out-String)
    if ($saida -match 'java\.specification\.version = ([\d.]+)') {
        $partes = $Matches[1].Split('.'); $v = [int]$partes[0]
        if ($v -eq 1 -and $partes.Length -gt 1) { $v = [int]$partes[1] }
        $casa = if ($saida -match 'java\.home = (.+)') { $Matches[1].Trim() } else { Split-Path (Split-Path $java) }
        [Console]::Error.WriteLine("Java $v em $casa")
        if ($v -ge 25) { Write-Output $casa; exit 0 }
    } else { [Console]::Error.WriteLine("Não consegui ler a versão de $java") }
}
if (-not $achou) { [Console]::Error.WriteLine('Nenhum Java encontrado.') }
[Console]::Error.WriteLine('Nenhum Java 25 encontrado.')
exit 1
