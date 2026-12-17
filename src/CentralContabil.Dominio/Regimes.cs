namespace CentralContabil.Dominio;

/// <param name="Inicio">AAAA-MM-DD</param>
/// <param name="Fim">AAAA-MM-DD ou null (em vigor)</param>
public sealed record PeriodoRegime(string Regime, string Inicio, string? Fim);

/// <summary>Regras do histórico de regime tributário.</summary>
public static class Regimes
{
    public static bool Existe(string? r) => r is not null && Rotulos.Regimes.ContainsKey(r);

    public static string? NaData(IEnumerable<PeriodoRegime> historico, string data) =>
        historico.FirstOrDefault(h => string.CompareOrdinal(h.Inicio, data) <= 0 &&
                                      (h.Fim is null || string.CompareOrdinal(h.Fim, data) >= 0))?.Regime;

    public static string UltimoDiaCompetencia(string competencia)
    {
        var a = int.Parse(competencia[..4]);
        var m = int.Parse(competencia[5..7]);
        return new DateOnly(a, m, DateTime.DaysInMonth(a, m)).ToString("yyyy-MM-dd");
    }

    /// <summary>Regime da competência = o regime em vigor no ÚLTIMO dia do mês.</summary>
    public static string? NaCompetencia(IEnumerable<PeriodoRegime> historico, string competencia) =>
        NaData(historico, UltimoDiaCompetencia(competencia));

    /// <summary>Mensagem de erro, ou null se o novo período pode entrar sem sobrepor outro.</summary>
    public static string? ValidarNovoPeriodo(IEnumerable<PeriodoRegime> historico, PeriodoRegime novo)
    {
        if (novo.Fim is not null && string.CompareOrdinal(novo.Fim, novo.Inicio) < 0)
            return "A data de fim não pode ser anterior à de início.";
        var fimNovo = novo.Fim ?? "9999-12-31";
        foreach (var h in historico)
        {
            var fimH = h.Fim ?? "9999-12-31";
            if (string.CompareOrdinal(novo.Inicio, fimH) <= 0 && string.CompareOrdinal(h.Inicio, fimNovo) <= 0)
                return $"O período se sobrepõe ao regime {Rotulos.De(Rotulos.Regimes, h.Regime)} " +
                       $"({h.Inicio} até {h.Fim ?? "hoje"}). Encerre o período anterior primeiro.";
        }
        return null;
    }
}
