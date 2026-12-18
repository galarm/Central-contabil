namespace CentralContabil.Dominio;

public sealed record RegraVencimento(int DiaVencimento, int MesesAposCompetencia, string AjusteDiaUtil);

/// <summary>Cálculo de vencimentos e validade das regras.</summary>
public static class Vencimento
{
    /// <summary>
    /// Vencimento de uma competência AAAA-MM → AAAA-MM-DD.
    /// Se cair em sábado, domingo ou feriado (datas AAAA-MM-DD em <paramref name="feriados"/>), antecipa ou posterga
    /// até o dia útil mais próximo, conforme a regra ("manter" não mexe).
    /// </summary>
    public static string Calcular(string competencia, RegraVencimento regra, IReadOnlySet<string>? feriados = null)
    {
        var inicio = new DateOnly(int.Parse(competencia[..4]), int.Parse(competencia[5..7]), 1)
            .AddMonths(regra.MesesAposCompetencia);
        var dia = Math.Min(regra.DiaVencimento, DateTime.DaysInMonth(inicio.Year, inicio.Month));
        var data = new DateOnly(inicio.Year, inicio.Month, dia);
        if (regra.AjusteDiaUtil != "manter")
        {
            var passo = regra.AjusteDiaUtil == "antecipar" ? -1 : 1;
            while (!DiaUtil(data, feriados)) data = data.AddDays(passo);
        }
        return data.ToString("yyyy-MM-dd");
    }

    /// <summary>Dia útil: não é sábado, domingo nem feriado cadastrado.</summary>
    public static bool DiaUtil(DateOnly d, IReadOnlySet<string>? feriados = null) =>
        d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !(feriados?.Contains(d.ToString("yyyy-MM-dd")) ?? false);

    public static bool CompetenciaValida(string? c) =>
        c is { Length: 7 } && c[4] == '-' && int.TryParse(c[..4], out var a) && a is > 1900 and < 3000 &&
        int.TryParse(c[5..], out var m) && m is >= 1 and <= 12;

    public static bool RegraValidaNaCompetencia(string vigenciaInicio, string? vigenciaFim, bool ativa, string competencia) =>
        ativa && string.CompareOrdinal(competencia, vigenciaInicio) >= 0 &&
        (vigenciaFim is null || string.CompareOrdinal(competencia, vigenciaFim) <= 0);

    /// <summary>"concluida", "atrasada", "vence_em_breve" ou "em_dia".</summary>
    public static string Situacao(string status, string vencimento, string hoje, int diasAlerta = 7)
    {
        if (status == "concluida") return "concluida";
        if (string.CompareOrdinal(vencimento, hoje) < 0) return "atrasada";
        var limite = DateOnly.ParseExact(hoje, "yyyy-MM-dd").AddDays(diasAlerta).ToString("yyyy-MM-dd");
        return string.CompareOrdinal(vencimento, limite) <= 0 ? "vence_em_breve" : "em_dia";
    }

    public static readonly IReadOnlyDictionary<string, string> RotulosSituacao = new Dictionary<string, string>
    {
        ["concluida"] = "Concluída", ["atrasada"] = "Atrasada", ["vence_em_breve"] = "Vence em breve", ["em_dia"] = "No prazo",
    };

    /// <summary>Área interna responsável por cada tipo de obrigação.</summary>
    public static string AreaDoTipo(string tipo) => tipo == "trabalhista" ? "pessoal" : tipo;

    public static string CompetenciaAnterior(string c)
    {
        var d = new DateOnly(int.Parse(c[..4]), int.Parse(c[5..7]), 1).AddMonths(-1);
        return d.ToString("yyyy-MM");
    }
}
