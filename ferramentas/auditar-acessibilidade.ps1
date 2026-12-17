# Auditoria de acessibilidade do Central Contábil (equivalente, para Windows, ao axe-core da web).
# Usa a UI Automation do Windows - a mesma interface que leitores de tela como o NVDA e o Narrador usam.
# Abre cada tela do menu (só navegação, não altera nada) e lista:
#   - controles que recebem foco pelo teclado mas não têm nome acessível;
#   - linhas de tabela/lista cujo nome é o nome técnico de uma classe.
# Pré-requisito: o aplicativo aberto e com login feito.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$AE = [System.Windows.Automation.AutomationElement]
$CT = [System.Windows.Automation.ControlType]
$saida = Join-Path $PSScriptRoot '..\logs\acessibilidade.log'
$linhas = New-Object System.Collections.Generic.List[string]
function Log($t) { $linhas.Add($t) }

$proc = Get-Process -Name CentralContabil -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Log 'ERRO: o aplicativo CentralContabil não está aberto.'; $linhas | Out-File $saida -Encoding utf8; exit 1 }
$condProc = New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $proc.Id)
$janela = $AE::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, $condProc)
if (-not $janela) { Log 'ERRO: janela do aplicativo não encontrada.'; $linhas | Out-File $saida -Encoding utf8; exit 1 }
Log ("Janela: " + $janela.Current.Name)
if ($janela.Current.Name -notlike 'Central Contábil — *') { Log 'AVISO: parece ser a tela de login; faça o login e rode de novo para auditar todas as telas.' }

$verificar = @($CT::Button, $CT::Edit, $CT::ComboBox, $CT::CheckBox, $CT::RadioButton, $CT::Hyperlink, $CT::List, $CT::DataGrid, $CT::Calendar)
$totalProblemas = 0

function Auditar($tela) {
    $todos = $janela.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    $focaveis = 0; $problemas = @()
    foreach ($e in $todos) {
        try { $c = $e.Current } catch { continue }
        if ($c.IsOffscreen) { continue }
        if ($c.IsKeyboardFocusable) { $focaveis++ }
        $semNome = [string]::IsNullOrWhiteSpace($c.Name)
        if ($c.IsKeyboardFocusable -and $c.IsEnabled -and $semNome -and ($verificar -contains $c.ControlType)) {
            $problemas += ("  - SEM NOME: " + $c.ControlType.ProgrammaticName + " (AutomationId='" + $c.AutomationId + "')")
        }
        if (($c.ControlType -eq $CT::DataItem -or $c.ControlType -eq $CT::ListItem) -and $c.Name -like 'CentralContabil.*') {
            $problemas += ("  - NOME TÉCNICO: " + $c.ControlType.ProgrammaticName + " '" + $c.Name + "'")
        }
    }
    $problemas = $problemas | Select-Object -Unique
    Log ("[" + $tela + "] elementos visíveis: " + $todos.Count + " · focáveis pelo teclado: " + $focaveis + " · problemas: " + @($problemas).Count)
    foreach ($p in $problemas) { Log $p }
    $script:totalProblemas += @($problemas).Count
}

$telas = @('Painel','Documentos','Obrigações','Empresas','Usuários','Distribuição da carteira','Catálogo de obrigações','Registro de atividades','Minha conta')
foreach ($t in $telas) {
    $cond = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, $CT::Button)),
        (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $t)))
    $botao = $janela.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if (-not $botao) {
        # Documentos pode estar com o contador no nome ("Documentos, 2 aguardando triagem")
        $botao = $janela.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) |
                 Where-Object { $_.Current.ControlType -eq $CT::Button -and $_.Current.Name -like "$t*" } | Select-Object -First 1
    }
    if (-not $botao) { Log ("[" + $t + "] não encontrado no menu (perfil sem acesso?)"); continue }
    $botao.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 1800
    Auditar $t
}
# Volta para o Painel
$cond = New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, 'Painel')
$p = $janela.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
if ($p) { $p.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
Log ""
Log ("TOTAL DE PROBLEMAS: " + $totalProblemas)
Log "AUDITORIA_FIM"
$linhas | Out-File $saida -Encoding utf8
