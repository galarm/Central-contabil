using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Antivirus;
using CentralContabil.Servidor.Infra;
using CentralContabil.Servidor.Servicos;
using Npgsql;

namespace CentralContabil.Testes;

/// <summary>[Fact] que só roda se TEST_DATABASE_URL estiver no .env.</summary>
public sealed class FatoComBancoAttribute : FactAttribute
{
    public FatoComBancoAttribute()
    {
        if (BancoDeTeste.Conexao() is null) Skip = "TEST_DATABASE_URL não está no .env: teste com banco pulado.";
    }
}

/// <summary>
/// Prepara um banco de TESTE limpo (apaga tudo e aplica as migrações) e os serviços apontando para ele.
/// Por segurança só roda se o nome do banco tiver "test".
/// </summary>
public sealed class BancoDeTeste : IAsyncLifetime
{
    public static string? Conexao()
    {
        var env = Ambiente.AcharEnv(AppContext.BaseDirectory);
        if (env is null) return null;
        var v = Ambiente.LerArquivoEnv(env);
        return v.TryGetValue("TEST_DATABASE_URL", out var url) && url != "" && !url.Contains("TROQUE_PELA_SUA_SENHA")
            ? Ambiente.ConverterUrl(url) : null;
    }

    public NpgsqlDataSource Fonte = null!;
    public Bd Bd = null!;
    public EmpresasServico Empresas = null!;
    public DocumentosServico Documentos = null!;
    public ObrigacoesServico Obrigacoes = null!;
    public AtividadesServico Atividades = null!;
    public UsuariosServico Usuarios = null!;
    public PainelServico Painel = null!;
    public SimulacoesServico Simulacoes = null!;
    public ImportacaoEmpresasServico Importacao = null!;
    public FeriadosServico Feriados = null!;
    public AliquotasServico Aliquotas = null!;
    public CalculadoraDeTeste Calculadora = new();
    public IAntivirus AntivirusAtual = new TesteEicarAntivirus(assinatura: Ameaca.Falsa);
    public UsuarioLogado Admin = null!, Ana = null!, Bruno = null!;
    public Guid EmpresaAna, EmpresaBruno;
    private string _pasta = "";

    public async Task InitializeAsync()
    {
        var conexao = Conexao();
        if (conexao is null) return;
        var nome = new NpgsqlConnectionStringBuilder(conexao).Database ?? "";
        if (!nome.Contains("test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Recusado: \"{nome}\" não parece um banco de teste. Use um nome com \"teste\".");

        await Migrador.CriarBancoAsync(conexao);
        await using (var c = new NpgsqlConnection(conexao))
        {
            await c.OpenAsync();
            await c.ExecutarAsync("DROP SCHEMA IF EXISTS public CASCADE; DROP SCHEMA IF EXISTS drizzle CASCADE; CREATE SCHEMA public;");
        }
        await Migrador.AplicarAsync(conexao);

        _pasta = Path.Combine(Path.GetTempPath(), "cc-testes-" + Guid.NewGuid().ToString("N"));
        Fonte = NpgsqlDataSource.Create(conexao);
        Bd = new Bd(Fonte);
        var relogio = new Relogio("America/Cuiaba");
        var amb = new Ambiente { ConexaoBanco = conexao, PastaArmazenamento = _pasta, PastaDados = _pasta, MaxUploadMb = 5, Antivirus = "teste-eicar" };
        Empresas = new EmpresasServico(Bd, relogio);
        Documentos = new DocumentosServico(Bd, new Armazenamento(_pasta), () => AntivirusAtual, amb);
        Obrigacoes = new ObrigacoesServico(Bd, relogio);
        Atividades = new AtividadesServico(Bd);
        Usuarios = new UsuariosServico(Bd);
        Painel = new PainelServico(Bd, relogio, Documentos, Obrigacoes, Empresas, Atividades);
        Simulacoes = new SimulacoesServico(Bd, Calculadora, relogio);
        Importacao = new ImportacaoEmpresasServico(Bd, relogio);
        Feriados = new FeriadosServico(Bd);
        Aliquotas = new AliquotasServico(Bd);

        var hash = Senha.GerarHash("senha-de-teste-123");
        async Task<UsuarioLogado> Criar(string n, string perfil)
        {
            await using var c = await Bd.AbrirAsync();
            var id = await c.EscalarAsync<Guid>("INSERT INTO usuarios (nome, email, perfil, senha_hash) VALUES (@n, @e, @p, @h) RETURNING id",
                new { n, e = n.ToLowerInvariant() + "@teste.local", p = perfil, h = hash });
            return new UsuarioLogado(id, n, n.ToLowerInvariant() + "@teste.local", perfil);
        }
        Admin = await Criar("Admin", "admin");
        Ana = await Criar("Ana", "colaborador");
        Bruno = await Criar("Bruno", "colaborador");
        EmpresaAna = await Empresas.CriarAsync(Admin, new PedidoNovaEmpresa(
            new EmpresaDados("Padaria da Ana LTDA", null, "11.222.333/0001-81", null, "ativa", null), "simples_nacional", "2020-01-01"));
        EmpresaBruno = await Empresas.CriarAsync(Admin, new PedidoNovaEmpresa(
            new EmpresaDados("Oficina do Bruno LTDA", null, "12.ABC.345/01DE-35", null, "ativa", null), "lucro_presumido", "2021-01-01"));
        await Empresas.AtribuirAsync(Admin, new PedidoAtribuir([EmpresaAna], Ana.Id, "carteira", "fiscal"));
        await Empresas.AtribuirAsync(Admin, new PedidoAtribuir([EmpresaBruno], Bruno.Id, "carteira", "geral"));
    }

    public async Task DisposeAsync()
    {
        if (Fonte is not null) await Fonte.DisposeAsync();
        try { if (_pasta != "" && Directory.Exists(_pasta)) Directory.Delete(_pasta, true); } catch (IOException) { }
    }
}

/// <summary>
/// Calculadora falsa para os testes (não precisa da calculadora da Receita rodando).
/// As respostas imitam o formato documentado no Swagger dela; os valores são fictícios.
/// </summary>
public sealed class CalculadoraDeTeste : ICalculadoraSimples
{
    public bool Ligada = true;
    public int Chamadas;
    public string? UltimoEnvio;
    public RespostaCalculadora Resposta = new(200, RespostaCalculada, "1.0.2", "db-teste-1");

