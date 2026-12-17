using System.Text;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Infra;
using CentralContabil.Servidor.Servicos;

namespace CentralContabil.Testes;

/// <summary>Importação de empresas por planilha (mesmo banco de teste e mesma ordem dos outros testes de fluxo).</summary>
public partial class AcessoEFluxosTestes
{
    private static string CnpjValido(string base12) => base12 + Cnpj.CalcularDigitos(base12);
    private static readonly string CnpjUm = CnpjValido("318452760001");
    private static readonly string CnpjDois = CnpjValido("058124630001"); // começa com zero

    private static string Csv(params string[] linhas) => string.Join("\r\n", linhas);
    private static PedidoPreviaImportacao Pedido(string nome, byte[] bytes) => new(nome, Convert.ToBase64String(bytes));

    private static byte[] CsvDoExcelEmPortugues()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var texto = Csv(
            "Razão social;CNPJ;Regime;Desde;Código no Domínio;Responsável",
            $"Armazém Importado Um LTDA (FICTÍCIA);{Cnpj.Formatar(CnpjUm)};Simples Nacional;01/01/2021;501;Bruno",
            "Loja Com CNPJ Errado;11.111.111/1111-11;Lucro Presumido;01/02/2022;;",
            $"Repetida na Planilha;{CnpjUm};MEI;01/01/2023;;",
            "Padaria Já Cadastrada;11.222.333/0001-81;Simples Nacional;01/01/2020;;",
            $"Regime Estranho;{CnpjValido("402938170001")};Lucro Arbitrado;01/01/2020;;",
            $"Responsável Inexistente;{CnpjValido("402938170002")};Lucro Real;01/01/2020;;Zé Ninguém",
            $"Data Errada;{CnpjValido("402938170003")};Lucro Real;31/02/2021;;",
            "",
            $"Comercial Importada Dois ME (FICTÍCIA);{CnpjDois.TrimStart('0')};presumido;2022-05-10;;");
        return Encoding.GetEncoding(1252).GetBytes(texto); // o "CSV separado por ;" do Excel em português não é UTF-8
    }

    private async Task<long> ContarEmpresas()
    {
        await using var c = await b.Bd.AbrirAsync();
        return await c.EscalarAsync<long>("SELECT count(*) FROM empresas");
    }

    [FatoComBanco] public async Task G01_PreviaApontaOsErrosENaoGravaNada()
    {
        var antes = await ContarEmpresas();
        var p = await b.Importacao.PreviaAsync(b.Admin, Pedido("empresas.csv", CsvDoExcelEmPortugues()));
        Assert.Equal(await ContarEmpresas(), antes);
        Assert.Equal(new[] { 2, 3, 4, 5, 6, 7, 8, 10 }, p.Linhas.Select(l => l.Linha).ToArray()); // a linha 9 vazia é ignorada

        LinhaImportacao L(int n) => p.Linhas.Single(l => l.Linha == n);
        Assert.True(L(2).Pronta);
        Assert.Equal("Armazém Importado Um LTDA (FICTÍCIA)", L(2).RazaoSocial); // acentos lidos certo do Windows-1252
        Assert.Equal("simples_nacional", L(2).RegimeCodigo);
        Assert.Equal("2021-01-01", L(2).DesdeData);
        Assert.Equal(b.Bruno.Id, L(2).ResponsavelId);
        Assert.Contains("CNPJ inválido", Assert.Single(L(3).Erros));
        Assert.Contains("repetido na planilha (já está na linha 2)", Assert.Single(L(4).Erros));
        Assert.Contains("já cadastrada na Central: Padaria da Ana LTDA", Assert.Single(L(5).Erros));
        Assert.Contains("Regime desconhecido: \"Lucro Arbitrado\"", Assert.Single(L(6).Erros));
        Assert.Contains("Responsável não encontrado", Assert.Single(L(7).Erros));
        Assert.Contains("Data inválida", Assert.Single(L(8).Erros));
        Assert.True(L(10).Pronta);
        Assert.Equal("lucro_presumido", L(10).RegimeCodigo);
        Assert.Contains("Sem responsável", Assert.Single(L(10).Avisos));
        Assert.Equal(2, p.Linhas.Count(l => l.Pronta));
    }

    [FatoComBanco] public async Task G02_LePlanilhasXlsxDeVerdade()
    {
        string Arq(string n) => Path.Combine(AppContext.BaseDirectory, "Planilhas", n);

        // Gerada por outro programa: aba "Empresas" em segundo lugar, CNPJ como número, data como data.
        var p1 = await b.Importacao.PreviaAsync(b.Admin, Pedido("empresas-openpyxl.xlsx", await File.ReadAllBytesAsync(Arq("empresas-openpyxl.xlsx"))));
        var a = p1.Linhas[0];
        Assert.True(a.Pronta, string.Join(" ", a.Erros));
        Assert.Equal("04572317000153", ImportacaoEmpresasServico.CnpjDe(a.Cnpj));
        Assert.Equal("2019-03-01", a.DesdeData);
        Assert.Equal("778", a.CodigoDominio);
        Assert.Equal(b.Bruno.Id, a.ResponsavelId); // pelo e-mail
        Assert.Equal("lucro_real", p1.Linhas[1].RegimeCodigo);
        Assert.Equal("2023-07-15", p1.Linhas[1].DesdeData);

        // No formato do Excel: textos em sharedStrings, texto com formatação, linha vazia, data como número.
        var p2 = await b.Importacao.PreviaAsync(b.Admin, Pedido("x.xlsx", await File.ReadAllBytesAsync(Arq("empresas-strings-compartilhadas.xlsx"))));
        var e = Assert.Single(p2.Linhas);
        Assert.Equal(3, e.Linha);
        Assert.Equal("Mercado Compartilhado LTDA (FICTÍCIA)", e.RazaoSocial);
        Assert.Equal("03698741000186", ImportacaoEmpresasServico.CnpjDe(e.Cnpj));
        Assert.Equal("lucro_presumido", e.RegimeCodigo);
        Assert.Equal("2019-03-01", e.DesdeData);
        Assert.True(e.Pronta, string.Join(" ", e.Erros));

        // Arquivos que não são planilha aceita.
        var xls = await Assert.ThrowsAsync<ErroValidacao>(() => b.Importacao.PreviaAsync(b.Admin, Pedido("velho.xls", [1, 2, 3])));
        Assert.Contains(".xlsx", xls.Message);
        await Assert.ThrowsAsync<ErroValidacao>(() => b.Importacao.PreviaAsync(b.Admin, Pedido("falsa.xlsx", Encoding.UTF8.GetBytes("não sou zip"))));
        var semTitulos = await Assert.ThrowsAsync<ErroValidacao>(() => b.Importacao.PreviaAsync(b.Admin, Pedido("a.csv", Encoding.UTF8.GetBytes("a;b\n1;2"))));
        Assert.Contains("Faltando: Razão social, CNPJ, Regime, Desde", semTitulos.Message);
    }

    [FatoComBanco] public async Task G03_PlanilhaModeloVoltaComOsMesmosTitulos()
    {
        var modelo = ImportacaoEmpresasServico.Modelo();
        var linhas = Planilhas.Ler("modelo.xlsx", modelo, ImportacaoEmpresasServico.AbaEmpresas);
        Assert.Equal(ImportacaoEmpresasServico.Cabecalhos, Assert.Single(linhas).Celulas);
        var vazio = await Assert.ThrowsAsync<ErroValidacao>(() => b.Importacao.PreviaAsync(b.Admin, Pedido("modelo.xlsx", modelo)));
        Assert.Contains("nenhuma empresa", vazio.Message);

        // O que o próprio escritor grava (texto, número, data) é lido igual.
        var xlsx = Planilhas.EscreverXlsx([new AbaXlsx("Empresas",
        [
            [.. ImportacaoEmpresasServico.Cabecalhos],
            ["Teste Escrita & Leitura <LTDA>", 1222333000181L, "Lucro Real", new DateOnly(2024, 2, 29), "0099", null],
        ])]);
        var lida = Planilhas.Ler("t.xlsx", xlsx)[1].Celulas;
        Assert.Equal("Teste Escrita & Leitura <LTDA>", lida[0]);
        Assert.Equal("01222333000181", ImportacaoEmpresasServico.CnpjDe(lida[1]));
        Assert.Equal("2024-02-29", ImportacaoEmpresasServico.DataDe(lida[3]));
        Assert.Equal("0099", lida[4]);
    }

    [FatoComBanco] public async Task G04_ConfirmarGravaSoAsMarcadasComRegimeCarteiraERegistro()
    {
        var p = await b.Importacao.PreviaAsync(b.Admin, Pedido("empresas.csv", CsvDoExcelEmPortugues()));
        var marcada = p.Linhas.Single(l => l.Linha == 2);
        var naoMarcada = p.Linhas.Single(l => l.Linha == 10);

        await Assert.ThrowsAsync<ErroAcesso>(() => b.Importacao.PreviaAsync(b.Bruno, Pedido("empresas.csv", CsvDoExcelEmPortugues())));
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Importacao.ConfirmarAsync(b.Bruno, new PedidoConfirmarImportacao("empresas.csv", [marcada])));

        var antes = await ContarEmpresas();
        var r = await b.Importacao.ConfirmarAsync(b.Admin, new PedidoConfirmarImportacao("empresas.csv", [marcada]));
        Assert.Equal(1, r.Importadas);
        Assert.Equal(antes + 1, await ContarEmpresas());

        var criada = (await b.Empresas.ListarAsync(b.Admin, CnpjUm, null, null, null)).Single();
        var d = await b.Empresas.ObterAsync(b.Admin, criada.Id);
        Assert.Equal("Armazém Importado Um LTDA (FICTÍCIA)", d.Dados.RazaoSocial);
        Assert.Equal("501", d.Dados.CodigoDominio);
        Assert.Equal("ativa", d.Dados.Situacao);
        var regime = Assert.Single(d.Regimes);
        Assert.Equal(("simples_nacional", "2021-01-01", (string?)null), (regime.Regime, regime.Inicio, regime.Fim));
        var acesso = Assert.Single(d.Acessos);
        Assert.Equal((b.Bruno.Id, "carteira"), (acesso.UsuarioId, acesso.Tipo));
        Assert.Contains(await b.Empresas.ListarAsync(b.Bruno, null, null, null, null), e => e.Id == criada.Id); // entrou na carteira dele
        var atividade = Assert.Single(await b.Empresas.LinhaDoTempoAsync(b.Admin, criada.Id), a => a.Acao == "empresa.importada");
        Assert.Contains("empresas.csv (linha 2)", atividade.Descricao);

        // A linha não marcada não foi gravada.
        Assert.Empty(await b.Empresas.ListarAsync(b.Admin, CnpjDois, null, null, null));
    }

    [FatoComBanco] public async Task G05_ConfirmarNaoGravaNadaSeUmaLinhaFicouComErro()
    {
        var p = await b.Importacao.PreviaAsync(b.Admin, Pedido("empresas.csv", CsvDoExcelEmPortugues()));
        // A linha 2 agora já existe (G04); a linha 10 continua boa. Nenhuma das duas pode ser gravada.
        var linha2 = p.Linhas.Single(l => l.Linha == 2) with { Erros = [] }; // o aplicativo não decide: o servidor valida de novo
        var linha10 = p.Linhas.Single(l => l.Linha == 10);
        var antes = await ContarEmpresas();
        var r = await b.Importacao.ConfirmarAsync(b.Admin, new PedidoConfirmarImportacao("empresas.csv", [linha2, linha10]));
        Assert.Equal(0, r.Importadas);
        Assert.Contains("já cadastrada", Assert.Single(r.Recusadas).Erros.Single());
        Assert.Equal(antes, await ContarEmpresas());
        await Assert.ThrowsAsync<ErroValidacao>(() => b.Importacao.ConfirmarAsync(b.Admin, new PedidoConfirmarImportacao("empresas.csv", [])));
    }

    [Fact] public void RegimesEDatasDaPlanilhaSaoEntendidos()
    {
        Assert.Equal("simples_nacional", ImportacaoEmpresasServico.RegimeDe("SIMPLES NACIONAL"));
        Assert.Equal("simples_hibrido", ImportacaoEmpresasServico.RegimeDe("Simples Híbrido"));
        Assert.Equal("mei", ImportacaoEmpresasServico.RegimeDe("mei"));
        Assert.Equal("lucro_real", ImportacaoEmpresasServico.RegimeDe("lucro_real"));
        Assert.Null(ImportacaoEmpresasServico.RegimeDe("Lucro Arbitrado"));
        Assert.Equal("2026-12-01", ImportacaoEmpresasServico.DataDe("01/12/2026"));
        Assert.Equal("2026-12-01", ImportacaoEmpresasServico.DataDe("1/12/2026"));
        Assert.Equal("2019-03-01", ImportacaoEmpresasServico.DataDe("43525"));
        Assert.Null(ImportacaoEmpresasServico.DataDe("31/02/2021"));
        Assert.Null(ImportacaoEmpresasServico.DataDe("ontem"));
        Assert.Equal("04572317000153", ImportacaoEmpresasServico.CnpjDe("4572317000153"));
        Assert.Equal("04572317000153", ImportacaoEmpresasServico.CnpjDe("4.572317000153E+12"));
        Assert.Equal("12ABC34501DE35", ImportacaoEmpresasServico.CnpjDe("12.ABC.345/01DE-35"));
    }
}
