using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Infra;

namespace CentralContabil.Testes;

/// <summary>Feriados (mesmo banco de teste e mesma ordem dos outros testes de fluxo).</summary>
public partial class AcessoEFluxosTestes
{
    [FatoComBanco] public async Task H01_JaVemComOsFeriadosNacionaisDe2027()
    {
        var f = await b.Feriados.ListarAsync(2027);
        Assert.Equal(
            ["2027-01-01", "2027-03-26", "2027-04-21", "2027-05-01", "2027-09-07", "2027-10-12", "2027-11-02", "2027-11-15", "2027-11-20", "2027-12-25"],
            f.Where(x => x.Abrangencia == "nacional").Select(x => x.Data).ToArray());
        Assert.Contains(f, x => x.Data == "2027-11-20" && x.Nome == "Dia Nacional de Zumbi e da Consciência Negra");
        Assert.DoesNotContain(f, x => x.Nome.Contains("Carnaval")); // ponto facultativo não é feriado
    }

    [FatoComBanco] public async Task H02_SoAdministradorCadastraEOsDadosSaoConferidos()
    {
        var cuiaba = new FeriadoDados("2027-04-08", "Aniversário de Cuiabá (TESTE)", "municipal", "mt", "Cuiabá");
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Feriados.SalvarAsync(b.Bruno, null, cuiaba));
        await Assert.ThrowsAsync<ErroValidacao>(() => b.Feriados.SalvarAsync(b.Admin, null, cuiaba with { Municipio = "" }));
        await Assert.ThrowsAsync<ErroValidacao>(() => b.Feriados.SalvarAsync(b.Admin, null, cuiaba with { Uf = "Mato" }));
        await Assert.ThrowsAsync<ErroValidacao>(() => b.Feriados.SalvarAsync(b.Admin, null, cuiaba with { Data = "2027-02-30" }));
        await Assert.ThrowsAsync<ErroValidacao>(() => b.Feriados.SalvarAsync(b.Admin, null, cuiaba with { Abrangencia = "mundial" }));

        var r = await b.Feriados.SalvarAsync(b.Admin, null, cuiaba);
        var salvo = (await b.Feriados.ListarAsync(2027)).Single(x => x.Id == r.Id);
        Assert.Equal(("MT", "Cuiabá"), (salvo.Uf, salvo.Municipio)); // UF em maiúsculas
        var repetido = await Assert.ThrowsAsync<ErroValidacao>(() => b.Feriados.SalvarAsync(b.Admin, null, cuiaba with { Municipio = "CUIABÁ" }));
        Assert.Contains("já está cadastrado", repetido.Message);

        // Estadual não guarda município; nacional não guarda UF.
        var est = await b.Feriados.SalvarAsync(b.Admin, r.Id, cuiaba with { Abrangencia = "estadual", Nome = "Estadual (TESTE)" });
        var alterado = (await b.Feriados.ListarAsync(2027)).Single(x => x.Id == est.Id);
        Assert.Equal(("estadual", "MT", (string?)null), (alterado.Abrangencia, alterado.Uf, alterado.Municipio));

        var atividades = await b.Atividades.RecentesAsync(b.Admin, 20, null, "feriado");
        Assert.Contains(atividades, a => a.Acao == "feriado.criado");
        Assert.Contains(atividades, a => a.Acao == "feriado.alterado" && a.Antes!.Contains("Cuiabá"));

        await Assert.ThrowsAsync<ErroAcesso>(() => b.Feriados.ExcluirAsync(b.Bruno, r.Id!.Value));
        await b.Feriados.ExcluirAsync(b.Admin, r.Id!.Value);
        Assert.DoesNotContain(await b.Feriados.ListarAsync(2027), x => x.Id == r.Id);
        Assert.Contains(await b.Atividades.RecentesAsync(b.Admin, 20, null, "feriado"), a => a.Acao == "feriado.excluido");
    }

    [FatoComBanco] public async Task H03_VencimentosConsideramFeriadosERecalculamSoOsPendentes()
    {
        // Competência 10/2027: DCTFWeb (dia 15, antecipa) cairia em 15/11 (Proclamação, segunda) → sexta 12/11;
        // DAS (dia 20, posterga) cairia em 20/11 (Consciência Negra, sábado) → segunda 22/11.
        await b.Obrigacoes.GerarAsync(b.Admin, "2027-10");
        async Task<List<ObrigacaoDto>> Doze() => await b.Obrigacoes.ListarAsync(b.Admin, "2027-10", null, "todas");
        var lista = await Doze();
        Assert.NotEmpty(lista.Where(o => o.Nome == "DAS"));
        Assert.All(lista.Where(o => o.Nome == "DCTFWeb"), o => Assert.Equal("2027-11-12", o.Vencimento));
        Assert.All(lista.Where(o => o.Nome == "DAS"), o => Assert.Equal("2027-11-22", o.Vencimento));

        var concluida = lista.First(o => o.Nome == "DAS");
        await b.Obrigacoes.ConcluirAsync(b.Admin, concluida.Id);
        var pendentesDas = lista.Count(o => o.Nome == "DAS") - 1;

        // Feriado municipal novo na segunda 22/11: os DAS pendentes vão para terça 23; o concluído não muda.
        var r = await b.Feriados.SalvarAsync(b.Admin, null, new FeriadoDados("2027-11-22", "Feriado de teste (FICTÍCIO)", "municipal", "MT", "Cuiabá"));
        Assert.Equal(pendentesDas, r.VencimentosRecalculados);
        lista = await Doze();
        Assert.Equal("2027-11-22", lista.Single(o => o.Id == concluida.Id).Vencimento);
        Assert.All(lista.Where(o => o.Nome == "DAS" && o.Id != concluida.Id), o => Assert.Equal("2027-11-23", o.Vencimento));
        Assert.Contains(await b.Atividades.RecentesAsync(b.Admin, 50, null, "obrigacao"),
            a => a.Acao == "obrigacao.vencimento_recalculado" && a.Descricao.Contains("22/11/2027 → 23/11/2027"));

        // Excluir o feriado volta os pendentes para 22/11.
        var volta = await b.Feriados.ExcluirAsync(b.Admin, r.Id!.Value);
        Assert.Equal(pendentesDas, volta.VencimentosRecalculados);
        Assert.All((await Doze()).Where(o => o.Nome == "DAS"), o => Assert.Equal("2027-11-22", o.Vencimento));
    }
}