    public const string RespostaCalculada = """
        {"oper":{"data":"2027-03-15","tpDoc":"55","CRT":"1","regimeApuracao":"SN_PLENO"},
         "objetos":[
           {"nObj":1,"estadoItem":"CALCULADO","tribCalc":{"vRBSNitem":1000.00,"tpRBSN":1,"vBC":1000.00,
              "pCBSSN":1.1612,"vCBSSN":11.61,"pIBSSN":0.0129,"vIBSSN":0.13,"totalItem":11.74}},
           {"nObj":2,"estadoItem":"INCONSISTENCIA_ENTRADA","erros":[{"type":"x","title":"Número do item","code":"VSN-010",
              "pointer":"#/itens/1/numero","detail":"Informe o número do item."}]}],
         "total":{"vCBSSNtot":11.61,"vIBSSNtot":0.13,"totalTributos":11.74}}
        """;

    public const string RespostaRecusada = """
        {"type":"about:blank","title":"Erros no processamento do cálculo do Simples Nacional","status":422,
         "errors":[{"type":"x","title":"Alíquotas efetivas","code":"VSN-039","pointer":"#/aliquotasEfetivas","detail":"Informe as alíquotas."}]}
        """;

    public bool Configurada => true;

    public Task<RespostaCalculadora> CalcularAsync(string operacaoJson)
    {
        if (!Ligada) throw new CalculadoraIndisponivel(CalculadoraHttp.MensagemDesligada);
        Chamadas++;
        UltimoEnvio = operacaoJson;
        return Task.FromResult(Resposta);
    }

    public Task<(string Titulo, string Descricao)?> DescreverErroAsync(string codigo)
    {
        if (!Ligada) throw new CalculadoraIndisponivel(CalculadoraHttp.MensagemDesligada);
        return Task.FromResult<(string, string)?>(($"Título {codigo}", $"Descrição oficial de {codigo}"));
    }

    public Task<(string? App, string? Banco)> VersaoAsync()
    {
        if (!Ligada) throw new CalculadoraIndisponivel(CalculadoraHttp.MensagemDesligada);
        return Task.FromResult<(string?, string?)>(("1.0.2", "db-teste-1"));
    }
}
