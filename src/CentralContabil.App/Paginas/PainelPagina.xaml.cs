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
        CartaoAtrasadas.BorderBrush = (System.Windows.Media.Brush)FindResource(p.Atrasadas > 0 ? "Perigo" : "Teal");
        CartaoProblemas.BorderBrush = (System.Windows.Media.Brush)FindResource(p.Problemas > 0 ? "Perigo" : "Teal");
        CartaoTriagem.BorderBrush = (System.Windows.Media.Brush)FindResource(p.Triagem > 0 ? "Alerta" : "Teal");
        CartaoSemana.BorderBrush = (System.Windows.Media.Brush)FindResource(p.Semana > 0 ? "Alerta" : "Teal");

        AvisoSemResponsavel.Visibility = p.EmpresasSemResponsavel > 0 ? Visibility.Visible : Visibility.Collapsed;
        TextoSemResponsavel.Text = $"{p.EmpresasSemResponsavel} empresa(s) ativa(s) sem responsável na carteira. Use o menu Carteira para atribuir.";

        GradeAtrasadas.ItemsSource = p.ListaAtrasadas.Select(o => new LinhaObrigacao(o)).ToList();
        VazioAtrasadas.Visibility = p.ListaAtrasadas.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        GradeSemana.ItemsSource = p.ListaSemana.Select(o => new LinhaObrigacao(o)).ToList();
        VazioSemana.Visibility = p.ListaSemana.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        GradeRecentes.ItemsSource = p.Recentes.Select(d => new LinhaDocumento(d)).ToList();
        GradeTriagem.ItemsSource = p.TriagemEProblemas.Select(d => new LinhaDocumento(d)).ToList();
        VazioTriagem.Visibility = p.TriagemEProblemas.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        GradePendencias.ItemsSource = p.ComPendencia;
        GradeResponsaveis.ItemsSource = p.PorResponsavel;
        ListaAtividades.ItemsSource = Ui.Atividades(p.Atividades);
    }

    private void Enviar_Click(object sender, RoutedEventArgs e) => PrincipalJanela.Atual.Ir(new EnviarDocumentoPagina(null));
    private void IrObrigacoes(object sender, MouseButtonEventArgs e) => PrincipalJanela.Atual.Ir(new ObrigacoesPagina(), true);
    private void IrTriagem(object sender, MouseButtonEventArgs e) => PrincipalJanela.Atual.Ir(new DocumentosPagina(triagem: true), true);
    private void IrDocumentos(object sender, MouseButtonEventArgs e) => PrincipalJanela.Atual.Ir(new DocumentosPagina(), true);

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
