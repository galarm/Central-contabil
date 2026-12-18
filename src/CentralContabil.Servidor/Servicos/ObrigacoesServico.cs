using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Infra;
using Npgsql;

namespace CentralContabil.Servidor.Servicos;

public sealed class ObrigacoesServico(Bd bd, Relogio relogio)
{
    // ------------------------------------------------------------------ catálogo (admin edita; todos podem ler)
    private static RegraDto LerRegra(NpgsqlDataReader r) =>
        new(r.Ler<Guid>("id"), r.Ler<string>("nome"), r.Ler<string>("tipo"), r.Ler<string[]>("regimes").ToList(), r.Ler<int>("dia_vencimento"),
            r.Ler<int>("meses_apos_competencia"), r.Ler<string>("ajuste_dia_util"), r.Ler<string>("vigencia_inicio"), r.Texto("vigencia_fim"),
            r.Ler<bool>("ativa"), r.Texto("descricao"));

    public async Task<List<RegraDto>> RegrasAsync()
    {
        await using var c = await bd.AbrirAsync();
        return await c.ListarAsync("SELECT * FROM obrigacao_regras ORDER BY ativa DESC, nome, vigencia_inicio DESC", LerRegra);
    }

    private static DadosRegra Validar(DadosRegra d)
    {
        var nome = (d.Nome ?? "").Trim();
        if (nome.Length < 2) throw new ErroValidacao("Informe o nome.");
        if (!Rotulos.TiposObrigacao.ContainsKey(d.Tipo ?? "")) throw new ErroValidacao("Tipo inválido.");
        var regimes = (d.Regimes ?? []).Distinct().ToList();
        if (regimes.Count == 0 || regimes.Any(r => !Regimes.Existe(r))) throw new ErroValidacao("Marque pelo menos um regime.");
        if (d.DiaVencimento is < 1 or > 31) throw new ErroValidacao("Dia do vencimento deve ser de 1 a 31.");
        if (d.MesesAposCompetencia is < 0 or > 12) throw new ErroValidacao("Meses após a competência deve ser de 0 a 12.");
        if (!Rotulos.Ajustes.ContainsKey(d.AjusteDiaUtil ?? "")) throw new ErroValidacao("Ajuste de fim de semana inválido.");
        if (!Vencimento.CompetenciaValida(d.VigenciaInicio)) throw new ErroValidacao("Início da vigência inválido (AAAA-MM).");
        var fim = string.IsNullOrWhiteSpace(d.VigenciaFim) ? null : d.VigenciaFim.Trim();
        if (fim is not null && !Vencimento.CompetenciaValida(fim)) throw new ErroValidacao("Fim da vigência inválido (AAAA-MM).");
        if (fim is not null && string.CompareOrdinal(fim, d.VigenciaInicio) < 0) throw new ErroValidacao("O fim da vigência é anterior ao início.");
        var desc = string.IsNullOrWhiteSpace(d.Descricao) ? null : d.Descricao.Trim();
        return d with { Nome = nome, Regimes = regimes, VigenciaFim = fim, Descricao = desc };
    }

    private static Dictionary<string, object?> Parametros(DadosRegra d) => new()
    {
        ["nome"] = d.Nome, ["tipo"] = d.Tipo, ["regimes"] = d.Regimes.ToArray(), ["dia"] = d.DiaVencimento,
        ["meses"] = d.MesesAposCompetencia, ["ajuste"] = d.AjusteDiaUtil, ["ini"] = d.VigenciaInicio, ["fim"] = d.VigenciaFim,
        ["ativa"] = d.Ativa, ["descricao"] = d.Descricao,
    };

    private static Dictionary<string, object?> ParaAuditoria(DadosRegra d) => new()
    {
        ["nome"] = d.Nome, ["tipo"] = d.Tipo, ["regimes"] = string.Join(",", d.Regimes), ["diaVencimento"] = d.DiaVencimento,
        ["mesesAposCompetencia"] = d.MesesAposCompetencia, ["ajusteDiaUtil"] = d.AjusteDiaUtil, ["vigenciaInicio"] = d.VigenciaInicio,
        ["vigenciaFim"] = d.VigenciaFim, ["ativa"] = d.Ativa, ["descricao"] = d.Descricao,
    };

