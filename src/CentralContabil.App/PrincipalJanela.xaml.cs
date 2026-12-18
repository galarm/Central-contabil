using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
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
    private readonly DispatcherTimer _relogioAviso = new() { Interval = TimeSpan.FromSeconds(4) };
    private bool? _compacto;

    /// <summary>Abaixo desta largura o menu lateral mostra só os ícones.</summary>
    private const double LarguraMenuCompacto = 1100;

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

        Ui.Ocupado += MostrarCarregando;
        Ui.Avisar += MostrarAviso;
        _relogioAviso.Tick += (_, _) => { _relogioAviso.Stop(); Aviso.Visibility = Visibility.Collapsed; };

        SizeChanged += (_, _) => AjustarLargura();
        PreviewKeyDown += Atalhos;
        Loaded += (_, _) => { AjustarLargura(); Abrir("painel"); };
        Closed += (_, _) =>
        {
            Ui.Ocupado -= MostrarCarregando;
            Ui.Avisar -= MostrarAviso;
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
        "simulacao" => new SimulacaoPagina(),
        "usuarios" => new UsuariosPagina(),
        "distribuicao" => new CarteiraPagina(),
        "catalogo" => new CatalogoPagina(),
        "feriados" => new FeriadosPagina(),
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
        Entrar();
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
        Entrar();
        if (anterior is IPagina p) await Ui.Rodar(p.CarregarAsync); // mostra o que mudou
        await AtualizarContadoresAsync();
    }

    /// <summary>Destaca o item ativo do menu.</summary>
    private void MarcarAtivo(string item)
    {
        foreach (var b in ItensMenu())
            b.Tag = (b.CommandParameter as string) == item ? "ativo" : null;
    }

    private Button[] ItensMenu() =>
        [ItemPainel, ItemDocumentos, ItemObrigacoes, ItemEmpresas, ItemSimulacaoCbs, ItemUsuarios, ItemDistribuicao, ItemCatalogo, ItemFeriados, ItemAtividades];

    /// <summary>Contador de documentos aguardando triagem, ao lado de "Documentos".</summary>
    public async Task AtualizarContadoresAsync()
    {
        try
        {
            var n = await ContarTriagemAsync();
            ContadorTriagem.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
            ContadorTriagemTexto.Text = n.ToString();
            AutomationProperties.SetName(ItemDocumentos, n > 0 ? $"Documentos, {n} aguardando triagem" : "Documentos");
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

    /// <summary>F5 atualiza; Alt + seta para a esquerda volta.</summary>
    private void Atalhos(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F5) { Atualizar_Click(this, e); e.Handled = true; }
        else if (e.SystemKey == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt && _historico.Count > 0) { Voltar_Click(this, e); e.Handled = true; }
    }

    // ------------------------------------------------------------ largura (responsivo)
    /// <summary>Janela estreita: menu só com ícones (o nome aparece ao passar o mouse).</summary>
    private void AjustarLargura()
    {
        var compacto = ActualWidth < LarguraMenuCompacto;
        if (_compacto == compacto) return;
        _compacto = compacto;
        ColunaMenu.Width = new GridLength(compacto ? 68 : 252);
        Marca.Visibility = compacto ? Visibility.Collapsed : Visibility.Visible;
        MarcaCurta.Visibility = compacto ? Visibility.Visible : Visibility.Collapsed;
        Identidade.Visibility = compacto ? Visibility.Collapsed : Visibility.Visible;
        DivisorAdmin.Visibility = compacto ? Visibility.Visible : Visibility.Collapsed;
        Pagina.Margin = compacto ? new Thickness(28, 24, 28, 40) : new Thickness(48, 30, 48, 48);
        foreach (var t in Rotulos(Itens)) t.Visibility = compacto ? Visibility.Collapsed : Visibility.Visible;
        foreach (var b in ItensMenu()) b.ToolTip = compacto ? AutomationProperties.GetName(b) : null;
    }

    private static IEnumerable<FrameworkElement> Rotulos(DependencyObject raiz)
    {
        foreach (var filho in LogicalTreeHelper.GetChildren(raiz).OfType<DependencyObject>())
        {
            if (filho is FrameworkElement { Tag: "rotulo" } f) yield return f;
            foreach (var r in Rotulos(filho)) yield return r;
        }
    }

    // ------------------------------------------------------------ microinterações
    /// <summary>Página nova entra com um leve deslizar (desligado se o Windows pedir menos animação).</summary>
    private void Entrar()
    {
        if (!Ui.AnimacoesPermitidas) { Conteudo.Opacity = 1; Deslocamento.Y = 0; return; }
        var curva = new CubicEase { EasingMode = EasingMode.EaseOut };
        var tempo = TimeSpan.FromMilliseconds(160);
        Conteudo.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, tempo) { EasingFunction = curva });
        Deslocamento.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, new DoubleAnimation(8, 0, tempo) { EasingFunction = curva });
    }

    private void MostrarCarregando(bool ocupado)
    {
        Carregando.Visibility = ocupado ? Visibility.Visible : Visibility.Collapsed;
        if (!ocupado) { CarregandoPosicao.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, null); return; }
        if (!Ui.AnimacoesPermitidas) { CarregandoBarra.Width = Carregando.ActualWidth; return; }
        var largura = Math.Max(Carregando.ActualWidth, 400);
        CarregandoPosicao.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty,
            new DoubleAnimation(-180, largura, TimeSpan.FromMilliseconds(900)) { RepeatBehavior = RepeatBehavior.Forever });
    }

    /// <summary>Aviso curto de sucesso no canto inferior; também é lido por leitores de tela.</summary>
    public void MostrarAviso(string texto)
    {
        AvisoTexto.Text = texto;
        Aviso.Visibility = Visibility.Visible;
        if (Ui.AnimacoesPermitidas) Aviso.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
        (UIElementAutomationPeer.FromElement(AvisoTexto) ?? UIElementAutomationPeer.CreatePeerForElement(AvisoTexto))
            ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        _relogioAviso.Stop();
        _relogioAviso.Start();
    }
}
