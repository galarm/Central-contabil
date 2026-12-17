using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

public partial class CatalogoPagina : UserControl, IPagina
{
    private sealed record LinhaRegra(RegraDto R)
    {
        public string Nome => R.Nome + (R.Ativa ? "" : "  (inativa)");
        public string Tipo => Rotulos.De(Rotulos.TiposObrigacao, R.Tipo);
        public string Regimes => string.Join(", ", R.Regimes.Select(x => Rotulos.De(Rotulos.Regimes, x)));
        public string Vencimento => $"Dia {R.DiaVencimento}, {(R.MesesAposCompetencia == 0 ? "no mês" : $"+{R.MesesAposCompetencia} mês(es)")} · {Rotulos.De(Rotulos.Ajustes, R.AjusteDiaUtil)}";
        public string Validade => $"{Rotulos.Competencia(R.VigenciaInicio)} até {(R.VigenciaFim is null ? "hoje" : Rotulos.Competencia(R.VigenciaFim))}";
    }

    public CatalogoPagina() => InitializeComponent();

    public async Task CarregarAsync() =>
        Grade.ItemsSource = (await Sessao.Api.Get<List<RegraDto>>("api/regras")).Select(r => new LinhaRegra(r)).ToList();

    private async void Nova_Click(object sender, RoutedEventArgs e)
    {
        if (new RegraJanela(null) { Owner = Window.GetWindow(this) }.ShowDialog() == true) await Ui.Rodar(CarregarAsync);
    }

    private async void Grade_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Grade.SelectedItem is LinhaRegra l && new RegraJanela(l.R) { Owner = Window.GetWindow(this) }.ShowDialog() == true)
            await Ui.Rodar(CarregarAsync);
    }
}
