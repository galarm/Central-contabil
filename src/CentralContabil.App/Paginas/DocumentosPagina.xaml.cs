using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

public partial class DocumentosPagina : UserControl, IPagina
{
    private bool _iniciado;
    private readonly bool _triagem;

    /// <param name="triagem">true = só documentos sem empresa (tela de Triagem).</param>
    public DocumentosPagina(bool triagem = false)
    {
        InitializeComponent();
        _triagem = triagem;
        Tipo.ItemsSource = Opcao.De(Rotulos.TiposDocumento, "Todos");
        Tipo.SelectedIndex = 0;
        Status.ItemsSource = Opcao.De(StatusDocumento.Rotulos, "Todos");
        Status.SelectedIndex = 0;
        if (triagem)
        {
            Cabecalho.Text = "Triagem";
            Descricao.Text = "Documentos recebidos sem empresa identificada. Abra um documento para escolher a empresa. " +
                             (Sessao.EhAdmin ? "Você vê os de todos." : "Você vê os que você mesmo registrou.");
            Filtros.Visibility = Visibility.Collapsed;
        }
    }

    public async Task CarregarAsync()
    {
        if (!_iniciado && !_triagem)
        {
            var l = new List<KeyValuePair<Guid, string>> { new(Guid.Empty, "Todas") };
            l.AddRange(Ui.OpcoesEmpresas(await Sessao.Api.Get<List<OpcaoEmpresa>>("api/empresas/opcoes")));
            Empresa.ItemsSource = l;
            Empresa.SelectedIndex = 0;
        }
        _iniciado = true;
        List<DocumentoResumo> lista;
        if (_triagem)
            lista = (await Sessao.Api.Get<List<DocumentoResumo>>("api/documentos", ("semEmpresa", "true"))).Where(d => d.Verificacao == "limpo").ToList();
        else
        {
            var emp = Empresa.SelectedValue is Guid g && g != Guid.Empty ? g.ToString() : null;
            lista = await Sessao.Api.Get<List<DocumentoResumo>>("api/documentos", ("nome", Nome.Text.Trim()), ("empresa", emp),
                ("competencia", Competencia.Text.Trim()), ("tipo", Ui.Texto(Tipo)), ("status", Ui.Texto(Status)));
        }
        Grade.ItemsSource = lista.Select(d => new LinhaDocumento(d)).ToList();
        Contagem.Text = _triagem
            ? (lista.Count == 0 ? "Nada para triar." : $"{lista.Count} documento(s) aguardando identificação")
            : $"{lista.Count} documento(s){(lista.Count == 200 ? " — mostrando os 200 mais recentes; refine a pesquisa" : "")}";
    }

    private async void Pesquisar_Click(object sender, RoutedEventArgs e) => await Ui.Rodar(CarregarAsync);
    private void Enviar_Click(object sender, RoutedEventArgs e) => PrincipalJanela.Atual.Ir(new EnviarDocumentoPagina(null));

    private void Grade_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Grade.SelectedItem is LinhaDocumento d) PrincipalJanela.Atual.Ir(new DocumentoPagina(d.Id));
    }
}
