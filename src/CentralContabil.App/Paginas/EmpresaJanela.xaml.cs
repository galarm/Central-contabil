using System.Windows;
using CentralContabil.App.Infra;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

/// <summary>Cadastro (id nulo) ou edição de empresa.</summary>
public partial class EmpresaJanela : Window
{
    private readonly Guid? _id;
    public Guid? IdCriado { get; private set; }

    public EmpresaJanela(EmpresaDetalhe? existente)
    {
        InitializeComponent();
        _id = existente?.Id;
        Situacao.ItemsSource = Opcao.De(Rotulos.Situacoes);
        Regime.ItemsSource = Opcao.De(Rotulos.Regimes);
        Regime.SelectedValue = "simples_nacional";
        Inicio.SelectedDate = new DateTime(DateTime.Today.Year, 1, 1);
        if (existente is null)
        {
            Cabecalho.Text = "Nova empresa";
            Situacao.SelectedValue = "ativa";
        }
        else
        {
            Cabecalho.Text = $"Editar: {existente.Dados.RazaoSocial}";
            PainelRegime.Visibility = Visibility.Collapsed; // regime muda pela tela da empresa (com histórico)
            Razao.Text = existente.Dados.RazaoSocial;
            Fantasia.Text = existente.Dados.NomeFantasia;
            CnpjCampo.Text = Cnpj.Formatar(existente.Dados.Cnpj);
            CampoDominio.Text = existente.Dados.CodigoDominio;
            Situacao.SelectedValue = existente.Dados.Situacao;
            Observacoes.Text = existente.Dados.Observacoes;
        }
    }

    private async void Salvar_Click(object sender, RoutedEventArgs e)
    {
        var dados = new EmpresaDados(Razao.Text, Fantasia.Text, CnpjCampo.Text, CampoDominio.Text, Ui.Texto(Situacao), Observacoes.Text);
        if (!Cnpj.Valido(dados.Cnpj)) { MessageBox.Show("CNPJ inválido (confira os dígitos).", "Central Contábil"); return; }
        var ok = await Ui.Rodar(async () =>
        {
            if (_id is null)
            {
                var r = await Sessao.Api.Post<Criado>("api/empresas", new PedidoNovaEmpresa(dados, Ui.Texto(Regime), Ui.Data(Inicio) ?? ""));
                IdCriado = r.Id;
            }
            else await Sessao.Api.Put($"api/empresas/{_id}", dados);
        });
        if (ok) DialogResult = true;
    }
}
