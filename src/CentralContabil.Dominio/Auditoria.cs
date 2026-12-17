using System.Text.Json;
using System.Text.RegularExpressions;

namespace CentralContabil.Dominio;

/// <summary>Ajuda o registro de atividades: nunca guarda segredos e guarda só o que mudou.</summary>
public static partial class Auditoria
{
    [GeneratedRegex("senha|hash|token|segredo|secret|password", RegexOptions.IgnoreCase)]
    private static partial Regex CamposSecretos();

    public static Dictionary<string, object?>? Limpar(IDictionary<string, object?>? obj)
    {
        if (obj is null) return null;
        var saida = new Dictionary<string, object?>();
        foreach (var (k, v) in obj)
        {
            if (CamposSecretos().IsMatch(k) || k is "criadoEm" or "atualizadoEm") continue;
            saida[k] = v is DateTime d ? d.ToString("O") : v;
        }
        return saida;
    }

    public static (Dictionary<string, object?> Antes, Dictionary<string, object?> Depois, bool Mudou) Diferenca(
        IDictionary<string, object?> antes, IDictionary<string, object?> depois)
    {
        var a = Limpar(antes)!;
        var d = Limpar(depois)!;
        var ra = new Dictionary<string, object?>();
        var rd = new Dictionary<string, object?>();
        foreach (var k in a.Keys.Union(d.Keys))
        {
            a.TryGetValue(k, out var va);
            d.TryGetValue(k, out var vd);
            if (JsonSerializer.Serialize(va) != JsonSerializer.Serialize(vd)) { ra[k] = va; rd[k] = vd; }
        }
        return (ra, rd, rd.Count > 0);
    }
}
