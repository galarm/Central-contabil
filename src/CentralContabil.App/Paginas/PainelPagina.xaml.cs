using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using CentralContabil.App.Infra;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

/// <summary>Empresa com pendência, com o resumo já escrito ("2 atrasadas · 1 em 7 dias").</summary>
public sealed class LinhaPendencia(EmpresaPendencia p)
{
    public Guid Id => p.Id;
    public string RazaoSocial => p.RazaoSocial;
    public string Resumo => string.Join("  ·  ", new[]
    {
        p.Atrasadas > 0 ? $"{p.Atrasadas} atrasada(s)" : null,
        p.Semana > 0 ? $"{p.Semana} em 7 dias" : null,
        p.Documentos > 0 ? $"{p.Documentos} documento(s)" : null,
    }.Where(x => x is not null));
    public override string ToString() => $"{RazaoSocial}: {Resumo}";
}

public partial class PainelPagina : UserControl, IPagina
{
    private static readonly CultureInfo Br = new("pt-BR");

    public PainelPagina() => InitializeComponent();

    public async Task CarregarAsync()
    {
        var u = Sessao.Usuario!;
        var agora = DateTime.Now;
        Data.Text = agora.ToString("dddd, d 'de' MMMM", Br).ToUpper(Br);
        var saudacao = agora.Hour < 12 ? "Bom dia" : agora.Hour < 18 ? "Boa tarde" : "Boa noite";
        Ola.Text = $"{saudacao}, {u.Nome.Split(' ')[0]}";
        Visao.Text = u.EhAdmin ? "Visão de todo o escritório." : "Visão das empresas da sua carteira.";
        BotaoDistribuir.Visibility = u.EhAdmin ? Visibility.Visible : Visibility.Collapsed;
        BotaoRegistro.Visibility = u.EhAdmin ? Visibility.Visible : Visibility.Collapsed;

        var p = await Sessao.Api.Get<Painel>("api/painel");

        // Números: zero fica calmo; acima de zero ganha a cor da situação.
        Numero(NAtrasadas, IndAtrasadas, p.Atrasadas, "Erro", "obrigações atrasadas");
        Numero(NSemana, IndSemana, p.Semana, "Atencao", "obrigações vencem nos próximos 7 dias");
        Numero(NTriagem, IndTriagem, p.Triagem, "Mint", "documentos aguardando triagem");
        Numero(NProblemas, IndProblemas, p.Problemas, "Erro", "documentos com problema");
        Resumo.Text = Frase(p);

        AvisoSemResponsavel.Visibility = p.EmpresasSemResponsavel > 0 ? Visibility.Visible : Visibility.Collapsed;
        TextoSemResponsavel.Text = p.EmpresasSemResponsavel == 1
            ? "1 empresa ativa está sem responsável na carteira."
            : $"{p.EmpresasSemResponsavel} empresas ativas estão sem responsável na carteira.";

        // Prazos
        var semPrazos = p.ListaAtrasadas.Count == 0 && p.ListaSemana.Count == 0;
        VazioPrazos.Visibility = semPrazos ? Visibility.Visible : Visibility.Collapsed;
        Bloco(BlocoAtrasadas, TituloAtrasadas, ListaAtrasadas, "ATRASADAS", p.ListaAtrasadas.Select(o => new LinhaObrigacao(o)).ToList(), p.Atrasadas);
        Bloco(BlocoSemana, TituloSemana, ListaSemana, "PRÓXIMOS 7 DIAS", p.ListaSemana.Select(o => new LinhaObrigacao(o)).ToList(), p.Semana);
        if (semPrazos) BlocoSemana.Margin = new Thickness(0);
        else BlocoSemana.Margin = new Thickness(0, 0, 0, 40);

        // Documentos
        Bloco(BlocoTriagem, TituloTriagem, ListaTriagem, "TRIAGEM E PROBLEMAS", p.TriagemEProblemas.Select(d => new LinhaDocumento(d)).ToList(),
            p.TriagemEProblemas.Count);
        ListaRecentes.ItemsSource = p.Recentes.Select(d => new LinhaDocumento(d)).ToList();
        Mostrar(ListaRecentes, VazioRecentes, p.Recentes.Count);

        ListaPendencias.ItemsSource = p.ComPendencia.Select(e => new LinhaPendencia(e)).ToList();
        Mostrar(ListaPendencias, VazioPendencias, p.ComPendencia.Count);

        GradeResponsaveis.ItemsSource = p.PorResponsavel;
        Mostrar(GradeResponsaveis, VazioResponsaveis, p.PorResponsavel.Count);

        var atividades = Ui.Atividades(p.Atividades.Take(8));
        ListaAtividades.ItemsSource = atividades;
        Mostrar(ListaAtividades, VazioAtividades, atividades.Count);
    }

