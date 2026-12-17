using System.Text;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Antivirus;
using CentralContabil.Servidor.Infra;
using CentralContabil.Servidor.Servicos;

namespace CentralContabil.Testes;

/// <summary>
/// Testes com banco real (banco de TESTE, recriado a cada execução).
/// Provam que um colaborador NÃO vê empresa, documento, obrigação nem atividade fora da carteira dele.
/// Rodam em ordem (um de cada vez), pois compartilham o mesmo banco.
/// </summary>
[TestCaseOrderer("CentralContabil.Testes.OrdemAlfabetica", "CentralContabil.Testes")]
public partial class AcessoEFluxosTestes(BancoDeTeste b) : IClassFixture<BancoDeTeste>
{
    private static byte[] T(string s) => Encoding.UTF8.GetBytes(s);
    private static DadosEnvio Envio(Guid? empresa, string tipo = "outro", string? comp = null) => new(empresa, tipo, comp, "email", null, null);

    [FatoComBanco] public async Task A01_AdminVeTodasAsEmpresas()
    {
        var ids = (await b.Empresas.ListarAsync(b.Admin, null, null, null, null)).Select(e => e.Id).ToHashSet();
        Assert.Contains(b.EmpresaAna, ids);
        Assert.Contains(b.EmpresaBruno, ids);
    }

