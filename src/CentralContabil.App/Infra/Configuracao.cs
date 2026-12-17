using System.IO;
using System.Text.Json;

namespace CentralContabil.App.Infra;

/// <summary>
/// "servidor.json": endereço do servidor e a impressão digital do certificado dele.
/// Procurado ao lado do programa e em %APPDATA%\CentralContabil.
/// O servidor cria este arquivo em dados-servidor\aplicativo\servidor.json.
/// </summary>
public sealed record Configuracao(string Url, string ImpressaoCertificado)
{
    public static string PastaUsuario => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CentralContabil");

    public static IEnumerable<string> Locais()
    {
        yield return Path.Combine(AppContext.BaseDirectory, "servidor.json");
        yield return Path.Combine(PastaUsuario, "servidor.json");
    }

    public static Configuracao? Carregar(out string? erro)
    {
        erro = null;
        foreach (var caminho in Locais())
        {
            if (!File.Exists(caminho)) continue;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(caminho));
                var r = doc.RootElement;
                var url = r.GetProperty("url").GetString();
                var imp = r.GetProperty("impressaoCertificado").GetString();
                if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(imp)) { erro = $"Arquivo incompleto: {caminho}"; return null; }
                return new Configuracao(url.TrimEnd('/'), imp.Replace(":", "").ToUpperInvariant());
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or IOException)
            {
                erro = $"Não consegui ler {caminho}: {e.Message}";
                return null;
            }
        }
        erro = "Arquivo servidor.json não encontrado. Copie o arquivo dados-servidor\\aplicativo\\servidor.json do computador do servidor " +
               $"para a pasta do aplicativo ou para {PastaUsuario}.";
        return null;
    }
}
