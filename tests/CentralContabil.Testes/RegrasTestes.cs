using CentralContabil.Dominio;

namespace CentralContabil.Testes;

public class CnpjTestes
{
    [Fact] public void AceitaNumericoComESemMascara()
    {
        Assert.True(Cnpj.Valido("11.222.333/0001-81"));
        Assert.True(Cnpj.Valido("11222333000181"));
    }

    [Fact] public void RecusaDigitoErradoTamanhoErradoERepetidos()
    {
        Assert.False(Cnpj.Valido("11.222.333/0001-82"));
        Assert.False(Cnpj.Valido("1122233300018"));
        Assert.False(Cnpj.Valido("00000000000000"));
        Assert.False(Cnpj.Valido("11111111111111"));
    }

    [Fact] public void AceitaAlfanumericoExemploOficialDaReceita()
    {
        Assert.Equal("35", Cnpj.CalcularDigitos("12ABC34501DE"));
        Assert.True(Cnpj.Valido("12.ABC.345/01DE-35"));
        Assert.True(Cnpj.Valido("12.abc.345/01de-35"));
        Assert.False(Cnpj.Valido("12.ABC.345/01DE-36"));
        Assert.False(Cnpj.Valido("12ABC34501DE3A"));
    }

    [Fact] public void FormataELimpa()
    {
        Assert.Equal("11222333000181", Cnpj.Limpar("11.222.333/0001-81"));
        Assert.Equal("11.222.333/0001-81", Cnpj.Formatar("11222333000181"));
    }
}

public class RegimeTestes
{
    private static readonly PeriodoRegime[] Historico =
    [
        new("simples_nacional", "2020-01-01", "2025-12-31"),
        new("lucro_presumido", "2026-01-01", null),
    ];

    [Fact] public void RegimeVigenteNaCompetencia()
    {
        Assert.Equal("simples_nacional", Regimes.NaCompetencia(Historico, "2025-12"));
        Assert.Equal("lucro_presumido", Regimes.NaCompetencia(Historico, "2026-01"));
        Assert.Null(Regimes.NaCompetencia(Historico, "2019-12"));
    }

    [Fact] public void TrocaNoMeioDoMesValeORegimeDoUltimoDia()
    {
        PeriodoRegime[] h = [new("mei", "2024-01-01", "2026-03-14"), new("simples_nacional", "2026-03-15", null)];
        Assert.Equal("simples_nacional", Regimes.NaCompetencia(h, "2026-03"));
    }

    [Fact] public void NaoDeixaPeriodosSeSobreporem()
    {
        Assert.Contains("sobrepõe", Regimes.ValidarNovoPeriodo(Historico, new("lucro_real", "2026-06-01", null)));
        Assert.Null(Regimes.ValidarNovoPeriodo(Historico.Take(1), new("lucro_real", "2026-01-01", null)));
        Assert.Contains("anterior", Regimes.ValidarNovoPeriodo([], new("mei", "2026-02-01", "2026-01-01")));
    }
}

public class StatusDocumentoTestes
{
    [Fact] public void SemEmpresaNaoVaiParaVinculado()
    {
        Assert.Contains("Vincule", StatusDocumento.PodeMudar("aguardando_identificacao", false, "limpo", "vinculado"));
        Assert.DoesNotContain("vinculado", StatusDocumento.Proximos("aguardando_identificacao", false, "limpo"));
        Assert.Contains("com_problema", StatusDocumento.Proximos("aguardando_identificacao", false, "limpo"));
    }

    [Fact] public void ArquivoBloqueadoNaoAndaNoFluxo()
    {
        Assert.Empty(StatusDocumento.Proximos("com_problema", true, "infectado"));
        Assert.Contains("não foi liberado", StatusDocumento.PodeMudar("com_problema", true, "infectado", "vinculado"));
    }

    [Fact] public void SegueOFluxoERecusaSaltos()
    {
        Assert.Null(StatusDocumento.PodeMudar("vinculado", true, "limpo", "aguardando_conferencia"));
        Assert.Contains("Não é possível", StatusDocumento.PodeMudar("vinculado", true, "limpo", "processado"));
        Assert.Null(StatusDocumento.PodeMudar("aguardando_conferencia", true, "limpo", "processado"));
    }
}

public class VencimentoTestes
{
    private static readonly RegraVencimento Dia20 = new(20, 1, "postergar");

    [Fact] public void Dia20DoMesSeguinte() => Assert.Equal("2026-11-20", Vencimento.Calcular("2026-10", Dia20));
    [Fact] public void PostergaDomingoParaSegunda() => Assert.Equal("2026-09-21", Vencimento.Calcular("2026-08", Dia20));
    [Fact] public void Antecipa() => Assert.Equal("2026-09-18", Vencimento.Calcular("2026-08", Dia20 with { AjusteDiaUtil = "antecipar" }));

