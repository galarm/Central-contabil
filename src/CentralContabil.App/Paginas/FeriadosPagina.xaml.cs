using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

public sealed record LinhaFeriado(FeriadoDto Dados)
{
    private static readonly CultureInfo Br = new("pt-BR");
    public string Data => Rotulos.Data(Dados.Data);
    public string DiaSemana
    {
        get
        {
            var d = DateOnly.ParseExact(Dados.Data, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var nome = Br.DateTimeFormat.GetDayName(d.DayOfWeek);
            return char.ToUpper(nome[0], Br) + nome[1..];
        }
    }
    public string Nome => Dados.Nome;
    public string Abrangencia => Rotulos.De(Rotulos.Abrangencias, Dados.Abrangencia);
    public string Local => Dados.Abrangencia switch { "estadual" => Dados.Uf ?? "", "municipal" => $"{Dados.Municipio}/{Dados.Uf}", _ => "Todo o Brasil" };
    public override string ToString() => $"{Data} {Nome}";
}

public partial class FeriadosPagina : UserControl, IPagina
{
    private Guid? _editando;
    private bool _carregando;

    public FeriadosPagina()
    {
        InitializeComponent();
        Abrangencia.ItemsSource = Opcao.De(Rotulos.Abrangencias);
        Abrangencia.SelectedIndex = 0;
        var anoAtual = DateTime.Today.Year;
        _carregando = true;
        Ano.ItemsSource = Enumerable.Range(anoAtual - 1, 4).ToList();
        Ano.SelectedItem = anoAtual + (DateTime.Today.Month == 12 ? 1 : 0);
        _carregando = false;
    }

    public Task CarregarAsync() => Recarregar();

    private async Task Recarregar()
    {
        var ano = Ano.SelectedItem as int? ?? DateTime.Today.Year;
        var lista = await Sessao.Api.Get<List<FeriadoDto>>("api/feriados", ("ano", ano));
        Grade.ItemsSource = lista.Select(f => new LinhaFeriado(f)).ToList();
        Contagem.Text = lista.Count switch
        {
            0 => $"Nenhum feriado cadastrado em {ano}.",
            1 => "1 feriado",
            var n => $"{n} feriados",
        };
    }

    private async void Ano_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_carregando || !IsLoaded) return;
        await Ui.Rodar(Recarregar);
    }

    private LinhaFeriado? Selecionado => Grade.SelectedItem as LinhaFeriado;

    private void Grade_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        BotaoEditar.IsEnabled = BotaoExcluir.IsEnabled = Selecionado is not null;
    }

    private void Grade_DoubleClick(object sender, MouseButtonEventArgs e) => Editar_Click(sender, e);

    private void Abrangencia_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var ab = (Abrangencia.SelectedItem as Opcao)?.Codigo;
        Uf.IsEnabled = ab is "estadual" or "municipal";
        Municipio.IsEnabled = ab is "municipal";
    }

    private void Editar_Click(object sender, RoutedEventArgs e)
    {
        if (Selecionado is not { } s) return;
        _editando = s.Dados.Id;
        Data.SelectedDate = DateTime.ParseExact(s.Dados.Data, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        Nome.Text = s.Dados.Nome;
        Abrangencia.SelectedItem = ((List<Opcao>)Abrangencia.ItemsSource).First(o => o.Codigo == s.Dados.Abrangencia);
        Uf.Text = s.Dados.Uf ?? "MT";
        Municipio.Text = s.Dados.Municipio ?? "";
        TituloFormulario.Text = $"Alterar feriado de {s.Data}";
        BotaoSalvar.Content = "Salvar alteração";
        BotaoCancelar.Visibility = Visibility.Visible;
        CaixaErro.Visibility = Visibility.Collapsed;
        Nome.Focus();
    }

    private void Limpar()
    {
        _editando = null;
        Data.SelectedDate = null;
        Nome.Text = "";
        Municipio.Text = "";
        TituloFormulario.Text = "Novo feriado";
        BotaoSalvar.Content = "Incluir feriado";
        BotaoCancelar.Visibility = Visibility.Collapsed;
        CaixaErro.Visibility = Visibility.Collapsed;
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e) => Limpar();

    private static string Recalculados(int n) => n switch
    {
        0 => "Nenhum vencimento mudou.",
        1 => "1 vencimento de obrigação pendente foi recalculado.",
        _ => $"{n} vencimentos de obrigações pendentes foram recalculados.",
    };

    private async void Salvar_Click(object sender, RoutedEventArgs e)
    {
        CaixaErro.Visibility = Visibility.Collapsed;
        if (Data.SelectedDate is not { } data) { MostrarErro("Escolha a data do feriado."); return; }
        var dados = new FeriadoDados(data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Nome.Text.Trim(),
            (Abrangencia.SelectedItem as Opcao)?.Codigo ?? "", Uf.IsEnabled ? Uf.Text.Trim() : null, Municipio.IsEnabled ? Municipio.Text.Trim() : null);
        ResultadoFeriado? r = null;
        var editando = _editando;
        var ok = await Ui.Rodar(async () =>
        {
            r = editando is { } id
                ? await Sessao.Api.Put<ResultadoFeriado>($"api/feriados/{id}", dados)
                : await Sessao.Api.Post<ResultadoFeriado>("api/feriados", dados);
        });
        if (!ok || r is null) return;
        Limpar();
        if (Ano.SelectedItem as int? != data.Year && ((List<int>)Ano.ItemsSource).Contains(data.Year)) Ano.SelectedItem = data.Year;
        await Ui.Rodar(Recarregar, (editando is null ? "Feriado incluído. " : "Feriado alterado. ") + Recalculados(r.VencimentosRecalculados));
    }

    private async void Excluir_Click(object sender, RoutedEventArgs e)
    {
        if (Selecionado is not { } s) return;
        if (MessageBox.Show($"Excluir o feriado de {s.Data} ({s.Nome})?\n\nOs vencimentos das obrigações pendentes serão recalculados.",
                "Excluir feriado", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        ResultadoFeriado? r = null;
        var ok = await Ui.Rodar(async () => r = await Sessao.Api.Delete<ResultadoFeriado>($"api/feriados/{s.Dados.Id}"));
        if (!ok || r is null) return;
        if (_editando == s.Dados.Id) Limpar();
        await Ui.Rodar(Recarregar, "Feriado excluído. " + Recalculados(r.VencimentosRecalculados));
    }

    private void MostrarErro(string msg)
    {
        TextoErro.Text = msg;
        CaixaErro.Visibility = Visibility.Visible;
    }
}
