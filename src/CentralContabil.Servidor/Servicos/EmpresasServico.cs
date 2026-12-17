using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Infra;
using Npgsql;

namespace CentralContabil.Servidor.Servicos;

public sealed class EmpresasServico(Bd bd, Relogio relogio)
{
    /// <summary>Subconsulta: regime em vigor hoje (@hoje) da empresa "e".</summary>
    private const string RegimeAtualSql = """
        (SELECT r.regime FROM empresa_regimes r WHERE r.empresa_id = e.id
           AND r.inicio <= @hoje::date AND (r.fim IS NULL OR r.fim >= @hoje::date) ORDER BY r.inicio DESC LIMIT 1)
        """;

    private const string ResponsaveisSql = """
        (SELECT string_agg(us.nome, ', ' ORDER BY us.nome) FROM empresa_acessos a2
           JOIN usuarios us ON us.id = a2.usuario_id WHERE a2.empresa_id = e.id AND a2.tipo = 'carteira')
        """;

    private static string? Vazio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public async Task<List<EmpresaResumo>> ListarAsync(UsuarioLogado u, string? busca, string? regime, string? situacao, string? responsavel)
    {
        var p = Acesso.Param(u);
        p["hoje"] = relogio.Hoje;
        var cond = new List<string> { Acesso.FiltroEmpresa(u, "e.id") };
        if (!string.IsNullOrWhiteSpace(busca))
        {
            p["busca"] = $"%{busca.Trim()}%";
            var digitos = Cnpj.Limpar(busca);
            p["cnpj"] = digitos.Length >= 3 ? $"%{digitos}%" : "-";
            cond.Add("(e.razao_social ILIKE @busca OR e.nome_fantasia ILIKE @busca OR e.codigo_dominio ILIKE @busca OR e.cnpj LIKE @cnpj)");
        }
        if (situacao is not null && Rotulos.Situacoes.ContainsKey(situacao)) { p["situacao"] = situacao; cond.Add("e.situacao = @situacao"); }
        if (Regimes.Existe(regime)) { p["regime"] = regime; cond.Add($"{RegimeAtualSql} = @regime"); }
        if (responsavel == "sem")
            cond.Add("NOT EXISTS (SELECT 1 FROM empresa_acessos a3 WHERE a3.empresa_id = e.id AND a3.tipo = 'carteira')");
        else if (Guid.TryParse(responsavel, out var rid))
        {
            p["resp"] = rid;
            cond.Add("EXISTS (SELECT 1 FROM empresa_acessos a3 WHERE a3.empresa_id = e.id AND a3.tipo = 'carteira' AND a3.usuario_id = @resp)");
        }
        await using var c = await bd.AbrirAsync();
        return await c.ListarAsync($"""
            SELECT e.id, e.razao_social, e.nome_fantasia, e.cnpj, e.codigo_dominio, e.situacao,
                   {RegimeAtualSql} AS regime_atual, {ResponsaveisSql} AS responsaveis
            FROM empresas e WHERE {string.Join(" AND ", cond)} ORDER BY e.razao_social
            """, r => new EmpresaResumo(r.Ler<Guid>("id"), r.Ler<string>("razao_social"), r.Texto("nome_fantasia"), r.Ler<string>("cnpj"),
                r.Texto("codigo_dominio"), r.Ler<string>("situacao"), r.Texto("regime_atual"), r.Texto("responsaveis")), p);
    }

    public async Task<List<OpcaoEmpresa>> OpcoesAsync(UsuarioLogado u)
    {
        await using var c = await bd.AbrirAsync();
        return await c.ListarAsync($"SELECT e.id, e.razao_social, e.cnpj FROM empresas e WHERE {Acesso.FiltroEmpresa(u, "e.id")} AND e.situacao <> 'baixada' ORDER BY e.razao_social",
            r => new OpcaoEmpresa(r.Ler<Guid>("id"), r.Ler<string>("razao_social"), r.Ler<string>("cnpj")), Acesso.Param(u));
    }

