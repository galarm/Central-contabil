using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

/// <summary>Documentos com duas abas: "Todos" (pesquisa) e "Triagem" (sem empresa identificada).</summary>
public partial class DocumentosPagina : UserControl, IPagina
{
    private bool _iniciado;
    private bool _triagem;

    public DocumentosPagina(bool triagem = false)
    {
        InitializeComponent();
        _triagem = triagem;
        Tipo.ItemsSource = Opcao.De(Rotulos.TiposDocumento, "Todos");
        Tipo.SelectedIndex = 0;
        Status.ItemsSource = Opcao.De(StatusDocumento.Rotulos, "Todos");
        Status.SelectedIndex = 0;
        // Marca a aba sem disparar carregamento duplo (o carregamento vem de CarregarAsync).
        _carregandoAba = true;
        (triagem ? AbaTriagem : AbaTodos).IsChecked = true;
        _carregandoAba = false;
        AjustarTextos();
    }

    private bool _carregandoAba;

    private void AjustarTextos()
    {
        Filtros.Visibility = _triagem ? Visibility.Collapsed : Visibility.Visible;
        Descricao.Text = _triagem
            ? "Documentos que chegaram sem empresa identificada. Abra um deles e escolha a empresa. " +
              (Sessao.EhAdmin ? "Você vê os de todos." : "Você vê os que você mesmo registrou.")
            : "Tudo o que foi recebido. Pesquise por empresa, competência, tipo, status ou nome do arquivo.";
        Dica.Text = _triagem ? "Dê dois cliques num documento para identificar a empresa." : "Dê dois cliques num documento para abrir.";
    }

    public async Task CarregarAsync()
    {
        if (!_iniciado)
        {
            var l = new List<KeyValuePair<Guid, string>> { new(Guid.Empty, "Todas") };
            l.AddRange(Ui.OpcoesEmpresas(await Sessao.Api.Get<List<OpcaoEmpresa>>("api/empresas/opcoes")));
            Empresa.ItemsSource = l;
            Empresa.SelectedIndex = 0;
            _iniciado = true;
        }

        var triagem = (await Sessao.Api.Get<List<DocumentoResumo>>("api/documentos", ("semEmpresa", "true")))
            .Where(d => d.Verificacao == "limpo").ToList();
        ContadorTriagem.Visibility = triagem.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ContadorTriagemTexto.Text = triagem.Count.ToString();

        List<DocumentoResumo> lista;
        if (_triagem) lista = triagem;
        else
        {
            var emp = Empresa.SelectedValue is Guid g && g != Guid.Empty ? g.ToString() : null;
            lista = await Sessao.Api.Get<List<DocumentoResumo>>("api/documentos", ("nome", Nome.Text.Trim()), ("empresa", emp),
                ("competencia", Competencia.Text.Trim()), ("tipo", Ui.Texto(Tipo)), ("status", Ui.Texto(Status)));
        }
        Grade.ItemsSource = lista.Select(d => new LinhaDocumento(d)).ToList();
        Contagem.Text = _triagem
            ? (lista.Count == 0 ? "Nada para triar. 👍" : $"{lista.Count} documento(s) aguardando identificação")
            : $"{lista.Count} documento(s){(lista.Count == 200 ? " — mostrando os 200 mais recentes; refine a pesquisa" : "")}";
    }

    private async void Aba_Checked(object sender, RoutedEventArgs e)
    {
        if (_carregandoAba || !IsLoaded) return;
        _triagem = sender == AbaTriagem;
        AjustarTextos();
        await Ui.Rodar(CarregarAsync);
    }

    private async void Pesquisar_Click(object sender, RoutedEventArgs e) => await Ui.Rodar(CarregarAsync);
    private void Campo_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) Pesquisar_Click(sender, e); }
    private void Enviar_Click(object sender, RoutedEventArgs e) => PrincipalJanela.Atual.Ir(new EnviarDocumentoPagina(null));

    private void Grade_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Grade.SelectedItem is LinhaDocumento d) PrincipalJanela.Atual.Ir(new DocumentoPagina(d.Id));
    }
}
