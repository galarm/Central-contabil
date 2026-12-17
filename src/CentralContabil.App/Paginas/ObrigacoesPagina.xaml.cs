using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

public partial class ObrigacoesPagina : UserControl, IPagina
{
    private bool _iniciado;

    public ObrigacoesPagina()
    {
        InitializeComponent();
        var admin = Sessao.EhAdmin;
        CartaoGerar.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        PainelResponsavel.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        CompetenciaGerar.Text = DateTime.Today.AddMonths(-1).ToString("yyyy-MM");
        Situacao.ItemsSource = new List<Opcao>
        {
            new("pendentes", "Pendentes"), new("atrasadas", "Atrasadas"), new("semana", "Vencem em 7 dias"),
            new("concluidas", "Concluídas"), new("todas", "Todas"),
        };
        Situacao.SelectedIndex = 0;
    }

    public async Task CarregarAsync()
    {
        if (!_iniciado)
        {
            var l = new List<KeyValuePair<Guid, string>> { new(Guid.Empty, "Todas") };
            l.AddRange(Ui.OpcoesEmpresas(await Sessao.Api.Get<List<OpcaoEmpresa>>("api/empresas/opcoes")));
            Empresa.ItemsSource = l;
            Empresa.SelectedIndex = 0;
            if (Sessao.EhAdmin)
            {
                var r = new List<Opcao> { new("", "Todos") };
                r.AddRange((await Sessao.Api.Get<List<OpcaoUsuario>>("api/usuarios/ativos")).Select(x => new Opcao(x.Id.ToString(), x.Nome)));
                Responsavel.ItemsSource = r;
                Responsavel.SelectedIndex = 0;
            }
            _iniciado = true;
        }
        var emp = Empresa.SelectedValue is Guid g && g != Guid.Empty ? g.ToString() : null;
        var lista = await Sessao.Api.Get<List<ObrigacaoDto>>("api/obrigacoes", ("situacao", Ui.Texto(Situacao)),
            ("competencia", Competencia.Text.Trim()), ("empresa", emp), ("responsavel", Ui.Texto(Responsavel)));
        Grade.ItemsSource = lista.Select(o => new LinhaObrigacao(o)).ToList();
        Contagem.Text = $"{lista.Count} obrigação(ões)";
    }

    private async void Filtrar_Click(object sender, RoutedEventArgs e) => await Ui.Rodar(CarregarAsync);

    private async void Gerar_Click(object sender, RoutedEventArgs e)
    {
        var comp = CompetenciaGerar.Text.Trim();
        if (!Vencimento.CompetenciaValida(comp)) { MessageBox.Show("Competência inválida (use AAAA-MM, ex.: 2026-11).", "Central Contábil"); return; }
        ResultadoGeracao? r = null;
        if (!await Ui.Rodar(async () => r = await Sessao.Api.Post<ResultadoGeracao>("api/obrigacoes/gerar", new PedidoGerar(comp)))) return;
        var msg = $"{Rotulos.Competencia(comp)}: {r!.Criadas} obrigação(ões) criada(s); {r.Existentes} já existia(m).";
        if (r.SemRegime.Count > 0) msg += $"\n\nSem regime vigente na competência (nada gerado): {string.Join(", ", r.SemRegime)}.";
        MessageBox.Show(msg, "Central Contábil", MessageBoxButton.OK, MessageBoxImage.Information);
        Competencia.Text = comp;
        await Ui.Rodar(CarregarAsync);
    }

    private async void Concluir_Click(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).Tag is Guid id && await Ui.Rodar(() => Sessao.Api.Post($"api/obrigacoes/{id}/concluir"))) await Ui.Rodar(CarregarAsync);
    }

    private async void Reabrir_Click(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).Tag is Guid id && Ui.Confirmar("Reabrir esta obrigação?") &&
            await Ui.Rodar(() => Sessao.Api.Post($"api/obrigacoes/{id}/reabrir")))
            await Ui.Rodar(CarregarAsync);
    }

    private void Grade_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { TemplatedParent: Button }) return;
        if (Grade.SelectedItem is LinhaObrigacao o) PrincipalJanela.Atual.Ir(new EmpresaPagina(o.EmpresaId));
    }
}