    public async Task<Guid> SalvarRegraAsync(UsuarioLogado u, Guid? id, DadosRegra dados)
    {
        Acesso.ExigirAdmin(u);
        var d = Validar(dados);
        await using var c = await bd.AbrirAsync();
        await using var tx = await c.BeginTransactionAsync();
        if (id is null)
        {
            var novo = await c.EscalarAsync<Guid>("""
                INSERT INTO obrigacao_regras (nome, tipo, regimes, dia_vencimento, meses_apos_competencia, ajuste_dia_util, vigencia_inicio, vigencia_fim, ativa, descricao)
                VALUES (@nome, @tipo, @regimes, @dia, @meses, @ajuste, @ini, @fim, @ativa, @descricao) RETURNING id
                """, Parametros(d), tx);
            await Registro.GravarAsync(c, u, new("regra.criada", "regra_obrigacao", $"Obrigação \"{d.Nome}\" adicionada ao catálogo.", novo.ToString(), Depois: ParaAuditoria(d)), tx);
            await tx.CommitAsync();
            return novo;
        }
        var antes = await c.PrimeiroAsync("SELECT * FROM obrigacao_regras WHERE id = @id FOR UPDATE", LerRegra, new { id }, tx)
                    ?? throw new NaoEncontrado("Regra não encontrada.");
        var p = Parametros(d);
        p["id"] = id;
        await c.ExecutarAsync("""
            UPDATE obrigacao_regras SET nome = @nome, tipo = @tipo, regimes = @regimes, dia_vencimento = @dia, meses_apos_competencia = @meses,
              ajuste_dia_util = @ajuste, vigencia_inicio = @ini, vigencia_fim = @fim, ativa = @ativa, descricao = @descricao, atualizado_em = now()
            WHERE id = @id
            """, p, tx);
        var dadosAntes = new DadosRegra(antes.Nome, antes.Tipo, antes.Regimes, antes.DiaVencimento, antes.MesesAposCompetencia,
            antes.AjusteDiaUtil, antes.VigenciaInicio, antes.VigenciaFim, antes.Ativa, antes.Descricao);
        var dif = Auditoria.Diferenca(ParaAuditoria(dadosAntes), ParaAuditoria(d));
        if (dif.Mudou)
            await Registro.GravarAsync(c, u, new("regra.alterada", "regra_obrigacao", $"Regra \"{d.Nome}\" alterada.", id.ToString(), Antes: dif.Antes, Depois: dif.Depois), tx);
        await tx.CommitAsync();
        return id.Value;
    }