    /// <summary>Empresa completa; NaoEncontrado se não existir OU se o usuário não tiver acesso.</summary>
    public async Task<EmpresaDetalhe> ObterAsync(UsuarioLogado u, Guid id)
    {
        await using var c = await bd.AbrirAsync();
        if (!await Acesso.PodeAcessarEmpresaAsync(c, u, id)) throw new NaoEncontrado("Empresa não encontrada.");
        var e = await c.PrimeiroAsync("SELECT * FROM empresas WHERE id = @id", r => new
        {
            Dados = new EmpresaDados(r.Ler<string>("razao_social"), r.Texto("nome_fantasia"), r.Ler<string>("cnpj"), r.Texto("codigo_dominio"),
                r.Ler<string>("situacao"), r.Texto("observacoes")),
            CriadoEm = r.Ler<DateTime>("criado_em"),
        }, new { id }) ?? throw new NaoEncontrado("Empresa não encontrada.");
        var regimes = await c.ListarAsync("SELECT id, regime, inicio::text AS inicio, fim::text AS fim FROM empresa_regimes WHERE empresa_id = @id ORDER BY inicio DESC",
            r => new PeriodoRegimeDto(r.Ler<Guid>("id"), r.Ler<string>("regime"), r.Ler<string>("inicio"), r.Texto("fim")), new { id });
        var contatos = await c.ListarAsync("SELECT id, nome, telefone, email, pode_enviar, ativo FROM empresa_contatos WHERE empresa_id = @id ORDER BY ativo DESC, nome",
            r => new ContatoDto(r.Ler<Guid>("id"), r.Ler<string>("nome"), r.Texto("telefone"), r.Texto("email"), r.Texto("pode_enviar"), r.Ler<bool>("ativo")), new { id });
        var acessos = await c.ListarAsync("""
            SELECT a.id, a.usuario_id, us.nome, a.tipo, a.area FROM empresa_acessos a JOIN usuarios us ON us.id = a.usuario_id
            WHERE a.empresa_id = @id ORDER BY a.tipo, us.nome
            """, r => new AcessoDto(r.Ler<Guid>("id"), r.Ler<Guid>("usuario_id"), r.Ler<string>("nome"), r.Ler<string>("tipo"), r.Ler<string>("area")), new { id });
        var hoje = relogio.Hoje;
        var atual = Regimes.NaData(regimes.Select(x => new PeriodoRegime(x.Regime, x.Inicio, x.Fim)), hoje);
        return new EmpresaDetalhe(id, e.Dados, e.CriadoEm, atual, regimes, contatos, acessos);
    }

    public async Task<List<AtividadeDto>> LinhaDoTempoAsync(UsuarioLogado u, Guid id)
    {
        await using var c = await bd.AbrirAsync();
        await Acesso.ExigirEmpresaAsync(c, u, id);
        return await c.ListarAsync("SELECT * , antes::text AS antes_t, depois::text AS depois_t FROM atividades WHERE empresa_id = @id ORDER BY criado_em DESC, id DESC LIMIT 200",
            AtividadesServico.Ler, new { id });
    }

    // ------------------------------------------------------------------ cadastro
    private static EmpresaDados Validar(EmpresaDados d)
    {
        var razao = (d.RazaoSocial ?? "").Trim();
        if (razao.Length < 2) throw new ErroValidacao("Informe a razão social.");
        if (!Cnpj.Valido(d.Cnpj)) throw new ErroValidacao("CNPJ inválido (confira os dígitos).");
        if (!Rotulos.Situacoes.ContainsKey(d.Situacao ?? "")) throw new ErroValidacao("Situação inválida.");
        return new EmpresaDados(razao, Vazio(d.NomeFantasia), Cnpj.Limpar(d.Cnpj), Vazio(d.CodigoDominio), d.Situacao!, Vazio(d.Observacoes));
    }

