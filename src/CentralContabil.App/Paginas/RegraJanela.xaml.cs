using System.Windows;
using System.Windows.Controls;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

public partial class RegraJanela : Window
{
    private readonly Guid? _id;

    public RegraJanela(RegraDto? r)
    {
        InitializeComponent();
        _id = r?.Id;
        Cabecalho.Text = r is null ? "Nova regra" : $"Editar: {r.Nome}";
        Tipo.ItemsSource = Opcao.De(Rotulos.TiposObrigacao);
        Meses.ItemsSource = new List<Opcao> { new("0", "0 — no próprio mês"), new("1", "1 — mês seguinte"), new("2", "2 meses depois"), new("3", "3 meses depois") };
        Ajuste.ItemsSource = Opcao.De(Rotulos.Ajustes);
        foreach (var (codigo, texto) in Rotulos.Regimes)
            PainelRegimes.Children.Add(new CheckBox { Content = texto, Tag = codigo, Margin = new Thickness(0, 0, 14, 6), IsChecked = r?.Regimes.Contains(codigo) == true });

        Nome.Text = r?.Nome ?? "";
        Tipo.SelectedValue = r?.Tipo ?? "fiscal";
        Dia.Text = (r?.DiaVencimento ?? 20).ToString();
        Meses.SelectedValue = (r?.MesesAposCompetencia ?? 1).ToString();
        Ajuste.SelectedValue = r?.AjusteDiaUtil ?? "postergar";
        Inicio.Text = r?.VigenciaInicio ?? DateTime.Today.ToString("yyyy-MM");
        Fim.Text = r?.VigenciaFim ?? "";
        Ativa.IsChecked = r?.Ativa ?? true;
        Descricao.Text = r?.Descricao ?? "";
    }

    private async void Salvar_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(Dia.Text.Trim(), out var dia)) { MessageBox.Show("Dia do vencimento inválido.", "Central Contábil"); return; }
        var regimes = PainelRegimes.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (string)c.Tag).ToList();
        var d = new DadosRegra(Nome.Text, Ui.Texto(Tipo), regimes, dia, int.Parse(Ui.Texto(Meses) is "" ? "1" : Ui.Texto(Meses)), Ui.Texto(Ajuste),
            Inicio.Text.Trim(), Fim.Text.Trim(), Ativa.IsChecked == true, Descricao.Text);
        var ok = await Ui.Rodar(() => _id is null ? (Task)Sessao.Api.Post<Criado>("api/regras", d) : Sessao.Api.Put($"api/regras/{_id}", d));
        if (ok) DialogResult = true;
    }
}
