using System.Globalization;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Infra;
using Npgsql;

namespace CentralContabil.Servidor.Servicos;

/// <summary>
/// Cadastro de feriados (nacionais, estaduais e municipais). Só o administrador altera.
/// Todo feriado cadastrado deixa de ser dia útil no cálculo dos vencimentos; ao incluir, mudar ou excluir um feriado,
/// os vencimentos das obrigações PENDENTES são recalculados (as concluídas ficam como estão) e cada mudança vai para o registro.
/// </summary>
public sealed class FeriadosServico(Bd bd)
{
    private static FeriadoDto Ler(NpgsqlDataReader r) => new(r.Ler<Guid>("id"), r.Ler<string>("data"), r.Ler<string>("nome"),
        r.Ler<string>("abrangencia"), r.Texto("uf")?.Trim(), r.Texto("municipio"));

    private const string Colunas = "id, data::text AS data, nome, abrangencia, uf, municipio";

    public async Task<List<FeriadoDto>> ListarAsync(int? ano = null)
    {
        await using var c = await bd.AbrirAsync();
        return ano is { } a
            ? await c.ListarAsync($"SELECT {Colunas} FROM feriados WHERE extract(year FROM data) = @a ORDER BY data, abrangencia", Ler, new { a })
            : await c.ListarAsync($"SELECT {Colunas} FROM feriados ORDER BY data, abrangencia", Ler);
    }

    /// <summary>Datas (AAAA-MM-DD) de todos os feriados cadastrados, para o cálculo dos vencimentos.</summary>
    public static async Task<HashSet<string>> DatasAsync(NpgsqlConnection c, NpgsqlTransaction? tx = null) =>
        (await c.ListarAsync("SELECT data::text AS data FROM feriados", r => r.Ler<string>("data"), null, tx)).ToHashSet();

