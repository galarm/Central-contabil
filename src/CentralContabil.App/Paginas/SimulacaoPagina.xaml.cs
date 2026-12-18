using System.Globalization;
using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

/// <summary>Linha editável de alíquotas por anexo.</summary>
public sealed class LinhaAnexo(string chave, string nome, bool temIss)
{
    public string Chave => chave;
    public string Nome => nome;
    public bool TemIss => temIss;
    public string Cbs { get; set; } = "";
    public string Ibs { get; set; } = "";
    public string CbsSem { get; set; } = "";
    public string IbsSem { get; set; } = "";
}

/// <summary>Item editável da operação (os nomes dos campos enviados são os do Swagger da calculadora).</summary>
public sealed class ItemSimulacao
{
    public int Numero { get; set; }
    public string Atividade { get; set; } = "";
    public string ClassTrib { get; set; } = "";
    public string Ncm { get; set; } = "";
    public string Nbs { get; set; } = "";
    public string Base { get; set; } = "";
    public string Is { get; set; } = "0,00";
    public string TribIss { get; set; } = "";
    public string RetIss { get; set; } = "";
    public string TpBm { get; set; } = "";
}

/// <summary>Linha do resultado por item, já traduzida.</summary>
public sealed class LinhaResultado
{
    public string Numero { get; init; } = "";
    public string Estado { get; init; } = "";
    public string Nivel { get; init; } = "";
    public string Anexo { get; init; } = "";
    public string Cbs { get; init; } = "";
    public string Ibs { get; init; } = "";
    public string Total { get; init; } = "";
    public string Observacao { get; init; } = "";
    public override string ToString() => $"Item {Numero}: {Estado}. {Observacao}";
}

public sealed class LinhaErroSimulacao
{
    public string Onde { get; init; } = "";
    public string Codigo { get; init; } = "";
    public string Titulo { get; init; } = "";
    public string Detalhe { get; init; } = "";
    public string Descricao { get; init; } = "";
}

public sealed class LinhaHistoricoSimulacao(SimulacaoResumo s)
{
    public Guid Id => s.Id;
    public string Quando => Ui.Momento(s.CriadoEm);
    public string Quem => s.UsuarioNome;
    public string Data => Rotulos.Data(s.DataFatoGerador);
    public string Documento => SimulacaoPagina.NomeDocumento(s.TpDoc);
    public string Situacao => s.Situacao == "calculada" ? "Calculada" : "Recusada";
    public string Nivel => s.Situacao == "calculada" ? "sucesso" : "erro";
    public string Cbs => SimulacaoPagina.Dinheiro(s.TotalCbs);
    public string Ibs => SimulacaoPagina.Dinheiro(s.TotalIbs);
    public string Versao => s.VersaoCalculadora ?? "—";
    public override string ToString() => $"Simulação de {Quando} por {Quem}, {Situacao}";
}

/// <summary>
/// Simulação de CBS/IBS do Simples Nacional. O aplicativo fala só com o servidor da Central;
/// o servidor é que chama a calculadora da Receita. É só SIMULAÇÃO: nada é lançado nem transmitido.
/// </summary>
public partial class SimulacaoPagina : UserControl, IPagina
{
    private static readonly CultureInfo Br = new("pt-BR");
    private bool _iniciado;
    private readonly List<LinhaAnexo> _anexos =
    [
        new("anexoI", "Anexo I", false), new("anexoII", "Anexo II", false),
        new("anexoIII", "Anexo III", true), new("anexoIV", "Anexo IV", true), new("anexoV", "Anexo V", true),
    ];
    private readonly System.Collections.ObjectModel.ObservableCollection<ItemSimulacao> _itens = [];

    // Domínios documentados no Swagger da calculadora (descrições dos campos).
    private static readonly List<Opcao> Documentos =
    [
        new("55", "55 · NF-e"), new("65", "65 · NFC-e"), new("57", "57 · CT-e"), new("67", "67 · CT-e OS"),
        new("63", "63 · BP-e"), new("93", "93 · BP-e TM"), new("62", "62 · NFCom"), new("91", "91 · NFS-e"),
    ];

