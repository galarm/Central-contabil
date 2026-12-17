using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Infra;
using Npgsql;

namespace CentralContabil.Servidor.Servicos;

/// <summary>
/// Simulação de CBS/IBS do Simples Nacional com a calculadora oficial da Receita.
/// É só SIMULAÇÃO: a Central não lança nem transmite nada. Cada simulação fica no histórico da
/// empresa (quem, quando, dados enviados, resultado, versão da calculadora) e no registro de atividades.
/// </summary>
public sealed class SimulacoesServico(Bd bd, ICalculadoraSimples calculadora, Relogio relogio)
{
    /// <summary>Regimes que contam como "Simples Nacional" para a simulação (MEI fica de fora: a calculadora recusa).</summary>
    public static readonly string[] RegimesDoSimples = ["simples_nacional", "simples_hibrido"];

    public async Task<EstadoCalculadora> EstadoAsync()
    {
        if (!calculadora.Configurada) return new(false, false, CalculadoraHttp.MensagemSemConfiguracao, null, null);
        try
        {
            var (app, banco) = await calculadora.VersaoAsync();
            return new(true, true, "Calculadora da Receita ligada.", app, banco);
        }
        catch (CalculadoraIndisponivel e) { return new(true, false, e.Message, null, null); }
    }

    /// <summary>Empresas ativas que o usuário pode ver (carteira) e que estão hoje no Simples Nacional.</summary>
    public async Task<List<OpcaoEmpresa>> EmpresasAsync(UsuarioLogado u)
    {
        var p = Acesso.Param(u);
        p["regimes"] = RegimesDoSimples;
        p["hoje"] = relogio.HojeData;
        await using var c = await bd.AbrirAsync();
        return await c.ListarAsync($"""
            SELECT e.id, e.razao_social, e.cnpj FROM empresas e
            WHERE {Acesso.FiltroEmpresa(u, "e.id")} AND e.situacao = 'ativa'
              AND EXISTS (SELECT 1 FROM empresa_regimes r WHERE r.empresa_id = e.id AND r.regime = ANY(@regimes)
                          AND r.inicio <= @hoje AND (r.fim IS NULL OR r.fim >= @hoje))
            ORDER BY e.razao_social
            """, r => new OpcaoEmpresa(r.Ler<Guid>("id"), r.Ler<string>("razao_social"), r.Ler<string>("cnpj")), p);
    }

