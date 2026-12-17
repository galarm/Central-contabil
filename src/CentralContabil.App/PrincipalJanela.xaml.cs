using System.Windows;
using System.Windows.Controls;
using CentralContabil.App.Infra;
using CentralContabil.App.Paginas;

namespace CentralContabil.App;

/// <summary>Página que sabe (re)carregar seus dados do servidor.</summary>
public interface IPagina
{
    Task CarregarAsync();
}

public partial class PrincipalJanela : Window
{
    public static PrincipalJanela Atual { get; private set; } = null!;
    private readonly Stack<UserControl> _historico = new();

    public PrincipalJanela()
    {
        InitializeComponent();
        Atual = this;
        var u = Sessao.Usuario!;
        NomeUsuario.Text = u.Nome;
        PerfilUsuario.Text = u.EhAdmin ? "Administrador" : "Colaborador";
        MenuAdmin.Visibility = u.EhAdmin ? Visibility.Visible : Visibility.Collapsed;
        MenuCarteira.Visibility = u.EhAdmin ? Visibility.Visible : Visibility.Collapsed;
        Title = $"Central Contábil — {u.Nome}";
        Loaded += (_, _) => Ir(new PainelPagina(), limparHistorico: true);
        Closed += (_, _) =>
        {
            if (!Application.Current.Windows.OfType<Window>().Any(w => w != this && w.IsVisible)) Application.Current.Shutdown();
        };
    }

    /// <summary>Abre uma página. Páginas de detalhe guardam a anterior para o botão "Voltar".</summary>
    public async void Ir(UserControl pagina, bool limparHistorico = false)
    {
        if (limparHistorico) _historico.Clear();
        else if (Conteudo.Content is UserControl atual) _historico.Push(atual);
        BotaoVoltar.Visibility = _historico.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Conteudo.Content = pagina;
        Rolagem.ScrollToTop();
        if (pagina is IPagina p) await Ui.Rodar(p.CarregarAsync);
    }

    public async void Voltar_Click(object sender, RoutedEventArgs e)
    {
        if (_historico.Count == 0) return;
        var anterior = _historico.Pop();
        BotaoVoltar.Visibility = _historico.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Conteudo.Content = anterior;
        if (anterior is IPagina p) await Ui.Rodar(p.CarregarAsync); // atualiza o que mudou
    }

    private void Menu_Click(object sender, RoutedEventArgs e)
    {
        UserControl? p = (((Button)sender).Tag as string) switch
        {
            "painel" => new PainelPagina(),
            "empresas" => new EmpresasPagina(),
            "carteira" => new CarteiraPagina(),
            "documentos" => new DocumentosPagina(),
            "enviar" => new EnviarDocumentoPagina(null),
            "triagem" => new DocumentosPagina(triagem: true),
            "obrigacoes" => new ObrigacoesPagina(),
            "catalogo" => new CatalogoPagina(),
            "usuarios" => new UsuariosPagina(),
            "atividades" => new AtividadesPagina(),
            "conta" => new MinhaContaPagina(),
            _ => null,
        };
        if (p is not null) Ir(p, limparHistorico: true);
    }

    private async void Sair_Click(object sender, RoutedEventArgs e) => await Sessao.SairAsync();
}