    public static string NomeDocumento(string tpDoc) => Documentos.FirstOrDefault(d => d.Codigo == tpDoc)?.Texto ?? tpDoc;

    public SimulacaoPagina()
    {
        InitializeComponent();
        TpDoc.ItemsSource = Documentos;
        TpDoc.SelectedIndex = 0;
        EnteGov.ItemsSource = new List<Opcao> { new("", "Não é compra governamental"), new("1", "1 · União"), new("2", "2 · Estado"), new("3", "3 · Distrito Federal"), new("4", "4 · Município") };
        EnteGov.SelectedIndex = 0;
        Crt.ItemsSource = new List<Opcao> { new("1", "1 · Simples Nacional"), new("2", "2 · Excesso de sublimite"), new("3", "3 · Regime normal") };
        Crt.SelectedIndex = 0;
        RegimeIbsCbs.ItemsSource = new List<Opcao>
        {
            new("", "Não informar"), new("1", "1 · Optou pelo regime regular do IBS/CBS"), new("2", "2 · Opção pelo Simples pendente"),
        };
        RegimeIbsCbs.SelectedIndex = 0;
        OpSimpNac.ItemsSource = new List<Opcao> { new("3", "3 · ME/EPP"), new("4", "4 · Opção pendente"), new("1", "1 · Não optante"), new("2", "2 · MEI") };
        OpSimpNac.SelectedIndex = 0;
        RegApIbsCbs.ItemsSource = new List<Opcao>
        {
            new("1", "1 · IBS e CBS pelo Simples"), new("2", "2 · CBS pelo Simples, IBS pelo regular"), new("3", "3 · Os dois pelo regime regular"),
        };
        RegApIbsCbs.SelectedIndex = 0;
        RegApTrib.ItemsSource = new List<Opcao>
        {
            new("1", "1 · Federais e ISS pelo Simples"), new("2", "2 · Federais pelo Simples, ISS fora"), new("3", "3 · Federais e ISS fora"),
        };
        RegApTrib.SelectedIndex = 0;
        DataFato.SelectedDate = DateTime.Today;
        GradeAliquotas.ItemsSource = _anexos;
        GradeItens.ItemsSource = _itens;
        _itens.Add(new ItemSimulacao { Numero = 1 });
        AtualizarTipoDocumento();
    }

    public async Task CarregarAsync()
    {
        if (!_iniciado)
        {
            var empresas = await Sessao.Api.Get<List<OpcaoEmpresa>>("api/simulacoes/empresas");
            Empresa.ItemsSource = Ui.OpcoesEmpresas(empresas);
            if (empresas.Count == 1) Empresa.SelectedIndex = 0;
            _iniciado = true;
        }
        await VerificarCalculadoraAsync();
        await CarregarHistoricoAsync();
    }

    private async Task VerificarCalculadoraAsync()
    {
        var e = await Sessao.Api.Get<EstadoCalculadora>("api/simulacoes/calculadora");
        AvisoCalculadora.Visibility = e.Ligada ? Visibility.Collapsed : Visibility.Visible;
        AvisoCalculadoraTexto.Text = e.Mensagem;
        EstadoCalculadora.Text = e.Ligada
            ? $"Calculadora da Receita ligada · versão {e.VersaoApp ?? "?"} · banco {e.VersaoBanco ?? "?"}"
            : "";
        EstadoCalculadora.Visibility = e.Ligada ? Visibility.Visible : Visibility.Collapsed;
    }

    private Guid? EmpresaEscolhida => Empresa.SelectedValue is Guid g ? g : null;

