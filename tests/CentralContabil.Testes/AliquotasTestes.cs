using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Infra;

namespace CentralContabil.Testes;

/// <summary>Alíquotas efetivas por empresa e competência (mesmo banco e mesma ordem dos outros testes de fluxo).</summary>
public partial class AcessoEFluxosTestes
{
    // "Armazém Importado Um" (G04): Simples Nacional desde 2021, na carteira do Bruno.
    private async Task<Guid> ArmazemDoBrunoAsync() => (await b.Empresas.ListarAsync(b.Admin, CnpjUm, null, null, null)).Single().Id;
    private async Task<Guid> OficinaDoBrunoAsync() => (await b.Empresas.ListarAsync(b.Admin, "Oficina do Bruno", null, null, null)).Single().Id;

    private static AliquotasEfetivasDados Dados(AliquotaAnexo anexo) => new(false, false, [anexo]);

    [FatoComBanco] public async Task I01_GuardaPorCompetenciaEPreencheComAMaisRecente()
    {
        var armazem = await ArmazemDoBrunoAsync();
        Assert.Null(await b.Aliquotas.ObterAsync(b.Bruno, armazem, "2027-03")); // nada guardado ainda

        var marco = await b.Aliquotas.SalvarAsync(b.Bruno, armazem, "2027-03", new AliquotasEfetivasDados(true, false,
        [
            new("anexoI", 1.1612m, 0.0129m, null, null),
            new("anexoIII", 2.5m, 0.75m, 2.1m, 0.4m),
            new("anexoII", null, null, null, null), // vazio: não é guardado
        ]));
        Assert.Equal(["anexoI", "anexoIII"], marco.Anexos.Select(a => a.Anexo).ToArray());
        Assert.Equal("Bruno", marco.AtualizadoPor.Split(' ')[0]);

        var mesmo = await b.Aliquotas.ObterAsync(b.Bruno, armazem, "2027-03");
        Assert.Equal("2027-03", mesmo!.Competencia);
        Assert.True(mesmo.FatorR);
        Assert.Equal(new AliquotaAnexo("anexoI", 1.1612m, 0.0129m, null, null), mesmo.Anexos[0]);
        Assert.Equal(new AliquotaAnexo("anexoIII", 2.5m, 0.75m, 2.1m, 0.4m), mesmo.Anexos[1]);

        // Abril sem alíquotas: vem a de março (o aplicativo avisa que é de outra competência). Fevereiro: nada.
        Assert.Equal("2027-03", (await b.Aliquotas.ObterAsync(b.Bruno, armazem, "2027-04"))!.Competencia);
        Assert.Null(await b.Aliquotas.ObterAsync(b.Bruno, armazem, "2027-02"));
    }

    [FatoComBanco] public async Task I02_SoQuemTemAEmpresaNaCarteiraConsultaEGuarda()
    {
        var armazem = await ArmazemDoBrunoAsync();
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Aliquotas.ObterAsync(b.Ana, armazem, "2027-03"));
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Aliquotas.SalvarAsync(b.Ana, armazem, "2027-03", Dados(new AliquotaAnexo("anexoI", 1m, 1m, null, null))));
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Aliquotas.ListarAsync(b.Ana, armazem));
        Assert.NotNull(await b.Aliquotas.ObterAsync(b.Admin, armazem, "2027-03")); // administrador vê todas
    }

    [FatoComBanco] public async Task I03_ConfereOsValores()
    {
        var armazem = await ArmazemDoBrunoAsync();
        async Task Erro(AliquotasEfetivasDados d, string trecho, string comp = "2027-05", Guid? empresa = null)
        {
            var e = await Assert.ThrowsAsync<ErroValidacao>(() => b.Aliquotas.SalvarAsync(b.Bruno, empresa ?? armazem, comp, d));
            Assert.Contains(trecho, e.Message);
        }
        await Erro(Dados(new AliquotaAnexo("anexoI", -1m, 1m, null, null)), "entre 0 e 100");
        await Erro(Dados(new AliquotaAnexo("anexoI", 100.5m, 1m, null, null)), "entre 0 e 100");
        await Erro(Dados(new AliquotaAnexo("anexoI", 1.12345m, 1m, null, null)), "4 casas");
        await Erro(Dados(new AliquotaAnexo("anexoVI", 1m, 1m, null, null)), "Anexo desconhecido");
        await Erro(Dados(new AliquotaAnexo("anexoI", 1m, 1m, 1m, null)), "só os anexos III, IV e V");
        await Erro(Dados(new AliquotaAnexo("anexoI", null, null, null, null)), "pelo menos um anexo");
        await Erro(Dados(new AliquotaAnexo("anexoI", 1m, 1m, null, null)), "Competência inválida", "2027-13");
        // A Oficina do Bruno é do Lucro Presumido: não tem alíquota efetiva do Simples.
        await Erro(Dados(new AliquotaAnexo("anexoI", 1m, 1m, null, null)), "não estava no Simples", "2027-05", await OficinaDoBrunoAsync());
        // O Armazém só entrou no Simples em 2021.
        await Erro(Dados(new AliquotaAnexo("anexoI", 1m, 1m, null, null)), "não estava no Simples", "2020-06");
    }

    [FatoComBanco] public async Task I04_GuardarDeNovoSubstituiERegistraAntesEDepois()
    {
        var armazem = await ArmazemDoBrunoAsync();
        var novo = await b.Aliquotas.SalvarAsync(b.Bruno, armazem, "2027-03", Dados(new AliquotaAnexo("anexoII", 1.5m, 0.02m, null, null)));
        Assert.Equal(["anexoII"], novo.Anexos.Select(a => a.Anexo).ToArray()); // o anexo I e o III de antes saíram
        Assert.False(novo.FatorR);
        Assert.Single(await b.Aliquotas.ListarAsync(b.Bruno, armazem)); // uma por competência

        var registro = (await b.Empresas.LinhaDoTempoAsync(b.Admin, armazem)).Where(a => a.Acao == "aliquotas.salvas").ToList();
        Assert.Equal(2, registro.Count);
        var alteracao = registro.First(a => a.Descricao.Contains("alteradas"));
        Assert.Contains("Anexo II CBS 1,5% IBS 0,02%", alteracao.Descricao);
        Assert.Contains("1.1612", alteracao.Antes);
        Assert.DoesNotContain("1.1612", alteracao.Depois);
    }
}
