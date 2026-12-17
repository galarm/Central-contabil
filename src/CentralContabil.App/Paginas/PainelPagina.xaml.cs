using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CentralContabil.App.Infra;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

public partial class PainelPagina : UserControl, IPagina
{
    public PainelPagina() => InitializeComponent();

    public async Task CarregarAsync()
    {
        var u = Sessao.Usuario!;
        Ola.Text = $"Olá, {u.Nome.Split(' ')[0]}";
        Visao.Text = u.EhAdmin ? "Visão de todo o escritório." : "Visão das empresas da sua carteira.";
        var p = await Sessao.Api.Get<Painel>("api/painel");

        NAtrasadas.Text = p.Atrasadas.ToString();
        NSemana.Text = p.Semana.ToString();
        NTriagem.Text = p.Triagem.ToString();
        NProblemas.Text = p.Problemas.ToString();
        Destacar(CartaoAtrasadasIcone, p.Atrasadas > 0, "Perigo", "PerigoFundo");
        Destacar(CartaoSemanaIcone, p.Semana > 0, "Alerta", "AlertaFundo");
        Destacar(CartaoTriagemIcone, p.Triagem > 0, "Alerta", "AlertaFundo");
        Destacar(CartaoProblemasIcone, p.Problemas > 0, "Perigo", "PerigoFundo");

        AvisoSemResponsavel.Visibility = p.EmpresasSemResponsavel > 0 ? Visibility.Visible : Visibility.Collapsed;
        TextoSemResponsavel.Text = $"{p.EmpresasSemResponsavel} empresa(s) ativa(s) sem responsável na carteira. Use Administração → Distribuição da carteira para atribuir.";

        Vazio(GradeRecentes, VazioRecentes, p.Recentes.Count);
        Vazio(GradePendencias, VazioPendencias, p.ComPendencia.Count);
        Vazio(GradeResponsaveis, VazioResponsaveis, p.PorResponsavel.Count);
        Vazio(GradeAtrasadas, VazioAtrasadas, p.ListaAtrasadas.Count);
        Vazio(GradeSemana, VazioSemana, p.ListaSemana.Count);
        Vazio(GradeTriagem, VazioTriagem, p.TriagemEProblemas.Count);
        GradeAtrasadas.ItemsSource = p.ListaAtrasadas.Select(o => new LinhaObrigacao(o)).ToList();
        GradeSemana.ItemsSource = p.ListaSemana.Select(o => new LinhaObrigacao(o)).ToList();
        GradeRecentes.ItemsSource = p.Recentes.Select(d => new LinhaDocumento(d)).ToList();
        GradeTriagem.ItemsSource = p.TriagemEProblemas.Select(d => new LinhaDocumento(d)).ToList();
        GradePendencias.ItemsSource = p.ComPendencia;
        GradeResponsaveis.ItemsSource = p.PorResponsavel;
        ListaAtividades.ItemsSource = Ui.Atividades(p.Atividades);
    }

    /// <summary>Tabela vazia some e no lugar aparece a frase explicando.</summary>
    private static void Vazio(DataGrid grade, TextBlock mensagem, int quantidade)
    {
        grade.Visibility = quantidade > 0 ? Visibility.Visible : Visibility.Collapsed;
        mensagem.Visibility = quantidade > 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Ícone do cartão fica colorido quando há algo pedindo atenção.</summary>
    private void Destacar(Border icone, bool atencao, string cor, string fundo)
    {
        icone.Background = (System.Windows.Media.Brush)FindResource(atencao ? fundo : "CartaoClaro");
        ((TextBlock)icone.Child).Foreground = (System.Windows.Media.Brush)FindResource(atencao ? cor : "Teal");
    }

    private void Enviar_Click(object sender, RoutedEventArgs e) => PrincipalJanela.Atual.Ir(new EnviarDocumentoPagina(null));
    private void IrObrigacoes(object sender, MouseButtonEventArgs e) => PrincipalJanela.Atual.Abrir("obrigacoes");
    private void IrTriagem(object sender, MouseButtonEventArgs e) => PrincipalJanela.Atual.Abrir("triagem");
    private void IrDocumentos(object sender, MouseButtonEventArgs e) => PrincipalJanela.Atual.Abrir("documentos");

    private void Obrigacao_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (((DataGrid)sender).SelectedItem is LinhaObrigacao o) PrincipalJanela.Atual.Ir(new EmpresaPagina(o.EmpresaId));
    }

    private void Documento_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (((DataGrid)sender).SelectedItem is LinhaDocumento d) PrincipalJanela.Atual.Ir(new DocumentoPagina(d.Id));
    }

    private void Empresa_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (((DataGrid)sender).SelectedItem is EmpresaPendencia p) PrincipalJanela.Atual.Ir(new EmpresaPagina(p.Id));
    }
}
