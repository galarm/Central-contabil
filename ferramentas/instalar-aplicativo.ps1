# Instala a Central Contábil neste computador, só para o usuário atual (sem administrador).
# Copia o programa e o servidor.json, cria atalhos e testa se o servidor responde.
$ErrorActionPreference = 'Stop'
$origem  = $PSScriptRoot
$destino = Join-Path $env:LOCALAPPDATA 'Programs\CentralContabil'

function Parar($msg) { Write-Host ""; Write-Host "✖ $msg" -ForegroundColor Red; exit 1 }

if (-not (Test-Path (Join-Path $origem 'CentralContabil.exe'))) { Parar 'Não achei o CentralContabil.exe nesta pasta. Rode o instalar.bat de dentro da pasta do aplicativo.' }
if (-not (Test-Path (Join-Path $origem 'servidor.json')))      { Parar 'Falta o servidor.json nesta pasta. No PC do servidor, ligue o servidor uma vez e rode de novo o publicar-aplicativo.bat.' }

Write-Host '[1/3] Copiando o aplicativo...'
Get-Process CentralContabil -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500
New-Item -ItemType Directory -Force -Path $destino | Out-Null
Copy-Item (Join-Path $origem 'CentralContabil.exe') $destino -Force
Copy-Item (Join-Path $origem 'servidor.json') $destino -Force
Write-Host "      Instalado em $destino"

Write-Host '[2/3] Criando os atalhos (Área de Trabalho e Menu Iniciar)...'
$shell = New-Object -ComObject WScript.Shell
foreach ($pasta in @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Programs'))) {
    $atalho = $shell.CreateShortcut((Join-Path $pasta 'Central Contábil.lnk'))
    $atalho.TargetPath = Join-Path $destino 'CentralContabil.exe'
    $atalho.WorkingDirectory = $destino
    $atalho.Description = 'Central Contábil'
    $atalho.Save()
}

Write-Host '[3/3] Testando a conexão com o servidor...'
$cfg = Get-Content (Join-Path $destino 'servidor.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$uri = [Uri]$cfg.url
$ok = $false
try {
    $tcp = New-Object System.Net.Sockets.TcpClient
    $tarefa = $tcp.ConnectAsync($uri.Host, $uri.Port)
    $ok = $tarefa.Wait(4000) -and $tcp.Connected
    $tcp.Dispose()
} catch { $ok = $false; $erro = $_.Exception.GetBaseException().Message }

Write-Host ''
if ($ok) {
    Write-Host "✔ Pronto. O servidor $($uri.Host) respondeu na porta $($uri.Port)." -ForegroundColor Green
    Write-Host '  Abra a Central Contábil pelo atalho na Área de Trabalho.'
} else {
    Write-Host "⚠ Instalado, mas o servidor $($uri.Host):$($uri.Port) NÃO respondeu agora." -ForegroundColor Yellow
    if ($erro) { Write-Host "  Detalhe: $erro" }
    Write-Host '  Confira no PC do servidor:'
    Write-Host '   1. o servidor está ligado (iniciar-servidor.bat);'
    Write-Host '   2. o liberar-firewall.bat foi rodado lá;'
    Write-Host '   3. os dois PCs estão na mesma rede.'
    Write-Host "  Se o nome $($uri.Host) não for encontrado, troque no servidor.json o nome pelo IP do servidor"
    Write-Host '  (o liberar-firewall.bat mostra o IP) e rode este instalar.bat de novo.'
}
