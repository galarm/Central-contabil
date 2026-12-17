using System.Windows;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Infra;

/// <summary>Quem está logado neste aplicativo e a conexão com o servidor.</summary>
public static class Sessao
{
    public static Api Api { get; set; } = null!;
    public static UsuarioDto? Usuario { get; private set; }
    public static bool EhAdmin => Usuario?.EhAdmin == true;
    private static bool _avisando;

    public static void Entrar(RespostaLogin r)
    {
        Usuario = r.Usuario;
        Api.DefinirToken(r.Token);
    }

    public static async Task SairAsync()
    {
        try { await Api.Post("api/sessao/sair"); } catch (ErroApi) { }
        Limpar();
    }

    private static void Limpar()
    {
        Usuario = null;
        Api.DefinirToken(null);
        var login = new LoginJanela();
        login.Show();
        foreach (var w in Application.Current.Windows.OfType<Window>().Where(w => w != login).ToList()) w.Close();
    }

    public static void Expirou()
    {
        if (Usuario is null || _avisando) return;
        _avisando = true;
        MessageBox.Show("Sua sessão expirou ou foi encerrada. Entre de novo.", "Central Contábil", MessageBoxButton.OK, MessageBoxImage.Information);
        _avisando = false;
        Limpar();
    }
}
