using System.Windows;
using System.Windows.Input;
using CentralContabil.App.Infra;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App;

public partial class LoginJanela : Window
{
    public LoginJanela()
    {
        InitializeComponent();
        Loaded += (_, _) => Email.Focus();
        Closed += (_, _) => { if (Sessao.Usuario is null && !Application.Current.Windows.OfType<Window>().Any(w => w.IsVisible)) Application.Current.Shutdown(); };
    }

    private void SenhaCampo_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Entrar_Click(sender, e);
    }

    private async void Entrar_Click(object sender, RoutedEventArgs e)
    {
        Erro.Text = "";
        if (Email.Text.Trim() == "" || SenhaCampo.Password == "") { Erro.Text = "Informe e-mail e senha."; return; }
        BotaoEntrar.IsEnabled = false;
        try
        {
            var r = await Sessao.Api.Post<RespostaLogin>("api/sessao/entrar", new PedidoLogin(Email.Text.Trim(), SenhaCampo.Password));
            Sessao.Entrar(r);
            new PrincipalJanela().Show();
            Close();
        }
        catch (ErroApi ex) { Erro.Text = ex.Message; }
        finally { BotaoEntrar.IsEnabled = true; SenhaCampo.Clear(); }
    }
}