    [FatoComBanco] public async Task A02_ColaboradorVeSoACarteiraDele()
    {
        Assert.Equal(new[] { b.EmpresaAna }, (await b.Empresas.ListarAsync(b.Ana, null, null, null, null)).Select(e => e.Id).ToList());
        Assert.Empty(await b.Empresas.ListarAsync(b.Ana, "Oficina", null, null, null));
        Assert.Empty(await b.Empresas.ListarAsync(b.Ana, "12ABC", null, null, null));
        await Assert.ThrowsAsync<NaoEncontrado>(() => b.Empresas.ObterAsync(b.Ana, b.EmpresaBruno));
        Assert.Equal("Padaria da Ana LTDA", (await b.Empresas.ObterAsync(b.Ana, b.EmpresaAna)).Dados.RazaoSocial);
        Assert.Equal(new[] { b.EmpresaAna }, (await b.Empresas.OpcoesAsync(b.Ana)).Select(e => e.Id).ToList());
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Empresas.LinhaDoTempoAsync(b.Ana, b.EmpresaBruno));
    }

    [FatoComBanco] public async Task A03_ColaboradorNaoMexeEmEmpresaDeOutro()
    {
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Documentos.EnviarAsync(b.Ana, "x.txt", T("oi"), Envio(b.EmpresaBruno)));
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Empresas.AdicionarContatoAsync(b.Ana, b.EmpresaBruno, new PedidoNovoContato("Fulano", null, null, null)));
    }

    [FatoComBanco] public async Task A04_ColaboradorNaoFazAcoesDeAdmin()
    {
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Empresas.CriarAsync(b.Ana, new PedidoNovaEmpresa(new EmpresaDados("X", null, "11444777000161", null, "ativa", null), "mei", "2026-01-01")));
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Empresas.AtribuirAsync(b.Ana, new PedidoAtribuir([b.EmpresaBruno], b.Ana.Id, "carteira", "geral")));
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Obrigacoes.GerarAsync(b.Ana, "2026-11"));
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Usuarios.ListarAsync(b.Ana));
    }

    [FatoComBanco] public async Task B01_DocumentoLimpoVaiParaODefinitivoESoQuemTemAcessoBaixa()
    {
        var r = await b.Documentos.EnviarAsync(b.Bruno, "extrato.csv", T("data;valor\n01/11/2026;100,00\n"), Envio(b.EmpresaBruno, "extrato_bancario", "2026-11"));
        Assert.Equal("limpo", r.Verificacao);
        var d = await b.Documentos.ObterAsync(b.Bruno, r.DocumentoId);
        Assert.Equal("vinculado", d.Status);
        Assert.Equal("definitivo", d.Local);

        await Assert.ThrowsAsync<NaoEncontrado>(() => b.Documentos.ObterAsync(b.Ana, r.DocumentoId));
        await Assert.ThrowsAsync<NaoEncontrado>(() => b.Documentos.ArquivoAsync(b.Ana, r.DocumentoId));
        Assert.DoesNotContain(await b.Documentos.ListarAsync(b.Ana), x => x.Id == r.DocumentoId);
        await Assert.ThrowsAsync<NaoEncontrado>(() => b.Documentos.MudarStatusAsync(b.Ana, r.DocumentoId, new PedidoStatus("aguardando_conferencia", null)));
        Assert.Contains("100,00", Encoding.UTF8.GetString((await b.Documentos.ArquivoAsync(b.Bruno, r.DocumentoId)).Conteudo));
        Assert.NotEmpty((await b.Documentos.ArquivoAsync(b.Admin, r.DocumentoId)).Conteudo);
    }

    [FatoComBanco] public async Task B02_AmeacaFicaEmQuarentenaENaoPodeSerBaixada()
    {
        var r = await b.Documentos.EnviarAsync(b.Ana, "ameaca.txt", T("conteudo " + Ameaca.Falsa), Envio(b.EmpresaAna));
        Assert.Equal("infectado", r.Verificacao);
        var d = await b.Documentos.ObterAsync(b.Ana, r.DocumentoId);
        Assert.Equal("quarentena", d.Local);
        Assert.Equal("com_problema", d.Status);
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Documentos.ArquivoAsync(b.Ana, r.DocumentoId));
        await Assert.ThrowsAsync<ErroValidacao>(() => b.Documentos.MudarStatusAsync(b.Ana, r.DocumentoId, new PedidoStatus("pendente_resolucao", null)));
    }

    [FatoComBanco] public async Task B03_AntivirusIndisponivelMantemEmQuarentena()
    {
        b.AntivirusAtual = new TesteEicarAntivirus(simularIndisponivel: true);
        var r = await b.Documentos.EnviarAsync(b.Ana, "nota.xml", T("<?xml version='1.0'?><nfe/>"), Envio(b.EmpresaAna, "nota_fiscal"));
        b.AntivirusAtual = new TesteEicarAntivirus(assinatura: Ameaca.Falsa);
        Assert.Equal("indisponivel", r.Verificacao);
        var d = await b.Documentos.ObterAsync(b.Ana, r.DocumentoId);
        Assert.Equal("quarentena", d.Local);
        Assert.Equal("pendente_resolucao", d.Status);
        // O antivírus volta; o admin manda verificar de novo e o arquivo é liberado.
        await b.Documentos.VerificarNovamenteAsync(b.Admin, r.DocumentoId);
        d = await b.Documentos.ObterAsync(b.Ana, r.DocumentoId);
        Assert.Equal("definitivo", d.Local);
        Assert.Equal("vinculado", d.Status);
    }

    [FatoComBanco] public async Task B04_ExtensaoFalsaERecusada()
    {
        byte[] exe = [(byte)'M', (byte)'Z', .. new byte[100]];
        var r = await b.Documentos.EnviarAsync(b.Ana, "nota.pdf", exe, Envio(b.EmpresaAna, "nota_fiscal"));
        Assert.Equal("rejeitado", r.Verificacao);
        Assert.Equal("quarentena", (await b.Documentos.ObterAsync(b.Ana, r.DocumentoId)).Local);
    }

    [FatoComBanco] public async Task B05_DuplicataAvisadaSemRevelarAQuemNaoTemAcesso()
    {
        var conteudo = T("data;valor\nduplicata;1\n");
        var original = await b.Documentos.EnviarAsync(b.Bruno, "original.csv", conteudo, Envio(b.EmpresaBruno));
        var r = await b.Documentos.EnviarAsync(b.Ana, "copia.csv", conteudo, Envio(b.EmpresaAna));
        Assert.Null(r.DuplicadoId);
        Assert.Contains("não acessa", r.DuplicadoDescricao);
        var r2 = await b.Documentos.EnviarAsync(b.Bruno, "de-novo.csv", conteudo, Envio(b.EmpresaBruno));
        Assert.Equal(original.DocumentoId, r2.DuplicadoId);
    }

    [FatoComBanco] public async Task B06_TriagemSoParaQuemEnviouEParaAdmin()
    {
        var r = await b.Documentos.EnviarAsync(b.Ana, "sem-dono.txt", T("documento sem empresa"), Envio(null));
        Assert.Equal("aguardando_identificacao", (await b.Documentos.ObterAsync(b.Ana, r.DocumentoId)).Status);
        await Assert.ThrowsAsync<NaoEncontrado>(() => b.Documentos.ObterAsync(b.Bruno, r.DocumentoId));
        Assert.Contains(await b.Documentos.ListarAsync(b.Admin, semEmpresa: true), x => x.Id == r.DocumentoId);
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Documentos.TriarAsync(b.Ana, r.DocumentoId, new PedidoTriagem(b.EmpresaBruno, null, null)));
        await b.Documentos.TriarAsync(b.Ana, r.DocumentoId, new PedidoTriagem(b.EmpresaAna, null, "2026-11"));
        var d = await b.Documentos.ObterAsync(b.Ana, r.DocumentoId);
        Assert.Equal(b.EmpresaAna, d.EmpresaId);
        Assert.Equal("vinculado", d.Status);
        var acoes = (await b.Documentos.LinhaDoTempoAsync(b.Ana, r.DocumentoId)).Select(a => a.Acao).ToList();
        Assert.Contains("documento.recebido", acoes);
        Assert.Contains("documento.verificacao", acoes);
        Assert.Contains("documento.triado", acoes);
    }

    [FatoComBanco] public async Task C01_ObrigacoesRespeitamORegimeNaCompetenciaEOAcesso()
    {
        DadosRegra R(string nome, List<string> regimes, int dia, string ini, string? fim, string ajuste = "postergar") =>
            new(nome, "fiscal", regimes, dia, 1, ajuste, ini, fim, true, null);
        await b.Obrigacoes.SalvarRegraAsync(b.Admin, null, R("DAS", ["simples_nacional"], 20, "2020-01", null));
        await b.Obrigacoes.SalvarRegraAsync(b.Admin, null, R("Regra antiga", ["simples_nacional"], 10, "2020-01", "2025-12"));
        await b.Obrigacoes.SalvarRegraAsync(b.Admin, null, R("DCTFWeb", ["lucro_presumido", "lucro_real"], 15, "2020-01", null, "antecipar"));
        // A empresa da Ana passa para Lucro Presumido em 01/12/2026.
        await b.Empresas.MudarRegimeAsync(b.Admin, b.EmpresaAna, new PedidoMudarRegime("lucro_presumido", "2026-12-01"));

        Assert.Equal(2, (await b.Obrigacoes.GerarAsync(b.Admin, "2026-11")).Criadas); // Ana: DAS; Bruno: DCTFWeb
        Assert.Equal(0, (await b.Obrigacoes.GerarAsync(b.Admin, "2026-11")).Criadas); // não duplica
        Assert.Equal(2, (await b.Obrigacoes.GerarAsync(b.Admin, "2026-12")).Criadas); // as duas em Presumido: DCTFWeb

        var daAna = await b.Obrigacoes.ListarAsync(b.Ana, situacao: "todas");
        Assert.All(daAna, o => Assert.Equal(b.EmpresaAna, o.EmpresaId));
        Assert.Equal(new[] { "DAS/2026-11", "DCTFWeb/2026-12" }, daAna.Select(o => $"{o.Nome}/{o.Competencia}").OrderBy(x => x));
        Assert.Equal("Ana", daAna.First(o => o.Nome == "DAS").Responsavel);

        var doBruno = await b.Obrigacoes.ListarAsync(b.Bruno, situacao: "todas");
        await Assert.ThrowsAsync<NaoEncontrado>(() => b.Obrigacoes.ConcluirAsync(b.Ana, doBruno[0].Id));
        await b.Obrigacoes.ConcluirAsync(b.Ana, daAna[0].Id);
        Assert.Equal("Ana", (await b.Obrigacoes.ListarAsync(b.Ana, situacao: "concluidas"))[0].ConcluidaPor);
    }

    [FatoComBanco] public async Task D01_ColaboradorNaoVeAtividadesNemPainelDeOutro()
    {
        var daAna = await b.Atividades.RecentesAsync(b.Ana, 1000);
        Assert.NotEmpty(daAna);
        await using var c = await b.Bd.AbrirAsync();
        var idsEmpresaBruno = await c.ListarAsync("SELECT id FROM atividades WHERE empresa_id = @e", r => r.GetInt64(0), new { e = b.EmpresaBruno });
        Assert.DoesNotContain(daAna, a => idsEmpresaBruno.Contains(a.Id));
        var painel = await b.Painel.ObterAsync(b.Ana);
        Assert.DoesNotContain(painel.Recentes, d => d.EmpresaId == b.EmpresaBruno);
        Assert.DoesNotContain(painel.ComPendencia, e => e.Id == b.EmpresaBruno);
    }

    [FatoComBanco] public async Task D02_AuditoriaEhSoInsercao()
    {
        await using var c = await b.Bd.AbrirAsync();
        await Assert.ThrowsAnyAsync<Npgsql.PostgresException>(() => c.ExecutarAsync("UPDATE atividades SET descricao = 'x'"));
        await Assert.ThrowsAnyAsync<Npgsql.PostgresException>(() => c.ExecutarAsync("DELETE FROM atividades"));
    }

    [FatoComBanco] public async Task E01_LoginEDesativacao()
    {
        var (token, u) = await b.Usuarios.EntrarAsync("ana@teste.local", "senha-de-teste-123", "teste");
        Assert.Equal(b.Ana.Id, u.Id);
        Assert.NotNull(await b.Usuarios.PorTokenAsync(token));
        await Assert.ThrowsAsync<ErroValidacao>(() => b.Usuarios.EntrarAsync("ana@teste.local", "errada-errada", "teste"));
        await b.Usuarios.AlterarAsync(b.Admin, b.Bruno.Id, new PedidoAlterarUsuario("colaborador", false));
        await Assert.ThrowsAsync<ErroValidacao>(() => b.Usuarios.EntrarAsync("bruno@teste.local", "senha-de-teste-123", "teste"));
        await b.Usuarios.AlterarAsync(b.Admin, b.Bruno.Id, new PedidoAlterarUsuario("colaborador", true));
    }

    // ------------------------------------------------------------ simulação CBS/IBS
    private static System.Text.Json.JsonElement Operacao(string data = "2027-03-15") => System.Text.Json.JsonDocument.Parse($$$"""
        {"versao":"3.0.0","data":"{{{data}}}","tpDoc":"55","CRT":"1",
         "aliquotasEfetivas":{"fatorR":false,"impedimentoSublimite":false,"anexoI":{"pCBSSN":"1.1612","pIBSSN":"0.0129"}},
         "itens":[{"numero":1,"cAtivSN":"01","cClassTrib":"000001","baseCalculo":"1000.00","valorImpostoSeletivo":"0.00"}]}
        """).RootElement;

    private static Guid _mercadinho;

    private async Task<Guid> MercadinhoDaAnaAsync()
    {
        if (_mercadinho != Guid.Empty) return _mercadinho;
        _mercadinho = await b.Empresas.CriarAsync(b.Admin, new PedidoNovaEmpresa(
            new EmpresaDados("Mercadinho da Ana ME (FICTÍCIA)", null, "45.723.174/0001-10", null, "ativa", null), "simples_nacional", "2020-01-01"));
        await b.Empresas.AtribuirAsync(b.Admin, new PedidoAtribuir([_mercadinho], b.Ana.Id, "carteira", "fiscal"));
        return _mercadinho;
    }

    [FatoComBanco] public async Task F01_SimulacaoRespeitaACarteira()
    {
        var mercadinho = await MercadinhoDaAnaAsync();
        b.Calculadora.Ligada = true;
        b.Calculadora.Resposta = new(200, CalculadoraDeTeste.RespostaCalculada, "1.0.2", "db-teste-1");

        // Só aparecem empresas do Simples que estão na carteira de quem pergunta.
        Assert.Contains(await b.Simulacoes.EmpresasAsync(b.Ana), e => e.Id == mercadinho);
        Assert.DoesNotContain(await b.Simulacoes.EmpresasAsync(b.Bruno), e => e.Id == mercadinho);

        var s = await b.Simulacoes.SimularAsync(b.Ana, mercadinho, Operacao());
        Assert.Equal("calculada", s.Resumo.Situacao);

        // O Bruno não simula, não lista e não abre simulação de empresa fora da carteira dele.
        var antes = b.Calculadora.Chamadas;
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Simulacoes.SimularAsync(b.Bruno, mercadinho, Operacao()));
        Assert.Equal(antes, b.Calculadora.Chamadas); // nem chegou na calculadora
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Simulacoes.ListarAsync(b.Bruno, mercadinho));
        await Assert.ThrowsAsync<NaoEncontrado>(() => b.Simulacoes.ObterAsync(b.Bruno, s.Resumo.Id));
        Assert.Equal(s.Resumo.Id, (await b.Simulacoes.ObterAsync(b.Admin, s.Resumo.Id)).Resumo.Id);
    }

    [FatoComBanco] public async Task F02_SoSimulaEmpresaNoSimplesNaData()
    {
        // A empresa do Bruno é Lucro Presumido: a simulação é recusada pela Central, sem chamar a calculadora.
        var antes = b.Calculadora.Chamadas;
        var e = await Assert.ThrowsAsync<ErroValidacao>(() => b.Simulacoes.SimularAsync(b.Admin, b.EmpresaBruno, Operacao()));
        Assert.Contains("Simples Nacional", e.Message);
        Assert.Equal(antes, b.Calculadora.Chamadas);
        await Assert.ThrowsAsync<ErroValidacao>(() => b.Simulacoes.SimularAsync(b.Admin, b.EmpresaBruno, Operacao("15/03/2027")));
    }

    [FatoComBanco] public async Task F03_CalculadoraDesligadaAvisaSemTravarONemSalvar()
    {
        var mercadinho = await MercadinhoDaAnaAsync();
        var antes = (await b.Simulacoes.ListarAsync(b.Ana, mercadinho)).Count;
        b.Calculadora.Ligada = false;
        try
        {
            var e = await Assert.ThrowsAsync<CalculadoraIndisponivel>(() => b.Simulacoes.SimularAsync(b.Ana, mercadinho, Operacao()));
            Assert.Contains("iniciar-calculadora.bat", e.Message);
            var estado = await b.Simulacoes.EstadoAsync();
            Assert.True(estado.Configurada);
            Assert.False(estado.Ligada);
            Assert.Equal(antes, (await b.Simulacoes.ListarAsync(b.Ana, mercadinho)).Count); // nada salvo
            Assert.NotEmpty(await b.Empresas.ListarAsync(b.Ana, null, null, null, null));     // o resto continua funcionando
        }
        finally { b.Calculadora.Ligada = true; }

        // Cliente HTTP de verdade apontando para uma porta fechada: aviso claro, sem travar.
        var real = new CalculadoraHttp("http://127.0.0.1:1/api");
        var inicio = DateTime.UtcNow;
        await Assert.ThrowsAsync<CalculadoraIndisponivel>(() => real.CalcularAsync("{}"));
        Assert.True(DateTime.UtcNow - inicio < TimeSpan.FromSeconds(10));
        var semUrl = new CalculadoraHttp(null);
        Assert.False(semUrl.Configurada);
        Assert.False((await new SimulacoesServico(b.Bd, semUrl, new Relogio("America/Cuiaba")).EstadoAsync()).Configurada);
    }

    [FatoComBanco] public async Task F04_HistoricoGuardaQuemQuandoDadosResultadoEVersao()
    {
        var mercadinho = await MercadinhoDaAnaAsync();
        b.Calculadora.Resposta = new(200, CalculadoraDeTeste.RespostaCalculada, "1.0.2", "db-teste-1");
        var feita = await b.Simulacoes.SimularAsync(b.Ana, mercadinho, Operacao());

        var item = (await b.Simulacoes.ListarAsync(b.Ana, mercadinho)).First(x => x.Id == feita.Resumo.Id);
        Assert.Equal("Ana", item.UsuarioNome);
        Assert.True(DateTime.UtcNow - item.CriadoEm.ToUniversalTime() < TimeSpan.FromMinutes(5));
        Assert.Equal("2027-03-15", item.DataFatoGerador);
        Assert.Equal(11.61m, item.TotalCbs);
        Assert.Equal(0.13m, item.TotalIbs);
        Assert.Equal("1.0.2", item.VersaoCalculadora);
        Assert.Equal("db-teste-1", item.VersaoBancoCalculadora);

        var d = await b.Simulacoes.ObterAsync(b.Ana, feita.Resumo.Id);
        Assert.Contains("\"cClassTrib\":\"000001\"", d.DadosEnviados.Replace(" ", ""));
        Assert.Contains(feita.Resumo.Id.ToString("N"), d.DadosEnviados);   // id da operação = id da simulação
        Assert.Contains("VSN-010", d.Resultado);
        var erro = Assert.Single(d.Erros);
        Assert.Equal("VSN-010", erro.Codigo);
        Assert.Equal("Descrição oficial de VSN-010", erro.Descricao);

        // Registro de atividades e linha do tempo da empresa.
        var tl = await b.Empresas.LinhaDoTempoAsync(b.Ana, mercadinho);
        Assert.Contains(tl, a => a.Acao == "simulacao.cbs_ibs" && a.Descricao.Contains("Só simulação"));

        // O histórico não pode ser alterado nem apagado.
        await using var c = await b.Bd.AbrirAsync();
        await Assert.ThrowsAnyAsync<Npgsql.PostgresException>(() => c.ExecutarAsync("UPDATE simulacoes_cbs_ibs SET total_cbs = 0"));
        await Assert.ThrowsAnyAsync<Npgsql.PostgresException>(() => c.ExecutarAsync("DELETE FROM simulacoes_cbs_ibs"));
    }

    [FatoComBanco] public async Task F05_RecusaDaCalculadoraTambemVaiParaOHistorico()
    {
        var mercadinho = await MercadinhoDaAnaAsync();
        b.Calculadora.Resposta = new(422, CalculadoraDeTeste.RespostaRecusada, null, null);
        try
        {
            var s = await b.Simulacoes.SimularAsync(b.Ana, mercadinho, Operacao());
            Assert.Equal("recusada", s.Resumo.Situacao);
            Assert.Equal(422, s.HttpStatus);
            Assert.Null(s.Resumo.TotalCbs);
            Assert.Equal("1.0.2", s.Resumo.VersaoCalculadora); // sem cabeçalho: pergunta a versão à calculadora
            Assert.Equal("VSN-039", Assert.Single(s.Erros).Codigo);
            Assert.Contains(await b.Simulacoes.ListarAsync(b.Ana, mercadinho), x => x.Id == s.Resumo.Id && x.Situacao == "recusada");
        }
        finally { b.Calculadora.Resposta = new(200, CalculadoraDeTeste.RespostaCalculada, "1.0.2", "db-teste-1"); }
    }

    private static string Real(string arquivo) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RespostasReais", arquivo));

    /// <summary>
    /// Respostas REAIS gravadas da calculadora 1.0.2 (ver RespostasReais/LEIA-ME.md): os valores vêm como
    /// texto ("14.51"), os cabeçalhos de versão só vêm no 200 e os erros ficam em errors[] (422) ou objetos[].erros.
    /// </summary>
    [FatoComBanco] public async Task F06_LeRespostasReaisDaCalculadora()
    {
        var mercadinho = await MercadinhoDaAnaAsync();
        try
        {
            // 200: calcula
            b.Calculadora.Resposta = new(200, Real("calcula.json"), "1.0.2", "V0074");
            var ok = await b.Simulacoes.SimularAsync(b.Ana, mercadinho, Operacao());
            Assert.Equal("calculada", ok.Resumo.Situacao);
            Assert.Equal(14.51m, ok.Resumo.TotalCbs);
            Assert.Equal(0.16m, ok.Resumo.TotalIbs);
            Assert.Equal("1.0.2", ok.Resumo.VersaoCalculadora);
            Assert.Equal("V0074", ok.Resumo.VersaoBancoCalculadora);
            Assert.Empty(ok.Erros);

            // 200 com itens inconsistentes: o erro do item é lido de objetos[].erros
            b.Calculadora.Resposta = new(200, Real("erros-por-item.json"), "1.0.2", "V0074");
            var parcial = await b.Simulacoes.SimularAsync(b.Ana, mercadinho, Operacao());
            Assert.Equal("calculada", parcial.Resumo.Situacao);
            Assert.Equal(11.61m, parcial.Resumo.TotalCbs);
            Assert.Equal("VSN-041", Assert.Single(parcial.Erros).Codigo);

            // 422: recusa, sem cabeçalhos de versão; o erro vem de errors[]
            b.Calculadora.Resposta = new(422, Real("recusa-422.json"), null, null);
            var recusa = await b.Simulacoes.SimularAsync(b.Ana, mercadinho, Operacao());
            Assert.Equal("recusada", recusa.Resumo.Situacao);
            Assert.Null(recusa.Resumo.TotalCbs);
            Assert.Equal("VSN-039", Assert.Single(recusa.Erros).Codigo);

            // Formato real de /erros e /versao
            using var erro = System.Text.Json.JsonDocument.Parse(Real("erro-VSN-039.json"));
            Assert.Equal("VSN-039", erro.RootElement.GetProperty("codigo").GetString());
            Assert.False(string.IsNullOrEmpty(erro.RootElement.GetProperty("descricao").GetString()));
            using var versao = System.Text.Json.JsonDocument.Parse(Real("versao.json"));
            Assert.Equal("1.0.2", versao.RootElement.GetProperty("versaoApp").GetString());
            Assert.Equal("V0074", versao.RootElement.GetProperty("versaoDb").GetString());
        }
        finally { b.Calculadora.Resposta = new(200, CalculadoraDeTeste.RespostaCalculada, "1.0.2", "db-teste-1"); }
    }

    [FatoComBanco] public async Task F99_PerderACarteiraTiraOAcessoAsSimulacoes()
    {
        // Devolve a carteira da Ana ao estado do início (o Z01 confere que ela fica sem nenhuma empresa).
        var mercadinho = await MercadinhoDaAnaAsync();
        var sim = (await b.Simulacoes.ListarAsync(b.Ana, mercadinho)).First();
        var emp = await b.Empresas.ObterAsync(b.Admin, mercadinho);
        await b.Empresas.RemoverAcessoAsync(b.Admin, emp.Acessos.First(a => a.UsuarioId == b.Ana.Id).Id);
        await Assert.ThrowsAsync<ErroAcesso>(() => b.Simulacoes.ListarAsync(b.Ana, mercadinho));
        await Assert.ThrowsAsync<NaoEncontrado>(() => b.Simulacoes.ObterAsync(b.Ana, sim.Id));
        Assert.DoesNotContain(await b.Simulacoes.EmpresasAsync(b.Ana), e => e.Id == mercadinho);
    }

    [FatoComBanco] public async Task Z01_PerderACarteiraTiraOAcessoNaHora()
    {
        var emp = await b.Empresas.ObterAsync(b.Admin, b.EmpresaAna);
        await b.Empresas.RemoverAcessoAsync(b.Admin, emp.Acessos.First(a => a.UsuarioId == b.Ana.Id).Id);
        Assert.Empty(await b.Empresas.ListarAsync(b.Ana, null, null, null, null));
        Assert.Empty(await b.Obrigacoes.ListarAsync(b.Ana, situacao: "todas"));
    }
}

/// <summary>Roda os testes da classe em ordem alfabética do nome (A01, B01, … Z01).</summary>
public sealed class OrdemAlfabetica : Xunit.Sdk.ITestCaseOrderer
{
    public IEnumerable<TTestCase> OrderTestCases<TTestCase>(IEnumerable<TTestCase> testCases) where TTestCase : Xunit.Abstractions.ITestCase =>
        testCases.OrderBy(t => t.TestMethod.Method.Name, StringComparer.Ordinal);
}