    private static Dictionary<string, object?> ComoDicionario(EmpresaDados d) => new()
    {
        ["razaoSocial"] = d.RazaoSocial, ["nomeFantasia"] = d.NomeFantasia, ["cnpj"] = d.Cnpj,
        ["codigoDominio"] = d.CodigoDominio, ["situacao"] = d.Situacao, ["observacoes"] = d.Observacoes,
    };

    public async Task<Guid> CriarAsync(UsuarioLogado u, PedidoNovaEmpresa p)
    {
        Acesso.ExigirAdmin(u);
        var d = Validar(p.Dados);
        if (!Regimes.Existe(p.Regime)) throw new ErroValidacao("Escolha o regime.");
        if (!DateOnly.TryParseExact(p.RegimeInicio, "yyyy-MM-dd", out _)) throw new ErroValidacao("Data de início do regime inválida.");
        await using var c = await bd.AbrirAsync();
        if (await c.EscalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM empresas WHERE cnpj = @cnpj)", new { cnpj = d.Cnpj }))
            throw new ErroValidacao($"Já existe uma empresa com o CNPJ {Cnpj.Formatar(d.Cnpj)}.");
        await using var tx = await c.BeginTransactionAsync();
        var id = await c.EscalarAsync<Guid>("""
            INSERT INTO empresas (razao_social, nome_fantasia, cnpj, codigo_dominio, situacao, observacoes)
            VALUES (@razao, @fantasia, @cnpj, @dominio, @situacao, @obs) RETURNING id
            """, new Dictionary<string, object?> { ["razao"] = d.RazaoSocial, ["fantasia"] = d.NomeFantasia, ["cnpj"] = d.Cnpj,
                ["dominio"] = d.CodigoDominio, ["situacao"] = d.Situacao, ["obs"] = d.Observacoes }, tx);
        await c.ExecutarAsync("INSERT INTO empresa_regimes (empresa_id, regime, inicio) VALUES (@id, @regime, @inicio::date)",
            new { id, regime = p.Regime, inicio = p.RegimeInicio }, tx);
        var depois = ComoDicionario(d);
        depois["regime"] = p.Regime;
        depois["regimeInicio"] = p.RegimeInicio;
        await Registro.GravarAsync(c, u, new("empresa.criada", "empresa",
            $"Cadastro criado: {d.RazaoSocial} ({Rotulos.De(Rotulos.Regimes, p.Regime)} desde {Rotulos.Data(p.RegimeInicio)}).",
            id.ToString(), id, Depois: depois), tx);
        await tx.CommitAsync();
        return id;
    }

    public async Task AtualizarAsync(UsuarioLogado u, Guid id, EmpresaDados dados)
    {
        Acesso.ExigirAdmin(u);
        var d = Validar(dados);
        await using var c = await bd.AbrirAsync();
        if (await c.EscalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM empresas WHERE cnpj = @cnpj AND id <> @id)", new { cnpj = d.Cnpj, id }))
            throw new ErroValidacao("Já existe outra empresa com este CNPJ.");
        await using var tx = await c.BeginTransactionAsync();
        var antes = await c.PrimeiroAsync("SELECT razao_social, nome_fantasia, cnpj, codigo_dominio, situacao, observacoes FROM empresas WHERE id = @id FOR UPDATE",
            Registro.Linha, new { id }, tx) ?? throw new NaoEncontrado("Empresa não encontrada.");
        await c.ExecutarAsync("""
            UPDATE empresas SET razao_social = @razao, nome_fantasia = @fantasia, cnpj = @cnpj, codigo_dominio = @dominio,
              situacao = @situacao, observacoes = @obs, atualizado_em = now() WHERE id = @id
            """, new Dictionary<string, object?> { ["id"] = id, ["razao"] = d.RazaoSocial, ["fantasia"] = d.NomeFantasia, ["cnpj"] = d.Cnpj,
                ["dominio"] = d.CodigoDominio, ["situacao"] = d.Situacao, ["obs"] = d.Observacoes }, tx);
        var dif = Auditoria.Diferenca(antes, ComoDicionario(d));
        if (dif.Mudou)
        {
            var sitAntes = (string)antes["situacao"]!;
            var mudouSituacao = sitAntes != d.Situacao;
            await Registro.GravarAsync(c, u, new(mudouSituacao ? "empresa.situacao" : "empresa.alterada", "empresa",
                mudouSituacao
                    ? $"Situação alterada de {Rotulos.De(Rotulos.Situacoes, sitAntes)} para {Rotulos.De(Rotulos.Situacoes, d.Situacao)}."
                    : $"Dados cadastrais alterados ({string.Join(", ", dif.Depois.Keys)}).",
                id.ToString(), id, Antes: dif.Antes, Depois: dif.Depois), tx);
        }
        await tx.CommitAsync();
    }

