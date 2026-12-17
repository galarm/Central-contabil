# Valida a Central contra a calculadora da Receita LIGADA neste PC (não usa o simulador dos testes).
# Chama direto a API da calculadora e grava as respostas REAIS (status, cabeçalhos e corpo) em
# logs\validacao-calculadora\. Os dados das operações são fictícios.
$ErrorActionPreference = 'Stop'
$base = 'http://127.0.0.1:8082/api'
$saida = Join-Path $PSScriptRoot '..\logs\validacao-calculadora'
New-Item -ItemType Directory -Force -Path $saida | Out-Null
Add-Type -AssemblyName System.Net.Http
$http = New-Object System.Net.Http.HttpClient
$http.Timeout = [TimeSpan]::FromSeconds(60)

function Chamar($nome, $metodo, $caminho, $corpo) {
    $req = New-Object System.Net.Http.HttpRequestMessage($metodo, "$base/$caminho")
    if ($corpo) { $req.Content = New-Object System.Net.Http.StringContent($corpo, [Text.Encoding]::UTF8, 'application/json') }
    $r = $http.SendAsync($req).GetAwaiter().GetResult()
    $texto = $r.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $cab = ($r.Headers | ForEach-Object { "$($_.Key): $($_.Value -join ', ')" }) -join "`n"
    if ($corpo) { [IO.File]::WriteAllText((Join-Path $saida "$nome.enviado.json"), $corpo, (New-Object Text.UTF8Encoding $false)) }
    [IO.File]::WriteAllText((Join-Path $saida "$nome.resposta.json"), $texto, (New-Object Text.UTF8Encoding $false))
    [IO.File]::WriteAllText((Join-Path $saida "$nome.status.txt"), "$metodo $base/$caminho`nHTTP $([int]$r.StatusCode)`n$cab", (New-Object Text.UTF8Encoding $false))
    Write-Host "$nome -> HTTP $([int]$r.StatusCode)"
    return @{ Status = [int]$r.StatusCode; Corpo = $texto }
}

$data = '2027-03-15'
Chamar '01-versao' 'GET' 'versao' $null | Out-Null
$atv = Chamar '02-atividades' 'GET' "calculadora/simples-nacional/atividades?data=$data&tpDoc=55&cClassTrib=000001" $null
$lista = $atv.Corpo | ConvertFrom-Json
$escolhida = $lista | Where-Object { $_.anexoSemFatorR -eq 'I' -and $_.admissivelNoDocumento -ne $false } | Select-Object -First 1
if (-not $escolhida) { $escolhida = $lista | Select-Object -First 1 }
Write-Host ("Atividade escolhida: " + $escolhida.codigo + " - " + $escolhida.descricao + " (anexo " + $escolhida.anexoSemFatorR + ")")
$anexo = 'anexo' + $escolhida.anexoSemFatorR

# 03: operação que deve CALCULAR (NF-e, CRT 1, um item de R$ 1.000,00). Alíquotas fictícias.
$calcula = [ordered]@{
    id = 'validacao-central-01'; versao = '3.0.0'; data = $data; tpDoc = '55'; CRT = '1'
    aliquotasEfetivas = [ordered]@{ fatorR = $false; impedimentoSublimite = $false }
    itens = @([ordered]@{ numero = 1; cAtivSN = $escolhida.codigo; cClassTrib = '000001'; ncm = '22021000'; baseCalculo = '1000.00'; valorImpostoSeletivo = '0.00' },
              [ordered]@{ numero = 2; cAtivSN = $escolhida.codigo; cClassTrib = '000001'; baseCalculo = '250.00'; valorImpostoSeletivo = '0.00' })
}
$par = [ordered]@{ pCBSSN = '1.1612'; pIBSSN = '0.0129' }
if ($escolhida.anexoSemFatorR -in @('III','IV','V')) { $par['semRedistribuicaoISS'] = [ordered]@{ pCBSSN = '1.2000'; pIBSSN = '0.0150' } }
$calcula.aliquotasEfetivas[$anexo] = $par
Chamar '03-calcula' 'POST' 'calculadora/observabilidade/simples-nacional/nao-assistido' ($calcula | ConvertTo-Json -Depth 10) | Out-Null

# 04: operação que deve ser RECUSADA (sem alíquotas efetivas).
$recusa = [ordered]@{
    id = 'validacao-central-02'; versao = '3.0.0'; data = $data; tpDoc = '55'; CRT = '1'
    itens = @([ordered]@{ numero = 1; cAtivSN = $escolhida.codigo; cClassTrib = '000001'; ncm = '22021000'; baseCalculo = '1000.00'; valorImpostoSeletivo = '0.00' })
}
$r4 = Chamar '04-recusa' 'POST' 'calculadora/observabilidade/simples-nacional/nao-assistido' ($recusa | ConvertTo-Json -Depth 10)

# 07: operação que calcula, mas com itens que a calculadora aponta como inconsistentes (erros por item).
$parcial = [ordered]@{
    id = 'validacao-central-03'; versao = '3.0.0'; data = $data; tpDoc = '55'; CRT = '1'
    aliquotasEfetivas = $calcula.aliquotasEfetivas
    itens = @([ordered]@{ numero = 1; cAtivSN = $escolhida.codigo; cClassTrib = '000001'; ncm = '22021000'; baseCalculo = '1000.00'; valorImpostoSeletivo = '0.00' },
              [ordered]@{ numero = 2; cAtivSN = $escolhida.codigo; cClassTrib = '000001'; ncm = '22021000'; nbs = '101011100'; baseCalculo = '100.00'; valorImpostoSeletivo = '0.00' },
              [ordered]@{ numero = 3; cAtivSN = '99'; cClassTrib = '000001'; ncm = '22021000'; baseCalculo = '100.00'; valorImpostoSeletivo = '0.00' })
}
Chamar '07-erros-por-item' 'POST' 'calculadora/observabilidade/simples-nacional/nao-assistido' ($parcial | ConvertTo-Json -Depth 10) | Out-Null

# 05: descrição de um código de erro que apareceu
$codigos = [regex]::Matches(((Get-ChildItem $saida -Filter '0[347]-*.resposta.json' | ForEach-Object { Get-Content $_.FullName -Raw }) -join ' '), '"code"\s*:\s*"(VSN-\d+)"') | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique
if (-not $codigos) { $codigos = @('VSN-039') }
$i = 0
foreach ($c in $codigos) { $i++; Chamar ("05-erro-" + $c) 'GET' "calculadora/observabilidade/simples-nacional/erros?codigo=$c" $null | Out-Null }
Chamar '06-erro-inexistente' 'GET' 'calculadora/observabilidade/simples-nacional/erros?codigo=VSN-999' $null | Out-Null
Write-Host 'VALIDACAO_FIM'
