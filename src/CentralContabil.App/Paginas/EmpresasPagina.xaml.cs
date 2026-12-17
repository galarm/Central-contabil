using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

public partial class EmpresasPagina : UserControl, IPagina
{
    private bool _iniciado;

    public EmpresasPagina()
    {
        InitializeComponent();
        var admin = Sessao.EhAdmin;
        Descricao.Text = admin ? "Todas as empresas do escritório." : "Empresas da sua carteira ou liberadas a você.";
        BotaoNova.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        BotaoImportar.Visibility = BotaoNova.Visibility;
        PainelResponsavel.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        Regime.ItemsSource = Opcao.De(Rotulos.Regimes, "Todos");
        Regime.SelectedIndex = 0;
        Situacao.ItemsSource = Opcao.De(Rotulos.Situacoes, "Todas");
        Situacao.SelectedIndex = 0;
        // Colaborador começa vendo só a carteira dele; o admin começa vendo todas.
        MinhaCarteira.IsChecked = !admin;
    }

    public async Task CarregarAsync()
    {
        if (!_iniciado && Sessao.EhAdmin)
        {
            var us = await Sessao.Api.Get<List<OpcaoUsuario>>("api/usuarios/ativos");
            var l = new List<Opcao> { new("", "Todos"), new("sem", "Sem responsável") };
            l.AddRange(us.Select(x => new Opcao(x.Id.ToString(), x.Nome)));
            Responsavel.ItemsSource = l;
            Responsavel.SelectedIndex = 0;
        }
        _iniciado = true;
        var lista = await Sessao.Api.Get<List<EmpresaResumo>>("api/empresas",
            ("busca", Busca.Text.Trim()), ("regime", Ui.Texto(Regime)), ("situacao", Ui.Texto(Situacao)), ("responsavel", MinhaCarteira.IsChecked == true ? Sessao.Usuario!.Id.ToString() : Ui.Texto(Responsavel)));
        PainelResponsavel.IsEnabled = MinhaCarteira.IsChecked != true;
        Grade.ItemsSource = lista.Select(e => new LinhaEmpresa(e)).ToList();
        Contagem.Text = $"{lista.Count} empresa(s)";
    }

    private async void Filtrar_Click(object sender, RoutedEventArgs e) => await Ui.Rodar(CarregarAsync);
    private void Busca_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) Filtrar_Click(sender, e); }

    private void Grade_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Grade.SelectedItem is LinhaEmpresa l) PrincipalJanela.Atual.Ir(new EmpresaPagina(l.Id));
    }

    private void Importar_Click(object sender, RoutedEventArgs e) => PrincipalJanela.Atual.Ir(new ImportarEmpresasPagina());

    private void Nova_Click(object sender, RoutedEventArgs e)
    {
        var j = new EmpresaJanela(null) { Owner = Window.GetWindow(this) };
        if (j.ShowDialog() == true && j.IdCriado is { } id) PrincipalJanela.Atual.Ir(new EmpresaPagina(id));
    }
}