    /// <summary>Muda o regime a partir de uma data: encerra o período em aberto no dia anterior e abre o novo.</summary>
    public async Task MudarRegimeAsync(UsuarioLogado u, Guid empresaId, PedidoMudarRegime p)
    {
        Acesso.ExigirAdmin(u);
        if (!Regimes.Existe(p.Regime) || !DateOnly.TryParseExact(p.Inicio, "yyyy-MM-dd", out var inicio))
            throw new ErroValidacao("Informe o regime e a data de início.");
        await using var c = await bd.AbrirAsync();
        await using var tx = await c.BeginTransactionAsync();
        var historico = await c.ListarAsync("SELECT id, regime, inicio::text AS inicio, fim::text AS fim FROM empresa_regimes WHERE empresa_id = @empresaId FOR UPDATE",
            r => new PeriodoRegimeDto(r.Ler<Guid>("id"), r.Ler<string>("regime"), r.Ler<string>("inicio"), r.Texto("fim")), new { empresaId }, tx);
        var aberto = historico.FirstOrDefault(h => h.Fim is null);
        if (aberto is not null && aberto.Regime == p.Regime) throw new ErroValidacao("A empresa já está neste regime.");
        if (aberto is not null && string.CompareOrdinal(aberto.Inicio, p.Inicio) >= 0)
            throw new ErroValidacao($"O novo regime precisa começar depois de {Rotulos.Data(aberto.Inicio)} (início do regime atual).");
        var fimAnterior = inicio.AddDays(-1).ToString("yyyy-MM-dd");
        var simulado = historico.Select(h => new PeriodoRegime(h.Regime, h.Inicio, aberto is not null && h.Id == aberto.Id ? fimAnterior : h.Fim));
        if (Regimes.ValidarNovoPeriodo(simulado, new PeriodoRegime(p.Regime, p.Inicio, null)) is { } erro) throw new ErroValidacao(erro);

        if (aberto is not null)
            await c.ExecutarAsync("UPDATE empresa_regimes SET fim = @fim::date WHERE id = @id", new { fim = fimAnterior, id = aberto.Id }, tx);
        await c.ExecutarAsync("INSERT INTO empresa_regimes (empresa_id, regime, inicio) VALUES (@empresaId, @regime, @inicio::date)",
            new { empresaId, regime = p.Regime, inicio = p.Inicio }, tx);
        await Registro.GravarAsync(c, u, new("empresa.regime", "empresa",
            $"Regime alterado{(aberto is null ? "" : $" de {Rotulos.De(Rotulos.Regimes, aberto.Regime)}")} para {Rotulos.De(Rotulos.Regimes, p.Regime)} a partir de {Rotulos.Data(p.Inicio)}.",
            empresaId.ToString(), empresaId,
            Antes: aberto is null ? null : new Dictionary<string, object?> { ["regime"] = aberto.Regime, ["inicio"] = aberto.Inicio, ["fim"] = null },
            Depois: new Dictionary<string, object?> { ["regime"] = p.Regime, ["inicio"] = p.Inicio, ["fimDoAnterior"] = aberto is null ? null : fimAnterior }), tx);
        await tx.CommitAsync();
    }

