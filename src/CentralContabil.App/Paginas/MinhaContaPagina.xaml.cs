using System.Windows;
using System.Windows.Controls;
using CentralContabil.App.Infra;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Paginas;

public partial class MinhaContaPagina : UserControl
{
    public MinhaContaPagina()
    {
        InitializeComponent();
        Quem.Text = $"{Sessao.Usuario!.Nome} · {Sessao.Usuario.Email}";
    }

    private async void Trocar_Click(object sender, RoutedEventArgs e)
    {
        if (Nova.Password != Confirmacao.Password) { MessageBox.Show("A confirmação não confere com a nova senha.", "Central Contábil"); return; }
        if (await Ui.Rodar(() => Sessao.Api.Post("api/eu/senha", new PedidoTrocarSenha(Atual.Password, Nova.Password)), "Senha trocada."))
        {
            Atual.Clear(); Nova.Clear(); Confirmacao.Clear();
        }
    }
}