    // ------------------------------------------------------------------ geração mensal (admin)
    /// <summary>
    /// Gera as obrigações de uma competência para as empresas ativas, conforme o regime vigente NAQUELA
    /// competência e as regras válidas nela. Pode rodar várias vezes: nada é duplicado.
    /// </summary>
    public async Task<ResultadoGeracao> GerarAsync(UsuarioLogado u, string competencia)
    {
        Acesso.ExigirAdmin(u);
        if (!Vencimento.CompetenciaValida(competencia)) throw new ErroValidacao("Competência inválida (use AAAA-MM).");
        await using var c = await bd.AbrirAsync();
        var empresas = await c.ListarAsync("SELECT id, razao_social FROM empresas WHERE situacao = 'ativa' ORDER BY razao_social",
            r => (Id: r.Ler<Guid>("id"), Nome: r.Ler<string>("razao_social")));
        var historicos = (await c.ListarAsync("SELECT empresa_id, regime, inicio::text AS inicio, fim::text AS fim FROM empresa_regimes",
            r => (EmpresaId: r.Ler<Guid>("empresa_id"), P: new PeriodoRegime(r.Ler<string>("regime"), r.Ler<string>("inicio"), r.Texto("fim")))))
            .ToLookup(x => x.EmpresaId, x => x.P);
        var regras = (await c.ListarAsync("SELECT * FROM obrigacao_regras", LerRegra))
            .Where(r => Vencimento.RegraValidaNaCompetencia(r.VigenciaInicio, r.VigenciaFim, r.Ativa, competencia)).ToList();
        var acessos = (await c.ListarAsync("""
            SELECT a.empresa_id, a.usuario_id, a.area, us.nome FROM empresa_acessos a JOIN usuarios us ON us.id = a.usuario_id
            WHERE a.tipo = 'carteira' AND us.ativo ORDER BY us.nome
            """, r => (EmpresaId: r.Ler<Guid>("empresa_id"), UsuarioId: r.Ler<Guid>("usuario_id"), Area: r.Ler<string>("area"), Nome: r.Ler<string>("nome"))))
            .ToLookup(x => x.EmpresaId);

        var feriados = await FeriadosServico.DatasAsync(c);
        int criadas = 0, existentes = 0;
        var semRegime = new List<string>();
        await using var tx = await c.BeginTransactionAsync();
        foreach (var e in empresas)
        {
            var regime = Regimes.NaCompetencia(historicos[e.Id], competencia);
            if (regime is null) { semRegime.Add(e.Nome); continue; }
            foreach (var r in regras.Where(x => x.Regimes.Contains(regime)))
            {
                var daEmpresa = acessos[e.Id].ToList();
                // Responsável: quem cuida da área da obrigação; senão "geral"; senão o primeiro da carteira.
                var resp = daEmpresa.FirstOrDefault(a => a.Area == Vencimento.AreaDoTipo(r.Tipo));
                if (resp.UsuarioId == Guid.Empty) resp = daEmpresa.FirstOrDefault(a => a.Area == "geral");
                if (resp.UsuarioId == Guid.Empty) resp = daEmpresa.FirstOrDefault();
                var temResp = resp.UsuarioId != Guid.Empty;
                var venc = Vencimento.Calcular(competencia, new RegraVencimento(r.DiaVencimento, r.MesesAposCompetencia, r.AjusteDiaUtil), feriados);
                var novoId = await c.EscalarAsync<Guid?>("""
                    INSERT INTO obrigacoes (empresa_id, regra_id, competencia, vencimento, responsavel_id)
                    VALUES (@e, @r, @comp, @venc::date, @resp) ON CONFLICT DO NOTHING RETURNING id
                    """, new Dictionary<string, object?> { ["e"] = e.Id, ["r"] = r.Id, ["comp"] = competencia, ["venc"] = venc,
                        ["resp"] = temResp ? resp.UsuarioId : (object)DBNull.Value }, tx);
                if (novoId is null) { existentes++; continue; }
                criadas++;
                await Registro.GravarAsync(c, u, new("obrigacao.gerada", "obrigacao",
                    $"Obrigação {r.Nome} ({Rotulos.Competencia(competencia)}) gerada; vence em {Rotulos.Data(venc)}{(temResp ? $"; responsável {resp.Nome}" : "; sem responsável")}.",
                    novoId.ToString(), e.Id, Depois: new Dictionary<string, object?> { ["regra"] = r.Nome, ["competencia"] = competencia,
                        ["vencimento"] = venc, ["regime"] = regime, ["responsavel"] = temResp ? resp.Nome : null }), tx);
            }
        }
        await tx.CommitAsync();
        return new ResultadoGeracao(criadas, existentes, semRegime);
    }

