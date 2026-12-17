using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

public partial class EmpresaPagina : UserControl, IPagina
{
    private readonly Guid _id;
    private EmpresaDetalhe? _empresa;
    private bool _iniciado;

    private sealed record LinhaRegime(string Regime, string Inicio, string Fim);
    private sealed record LinhaAcesso(Guid Id, string Nome, string TipoTexto, string AreaTexto);
    private sealed record LinhaContato(Guid Id, string Nome, string Meios, string PodeEnviar, string BotaoTexto);

    public EmpresaPagina(Guid id)
    {
        InitializeComponent();
        _id = id;
        var admin = Sessao.EhAdmin;
        BotaoEditar.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        PainelMudarRegime.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        PainelAtribuir.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        ColunaRemover.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
        NovoRegime.ItemsSource = Opcao.De(Rotulos.Regimes);
        TipoAcesso.ItemsSource = Opcao.De(Rotulos.TiposAcesso);
        TipoAcesso.SelectedValue = "carteira";
        Area.ItemsSource = Opcao.De(Rotulos.Areas);
        Area.SelectedValue = "geral";
    }

    public async Task CarregarAsync()
    {
        if (!_iniciado && Sessao.EhAdmin)
            Funcionario.ItemsSource = (await Sessao.Api.Get<List<OpcaoUsuario>>("api/usuarios/ativos")).Select(u => new Opcao(u.Id.ToString(), u.Nome)).ToList();
        _iniciado = true;

        var e = _empresa = await Sessao.Api.Get<EmpresaDetalhe>($"api/empresas/{_id}");
        Nome.Text = e.Dados.RazaoSocial;
        Resumo.Text = $"{Cnpj.Formatar(e.Dados.Cnpj)} · {(e.RegimeAtual is null ? "Sem regime vigente" : Rotulos.De(Rotulos.Regimes, e.RegimeAtual))} · {Rotulos.De(Rotulos.Situacoes, e.Dados.Situacao)}";
        Dados.Text = $"Nome fantasia: {e.Dados.NomeFantasia ?? "—"}\nCódigo no Domínio: {e.Dados.CodigoDominio ?? "—"}\n" +
                     $"Cadastrada em: {Ui.Momento(e.CriadoEm)}\nObservações: {e.Dados.Observacoes ?? "—"}";
        GradeRegimes.ItemsSource = e.Regimes.Select(r => new LinhaRegime(
            Rotulos.De(Rotulos.Regimes, r.Regime) + (r.Regime == e.RegimeAtual && r.Fim is null ? "  (vigente)" : ""),
            Rotulos.Data(r.Inicio), r.Fim is null ? "em vigor" : Rotulos.Data(r.Fim))).ToList();
        GradeAcessos.ItemsSource = e.Acessos.Select(a => new LinhaAcesso(a.Id, a.Nome, a.Tipo == "carteira" ? "Carteira" : "Acesso liberado",
            Rotulos.De(Rotulos.Areas, a.Area))).ToList();
        VazioAcessos.Visibility = e.Acessos.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        GradeContatos.ItemsSource = e.Contatos.Select(c => new LinhaContato(c.Id, c.Nome + (c.Ativo ? "" : " (inativo)"),
            string.Join(" · ", new[] { c.Telefone, c.Email }.Where(x => !string.IsNullOrEmpty(x))), c.PodeEnviar ?? "—",
            c.Ativo ? "Desativar" : "Reativar")).ToList();

        var obrig = await Sessao.Api.Get<List<ObrigacaoDto>>("api/obrigacoes", ("empresa", _id), ("situacao", "pendentes"));
        GradeObrigacoes.ItemsSource = obrig.Select(o => new LinhaObrigacao(o)).ToList();
        var docs = await Sessao.Api.Get<List<DocumentoResumo>>("api/documentos", ("empresa", _id));
        GradeDocumentos.ItemsSource = docs.Take(20).Select(d => new LinhaDocumento(d)).ToList();
        LinhaTempo.ItemsSource = Ui.Atividades(await Sessao.Api.Get<List<AtividadeDto>>($"api/empresas/{_id}/linha-do-tempo"));
    }

    private void Enviar_Click(object sender, RoutedEventArgs e) => PrincipalJanela.Atual.Ir(new EnviarDocumentoPagina(_id));

    private async void Editar_Click(object sender, RoutedEventArgs e)
    {
        if (_empresa is null) return;
        if (new EmpresaJanela(_empresa) { Owner = Window.GetWindow(this) }.ShowDialog() == true) await Ui.Rodar(CarregarAsync);
    }

    private async void MudarRegime_Click(object sender, RoutedEventArgs e)
    {
        if (Ui.Texto(NovoRegime) == "" || Ui.Data(NovoRegimeInicio) is null) { MessageBox.Show("Escolha o regime e a data.", "Central Contábil"); return; }
        if (await Ui.Rodar(() => Sessao.Api.Post($"api/empresas/{_id}/regime", new PedidoMudarRegime(Ui.Texto(NovoRegime), Ui.Data(NovoRegimeInicio)!)),
                "Regime atualizado. O período anterior foi encerrado no dia anterior."))
            await Ui.Rodar(CarregarAsync);
    }

    private async void Atribuir_Click(object sender, RoutedEventArgs e)
    {
        if (!Guid.TryParse(Ui.Texto(Funcionario), out var uid)) { MessageBox.Show("Escolha o funcionário.", "Central Contábil"); return; }
        if (await Ui.Rodar(() => Sessao.Api.Post("api/carteira", new PedidoAtribuir([_id], uid, Ui.Texto(TipoAcesso), Ui.Texto(Area)))))
            await Ui.Rodar(CarregarAsync);
    }

    private async void RemoverAcesso_Click(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).Tag is not Guid id || !Ui.Confirmar("Remover este funcionário da empresa?")) return;
        if (await Ui.Rodar(() => Sessao.Api.Delete($"api/acessos/{id}"))) await Ui.Rodar(CarregarAsync);
    }

    private async void AlternarContato_Click(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).Tag is not Guid id) return;
        if (await Ui.Rodar(() => Sessao.Api.Post($"api/contatos/{id}/alternar"))) await Ui.Rodar(CarregarAsync);
    }

    private async void AdicionarContato_Click(object sender, RoutedEventArgs e)
    {
        var p = new PedidoNovoContato(ContatoNome.Text, ContatoTelefone.Text, ContatoEmail.Text, ContatoPode.Text);
        if (await Ui.Rodar(() => Sessao.Api.Post($"api/empresas/{_id}/contatos", p)))
        {
            ContatoNome.Clear(); ContatoTelefone.Clear(); ContatoEmail.Clear(); ContatoPode.Clear();
            await Ui.Rodar(CarregarAsync);
        }
    }

    private void Documento_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (GradeDocumentos.SelectedItem is LinhaDocumento d) PrincipalJanela.Atual.Ir(new DocumentoPagina(d.Id));
    }
}
