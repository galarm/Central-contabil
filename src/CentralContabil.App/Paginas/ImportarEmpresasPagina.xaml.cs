using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using Microsoft.Win32;

namespace CentralContabil.App.Paginas;

/// <summary>Uma linha da prévia, com a marcação "importar" que o usuário escolhe.</summary>
public sealed class LinhaPrevia(LinhaImportacao l) : INotifyPropertyChanged
{
    public LinhaImportacao Dados { get; private set; } = l;
    private bool _marcada = l.Pronta;
    public event PropertyChangedEventHandler? PropertyChanged;

    public bool Marcada
    {
        get => _marcada;
        set { _marcada = value && Pronta; PropertyChanged?.Invoke(this, new(nameof(Marcada))); }
    }
    public bool Pronta => Dados.Pronta;
    public int Linha => Dados.Linha;
    public string Situacao => !Dados.Pronta ? "Com erro" : Dados.Avisos.Count > 0 ? "Pronta (aviso)" : "Pronta";
    public string Nivel => !Dados.Pronta ? "erro" : Dados.Avisos.Count > 0 ? "atencao" : "sucesso";
    public string RazaoSocial => Dados.RazaoSocial;
    public string Cnpj => CentralContabil.Dominio.Cnpj.Valido(Dados.Cnpj) ? CentralContabil.Dominio.Cnpj.Formatar(Dados.Cnpj) : Dados.Cnpj;
    public string Regime => Dados.RegimeCodigo is { } r ? Rotulos.De(Rotulos.Regimes, r) : Dados.Regime;
    public string Desde => Dados.DesdeData is { } d ? Rotulos.Data(d) : Dados.Desde;
    public string Dominio => Dados.CodigoDominio ?? "";
    public string Responsavel => Dados.ResponsavelNome ?? Dados.Responsavel ?? "—";
    public string Observacoes => string.Join("  ", Dados.Erros.Concat(Dados.Avisos));
    public bool TemProblema => Dados.Erros.Count > 0 || Dados.Avisos.Count > 0;

    /// <summary>A confirmação recusou a linha: mostra os erros novos e desmarca.</summary>
    public void Recusar(LinhaImportacao nova)
    {
        Dados = nova;
        Marcada = false;
        foreach (var p in new[] { nameof(Pronta), nameof(Situacao), nameof(Nivel), nameof(Observacoes), nameof(Responsavel), nameof(Regime), nameof(Desde) })
            PropertyChanged?.Invoke(this, new(p));
    }
}

public partial class ImportarEmpresasPagina : UserControl, IPagina
{
    private string _arquivo = "";
    private List<LinhaPrevia> _linhas = [];

    public ImportarEmpresasPagina() => InitializeComponent();

    public Task CarregarAsync() => Task.CompletedTask;

    private async void Modelo_Click(object sender, RoutedEventArgs e)
    {
        var d = new SaveFileDialog
        {
            Title = "Salvar a planilha-modelo",
            FileName = "modelo-importacao-empresas.xlsx",
            Filter = "Planilha do Excel (*.xlsx)|*.xlsx",
        };
        if (d.ShowDialog() != true) return;
        await Ui.Rodar(async () =>
        {
            var bytes = await Sessao.Api.Baixar("api/empresas/importacao/modelo");
            await File.WriteAllBytesAsync(d.FileName, bytes);
        }, "Planilha-modelo salva.");
    }