    public async Task<SimulacaoDetalhe> SimularAsync(UsuarioLogado u, Guid empresaId, JsonElement operacao)
    {
        if (operacao.ValueKind != JsonValueKind.Object) throw new ErroValidacao("Dados da simulação inválidos.");
        var data = Texto(operacao, "data");
        if (data is null || !DateOnly.TryParseExact(data, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dataFato))
            throw new ErroValidacao("Informe a data do fato gerador (dd/mm/aaaa).");
        var tpDoc = Texto(operacao, "tpDoc") ?? throw new ErroValidacao("Escolha o tipo de documento.");

        await using var c = await bd.AbrirAsync();
        await Acesso.ExigirEmpresaAsync(c, u, empresaId);
        var nome = await c.EscalarAsync<string>("SELECT razao_social FROM empresas WHERE id = @id", new { id = empresaId })
                   ?? throw new NaoEncontrado();
        var historico = await c.ListarAsync("SELECT regime, inicio::text AS inicio, fim::text AS fim FROM empresa_regimes WHERE empresa_id = @e",
            r => new PeriodoRegime(r.Ler<string>("regime"), r.Ler<string>("inicio"), r.Texto("fim")), new { e = empresaId });
        var regime = Regimes.NaData(historico, data);
        if (regime is null || !RegimesDoSimples.Contains(regime))
            throw new ErroValidacao($"Em {dataFato:dd/MM/yyyy} a empresa não estava no Simples Nacional " +
                                    $"(regime: {(regime is null ? "sem regime" : Rotulos.De(Rotulos.Regimes, regime))}). " +
                                    "A simulação de CBS/IBS do Simples só vale para empresas do Simples.");

        // A identificação da operação é a da simulação; o resto vai exatamente como o usuário preencheu.
        var id = Guid.NewGuid();
        var envio = JsonNode.Parse(operacao.GetRawText())!.AsObject();
        envio["id"] = id.ToString("N");
        var dadosEnviados = envio.ToJsonString();

        var resposta = await calculadora.CalcularAsync(dadosEnviados); // desligada: CalculadoraIndisponivel (nada é salvo)
        var situacao = resposta.Status switch
        {
            200 => "calculada",
            400 or 422 => "recusada",
            _ => throw new CalculadoraIndisponivel(
                $"A calculadora da Receita respondeu com um erro inesperado (HTTP {resposta.Status}). Nada foi salvo; tente de novo."),
        };
        string resultado;
        try { using var _ = JsonDocument.Parse(resposta.Corpo); resultado = resposta.Corpo; }
        catch (JsonException) { resultado = JsonSerializer.Serialize(new { texto = resposta.Corpo }); }

        using var doc = JsonDocument.Parse(resultado);
        decimal? totalCbs = null, totalIbs = null;
        if (situacao == "calculada" && doc.RootElement.TryGetProperty("total", out var total))
        {
            totalCbs = Numero(total, "vCBSSNtot");
            totalIbs = Numero(total, "vIBSSNtot");
        }
        var erros = await DescreverErrosAsync(doc.RootElement);
        var (versaoApp, versaoBanco) = (resposta.VersaoApp, resposta.VersaoBanco);
        if (versaoApp is null)
            try { (versaoApp, versaoBanco) = await calculadora.VersaoAsync(); } catch (CalculadoraIndisponivel) { }

        await using var tx = await c.BeginTransactionAsync();
        await c.ExecutarAsync("""
            INSERT INTO simulacoes_cbs_ibs (id, empresa_id, usuario_id, usuario_nome, data_fato_gerador, tp_doc, situacao, http_status,
                dados_enviados, resultado, total_cbs, total_ibs, versao_calculadora, versao_banco_calculadora)
            VALUES (@id, @empresa, @usuario, @nome, @data, @tpDoc, @situacao, @status, @dados::jsonb, @resultado::jsonb,
                @cbs, @ibs, @versao, @versaoBanco)
            """, new Dictionary<string, object?>
        {
            ["id"] = id, ["empresa"] = empresaId, ["usuario"] = u.Id, ["nome"] = u.Nome, ["data"] = dataFato, ["tpDoc"] = tpDoc,
            ["situacao"] = situacao, ["status"] = resposta.Status, ["dados"] = dadosEnviados, ["resultado"] = resultado,
            ["cbs"] = totalCbs, ["ibs"] = totalIbs, ["versao"] = versaoApp, ["versaoBanco"] = versaoBanco,
        }, tx);
        await Registro.GravarAsync(c, u, new NovaAtividade("simulacao.cbs_ibs", "simulacao",
            situacao == "calculada"
                ? $"Simulação de CBS/IBS feita para {nome} (fato gerador {dataFato:dd/MM/yyyy}). Só simulação: nada foi lançado."
                : $"Simulação de CBS/IBS para {nome} recusada pela calculadora (fato gerador {dataFato:dd/MM/yyyy}).",
            id.ToString(), EmpresaId: empresaId,
            Depois: new Dictionary<string, object?>
            {
                ["tpDoc"] = tpDoc, ["situacao"] = situacao, ["totalCbs"] = totalCbs, ["totalIbs"] = totalIbs,
                ["versaoCalculadora"] = versaoApp, ["versaoBancoCalculadora"] = versaoBanco,
            }), tx);
        await tx.CommitAsync();

        var resumo = new SimulacaoResumo(id, empresaId, DateTime.UtcNow, u.Nome, data, tpDoc, situacao, totalCbs, totalIbs, versaoApp, versaoBanco);
        return new SimulacaoDetalhe(resumo, nome, dadosEnviados, resultado, resposta.Status, erros);
    }

    public async Task<List<SimulacaoResumo>> ListarAsync(UsuarioLogado u, Guid empresaId)
    {
        await using var c = await bd.AbrirAsync();
        await Acesso.ExigirEmpresaAsync(c, u, empresaId);
        return await c.ListarAsync("SELECT * FROM simulacoes_cbs_ibs WHERE empresa_id = @e ORDER BY criado_em DESC LIMIT 200",
            LerResumo, new { e = empresaId });
    }

