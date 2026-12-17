using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using CentralContabil.App.Infra;

namespace CentralContabil.App;

public partial class Aplicativo : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Datas, números e calendários sempre no padrão brasileiro (dd/MM/aaaa, vírgula decimal),
        // mesmo que o Windows do PC esteja em inglês.
        var br = new CultureInfo("pt-BR");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = br;
        Thread.CurrentThread.CurrentCulture = Thread.CurrentThread.CurrentUICulture = br;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(br.IetfLanguageTag)));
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