    private static FeriadoDados Validar(FeriadoDados d)
    {
        if (!DateOnly.TryParseExact(d.Data ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ErroValidacao("Data inválida.");
        var nome = (d.Nome ?? "").Trim();
        if (nome.Length < 2 || nome.Length > 120) throw new ErroValidacao("Informe o nome do feriado.");
        if (!Rotulos.Abrangencias.ContainsKey(d.Abrangencia ?? "")) throw new ErroValidacao("Escolha se o feriado é nacional, estadual ou municipal.");
        var uf = string.IsNullOrWhiteSpace(d.Uf) ? null : d.Uf.Trim().ToUpperInvariant();
        var municipio = string.IsNullOrWhiteSpace(d.Municipio) ? null : d.Municipio.Trim();
        switch (d.Abrangencia)
        {
            case "nacional":
                uf = null; municipio = null;
                break;
            case "estadual":
                if (uf is null || uf.Length != 2 || !uf.All(char.IsAsciiLetterUpper)) throw new ErroValidacao("Informe a UF com 2 letras (ex.: MT).");
                municipio = null;
                break;
            case "municipal":
                if (uf is null || uf.Length != 2 || !uf.All(char.IsAsciiLetterUpper)) throw new ErroValidacao("Informe a UF com 2 letras (ex.: MT).");
                if (municipio is null || municipio.Length < 2) throw new ErroValidacao("Informe o município do feriado municipal.");
                break;
        }
        return new FeriadoDados(d.Data!, nome, d.Abrangencia!, uf, municipio);
    }

    private static Dictionary<string, object?> Mapa(FeriadoDados d) => new()
    {
        ["data"] = d.Data, ["nome"] = d.Nome, ["abrangencia"] = d.Abrangencia, ["uf"] = d.Uf, ["municipio"] = d.Municipio,
    };

    private static string Descrever(FeriadoDados d) =>
        $"{Rotulos.Data(d.Data)} — {d.Nome} ({Rotulos.De(Rotulos.Abrangencias, d.Abrangencia)}" +
        (d.Abrangencia == "estadual" ? $", {d.Uf}" : d.Abrangencia == "municipal" ? $", {d.Municipio}/{d.Uf}" : "") + ")";

    public async Task<ResultadoFeriado> SalvarAsync(UsuarioLogado u, Guid? id, FeriadoDados dados)
    {
        Acesso.ExigirAdmin(u);
        var d = Validar(dados);
        await using var c = await bd.AbrirAsync();
        await using var tx = await c.BeginTransactionAsync();
        try
        {
            if (id is null)
            {
                var novo = await c.EscalarAsync<Guid>("""
                    INSERT INTO feriados (data, nome, abrangencia, uf, municipio) VALUES (@data::date, @nome, @abrangencia, @uf, @municipio) RETURNING id
                    """, Mapa(d), tx);
                await Registro.GravarAsync(c, u, new("feriado.criado", "feriado", $"Feriado cadastrado: {Descrever(d)}.", novo.ToString(), Depois: Mapa(d)), tx);
                id = novo;
            }
            else
            {
                var antes = await c.PrimeiroAsync($"SELECT {Colunas} FROM feriados WHERE id = @id", Ler, new { id }, tx)
                            ?? throw new NaoEncontrado("Feriado não encontrado.");
                var p = Mapa(d);
                p["id"] = id;
                await c.ExecutarAsync("""
                    UPDATE feriados SET data = @data::date, nome = @nome, abrangencia = @abrangencia, uf = @uf, municipio = @municipio, atualizado_em = now()
                    WHERE id = @id
                    """, p, tx);
                var antesDados = new FeriadoDados(antes.Data, antes.Nome, antes.Abrangencia, antes.Uf, antes.Municipio);
                await Registro.GravarAsync(c, u, new("feriado.alterado", "feriado", $"Feriado alterado: {Descrever(antesDados)} → {Descrever(d)}.",
                    id.ToString(), Antes: Mapa(antesDados), Depois: Mapa(d)), tx);
            }
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ErroValidacao("Esse feriado já está cadastrado.");
        }
        var recalculados = await RecalcularVencimentosAsync(c, u, tx);
        await tx.CommitAsync();
        return new ResultadoFeriado(id, recalculados);
    }

    public async Task<ResultadoFeriado> ExcluirAsync(UsuarioLogado u, Guid id)
    {
        Acesso.ExigirAdmin(u);
        await using var c = await bd.AbrirAsync();
        await using var tx = await c.BeginTransactionAsync();
        var antes = await c.PrimeiroAsync($"SELECT {Colunas} FROM feriados WHERE id = @id", Ler, new { id }, tx)
                    ?? throw new NaoEncontrado("Feriado não encontrado.");
        await c.ExecutarAsync("DELETE FROM feriados WHERE id = @id", new { id }, tx);
        var dados = new FeriadoDados(antes.Data, antes.Nome, antes.Abrangencia, antes.Uf, antes.Municipio);
        await Registro.GravarAsync(c, u, new("feriado.excluido", "feriado", $"Feriado excluído: {Descrever(dados)}.", id.ToString(), Antes: Mapa(dados)), tx);
        var recalculados = await RecalcularVencimentosAsync(c, u, tx);
        await tx.CommitAsync();
        return new ResultadoFeriado(null, recalculados);
    }

    /// <summary>Recalcula o vencimento das obrigações pendentes com os feriados atuais. Devolve quantas mudaram.</summary>
    public static async Task<int> RecalcularVencimentosAsync(NpgsqlConnection c, UsuarioLogado u, NpgsqlTransaction tx)
    {
        var feriados = await DatasAsync(c, tx);
        var pendentes = await c.ListarAsync("""
            SELECT o.id, o.empresa_id, o.competencia, o.vencimento::text AS vencimento, rg.nome, rg.dia_vencimento, rg.meses_apos_competencia, rg.ajuste_dia_util
            FROM obrigacoes o JOIN obrigacao_regras rg ON rg.id = o.regra_id WHERE o.status = 'pendente'
            """, r => (Id: r.Ler<Guid>("id"), EmpresaId: r.Ler<Guid>("empresa_id"), Competencia: r.Ler<string>("competencia"),
                Vencimento: r.Ler<string>("vencimento"), Nome: r.Ler<string>("nome"),
                Regra: new RegraVencimento(r.Ler<int>("dia_vencimento"), r.Ler<int>("meses_apos_competencia"), r.Ler<string>("ajuste_dia_util"))), null, tx);
        var mudaram = 0;
        foreach (var o in pendentes)
        {
            var novo = Vencimento.Calcular(o.Competencia, o.Regra, feriados);
            if (novo == o.Vencimento) continue;
            await c.ExecutarAsync("UPDATE obrigacoes SET vencimento = @novo::date WHERE id = @id", new { novo, id = o.Id }, tx);
            await Registro.GravarAsync(c, u, new("obrigacao.vencimento_recalculado", "obrigacao",
                $"Vencimento de {o.Nome} ({Rotulos.Competencia(o.Competencia)}) recalculado por causa dos feriados: {Rotulos.Data(o.Vencimento)} → {Rotulos.Data(novo)}.",
                o.Id.ToString(), o.EmpresaId,
                Antes: new Dictionary<string, object?> { ["vencimento"] = o.Vencimento },
                Depois: new Dictionary<string, object?> { ["vencimento"] = novo }), tx);
            mudaram++;
        }
        return mudaram;
    }
}
