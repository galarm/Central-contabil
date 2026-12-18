using System.Windows;
using System.Windows.Controls;
using CentralContabil.App.Infra;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

public partial class AtividadesPagina : UserControl, IPagina
{
    public AtividadesPagina()
    {
        InitializeComponent();
        Descricao.Text = "Somente leitura: ninguém edita nem apaga estes registros." +
                         (Sessao.EhAdmin ? "" : " Você vê o que é das suas empresas.");
        Entidade.ItemsSource = new List<Opcao>
        {
            new("", "Todas"), new("empresa", "Empresas"), new("documento", "Documentos"), new("obrigacao", "Obrigações"),
            new("regra_obrigacao", "Catálogo"), new("usuario", "Usuários"), new("sessao", "Logins"), new("simulacao", "Simulações CBS/IBS"), new("feriado", "Feriados"),
        };
        Entidade.SelectedIndex = 0;
    }

    public async Task CarregarAsync()
    {
        var l = await Sessao.Api.Get<List<AtividadeDto>>("api/atividades", ("busca", Busca.Text.Trim()), ("entidade", Ui.Texto(Entidade)));
        Lista.ItemsSource = Ui.Atividades(l);
        Contagem.Text = $"Mostrando as {l.Count} mais recentes.";
    }

    private async void Filtrar_Click(object sender, RoutedEventArgs e) => await Ui.Rodar(CarregarAsync);
}