    private async Task CarregarHistoricoAsync()
    {
        if (EmpresaEscolhida is not { } id)
        {
            GradeHistorico.ItemsSource = null;
            GradeHistorico.Visibility = Visibility.Collapsed;
            HistoricoVazio.Text = Empresa.Items.Count == 0
                ? "Nenhuma empresa do Simples Nacional na sua carteira."
                : "Escolha uma empresa para ver as simulações já feitas.";
            HistoricoVazio.Visibility = Visibility.Visible;
            return;
        }
        var lista = (await Sessao.Api.Get<List<SimulacaoResumo>>($"api/empresas/{id}/simulacoes")).Select(s => new LinhaHistoricoSimulacao(s)).ToList();
        GradeHistorico.ItemsSource = lista;
        GradeHistorico.Visibility = lista.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        HistoricoVazio.Text = "Nenhuma simulação feita para esta empresa ainda.";
        HistoricoVazio.Visibility = lista.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void Empresa_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        await Ui.Rodar(async () => { await CarregarHistoricoAsync(); await PreencherAliquotasAsync(); });

    private string? _competenciaPreenchida;

    private async void DataFato_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_iniciado || DataFato.SelectedDate?.ToString("yyyy-MM") == _competenciaPreenchida) return;
        await Ui.Rodar(PreencherAliquotasAsync);
    }

    // ------------------------------------------------------------ alíquotas guardadas por empresa e competência
    private static readonly CultureInfo Br = new("pt-BR");
    private static string Num(decimal? v) => v?.ToString("0.####", Br) ?? "";
    private string? Competencia => DataFato.SelectedDate?.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>Preenche a grade com as alíquotas guardadas da empresa para a competência da data (ou a anterior mais recente).</summary>
    private async Task PreencherAliquotasAsync()
    {
        GradeAliquotas.CancelEdit();
        var comp = Competencia;
        _competenciaPreenchida = comp;
        BotaoGuardarAliquotas.IsEnabled = Empresa.SelectedValue is Guid && comp is not null;
        BotaoGuardarAliquotas.Content = comp is null ? "Guardar estas alíquotas" : $"Guardar estas alíquotas para {Rotulos.Competencia(comp)}";
        if (Empresa.SelectedValue is not Guid empresa || comp is null) { OrigemAliquotas.Text = ""; return; }

        var r = await Sessao.Api.Get<AliquotasParaCompetencia>($"api/empresas/{empresa}/aliquotas", ("competencia", comp));
        foreach (var a in _anexos) { a.Cbs = a.Ibs = a.CbsSem = a.IbsSem = ""; }
        FatorR.IsChecked = Sublimite.IsChecked = false;
        if (r.Aliquotas is { } g)
        {
            foreach (var x in g.Anexos)
                if (_anexos.FirstOrDefault(a => a.Chave == x.Anexo) is { } linha)
                { linha.Cbs = Num(x.Cbs); linha.Ibs = Num(x.Ibs); linha.CbsSem = Num(x.CbsSemIss); linha.IbsSem = Num(x.IbsSemIss); }
            FatorR.IsChecked = g.FatorR;
            Sublimite.IsChecked = g.ImpedimentoSublimite;
            var quem = $"guardadas por {g.AtualizadoPor} em {Ui.Momento(g.AtualizadoEm)}";
            OrigemAliquotas.Text = g.Competencia == comp
                ? $"Preenchidas com as alíquotas de {Rotulos.Competencia(comp)} ({quem}). Pode editar antes de calcular."
                : $"Não há alíquotas guardadas para {Rotulos.Competencia(comp)}: preenchidas com as de {Rotulos.Competencia(g.Competencia)} ({quem}). " +
                  "Confira, porque a alíquota efetiva muda de um mês para outro.";
        }
        else
        {
            OrigemAliquotas.Text = $"Nenhuma alíquota guardada para esta empresa até {Rotulos.Competencia(comp)}. Preencha e clique em Guardar para usar nas próximas simulações.";
        }
        GradeAliquotas.Items.Refresh();
    }

    private async void GuardarAliquotas_Click(object sender, RoutedEventArgs e)
    {
        GradeAliquotas.CommitEdit(DataGridEditingUnit.Row, true);
        if (Empresa.SelectedValue is not Guid empresa || Competencia is not { } comp) return;
        AliquotasEfetivasDto? salvo = null;
        var ok = await Ui.Rodar(async () =>
        {
            decimal? D(string texto, string campo) => ParaDecimal(texto, campo) is { } t ? decimal.Parse(t, CultureInfo.InvariantCulture) : null;
            var anexos = _anexos.Select(a => new AliquotaAnexo(a.Chave, D(a.Cbs, $"CBS do {a.Nome}"), D(a.Ibs, $"IBS do {a.Nome}"),
                a.TemIss ? D(a.CbsSem, $"CBS sem redistribuição do {a.Nome}") : null, a.TemIss ? D(a.IbsSem, $"IBS sem redistribuição do {a.Nome}") : null)).ToList();
            salvo = await Sessao.Api.Put<AliquotasEfetivasDto>($"api/empresas/{empresa}/aliquotas/{comp}",
                new AliquotasEfetivasDados(FatorR.IsChecked == true, Sublimite.IsChecked == true, anexos));
        }, $"Alíquotas guardadas para {Rotulos.Competencia(comp)}.");
        if (ok && salvo is not null)
            OrigemAliquotas.Text = $"Alíquotas de {Rotulos.Competencia(comp)} guardadas por {salvo.AtualizadoPor} em {Ui.Momento(salvo.AtualizadoEm)}.";
    }

    private void TpDoc_SelectionChanged(object sender, SelectionChangedEventArgs e) => AtualizarTipoDocumento();

    private bool EhNfse => (TpDoc.SelectedItem as Opcao)?.Codigo == "91";

    private void AtualizarTipoDocumento()
    {
        if (CamposCrt is null) return;
        var nfse = EhNfse;
        CamposCrt.Visibility = nfse ? Visibility.Collapsed : Visibility.Visible;
        CamposNfse.Visibility = nfse ? Visibility.Visible : Visibility.Collapsed;
        var vis = nfse ? Visibility.Visible : Visibility.Collapsed;
        ColunaTribIss.Visibility = vis;
        ColunaRetIss.Visibility = vis;
        ColunaTpBm.Visibility = vis;
        ColunaIs.Visibility = nfse ? Visibility.Collapsed : Visibility.Visible;
        DicaItens.Text = nfse
            ? "NFS-e: exatamente 1 item. Base de cálculo = receita bruta do serviço. tribISSQN: 1 tributável, 2 imunidade, 3 exportação, 4 não incidência · " +
              "tpRetISSQN: 1 não retido, 2 retido pelo tomador, 3 pelo intermediário · tpBM: 1 isenção, 2 redução %, 3 redução R$, 4 alíquota diferenciada (opcional)."
            : "Base de cálculo = vProd + vFrete + vSeg + vOutro − vDesc, sem o Imposto Seletivo. Informe NCM (bens) ou NBS (serviços), nunca os dois. " +
              "Clique duas vezes numa célula para digitar.";
    }

    private void AdicionarItem_Click(object sender, RoutedEventArgs e)
    {
        GradeItens.CommitEdit(DataGridEditingUnit.Row, true);
        _itens.Add(new ItemSimulacao { Numero = _itens.Count + 1 });
    }

    private void RemoverItem_Click(object sender, RoutedEventArgs e)
    {
        GradeItens.CommitEdit(DataGridEditingUnit.Row, true);
        if (_itens.Count <= 1) return;
        var alvo = GradeItens.SelectedItem as ItemSimulacao ?? _itens[^1];
        _itens.Remove(alvo);
        for (var i = 0; i < _itens.Count; i++) _itens[i].Numero = i + 1;
        GradeItens.Items.Refresh();
    }

    private void Limpar_Click(object sender, RoutedEventArgs e)
    {
        GradeItens.CancelEdit();
        GradeAliquotas.CancelEdit();
        _itens.Clear();
        _itens.Add(new ItemSimulacao { Numero = 1 });
        foreach (var a in _anexos) { a.Cbs = a.Ibs = a.CbsSem = a.IbsSem = ""; }
        GradeAliquotas.Items.Refresh();
        FatorR.IsChecked = Sublimite.IsChecked = false;
        CartaoResultado.Visibility = Visibility.Collapsed;
        _ = Ui.Rodar(PreencherAliquotasAsync);
    }

    // ------------------------------------------------------------ montar o pedido
    /// <summary>Número digitado em formato brasileiro ou com ponto → texto com ponto decimal (como a calculadora pede).</summary>
    private static string? ParaDecimal(string? texto, string campo, bool obrigatorio = false)
    {
        var t = (texto ?? "").Trim().Replace("R$", "").Replace(" ", "");
        if (t == "")
        {
            if (obrigatorio) throw new ErroApi($"Preencha {campo}.");
            return null;
        }
        if (t.Contains(',')) t = t.Replace(".", "").Replace(',', '.');
        if (!decimal.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) || v < 0)
            throw new ErroApi($"{campo}: \"{texto}\" não é um número válido.");
        return t;
    }

    private static string? Vazio(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private JsonObject MontarOperacao()
    {
        GradeItens.CommitEdit(DataGridEditingUnit.Row, true);
        GradeAliquotas.CommitEdit(DataGridEditingUnit.Row, true);
        if (DataFato.SelectedDate is not { } data) throw new ErroApi("Escolha a data do fato gerador.");
        var tpDoc = ((Opcao)TpDoc.SelectedItem).Codigo;
        var op = new JsonObject
        {
            ["versao"] = "3.0.0",
            ["data"] = data.ToString("yyyy-MM-dd"),
            ["tpDoc"] = tpDoc,
        };
        if (EhNfse)
        {
            op["opSimpNac"] = ((Opcao)OpSimpNac.SelectedItem).Codigo;
            if (op["opSimpNac"]!.GetValue<string>() is "3" or "4")
            {
                op["regApIBSCBSSN"] = ((Opcao)RegApIbsCbs.SelectedItem).Codigo;
                op["regApTribSN"] = ((Opcao)RegApTrib.SelectedItem).Codigo;
            }
        }
        else
        {
            op["CRT"] = ((Opcao)Crt.SelectedItem).Codigo;
            if (Vazio(((Opcao)RegimeIbsCbs.SelectedItem).Codigo) is { } reg) op["tpRegimeIBSCBS"] = reg;
        }
        if (Vazio(((Opcao)EnteGov.SelectedItem).Codigo) is { } ente) op["tpEnteGov"] = ente;

        var aliq = new JsonObject { ["fatorR"] = FatorR.IsChecked == true, ["impedimentoSublimite"] = Sublimite.IsChecked == true };
        foreach (var a in _anexos)
        {
            var cbs = ParaDecimal(a.Cbs, $"CBS do {a.Nome}");
            var ibs = ParaDecimal(a.Ibs, $"IBS do {a.Nome}");
            if (cbs is null && ibs is null) continue;
            var anexo = new JsonObject { ["pCBSSN"] = cbs, ["pIBSSN"] = ibs };
            if (a.TemIss)
            {
                var cs = ParaDecimal(a.CbsSem, $"CBS sem redistribuição do {a.Nome}");
                var isem = ParaDecimal(a.IbsSem, $"IBS sem redistribuição do {a.Nome}");
                if (cs is not null || isem is not null) anexo["semRedistribuicaoISS"] = new JsonObject { ["pCBSSN"] = cs, ["pIBSSN"] = isem };
            }
            aliq[a.Chave] = anexo;
        }
        op["aliquotasEfetivas"] = aliq;

        var itens = new JsonArray();
        foreach (var i in _itens)
        {
            var item = new JsonObject { ["numero"] = i.Numero };
            if (Vazio(i.Atividade) is { } atv) item["cAtivSN"] = atv;
            if (Vazio(i.ClassTrib) is { } ct) item["cClassTrib"] = ct;
            if (Vazio(i.Nbs) is { } nbs) item["nbs"] = nbs;
            if (Vazio(i.Ncm) is { } ncm) item["ncm"] = ncm;
            item["baseCalculo"] = ParaDecimal(i.Base, $"a base de cálculo do item {i.Numero}", obrigatorio: true);
            if (EhNfse)
            {
                if (Vazio(i.TribIss) is { } t) item["tribISSQN"] = t;
                if (Vazio(i.RetIss) is { } r) item["tpRetISSQN"] = r;
                if (Vazio(i.TpBm) is { } bm) item["tpBM"] = bm;
            }
            else item["valorImpostoSeletivo"] = ParaDecimal(i.Is, $"o Imposto Seletivo do item {i.Numero}") ?? "0.00";
            itens.Add(item);
        }
        op["itens"] = itens;
        return op;
    }

    private async void Calcular_Click(object sender, RoutedEventArgs e)
    {
        if (EmpresaEscolhida is not { } empresa) { MessageBox.Show("Escolha a empresa.", "Simulação CBS/IBS", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        JsonObject op;
        try { op = MontarOperacao(); }
        catch (ErroApi ex) { MessageBox.Show(ex.Message, "Simulação CBS/IBS", MessageBoxButton.OK, MessageBoxImage.Information); return; }

        BotaoCalcular.IsEnabled = false;
        try
        {
            SimulacaoDetalhe? d = null;
            var ok = await Ui.Rodar(async () =>
            {
                try
                {
                    using var doc = JsonDocument.Parse(op.ToJsonString());
                    d = await Sessao.Api.Post<SimulacaoDetalhe>($"api/empresas/{empresa}/simulacoes", new PedidoSimulacao(doc.RootElement.Clone()));
                }
                catch (ErroApi ex) when (ex.Codigo == HttpStatusCode.ServiceUnavailable)
                {
                    // Calculadora desligada: aviso na própria tela, sem travar nada.
                    AvisoCalculadora.Visibility = Visibility.Visible;
                    AvisoCalculadoraTexto.Text = ex.Message;
                    EstadoCalculadora.Visibility = Visibility.Collapsed;
                }
            });
            if (ok && d is not null)
            {
                Mostrar(d);
                await Ui.Rodar(CarregarHistoricoAsync);
                CartaoResultado.BringIntoView();
            }
        }
        finally { BotaoCalcular.IsEnabled = true; }
    }

    private async void AbrirHistorico(LinhaHistoricoSimulacao? linha)
    {
        if (linha is null) return;
        SimulacaoDetalhe? d = null;
        if (await Ui.Rodar(async () => d = await Sessao.Api.Get<SimulacaoDetalhe>($"api/simulacoes/{linha.Id}")) && d is not null)
        {
            Mostrar(d);
            CartaoResultado.BringIntoView();
        }
    }

    private void Historico_DoubleClick(object sender, MouseButtonEventArgs e) => AbrirHistorico(GradeHistorico.SelectedItem as LinhaHistoricoSimulacao);

    private void Historico_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        AbrirHistorico(GradeHistorico.SelectedItem as LinhaHistoricoSimulacao);
    }

    // ------------------------------------------------------------ mostrar o resultado
    public static string Dinheiro(decimal? v) => v is null ? "—" : v.Value.ToString("N2", Br);

    private static readonly Dictionary<string, (string Texto, string Nivel)> Estados = new()
    {
        ["CALCULADO"] = ("Calculado", "sucesso"),
        ["NAO_CALCULADO"] = ("Não calculado", "atencao"),
        ["NAO_IMPLEMENTADO"] = ("Não implementado na calculadora", "erro"),
        ["INCONSISTENCIA_ENTRADA"] = ("Dados inconsistentes", "erro"),
        ["FALHA_TECNICA"] = ("Falha técnica", "erro"),
    };

    private static readonly Dictionary<string, string> Regimes = new()
    {
        ["SN_PLENO"] = "Simples Nacional pleno", ["SN_SUBLIMITE"] = "Simples Nacional com excesso de sublimite",
        ["PENDENTE"] = "Opção pelo Simples pendente", ["PENDENTE_SUBLIMITE"] = "Opção pendente, com excesso de sublimite",
        ["SOMENTE_RECEITA"] = "Optante pelo regime regular do IBS/CBS (só a receita bruta é informada)",
    };

    private static JsonElement? Prop(JsonElement e, string nome) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nome, out var v) && v.ValueKind != JsonValueKind.Null ? v : null;

    private static string Txt(JsonElement? e) => e is null ? "" : e.Value.ValueKind == JsonValueKind.String ? e.Value.GetString() ?? "" : e.Value.GetRawText();

    private static decimal? Num(JsonElement? e)
    {
        if (e is not { } v) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var n)) return n;
        return v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var t) ? t : null;
    }

    private static readonly JsonSerializerOptions Bonito = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static string Formatar(string json)
    {
        try { using var d = JsonDocument.Parse(json); return JsonSerializer.Serialize(d.RootElement, Bonito); }
        catch (JsonException) { return json; }
    }

    private void Mostrar(SimulacaoDetalhe d)
    {
        CartaoResultado.Visibility = Visibility.Visible;
        var r = d.Resumo;
        var calculada = r.Situacao == "calculada";
        ResultadoTitulo.Text = $"Resultado da simulação · {d.EmpresaNome}";
        ResultadoSituacao.Text = calculada ? "Simulação calculada" : "Recusada pela calculadora";
        ResultadoSituacao.Foreground = (System.Windows.Media.Brush)FindResource(calculada ? "Sucesso" : "Erro");
        JsonEnviado.Text = Formatar(d.DadosEnviados);
        JsonResposta.Text = Formatar(d.Resultado);
        ResultadoRodape.Text = $"SIMULAÇÃO · nada foi lançado nem transmitido. Feita por {r.UsuarioNome} em {Ui.Momento(r.CriadoEm)} · " +
                               $"fato gerador {Rotulos.Data(r.DataFatoGerador)} · {NomeDocumento(r.TpDoc)} · " +
                               $"calculadora {r.VersaoCalculadora ?? "?"}, banco {r.VersaoBancoCalculadora ?? "?"}. Salva no histórico da empresa.";

        using var doc = JsonDocument.Parse(d.Resultado);
        var raiz = doc.RootElement;
        var descricoes = d.Erros.ToDictionary(x => x.Codigo, x => x);
        var erros = new List<LinhaErroSimulacao>();
        var avisos = new List<string>();

        LinhaErroSimulacao Erro(JsonElement e, string onde)
        {
            var cod = Txt(Prop(e, "code"));
            descricoes.TryGetValue(cod, out var desc);
            return new LinhaErroSimulacao
            {
                Onde = onde, Codigo = cod, Titulo = desc?.Titulo ?? Txt(Prop(e, "title")),
                Detalhe = Txt(Prop(e, "detail")), Descricao = desc?.Descricao ?? "",
            };
        }

        // Erros da operação inteira (HTTP 422/400).
        if (Prop(raiz, "errors") is { ValueKind: JsonValueKind.Array } globais)
            foreach (var e in globais.EnumerateArray()) erros.Add(Erro(e, "Operação ·"));

        var oper = Prop(raiz, "oper");
        var regime = oper is { } o ? Txt(Prop(o, "regimeApuracao")) : "";
        ResultadoRegime.Text = calculada
            ? $"Regime de apuração: {(Regimes.TryGetValue(regime, out var rr) ? rr : regime == "" ? "—" : regime)}"
            : Txt(Prop(raiz, "title")) is { Length: > 0 } t ? $"{t}. {Txt(Prop(raiz, "detail"))}".Trim() : "A calculadora recusou a operação.";

        // Escolha de alíquotas por item e avisos.
        var anexos = new Dictionary<string, string>();
        if (Prop(raiz, "resolucaoAliquotas") is { } res)
        {
            if (Prop(res, "avisos") is { ValueKind: JsonValueKind.Array } av) avisos.AddRange(av.EnumerateArray().Select(x => Txt(x)));
            if (Prop(res, "itens") is { ValueKind: JsonValueKind.Array } ri)
                foreach (var i in ri.EnumerateArray())
                {
                    var n = Txt(Prop(i, "numero"));
                    anexos[n] = Txt(Prop(i, "anexoAplicado"));
                    if (Prop(i, "avisos") is { ValueKind: JsonValueKind.Array } ai)
                        avisos.AddRange(ai.EnumerateArray().Select(x => $"Item {n}: {Txt(x)}"));
                }
        }

        var linhas = new List<LinhaResultado>();
        if (Prop(raiz, "objetos") is { ValueKind: JsonValueKind.Array } objetos)
            foreach (var obj in objetos.EnumerateArray())
            {
                var n = Txt(Prop(obj, "nObj"));
                var estado = Txt(Prop(obj, "estadoItem"));
                var (texto, nivel) = Estados.TryGetValue(estado, out var es) ? es : (estado, "");
                var trib = Prop(obj, "tribCalc");
                var obs = new List<string>();
                if (Prop(obj, "motivoEstado") is { } m) obs.Add(Txt(Prop(m, "descricao")));
                if (trib is { } tc && Txt(Prop(tc, "tpRBSNDescricao")) is { Length: > 0 } rb) obs.Add(rb);
                if (Prop(obj, "erros") is { ValueKind: JsonValueKind.Array } ie)
                    foreach (var e in ie.EnumerateArray())
                    {
                        var le = Erro(e, $"Item {n} ·");
                        erros.Add(le);
                        obs.Add($"{le.Codigo}: {le.Titulo}");
                    }
                linhas.Add(new LinhaResultado
                {
                    Numero = n, Estado = texto, Nivel = nivel, Anexo = anexos.GetValueOrDefault(n) is { Length: > 0 } ax ? ax : "—",
                    Cbs = trib is { } a ? Dinheiro(Num(Prop(a, "vCBSSN"))) : "—",
                    Ibs = trib is { } b ? Dinheiro(Num(Prop(b, "vIBSSN"))) : "—",
                    Total = trib is { } c ? Dinheiro(Num(Prop(c, "totalItem"))) : "—",
                    Observacao = string.Join(" · ", obs.Where(x => x != "")),
                });
            }
        GradeResultado.ItemsSource = linhas;
        GradeResultado.Visibility = linhas.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        var total = Prop(raiz, "total");
        Totais.Visibility = total is null ? Visibility.Collapsed : Visibility.Visible;
        if (total is { } tt)
        {
            TotalCbs.Text = $"R$ {Dinheiro(Num(Prop(tt, "vCBSSNtot")))}";
            TotalIbs.Text = $"R$ {Dinheiro(Num(Prop(tt, "vIBSSNtot")))}";
            TotalTributos.Text = $"R$ {Dinheiro(Num(Prop(tt, "totalTributos")))}";
            TotalReceita.Text = $"R$ {Dinheiro(Num(Prop(tt, "vRBSNtot")))}";
        }

        ListaErros.ItemsSource = erros;
        BlocoErros.Visibility = erros.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ListaAvisos.ItemsSource = avisos.Where(a => a != "").ToList();
        BlocoAvisos.Visibility = avisos.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