    private async void Escolher_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Title = "Escolha a planilha de empresas", Filter = "Planilhas (*.xlsx;*.csv)|*.xlsx;*.csv" };
        if (d.ShowDialog() != true) return;
        Resultado.Visibility = Visibility.Collapsed;
        var info = new FileInfo(d.FileName);
        if (info.Length > 5 * 1024 * 1024) { MessageBox.Show("A planilha passa de 5 MB.", "Central Contábil"); return; }
        PreviaImportacao? previa = null;
        var ok = await Ui.Rodar(async () =>
        {
            var bytes = await File.ReadAllBytesAsync(d.FileName);
            previa = await Sessao.Api.Post<PreviaImportacao>("api/empresas/importacao/previa",
                new PedidoPreviaImportacao(info.Name, Convert.ToBase64String(bytes)));
        });
        if (!ok || previa is null) return;
        _arquivo = previa.NomeArquivo;
        ArquivoNome.Text = _arquivo;
        _linhas = previa.Linhas.Select(l => new LinhaPrevia(l)).ToList();
        foreach (var l in _linhas) l.PropertyChanged += (_, a) => { if (a.PropertyName == nameof(LinhaPrevia.Marcada)) AtualizarResumo(); };
        SoProblemas.IsChecked = false;
        Mostrar();
        PainelPrevia.Visibility = Visibility.Visible;
    }

    private void Mostrar()
    {
        Grade.ItemsSource = SoProblemas.IsChecked == true ? _linhas.Where(l => l.TemProblema).ToList() : _linhas;
        AtualizarResumo();
    }

    private void AtualizarResumo()
    {
        var prontas = _linhas.Count(l => l.Pronta);
        var comErro = _linhas.Count - prontas;
        var avisos = _linhas.Count(l => l.Pronta && l.Dados.Avisos.Count > 0);
        var marcadas = _linhas.Count(l => l.Marcada);
        Resumo.Text = $"{_linhas.Count} linha(s) lida(s): {prontas} pronta(s) para importar" +
                      (avisos > 0 ? $" ({avisos} com aviso)" : "") + $", {comErro} com erro (não podem ser importadas).";
        BotaoImportar.Content = marcadas == 1 ? "Importar 1 empresa marcada" : $"Importar {marcadas} empresas marcadas";
        BotaoImportar.IsEnabled = marcadas > 0;
    }

    private void Filtro_Click(object sender, RoutedEventArgs e) => Mostrar();
    private void Marcacao_Click(object sender, RoutedEventArgs e) => AtualizarResumo();
    private void MarcarTodas_Click(object sender, RoutedEventArgs e) { foreach (var l in _linhas) l.Marcada = l.Pronta; }
    private void Desmarcar_Click(object sender, RoutedEventArgs e) { foreach (var l in _linhas) l.Marcada = false; }

    private async void Importar_Click(object sender, RoutedEventArgs e)
    {
        var marcadas = _linhas.Where(l => l.Marcada).ToList();
        if (marcadas.Count == 0) return;
        var pergunta = $"Gravar {marcadas.Count} empresa(s) da planilha {_arquivo}?\n\n" +
                       "Cada uma entra como ativa, com o regime informado e, se houver, na carteira do responsável. " +
                       $"{_linhas.Count - marcadas.Count} linha(s) não marcada(s) ficam de fora.";
        if (MessageBox.Show(pergunta, "Confirmar importação", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        ResultadoImportacao? r = null;
        var ok = await Ui.Rodar(async () =>
            r = await Sessao.Api.Post<ResultadoImportacao>("api/empresas/importacao/confirmar",
                new PedidoConfirmarImportacao(_arquivo, marcadas.Select(l => l.Dados).ToList())));
        if (!ok || r is null) return;

        if (r.Importadas == 0)
        {
            foreach (var rec in r.Recusadas) _linhas.FirstOrDefault(l => l.Linha == rec.Linha)?.Recusar(rec);
            Mostrar();
            MessageBox.Show($"Nada foi gravado: {r.Recusadas.Count} linha(s) marcada(s) têm erro agora (por exemplo, a empresa foi cadastrada " +
                            "por outra pessoa enquanto você conferia). Elas foram desmarcadas; confira e importe de novo.",
                            "Central Contábil", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        PainelPrevia.Visibility = Visibility.Collapsed;
        Resultado.Visibility = Visibility.Visible;
        ResultadoTexto.Text = $"✔ {r.Importadas} empresa(s) importada(s) da planilha {_arquivo}. " +
                              "Cada cadastro ficou registrado no Registro de atividades. Veja a lista em Empresas.";
        _linhas = [];
        ArquivoNome.Text = "";
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e)
    {
        _linhas = [];
        Grade.ItemsSource = null;
        PainelPrevia.Visibility = Visibility.Collapsed;
        ArquivoNome.Text = "Importação cancelada. Nada foi gravado.";
    }
}