    // ------------------------------------------------------------------ contatos (quem tem acesso à empresa)
    public async Task AdicionarContatoAsync(UsuarioLogado u, Guid empresaId, PedidoNovoContato p)
    {
        var nome = (p.Nome ?? "").Trim();
        if (nome.Length < 2) throw new ErroValidacao("Informe o nome do contato.");
        var email = Vazio(p.Email);
        if (email is not null && (!email.Contains('@') || email.Length < 5)) throw new ErroValidacao("E-mail do contato inválido.");
        await using var c = await bd.AbrirAsync();
        await Acesso.ExigirEmpresaAsync(c, u, empresaId);
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecutarAsync("INSERT INTO empresa_contatos (empresa_id, nome, telefone, email, pode_enviar) VALUES (@empresaId, @nome, @tel, @email, @pode)",
            new Dictionary<string, object?> { ["empresaId"] = empresaId, ["nome"] = nome, ["tel"] = Vazio(p.Telefone), ["email"] = email, ["pode"] = Vazio(p.PodeEnviar) }, tx);
        await Registro.GravarAsync(c, u, new("contato.criado", "empresa", $"Contato autorizado {nome} adicionado.", empresaId.ToString(), empresaId,
            Depois: new Dictionary<string, object?> { ["nome"] = nome, ["telefone"] = Vazio(p.Telefone), ["email"] = email, ["podeEnviar"] = Vazio(p.PodeEnviar) }), tx);
        await tx.CommitAsync();
    }

    public async Task AlternarContatoAsync(UsuarioLogado u, Guid contatoId)
    {
        await using var c = await bd.AbrirAsync();
        var ct = await c.PrimeiroAsync("SELECT empresa_id, nome, ativo FROM empresa_contatos WHERE id = @contatoId",
            r => new { EmpresaId = r.Ler<Guid>("empresa_id"), Nome = r.Ler<string>("nome"), Ativo = r.Ler<bool>("ativo") }, new { contatoId })
            ?? throw new NaoEncontrado("Contato não encontrado.");
        await Acesso.ExigirEmpresaAsync(c, u, ct.EmpresaId);
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecutarAsync("UPDATE empresa_contatos SET ativo = NOT ativo WHERE id = @contatoId", new { contatoId }, tx);
        await Registro.GravarAsync(c, u, new("contato.alterado", "empresa", $"Contato {ct.Nome} {(ct.Ativo ? "desativado" : "reativado")}.",
            ct.EmpresaId.ToString(), ct.EmpresaId, Antes: new Dictionary<string, object?> { ["ativo"] = ct.Ativo },
            Depois: new Dictionary<string, object?> { ["ativo"] = !ct.Ativo }), tx);
        await tx.CommitAsync();
    }