    // ------------------------------------------------------------------ consultas
    public async Task<List<ObrigacaoDto>> ListarAsync(UsuarioLogado u, string? competencia = null, Guid? empresaId = null,
        string? situacao = "pendentes", Guid? responsavelId = null, int limite = 500)
    {
        var hoje = relogio.Hoje;
        var p = Acesso.Param(u);
        p["hoje"] = hoje;
        p["semana"] = relogio.EmDias(7);
        p["limite"] = limite;
        var cond = new List<string> { Acesso.FiltroEmpresa(u, "o.empresa_id") };
        if (Vencimento.CompetenciaValida(competencia)) { p["comp"] = competencia; cond.Add("o.competencia = @comp"); }
        if (empresaId is { } eid) { p["empresa"] = eid; cond.Add("o.empresa_id = @empresa"); }
        if (responsavelId is { } rid) { p["resp"] = rid; cond.Add("o.responsavel_id = @resp"); }
        cond.Add((situacao ?? "pendentes") switch
        {
            "atrasadas" => "o.status = 'pendente' AND o.vencimento < @hoje::date",
            "semana" => "o.status = 'pendente' AND o.vencimento BETWEEN @hoje::date AND @semana::date",
            "concluidas" => "o.status = 'concluida'",
            "todas" => "true",
            _ => "o.status = 'pendente'",
        });
        await using var c = await bd.AbrirAsync();
        return await c.ListarAsync($"""
            SELECT o.id, o.competencia, o.vencimento::text AS vencimento, o.status, o.concluida_em, o.empresa_id, e.razao_social AS empresa_nome,
                   rg.nome, rg.tipo, o.responsavel_id, ur.nome AS responsavel, uc.nome AS concluida_por
            FROM obrigacoes o JOIN empresas e ON e.id = o.empresa_id JOIN obrigacao_regras rg ON rg.id = o.regra_id
            LEFT JOIN usuarios ur ON ur.id = o.responsavel_id LEFT JOIN usuarios uc ON uc.id = o.concluida_por
            WHERE {string.Join(" AND ", cond)} ORDER BY o.vencimento, e.razao_social LIMIT @limite
            """, r =>
        {
            var status = r.Ler<string>("status");
            var venc = r.Ler<string>("vencimento");
            return new ObrigacaoDto(r.Ler<Guid>("id"), r.Ler<string>("competencia"), venc, status, r.MomentoOuNulo("concluida_em"), r.Ler<Guid>("empresa_id"),
                r.Ler<string>("empresa_nome"), r.Ler<string>("nome"), r.Ler<string>("tipo"), r.GuidOuNulo("responsavel_id"), r.Texto("responsavel"),
                r.Texto("concluida_por"), Vencimento.Situacao(status, venc, hoje));
        }, p);
    }

    private async Task<(Guid EmpresaId, string Nome, string Competencia, string Status, string Vencimento, Guid? ResponsavelId)> CarregarAsync(
        NpgsqlConnection c, UsuarioLogado u, Guid id)
    {
        var o = await c.ListarAsync("""
            SELECT o.empresa_id, rg.nome, o.competencia, o.status, o.vencimento::text AS vencimento, o.responsavel_id
            FROM obrigacoes o JOIN obrigacao_regras rg ON rg.id = o.regra_id WHERE o.id = @id
            """, r => (r.Ler<Guid>("empresa_id"), r.Ler<string>("nome"), r.Ler<string>("competencia"), r.Ler<string>("status"),
                r.Ler<string>("vencimento"), r.GuidOuNulo("responsavel_id")), new { id });
        if (o.Count == 0 || !await Acesso.PodeAcessarEmpresaAsync(c, u, o[0].Item1)) throw new NaoEncontrado("Obrigação não encontrada.");
        return o[0];
    }

    public async Task ConcluirAsync(UsuarioLogado u, Guid id)
    {
        await using var c = await bd.AbrirAsync();
        var o = await CarregarAsync(c, u, id);
        if (o.Status == "concluida") throw new ErroValidacao("Esta obrigação já está concluída.");
        var agora = DateTime.UtcNow;
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecutarAsync("UPDATE obrigacoes SET status = 'concluida', concluida_por = @u, concluida_em = @agora WHERE id = @id", new { u = u.Id, agora, id }, tx);
        var atrasada = string.CompareOrdinal(o.Vencimento, relogio.Hoje) < 0;
        await Registro.GravarAsync(c, u, new("obrigacao.concluida", "obrigacao",
            $"Obrigação {o.Nome} ({Rotulos.Competencia(o.Competencia)}) marcada como concluída por {u.Nome}{(atrasada ? " — após o vencimento" : "")}.",
            id.ToString(), o.EmpresaId, Antes: new Dictionary<string, object?> { ["status"] = "pendente" },
            Depois: new Dictionary<string, object?> { ["status"] = "concluida", ["concluidaPor"] = u.Nome, ["concluidaEm"] = agora }), tx);
        await tx.CommitAsync();
    }