    /// <summary>Uma frase que resume a situação, a partir dos mesmos números da faixa.</summary>
    private static string Frase(Painel p)
    {
        var partes = new List<string>();
        if (p.Atrasadas > 0) partes.Add(p.Atrasadas == 1 ? "1 obrigação atrasada" : $"{p.Atrasadas} obrigações atrasadas");
        if (p.Problemas > 0) partes.Add(p.Problemas == 1 ? "1 documento com problema" : $"{p.Problemas} documentos com problema");
        if (p.Triagem > 0) partes.Add(p.Triagem == 1 ? "1 documento para triar" : $"{p.Triagem} documentos para triar");
        if (partes.Count > 0) return "Pede atenção agora: " + Juntar(partes) + ".";
        return p.Semana > 0
            ? $"Nada atrasado. {(p.Semana == 1 ? "1 obrigação vence" : $"{p.Semana} obrigações vencem")} nos próximos 7 dias."
            : "Tudo em dia: nada atrasado, nada vencendo nesta semana e nenhum documento esperando.";
    }

    private static string Juntar(List<string> l) => l.Count == 1 ? l[0] : string.Join(", ", l.Take(l.Count - 1)) + " e " + l[^1];

    /// <summary>Zero fica em texto secundário; acima de zero, na cor da situação (erro, atenção ou contador).</summary>
    private void Numero(TextBlock numero, Button indicador, int valor, string cor, string descricao)
    {
        numero.Text = valor.ToString();
        numero.Foreground = (System.Windows.Media.Brush)FindResource(valor > 0 ? cor : "TextoSecundario");
        AutomationProperties.SetName(indicador, $"{valor} {descricao}");
    }

    /// <summary>Bloco de lista com título "NOME · N"; some inteiro quando está vazio.</summary>
    private static void Bloco<T>(StackPanel bloco, TextBlock titulo, ListBox lista, string nome, List<T> itens, int total)
    {
        bloco.Visibility = itens.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        titulo.Text = total > itens.Count ? $"{nome} · {itens.Count} DE {total}" : $"{nome} · {itens.Count}";
        lista.ItemsSource = itens;
    }

    private static void Mostrar(FrameworkElement conteudo, TextBlock vazio, int quantidade)
    {
        conteudo.Visibility = quantidade > 0 ? Visibility.Visible : Visibility.Collapsed;
        vazio.Visibility = quantidade > 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Janela estreita: a coluna lateral desce para baixo da principal.</summary>
    private void Colunas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var estreito = e.NewSize.Width < 860;
        ColEspaco.Width = new GridLength(estreito ? 0 : 56);
        ColLateral.Width = estreito ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Grid.SetRow(Lateral, estreito ? 1 : 0);
        Grid.SetColumn(Lateral, estreito ? 0 : 2);
    }

    // ------------------------------------------------------------ navegação (clique ou Enter)
    private static T? ItemClicado<T>(object sender, MouseButtonEventArgs e) where T : class
    {
        var atual = e.OriginalSource as DependencyObject;
        while (atual is not null and not ListBoxItem)
            atual = atual is System.Windows.Media.Visual ? System.Windows.Media.VisualTreeHelper.GetParent(atual) : (atual as FrameworkContentElement)?.Parent;
        return (atual as ListBoxItem)?.DataContext as T;
    }

    private static T? ItemTecla<T>(object sender, KeyEventArgs e) where T : class =>
        e.Key == Key.Enter ? ((ListBox)sender).SelectedItem as T : null;

    private void Obrigacao_Abrir(object sender, MouseButtonEventArgs e) => AbrirObrigacao(ItemClicado<LinhaObrigacao>(sender, e));
    private void Obrigacao_Tecla(object sender, KeyEventArgs e) => AbrirObrigacao(ItemTecla<LinhaObrigacao>(sender, e));
    private static void AbrirObrigacao(LinhaObrigacao? o) { if (o is not null) PrincipalJanela.Atual.Ir(new EmpresaPagina(o.EmpresaId)); }

    private void Documento_Abrir(object sender, MouseButtonEventArgs e) => AbrirDocumento(ItemClicado<LinhaDocumento>(sender, e));
    private void Documento_Tecla(object sender, KeyEventArgs e) => AbrirDocumento(ItemTecla<LinhaDocumento>(sender, e));
    private static void AbrirDocumento(LinhaDocumento? d) { if (d is not null) PrincipalJanela.Atual.Ir(new DocumentoPagina(d.Id)); }

    private void Empresa_Abrir(object sender, MouseButtonEventArgs e) => AbrirEmpresa(ItemClicado<LinhaPendencia>(sender, e));
    private void Empresa_Tecla(object sender, KeyEventArgs e) => AbrirEmpresa(ItemTecla<LinhaPendencia>(sender, e));
    private static void AbrirEmpresa(LinhaPendencia? p) { if (p is not null) PrincipalJanela.Atual.Ir(new EmpresaPagina(p.Id)); }

    private void Enviar_Click(object sender, RoutedEventArgs e) => PrincipalJanela.Atual.Ir(new EnviarDocumentoPagina(null));
    private void IrObrigacoes(object sender, RoutedEventArgs e) => PrincipalJanela.Atual.Abrir("obrigacoes");
    private void IrTriagem(object sender, RoutedEventArgs e) => PrincipalJanela.Atual.Abrir("triagem");
    private void IrDocumentos(object sender, RoutedEventArgs e) => PrincipalJanela.Atual.Abrir("documentos");
    private void Distribuir_Click(object sender, RoutedEventArgs e) => PrincipalJanela.Atual.Abrir("distribuicao");
    private void Registro_Click(object sender, RoutedEventArgs e) => PrincipalJanela.Atual.Abrir("atividades");
}
