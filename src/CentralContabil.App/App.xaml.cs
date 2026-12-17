using System.Windows;
using CentralContabil.App.Infra;

namespace CentralContabil.App;

public partial class Aplicativo : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        TemaEscuro.Registrar();
        DispatcherUnhandledException += (_, ev) =>
        {
            MessageBox.Show(ev.Exception is ErroApi ? ev.Exception.Message : $"Erro inesperado: {ev.Exception.Message}",
                "Central Contábil", MessageBoxButton.OK, MessageBoxImage.Warning);
            ev.Handled = true;
        };
        var cfg = Configuracao.Carregar(out var erro);
        if (cfg is null)
        {
            MessageBox.Show(erro, "Central Contábil — configuração", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }
        Sessao.Api = new Api(cfg);
        Sessao.Api.SessaoExpirada += () => Dispatcher.InvokeAsync(Sessao.Expirou);
        new LoginJanela().Show();
    }
}