    public async Task ReabrirAsync(UsuarioLogado u, Guid id)
    {
        await using var c = await bd.AbrirAsync();
        var o = await CarregarAsync(c, u, id);
        if (o.Status != "concluida") throw new ErroValidacao("A obrigação não está concluída.");
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecutarAsync("UPDATE obrigacoes SET status = 'pendente', concluida_por = NULL, concluida_em = NULL WHERE id = @id", new { id }, tx);
        await Registro.GravarAsync(c, u, new("obrigacao.reaberta", "obrigacao", $"Obrigação {o.Nome} ({Rotulos.Competencia(o.Competencia)}) reaberta por {u.Nome}.",
            id.ToString(), o.EmpresaId, Antes: new Dictionary<string, object?> { ["status"] = "concluida" }, Depois: new Dictionary<string, object?> { ["status"] = "pendente" }), tx);
        await tx.CommitAsync();
    }

    public async Task MudarResponsavelAsync(UsuarioLogado u, Guid id, Guid? responsavelId)
    {
        Acesso.ExigirAdmin(u);
        await using var c = await bd.AbrirAsync();
        var o = await CarregarAsync(c, u, id);
        string? nome = null;
        if (responsavelId is { } rid)
            nome = await c.EscalarAsync<string>("SELECT nome FROM usuarios WHERE id = @rid", new { rid }) ?? throw new ErroValidacao("Funcionário não encontrado.");
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecutarAsync("UPDATE obrigacoes SET responsavel_id = @r WHERE id = @id",
            new Dictionary<string, object?> { ["r"] = (object?)responsavelId ?? DBNull.Value, ["id"] = id }, tx);
        await Registro.GravarAsync(c, u, new("obrigacao.responsavel", "obrigacao",
            $"Responsável por {o.Nome} ({Rotulos.Competencia(o.Competencia)}) alterado para {nome ?? "ninguém"}.", id.ToString(), o.EmpresaId,
            Antes: new Dictionary<string, object?> { ["responsavelId"] = o.ResponsavelId }, Depois: new Dictionary<string, object?> { ["responsavelId"] = responsavelId }), tx);
        await tx.CommitAsync();
    }

    public async Task<List<ResumoResponsavel>> ResumoPorResponsavelAsync(UsuarioLogado u)
    {
        var p = Acesso.Param(u);
        p["hoje"] = relogio.Hoje;
        p["semana"] = relogio.EmDias(7);
        await using var c = await bd.AbrirAsync();
        return await c.ListarAsync($"""
            SELECT o.responsavel_id, coalesce(us.nome, 'Sem responsável') AS responsavel,
                   count(*) FILTER (WHERE o.status = 'pendente')::int AS pendentes,
                   count(*) FILTER (WHERE o.status = 'pendente' AND o.vencimento < @hoje::date)::int AS atrasadas,
                   count(*) FILTER (WHERE o.status = 'pendente' AND o.vencimento BETWEEN @hoje::date AND @semana::date)::int AS semana
            FROM obrigacoes o LEFT JOIN usuarios us ON us.id = o.responsavel_id
            WHERE {Acesso.FiltroEmpresa(u, "o.empresa_id")}
            GROUP BY o.responsavel_id, us.nome ORDER BY atrasadas DESC, pendentes DESC
            """, r => new ResumoResponsavel(r.GuidOuNulo("responsavel_id"), r.Ler<string>("responsavel"), r.Ler<int>("pendentes"),
                r.Ler<int>("atrasadas"), r.Ler<int>("semana")), p);
    }
}