    private static readonly HashSet<string> Feriados2027 =
        ["2027-01-01", "2027-03-26", "2027-04-21", "2027-05-01", "2027-09-07", "2027-10-12", "2027-11-02", "2027-11-15", "2027-11-20", "2027-12-25"];

    [Fact] public void FeriadoNaoEDiaUtil()
    {
        var dia21 = new RegraVencimento(21, 1, "postergar");
        Assert.Equal("2027-04-21", Vencimento.Calcular("2027-03", dia21));                       // sem feriados: quarta-feira
        Assert.Equal("2027-04-22", Vencimento.Calcular("2027-03", dia21, Feriados2027));         // Tiradentes → quinta
        Assert.Equal("2027-04-20", Vencimento.Calcular("2027-03", dia21 with { AjusteDiaUtil = "antecipar" }, Feriados2027));
        Assert.Equal("2027-04-21", Vencimento.Calcular("2027-03", dia21 with { AjusteDiaUtil = "manter" }, Feriados2027));
    }

    [Fact] public void FeriadoEmendadoComFimDeSemana()
    {
        // Paixão de Cristo (sexta 26/03/2027) + sábado + domingo de Páscoa → segunda 29; antecipando → quinta 25.
        var dia26 = new RegraVencimento(26, 1, "postergar");
        Assert.Equal("2027-03-29", Vencimento.Calcular("2027-02", dia26, Feriados2027));
        Assert.Equal("2027-03-25", Vencimento.Calcular("2027-02", dia26 with { AjusteDiaUtil = "antecipar" }, Feriados2027));
        // Proclamação da República numa segunda (15/11/2027) → terça 16.
        Assert.Equal("2027-11-16", Vencimento.Calcular("2027-10", new RegraVencimento(15, 1, "postergar"), Feriados2027));
        Assert.False(Vencimento.DiaUtil(new DateOnly(2027, 11, 15), Feriados2027));
        Assert.True(Vencimento.DiaUtil(new DateOnly(2027, 11, 16), Feriados2027));
    }

    [Fact] public void ViraDeAnoEUsaUltimoDiaDoMesCurto()
    {
        Assert.Equal("2027-01-20", Vencimento.Calcular("2026-12", Dia20 with { AjusteDiaUtil = "manter" }));
        Assert.Equal("2027-02-28", Vencimento.Calcular("2027-01", new RegraVencimento(31, 1, "manter")));
    }

    [Fact] public void RespeitaAValidadeDaRegra()
    {
        Assert.False(Vencimento.RegraValidaNaCompetencia("2026-01", "2026-06", true, "2025-12"));
        Assert.True(Vencimento.RegraValidaNaCompetencia("2026-01", "2026-06", true, "2026-03"));
        Assert.False(Vencimento.RegraValidaNaCompetencia("2026-01", "2026-06", true, "2026-07"));
        Assert.False(Vencimento.RegraValidaNaCompetencia("2026-01", "2026-06", false, "2026-03"));
    }

    [Fact] public void ClassificaSituacao()
    {
        Assert.Equal("atrasada", Vencimento.Situacao("pendente", "2026-12-10", "2026-12-17"));
        Assert.Equal("vence_em_breve", Vencimento.Situacao("pendente", "2026-12-20", "2026-12-17"));
        Assert.Equal("em_dia", Vencimento.Situacao("pendente", "2027-01-20", "2026-12-17"));
        Assert.Equal("concluida", Vencimento.Situacao("concluida", "2026-12-10", "2026-12-17"));
    }
}

public class AuditoriaESenhaTestes
{
    [Fact] public void NuncaGuardaSenhasHashesOuTokens()
    {
        var limpo = Auditoria.Limpar(new Dictionary<string, object?> { ["nome"] = "Ana", ["senhaHash"] = "x", ["token"] = "y", ["senha"] = "z" })!;
        Assert.Equal(new[] { "nome" }, limpo.Keys);
    }

    [Fact] public void GuardaSoOQueMudou()
    {
        var (antes, depois, mudou) = Auditoria.Diferenca(
            new Dictionary<string, object?> { ["nome"] = "A", ["cnpj"] = "1" }, new Dictionary<string, object?> { ["nome"] = "B", ["cnpj"] = "1" });
        Assert.True(mudou);
        Assert.Equal("A", antes["nome"]);
        Assert.Equal("B", depois["nome"]);
        Assert.False(depois.ContainsKey("cnpj"));
    }

    [Fact] public void SenhaHashConfereERecusa()
    {
        var h = Senha.GerarHash("minha-senha-forte");
        Assert.True(Senha.Conferir("minha-senha-forte", h));
        Assert.False(Senha.Conferir("outra-senha-forte", h));
        Assert.NotEqual(h, Senha.GerarHash("minha-senha-forte")); // sal diferente a cada vez
        Assert.NotNull(Senha.Problema("curta"));
    }
}