    public async Task<SimulacaoDetalhe> ObterAsync(UsuarioLogado u, Guid id)
    {
        var p = Acesso.Param(u);
        p["id"] = id;
        await using var c = await bd.AbrirAsync();
        var s = await c.PrimeiroAsync($"""
            SELECT s.*, s.dados_enviados::text AS dados_t, s.resultado::text AS resultado_t, e.razao_social
            FROM simulacoes_cbs_ibs s JOIN empresas e ON e.id = s.empresa_id
            WHERE s.id = @id AND {Acesso.FiltroEmpresa(u, "s.empresa_id")}
            """, r => new LinhaGravada(LerResumo(r), r.Ler<string>("razao_social"), r.Ler<string>("dados_t"),
                       r.Ler<string>("resultado_t"), r.Ler<int>("http_status")), p)
                ?? throw new NaoEncontrado("Simulação não encontrada.");
        using var doc = JsonDocument.Parse(s.Resultado);
        List<DescricaoErroCalculadora> erros;
        try { erros = await DescreverErrosAsync(doc.RootElement); }
        catch (CalculadoraIndisponivel) { erros = ErrosSemDescricao(doc.RootElement); }
        return new SimulacaoDetalhe(s.Resumo, s.Empresa, s.Dados, s.Resultado, s.Status, erros);
    }

    private sealed record LinhaGravada(SimulacaoResumo Resumo, string Empresa, string Dados, string Resultado, int Status);

    private static SimulacaoResumo LerResumo(NpgsqlDataReader r) => new(
        r.Ler<Guid>("id"), r.Ler<Guid>("empresa_id"), r.Ler<DateTime>("criado_em"), r.Ler<string>("usuario_nome"),
        r.Ler<DateOnly>("data_fato_gerador").ToString("yyyy-MM-dd"), r.Ler<string>("tp_doc"), r.Ler<string>("situacao"),
        r.IsDBNull(r.GetOrdinal("total_cbs")) ? null : r.Ler<decimal>("total_cbs"),
        r.IsDBNull(r.GetOrdinal("total_ibs")) ? null : r.Ler<decimal>("total_ibs"),
        r.Texto("versao_calculadora"), r.Texto("versao_banco_calculadora"));

    // ------------------------------------------------------------ códigos de erro (VSN-…)
    /// <summary>Todos os códigos de erro da resposta: os da operação ("errors") e os de cada item ("objetos[].erros").</summary>
    public static List<(string Codigo, string Titulo)> CodigosDeErro(JsonElement resposta)
    {
        var lista = new List<(string, string)>();
        void Ler(JsonElement erros)
        {
            if (erros.ValueKind != JsonValueKind.Array) return;
            foreach (var e in erros.EnumerateArray())
                if (Texto(e, "code") is { } cod) lista.Add((cod, Texto(e, "title") ?? cod));
        }
        if (resposta.ValueKind != JsonValueKind.Object) return lista;
        if (resposta.TryGetProperty("errors", out var globais)) Ler(globais);
        if (resposta.TryGetProperty("objetos", out var objetos) && objetos.ValueKind == JsonValueKind.Array)
            foreach (var o in objetos.EnumerateArray())
                if (o.ValueKind == JsonValueKind.Object && o.TryGetProperty("erros", out var e)) Ler(e);
        return lista.DistinctBy(x => x.Item1).ToList();
    }

    private async Task<List<DescricaoErroCalculadora>> DescreverErrosAsync(JsonElement resposta)
    {
        var lista = new List<DescricaoErroCalculadora>();
        foreach (var (codigo, titulo) in CodigosDeErro(resposta))
        {
            (string Titulo, string Descricao)? d = null;
            try { d = await calculadora.DescreverErroAsync(codigo); } catch (CalculadoraIndisponivel) { }
            lista.Add(new(codigo, d?.Titulo ?? titulo, d?.Descricao ?? ""));
        }
        return lista;
    }

    private static List<DescricaoErroCalculadora> ErrosSemDescricao(JsonElement resposta) =>
        CodigosDeErro(resposta).Select(x => new DescricaoErroCalculadora(x.Codigo, x.Titulo, "")).ToList();

    private static string? Texto(JsonElement e, string nome) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>Valor da calculadora (número ou texto com ponto decimal).</summary>
    private static decimal? Numero(JsonElement e, string nome)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(nome, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var n)) return n;
        if (v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var t)) return t;
        return null;
    }
}