    // ------------------------------------------------------------------ carteira e acessos (admin)
    public async Task AtribuirAsync(UsuarioLogado u, PedidoAtribuir p)
    {
        Acesso.ExigirAdmin(u);
        if (p.Tipo is not ("carteira" or "liberado")) throw new ErroValidacao("Tipo de acesso inválido.");
        if (!Rotulos.Areas.ContainsKey(p.Area ?? "")) throw new ErroValidacao("Área inválida.");
        if (p.EmpresaIds is null || p.EmpresaIds.Count == 0) throw new ErroValidacao("Selecione pelo menos uma empresa.");
        await using var c = await bd.AbrirAsync();
        var alvo = await c.EscalarAsync<string>("SELECT nome FROM usuarios WHERE id = @id AND ativo", new { id = p.UsuarioId })
                   ?? throw new ErroValidacao("Funcionário não encontrado ou inativo.");
        await using var tx = await c.BeginTransactionAsync();
        var ids = p.EmpresaIds.Distinct().ToArray();
        var empresas = await c.ListarAsync("SELECT id, razao_social FROM empresas WHERE id = ANY(@ids)",
            r => (Id: r.Ler<Guid>("id"), Nome: r.Ler<string>("razao_social")), new { ids }, tx);
        var existentes = await c.ListarAsync("SELECT id, empresa_id, tipo, area FROM empresa_acessos WHERE usuario_id = @uid AND empresa_id = ANY(@ids)",
            r => (Id: r.Ler<Guid>("id"), EmpresaId: r.Ler<Guid>("empresa_id"), Tipo: r.Ler<string>("tipo"), Area: r.Ler<string>("area")),
            new { uid = p.UsuarioId, ids }, tx);
        foreach (var e in empresas)
        {
            var atual = existentes.FirstOrDefault(x => x.EmpresaId == e.Id);
            var tem = atual.Id != Guid.Empty;
            if (tem && atual.Tipo == p.Tipo && atual.Area == p.Area) continue;
            if (tem) await c.ExecutarAsync("UPDATE empresa_acessos SET tipo = @tipo, area = @area WHERE id = @id", new { tipo = p.Tipo, area = p.Area, id = atual.Id }, tx);
            else await c.ExecutarAsync("INSERT INTO empresa_acessos (empresa_id, usuario_id, tipo, area) VALUES (@e, @uid, @tipo, @area)",
                new { e = e.Id, uid = p.UsuarioId, tipo = p.Tipo, area = p.Area }, tx);
            await Registro.GravarAsync(c, u, new("carteira.atribuida", "empresa",
                p.Tipo == "carteira"
                    ? $"{alvo} incluído(a) na carteira como responsável ({Rotulos.De(Rotulos.Areas, p.Area)})."
                    : $"Acesso liberado para {alvo} ({Rotulos.De(Rotulos.Areas, p.Area)}).",
                e.Id.ToString(), e.Id,
                Antes: tem ? new Dictionary<string, object?> { ["usuario"] = alvo, ["tipo"] = atual.Tipo, ["area"] = atual.Area } : null,
                Depois: new Dictionary<string, object?> { ["usuario"] = alvo, ["tipo"] = p.Tipo, ["area"] = p.Area }), tx);
        }
        await tx.CommitAsync();
    }

    public async Task RemoverAcessoAsync(UsuarioLogado u, Guid acessoId)
    {
        Acesso.ExigirAdmin(u);
        await using var c = await bd.AbrirAsync();
        await using var tx = await c.BeginTransactionAsync();
        var a = await c.PrimeiroAsync("""
            SELECT a.empresa_id, a.tipo, a.area, us.nome FROM empresa_acessos a JOIN usuarios us ON us.id = a.usuario_id WHERE a.id = @acessoId
            """, r => new { EmpresaId = r.Ler<Guid>("empresa_id"), Tipo = r.Ler<string>("tipo"), Area = r.Ler<string>("area"), Nome = r.Ler<string>("nome") },
            new { acessoId }, tx) ?? throw new NaoEncontrado("Acesso não encontrado.");
        await c.ExecutarAsync("DELETE FROM empresa_acessos WHERE id = @acessoId", new { acessoId }, tx);
        await Registro.GravarAsync(c, u, new("carteira.removida", "empresa",
            $"{a.Nome} removido(a) {(a.Tipo == "carteira" ? "da carteira" : "dos acessos liberados")}.", a.EmpresaId.ToString(), a.EmpresaId,
            Antes: new Dictionary<string, object?> { ["usuario"] = a.Nome, ["tipo"] = a.Tipo, ["area"] = a.Area }), tx);
        await tx.CommitAsync();
    }

    public async Task<int> ContarSemResponsavelAsync(UsuarioLogado u)
    {
        if (!u.EhAdmin) return 0;
        await using var c = await bd.AbrirAsync();
        return await c.EscalarAsync<int>("""
            SELECT count(*)::int FROM empresas e WHERE e.situacao = 'ativa'
              AND NOT EXISTS (SELECT 1 FROM empresa_acessos a WHERE a.empresa_id = e.id AND a.tipo = 'carteira')
            """);
    }
}
