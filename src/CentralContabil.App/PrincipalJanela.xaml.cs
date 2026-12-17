using System.Windows;
using System.Windows.Controls;
using CentralContabil.App.Infra;
using CentralContabil.App.Paginas;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App;

/// <summary>Página que sabe (re)carregar seus dados do servidor.</summary>
public interface IPagina
{
    Task CarregarAsync();
}

public partial class PrincipalJanela : Window
{
    public static PrincipalJanela Atual { get; private set; } = null!;
    private readonly Stack<(UserControl Pagina, string Item)> _historico = new();
    private string _itemAtual = "painel";

    public PrincipalJanela()
    {
        InitializeComponent();
        Atual = this;
        var u = Sessao.Usuario!;
        NomeUsuario.Text = u.Nome;
        PerfilUsuario.Text = u.EhAdmin ? "Administrador" : "Colaborador";
        Iniciais.Text = string.Concat(u.Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));
        MenuAdmin.Visibility = u.EhAdmin ? Visibility.Visible : Visibility.Collapsed;
        Title = $"Central Contábil — {u.Nome}";
        Loaded += (_, _) => Abrir("painel");
        Closed += (_, _) =>
        {
            if (!Application.Current.Windows.OfType<Window>().Any(w => w != this && w.IsVisible)) Application.Current.Shutdown();
        };
    }

    // ------------------------------------------------------------ navegação
    private static UserControl? Criar(string item) => item switch
    {
        "painel" => new PainelPagina(),
        "documentos" => new DocumentosPagina(),
        "triagem" => new DocumentosPagina(triagem: true),
        "obrigacoes" => new ObrigacoesPagina(),
        "empresas" => new EmpresasPagina(),
        "usuarios" => new UsuariosPagina(),
        "distribuicao" => new CarteiraPagina(),
        "catalogo" => new CatalogoPagina(),
        "atividades" => new AtividadesPagina(),
        "conta" => new MinhaContaPagina(),
        _ => null,
    };

    /// <summary>Abre um item do menu (limpa o histórico do "Voltar").</summary>
    public void Abrir(string item)
    {
        if (Criar(item) is not { } p) return;
        _historico.Clear();
        Mostrar(p, item == "triagem" ? "documentos" : item);
    }

    /// <summary>Abre uma página de detalhe; o "Voltar" retorna para a anterior.</summary>
    public void Ir(UserControl pagina)
    {
        if (Conteudo.Content is UserControl atual) _historico.Push((atual, _itemAtual));
        Mostrar(pagina, _itemAtual);
    }

    private async void Mostrar(UserControl pagina, string item)
    {
        _itemAtual = item;
        MarcarAtivo(item);
        BotaoVoltar.Visibility = _historico.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Conteudo.Content = pagina;
        Rolagem.ScrollToTop();
        if (pagina is IPagina p) await Ui.Rodar(p.CarregarAsync);
        await AtualizarContadoresAsync();
    }

    public async void Voltar_Click(object sender, RoutedEventArgs e)
    {
        if (_historico.Count == 0) return;
        var (anterior, item) = _historico.Pop();
        _itemAtual = item;
        MarcarAtivo(item);
        BotaoVoltar.Visibility = _historico.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Conteudo.Content = anterior;
        if (anterior is IPagina p) await Ui.Rodar(p.CarregarAsync); // mostra o que mudou
        await AtualizarContadoresAsync();
    }

    /// <summary>Destaca o item ativo do menu (fundo Slate + barrinha Mint).</summary>
    private void MarcarAtivo(string item)
    {
        foreach (var b in new[] { ItemPainel, ItemDocumentos, ItemObrigacoes, ItemEmpresas, ItemUsuarios, ItemDistribuicao, ItemCatalogo, ItemAtividades })
            b.Tag = (b.CommandParameter as string) == item ? "ativo" : null;
    }

    /// <summary>Contador de documentos aguardando triagem, ao lado de "Documentos".</summary>
    public async Task AtualizarContadoresAsync()
    {
        try
        {
            var n = await ContarTriagemAsync();
            ContadorTriagem.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
            ContadorTriagemTexto.Text = n.ToString();
        }
        catch (ErroApi) { /* sem servidor, sem contador */ }
    }

    public static async Task<int> ContarTriagemAsync() =>
        (await Sessao.Api.Get<List<DocumentoResumo>>("api/documentos", ("semEmpresa", "true"))).Count(d => d.Verificacao == "limpo");

    private void Menu_Click(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).CommandParameter is string item) Abrir(item);
    }

    private void MinhaConta_Click(object sender, RoutedEventArgs e) => Abrir("conta");

    private async void Atualizar_Click(object sender, RoutedEventArgs e)
    {
        if (Conteudo.Content is IPagina p) await Ui.Rodar(p.CarregarAsync);
        await AtualizarContadoresAsync();
    }

    private async void Sair_Click(object sender, RoutedEventArgs e) => await Sessao.SairAsync();
}
