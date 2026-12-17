using System.Windows;
using System.Windows.Controls;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

public partial class CarteiraPagina : UserControl, IPagina
{
    private bool _iniciado;
    private List<LinhaEmpresa> _linhas = [];

    public CarteiraPagina()
    {
        InitializeComponent();
        Regime.ItemsSource = Opcao.De(Rotulos.Regimes, "Todos");
        Regime.SelectedIndex = 0;
        Situacao.ItemsSource = Opcao.De(Rotulos.Situacoes);
        Situacao.SelectedValue = "ativa";
        TipoAcesso.ItemsSource = Opcao.De(Rotulos.TiposAcesso);
        TipoAcesso.SelectedValue = "carteira";
        Area.ItemsSource = Opcao.De(Rotulos.Areas);
        Area.SelectedValue = "geral";
    }

    public async Task CarregarAsync()
    {
        if (!_iniciado)
        {
            var us = (await Sessao.Api.Get<List<OpcaoUsuario>>("api/usuarios/ativos")).Select(x => new Opcao(x.Id.ToString(), x.Nome)).ToList();
            Funcionario.ItemsSource = us;
            var resp = new List<Opcao> { new("", "Todos"), new("sem", "Sem responsável") };
            resp.AddRange(us);
            Responsavel.ItemsSource = resp;
            Responsavel.SelectedIndex = 0;
            _iniciado = true;
        }
        var lista = await Sessao.Api.Get<List<EmpresaResumo>>("api/empresas",
            ("busca", Busca.Text.Trim()), ("regime", Ui.Texto(Regime)), ("situacao", Ui.Texto(Situacao)), ("responsavel", Ui.Texto(Responsavel)));
        _linhas = lista.Select(e => new LinhaEmpresa(e)).ToList();
        Grade.ItemsSource = _linhas;
    }

    private async void Filtrar_Click(object sender, RoutedEventArgs e) => await Ui.Rodar(CarregarAsync);

    private void MarcarTodas_Click(object sender, RoutedEventArgs e)
    {
        var marcar = !_linhas.All(l => l.Marcada);
        foreach (var l in _linhas) l.Marcada = marcar;
        Grade.Items.Refresh();
    }

    private async void Atribuir_Click(object sender, RoutedEventArgs e)
    {
        Grade.CommitEdit(DataGridEditingUnit.Row, true);
        var ids = _linhas.Where(l => l.Marcada).Select(l => l.Id).ToList();
        if (ids.Count == 0) { MessageBox.Show("Marque pelo menos uma empresa.", "Central Contábil"); return; }
        if (!Guid.TryParse(Ui.Texto(Funcionario), out var uid)) { MessageBox.Show("Escolha o funcionário.", "Central Contábil"); return; }
        if (await Ui.Rodar(() => Sessao.Api.Post("api/carteira", new PedidoAtribuir(ids, uid, Ui.Texto(TipoAcesso), Ui.Texto(Area))),
                $"{ids.Count} empresa(s) atribuída(s)."))
            await Ui.Rodar(CarregarAsync);
    }
}
