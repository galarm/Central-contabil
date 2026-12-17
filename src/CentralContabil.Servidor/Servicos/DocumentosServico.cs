using System.Security.Cryptography;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Antivirus;
using CentralContabil.Servidor.Infra;
using Npgsql;

namespace CentralContabil.Servidor.Servicos;

public sealed record DadosEnvio(Guid? EmpresaId, string Tipo, string? Competencia, string CanalOrigem, string? EnviadoPor, string? Observacao);

public sealed class DocumentosServico(Bd bd, Armazenamento armazenamento, Func<IAntivirus> antivirus, Ambiente ambiente)
{
    private static string? Vazio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string? ValidarCompetencia(string? c)
    {
        c = Vazio(c);
        if (c is not null && !Vencimento.CompetenciaValida(c)) throw new ErroValidacao("Competência inválida (use AAAA-MM).");
        return c;
    }

    private static Task GravarAsync(NpgsqlConnection c, UsuarioLogado? u, Guid docId, Guid? empresaId, string acao, string descricao,
        IDictionary<string, object?>? antes, IDictionary<string, object?>? depois, NpgsqlTransaction? tx = null) =>
        Registro.GravarAsync(c, u, new(acao, "documento", descricao, docId.ToString(), empresaId, docId, antes, depois), tx);

    /// <summary>
    /// Envio manual. Fluxo: grava na quarentena → valida o tipo real → antivírus →
    /// só se estiver limpo vai para o armazenamento definitivo.
    /// </summary>
    public async Task<ResultadoEnvio> EnviarAsync(UsuarioLogado u, string nomeArquivo, byte[] conteudo, DadosEnvio d)
    {
        if (!Rotulos.TiposDocumento.ContainsKey(d.Tipo ?? "")) throw new ErroValidacao("Tipo de documento inválido.");
        if (!Rotulos.Canais.ContainsKey(d.CanalOrigem ?? "")) throw new ErroValidacao("Canal de origem inválido.");
        var competencia = ValidarCompetencia(d.Competencia);
        if (conteudo.Length == 0) throw new ErroValidacao("O arquivo está vazio.");
        if (conteudo.LongLength > ambiente.MaxUploadMb * 1024L * 1024L) throw new ErroValidacao($"Arquivo maior que o limite de {ambiente.MaxUploadMb} MB.");

        var nomeOriginal = Path.GetFileName((nomeArquivo ?? "arquivo").Replace('\\', '/'));
        if (nomeOriginal.Length > 200) nomeOriginal = nomeOriginal[^200..];
        if (nomeOriginal.Length == 0) nomeOriginal = "arquivo";
        var sha = Convert.ToHexString(SHA256.HashData(conteudo)).ToLowerInvariant();
        var id = Guid.NewGuid();
        var nomeInterno = Guid.NewGuid().ToString("D");

        await using var c = await bd.AbrirAsync();
        if (d.EmpresaId is { } eid) await Acesso.ExigirEmpresaAsync(c, u, eid);

        var original = await c.PrimeiroAsync("SELECT id, empresa_id, nome_original FROM documentos WHERE sha256 = @sha ORDER BY criado_em LIMIT 1",
            r => new { Id = r.Ler<Guid>("id"), EmpresaId = r.GuidOuNulo("empresa_id"), Nome = r.Ler<string>("nome_original") }, new { sha });

        await using (var tx = await c.BeginTransactionAsync())
        {
            await c.ExecutarAsync("""
                INSERT INTO documentos (id, empresa_id, tipo, competencia, canal_origem, enviado_por, observacao, nome_original, tamanho,
                  sha256, duplicado_de, nome_arquivo_interno, criado_por)
                VALUES (@id, @empresa, @tipo, @comp, @canal, @enviadoPor, @obs, @nome, @tamanho, @sha, @dup, @interno, @criadoPor)
                """, new Dictionary<string, object?>
                {
                    ["id"] = id, ["empresa"] = (object?)d.EmpresaId ?? DBNull.Value, ["tipo"] = d.Tipo, ["comp"] = competencia,
                    ["canal"] = d.CanalOrigem, ["enviadoPor"] = Vazio(d.EnviadoPor), ["obs"] = Vazio(d.Observacao), ["nome"] = nomeOriginal,
                    ["tamanho"] = conteudo.LongLength, ["sha"] = sha, ["dup"] = (object?)original?.Id ?? DBNull.Value,
                    ["interno"] = nomeInterno, ["criadoPor"] = u.Id,
                }, tx);
            await GravarAsync(c, u, id, d.EmpresaId, "documento.recebido",
                $"Documento \"{nomeOriginal}\" recebido via {Rotulos.De(Rotulos.Canais, d.CanalOrigem)}{(Vazio(d.EnviadoPor) is { } ep ? $" (enviado por {ep})" : "")}.",
                null, new Dictionary<string, object?>
                {
                    ["nomeOriginal"] = nomeOriginal, ["tipo"] = d.Tipo, ["competencia"] = competencia, ["canalOrigem"] = d.CanalOrigem,
                    ["tamanho"] = conteudo.LongLength, ["sha256"] = sha, ["status"] = "recebido", ["local"] = "quarentena",
                }, tx);
            await tx.CommitAsync();
        }

        Guid? dupId = null;
        string? dupDescricao = null;
        if (original is not null)
        {
            var visivel = original.EmpresaId is { } oe ? await Acesso.PodeAcessarEmpresaAsync(c, u, oe) : u.EhAdmin;
            dupId = visivel ? original.Id : null;
            dupDescricao = visivel
                ? $"Este arquivo é idêntico a \"{original.Nome}\", já recebido antes."
                : "Já existe um arquivo idêntico no sistema (de uma empresa que você não acessa).";
        }

        // Quarentena. Se o Windows/Defender bloquear a gravação, o arquivo é tratado como ameaça.
        try
        {
            await armazenamento.GravarNaQuarentenaAsync(nomeInterno, conteudo);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            var detalhe = $"Gravação bloqueada ({e.GetType().Name}) — provável ação do antivírus em tempo real.";
            await ConcluirVerificacaoAsync(c, null, id, "infectado", detalhe);
            return new ResultadoEnvio(id, "infectado", detalhe, dupId, dupDescricao);
        }

        var (verif, msg) = await ProcessarQuarentenaAsync(c, id, conteudo);
        return new ResultadoEnvio(id, verif, msg, dupId, dupDescricao);
    }

    private async Task<(string Verificacao, string Mensagem)> ProcessarQuarentenaAsync(NpgsqlConnection c, Guid id, byte[] conteudo)
    {
        var doc = await c.PrimeiroAsync("SELECT nome_original, nome_arquivo_interno FROM documentos WHERE id = @id",
            r => new { Nome = r.Ler<string>("nome_original"), Interno = r.Ler<string>("nome_arquivo_interno") }, new { id })!;
        var tipo = TipoArquivo.Validar(doc!.Nome, conteudo);
        if (!tipo.Ok)
        {
            await ConcluirVerificacaoAsync(c, null, id, "rejeitado", tipo.Motivo!);
            return ("rejeitado", tipo.Motivo!);
        }
        await c.ExecutarAsync("UPDATE documentos SET mime = @mime WHERE id = @id", new { mime = tipo.Mime, id });

        var av = antivirus();
        ResultadoVerificacao r;
        try { r = await av.VerificarAsync(armazenamento.Caminho("quarentena", doc.Interno)); }
        catch (Exception e) { r = new("indisponivel", $"Falha ao chamar o antivírus: {e.Message}"); }
        await ConcluirVerificacaoAsync(c, null, id, r.Status, $"{av.Nome}: {r.Detalhe}");
        return (r.Status, r.Detalhe);
    }

    /// <summary>Aplica o resultado da verificação: só "limpo" sai da quarentena.</summary>
    private async Task ConcluirVerificacaoAsync(NpgsqlConnection c, UsuarioLogado? u, Guid id, string verificacao, string detalhe)
    {
        var doc = await c.PrimeiroAsync("SELECT empresa_id, nome_arquivo_interno, verificacao, status, local FROM documentos WHERE id = @id",
            r => new { EmpresaId = r.GuidOuNulo("empresa_id"), Interno = r.Ler<string>("nome_arquivo_interno"), Verificacao = r.Ler<string>("verificacao"),
                Status = r.Ler<string>("status"), Local = r.Ler<string>("local") }, new { id })!;
        if (verificacao == "limpo") armazenamento.MoverParaDefinitivo(doc!.Interno);
        var novoStatus = verificacao switch
        {
            "limpo" => doc!.EmpresaId is null ? "aguardando_identificacao" : "vinculado",
            "indisponivel" => "pendente_resolucao",
            _ => "com_problema",
        };
        var local = verificacao == "limpo" ? "definitivo" : "quarentena";
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecutarAsync("""
            UPDATE documentos SET verificacao = @v, verificacao_detalhe = @det, status = @s, local = @local, atualizado_em = now() WHERE id = @id
            """, new { v = verificacao, det = detalhe, s = novoStatus, local, id }, tx);
        var texto = verificacao switch
        {
            "limpo" => "Arquivo liberado pela verificação e movido para o armazenamento definitivo.",
            "infectado" => "ARQUIVO BLOQUEADO: ameaça detectada. Continua em quarentena e não pode ser baixado.",
            "indisponivel" => "Antivírus indisponível: o arquivo continua em quarentena até nova verificação.",
            _ => "Arquivo recusado na validação de tipo. Continua em quarentena.",
        };
        await GravarAsync(c, u, id, doc!.EmpresaId, "documento.verificacao", $"{texto} {detalhe}",
            new Dictionary<string, object?> { ["verificacao"] = doc.Verificacao, ["status"] = doc.Status, ["local"] = doc.Local },
            new Dictionary<string, object?> { ["verificacao"] = verificacao, ["status"] = novoStatus, ["local"] = local }, tx);
        await tx.CommitAsync();
    }

    /// <summary>Nova verificação para arquivo que ficou aguardando o antivírus. Só admin.</summary>
    public async Task VerificarNovamenteAsync(UsuarioLogado u, Guid id)
    {
        Acesso.ExigirAdmin(u);
        await using var c = await bd.AbrirAsync();
        var doc = await c.PrimeiroAsync("SELECT empresa_id, verificacao, nome_arquivo_interno FROM documentos WHERE id = @id",
            r => new { EmpresaId = r.GuidOuNulo("empresa_id"), Verificacao = r.Ler<string>("verificacao"), Interno = r.Ler<string>("nome_arquivo_interno") },
            new { id }) ?? throw new NaoEncontrado("Documento não encontrado.");
        if (doc.Verificacao is not ("indisponivel" or "pendente"))
            throw new ErroValidacao("Só é possível verificar novamente arquivos que aguardam o antivírus.");
        byte[] conteudo;
        try { conteudo = await armazenamento.LerQuarentenaAsync(doc.Interno); }
        catch (IOException)
        {
            await ConcluirVerificacaoAsync(c, u, id, "infectado", "O arquivo sumiu da quarentena (provável remoção pelo antivírus).");
            return;
        }
        await GravarAsync(c, u, id, doc.EmpresaId, "documento.reverificacao", "Nova verificação de segurança solicitada.", null, null);
        await ProcessarQuarentenaAsync(c, id, conteudo);
    }

    // ------------------------------------------------------------------ consultas
    private const string ColunasResumo = """
        d.id, d.nome_original, d.tipo, d.competencia, d.status, d.verificacao, d.canal_origem, d.duplicado_de, d.criado_em,
        d.empresa_id, e.razao_social AS empresa_nome, us.nome AS criado_por_nome
        """;

    public static DocumentoResumo LerResumo(NpgsqlDataReader r) =>
        new(r.Ler<Guid>("id"), r.Ler<string>("nome_original"), r.Ler<string>("tipo"), r.Texto("competencia"), r.Ler<string>("status"),
            r.Ler<string>("verificacao"), r.Ler<string>("canal_origem"), r.GuidOuNulo("duplicado_de"), r.Ler<DateTime>("criado_em"),
            r.GuidOuNulo("empresa_id"), r.Texto("empresa_nome"), r.Ler<string>("criado_por_nome"));

    public async Task<List<DocumentoResumo>> ListarAsync(UsuarioLogado u, Guid? empresaId = null, string? competencia = null, string? tipo = null,
        string? status = null, string? nome = null, bool semEmpresa = false, int limite = 200, string? extra = null)
    {
        var p = Acesso.Param(u);
        p["limite"] = limite;
        var cond = new List<string> { Acesso.FiltroDocumento(u, "d") };
        if (empresaId is { } eid) { p["empresa"] = eid; cond.Add("d.empresa_id = @empresa"); }
        if (semEmpresa) cond.Add("d.empresa_id IS NULL");
        if (Vencimento.CompetenciaValida(competencia)) { p["comp"] = competencia; cond.Add("d.competencia = @comp"); }
        if (tipo is not null && Rotulos.TiposDocumento.ContainsKey(tipo)) { p["tipo"] = tipo; cond.Add("d.tipo = @tipo"); }
        if (StatusDocumento.Existe(status)) { p["status"] = status; cond.Add("d.status = @status"); }
        if (!string.IsNullOrWhiteSpace(nome)) { p["nome"] = $"%{nome.Trim()}%"; cond.Add("d.nome_original ILIKE @nome"); }
        if (extra is not null) cond.Add(extra);
        await using var c = await bd.AbrirAsync();
        return await c.ListarAsync($"""
            SELECT {ColunasResumo} FROM documentos d LEFT JOIN empresas e ON e.id = d.empresa_id JOIN usuarios us ON us.id = d.criado_por
            WHERE {string.Join(" AND ", cond)} ORDER BY d.criado_em DESC LIMIT @limite
            """, LerResumo, p);
    }

    private sealed record DocInterno(DocumentoDetalhe Detalhe, string Interno);

    private async Task<DocInterno?> CarregarAsync(NpgsqlConnection c, UsuarioLogado u, Guid id)
    {
        var p = Acesso.Param(u);
        p["id"] = id;
        var d = await c.PrimeiroAsync($"""
            SELECT d.*, e.razao_social AS empresa_nome, us.nome AS criado_por_nome FROM documentos d
            LEFT JOIN empresas e ON e.id = d.empresa_id JOIN usuarios us ON us.id = d.criado_por
            WHERE d.id = @id AND {Acesso.FiltroDocumento(u, "d")}
            """, r => new
        {
            Id = r.Ler<Guid>("id"), EmpresaId = r.GuidOuNulo("empresa_id"), EmpresaNome = r.Texto("empresa_nome"), Tipo = r.Ler<string>("tipo"),
            Competencia = r.Texto("competencia"), Canal = r.Ler<string>("canal_origem"), EnviadoPor = r.Texto("enviado_por"),
            Nome = r.Ler<string>("nome_original"), Tamanho = r.Ler<long>("tamanho"), Mime = r.Texto("mime"), Sha = r.Ler<string>("sha256"),
            Dup = r.GuidOuNulo("duplicado_de"), Local = r.Ler<string>("local"), Verif = r.Ler<string>("verificacao"),
            VerifDet = r.Texto("verificacao_detalhe"), Status = r.Ler<string>("status"), Obs = r.Texto("observacao"),
            CriadoPor = r.Ler<string>("criado_por_nome"), CriadoEm = r.Ler<DateTime>("criado_em"), Interno = r.Ler<string>("nome_arquivo_interno"),
        }, p);
        if (d is null) return null;
        var pi = Acesso.Param(u);
        pi["sha"] = d.Sha;
        pi["id"] = id;
        var iguais = await c.ListarAsync($"SELECT d.id, d.nome_original, d.criado_em FROM documentos d WHERE d.sha256 = @sha AND d.id <> @id AND {Acesso.FiltroDocumento(u, "d")} ORDER BY d.criado_em",
            r => new DocumentoIgual(r.Ler<Guid>("id"), r.Ler<string>("nome_original"), r.Ler<DateTime>("criado_em")), pi);
        var proximos = StatusDocumento.Proximos(d.Status, d.EmpresaId is not null, d.Verif).ToList();
        return new DocInterno(new DocumentoDetalhe(d.Id, d.EmpresaId, d.EmpresaNome, d.Tipo, d.Competencia, d.Canal, d.EnviadoPor, d.Nome, d.Tamanho,
            d.Mime, d.Sha, d.Dup, d.Local, d.Verif, d.VerifDet, d.Status, d.Obs, d.CriadoPor, d.CriadoEm, proximos, iguais), d.Interno);
    }

    /// <summary>Documento; NaoEncontrado se não existir ou se o usuário não puder vê-lo.</summary>
    public async Task<DocumentoDetalhe> ObterAsync(UsuarioLogado u, Guid id)
    {
        await using var c = await bd.AbrirAsync();
        return (await CarregarAsync(c, u, id))?.Detalhe ?? throw new NaoEncontrado("Documento não encontrado.");
    }

    public async Task<List<AtividadeDto>> LinhaDoTempoAsync(UsuarioLogado u, Guid id)
    {
        await using var c = await bd.AbrirAsync();
        _ = await CarregarAsync(c, u, id) ?? throw new NaoEncontrado("Documento não encontrado.");
        return await c.ListarAsync("SELECT *, antes::text AS antes_t, depois::text AS depois_t FROM atividades WHERE documento_id = @id ORDER BY criado_em DESC, id DESC",
            AtividadesServico.Ler, new { id });
    }

    // ------------------------------------------------------------------ ações
    public async Task MudarStatusAsync(UsuarioLogado u, Guid id, PedidoStatus p)
    {
        await using var c = await bd.AbrirAsync();
        var d = (await CarregarAsync(c, u, id))?.Detalhe ?? throw new NaoEncontrado("Documento não encontrado.");
        if (StatusDocumento.PodeMudar(d.Status, d.EmpresaId is not null, d.Verificacao, p.Status) is { } erro) throw new ErroValidacao(erro);
        var obs = Vazio(p.Comentario);
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecutarAsync("UPDATE documentos SET status = @s, atualizado_em = now() WHERE id = @id", new { s = p.Status, id }, tx);
        await GravarAsync(c, u, id, d.EmpresaId, "documento.status",
            $"Status: {StatusDocumento.Rotulos[d.Status]} → {StatusDocumento.Rotulos[p.Status]}{(obs is null ? "." : $". Comentário: {obs}")}",
            new Dictionary<string, object?> { ["status"] = d.Status }, new Dictionary<string, object?> { ["status"] = p.Status, ["comentario"] = obs }, tx);
        await tx.CommitAsync();
    }

    /// <summary>Triagem: liga um documento sem empresa a uma empresa (que o usuário acessa).</summary>
    public async Task TriarAsync(UsuarioLogado u, Guid id, PedidoTriagem p)
    {
        await using var c = await bd.AbrirAsync();
        var d = (await CarregarAsync(c, u, id))?.Detalhe ?? throw new NaoEncontrado("Documento não encontrado.");
        if (d.EmpresaId is not null) throw new ErroValidacao("Este documento já está vinculado a uma empresa.");
        if (d.Verificacao != "limpo") throw new ErroValidacao("Arquivo não liberado pela verificação de segurança.");
        await Acesso.ExigirEmpresaAsync(c, u, p.EmpresaId);
        var tipo = p.Tipo is not null && Rotulos.TiposDocumento.ContainsKey(p.Tipo) ? p.Tipo : d.Tipo;
        var competencia = ValidarCompetencia(p.Competencia) ?? d.Competencia;
        var nomeEmpresa = await c.EscalarAsync<string>("SELECT razao_social FROM empresas WHERE id = @e", new { e = p.EmpresaId })
                          ?? throw new NaoEncontrado("Empresa não encontrada.");
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecutarAsync("UPDATE documentos SET empresa_id = @e, tipo = @tipo, competencia = @comp, status = 'vinculado', atualizado_em = now() WHERE id = @id",
            new Dictionary<string, object?> { ["e"] = p.EmpresaId, ["tipo"] = tipo, ["comp"] = competencia, ["id"] = id }, tx);
        await GravarAsync(c, u, id, p.EmpresaId, "documento.triado",
            $"Triagem: empresa identificada ({nomeEmpresa}) e documento vinculado. Status: {StatusDocumento.Rotulos[d.Status]} → {StatusDocumento.Rotulos["vinculado"]}.",
            new Dictionary<string, object?> { ["empresaId"] = null, ["tipo"] = d.Tipo, ["competencia"] = d.Competencia, ["status"] = d.Status },
            new Dictionary<string, object?> { ["empresaId"] = p.EmpresaId, ["empresa"] = nomeEmpresa, ["tipo"] = tipo, ["competencia"] = competencia, ["status"] = "vinculado" }, tx);
        await tx.CommitAsync();
    }

    public async Task AtualizarDadosAsync(UsuarioLogado u, Guid id, PedidoDadosDocumento p)
    {
        await using var c = await bd.AbrirAsync();
        var d = (await CarregarAsync(c, u, id))?.Detalhe ?? throw new NaoEncontrado("Documento não encontrado.");
        if (!Rotulos.TiposDocumento.ContainsKey(p.Tipo ?? "")) throw new ErroValidacao("Tipo inválido.");
        var comp = ValidarCompetencia(p.Competencia);
        var obs = Vazio(p.Observacao);
        var antes = new Dictionary<string, object?> { ["tipo"] = d.Tipo, ["competencia"] = d.Competencia, ["observacao"] = d.Observacao };
        var depois = new Dictionary<string, object?> { ["tipo"] = p.Tipo, ["competencia"] = comp, ["observacao"] = obs };
        var dif = Auditoria.Diferenca(antes, depois);
        if (!dif.Mudou) return;
        await using var tx = await c.BeginTransactionAsync();
        await c.ExecutarAsync("UPDATE documentos SET tipo = @tipo, competencia = @comp, observacao = @obs, atualizado_em = now() WHERE id = @id",
            new Dictionary<string, object?> { ["tipo"] = p.Tipo, ["comp"] = comp, ["obs"] = obs, ["id"] = id }, tx);
        await GravarAsync(c, u, id, d.EmpresaId, "documento.alterado", "Dados do documento corrigidos.", dif.Antes, dif.Depois, tx);
        await tx.CommitAsync();
    }

    /// <summary>Arquivo para download: exige acesso, verificação limpa e armazenamento definitivo.</summary>
    public async Task<(byte[] Conteudo, string Nome, string Mime)> ArquivoAsync(UsuarioLogado u, Guid id)
    {
        await using var c = await bd.AbrirAsync();
        var d = await CarregarAsync(c, u, id) ?? throw new NaoEncontrado("Documento não encontrado.");
        if (d.Detalhe.Verificacao != "limpo" || d.Detalhe.Local != "definitivo")
            throw new ErroAcesso("Este arquivo não foi liberado pela verificação de segurança.");
        var conteudo = await armazenamento.LerDefinitivoAsync(d.Interno);
        await GravarAsync(c, u, id, d.Detalhe.EmpresaId, "documento.baixado", $"Arquivo baixado por {u.Nome}.", null, null);
        return (conteudo, d.Detalhe.NomeOriginal, d.Detalhe.Mime ?? "application/octet-stream");
    }

    public async Task<Dictionary<string, int>> ContarPorStatusAsync(UsuarioLogado u)
    {
        await using var c = await bd.AbrirAsync();
        var l = await c.ListarAsync($"SELECT d.status, count(*)::int AS n FROM documentos d WHERE {Acesso.FiltroDocumento(u, "d")} GROUP BY d.status",
            r => (Status: r.Ler<string>("status"), N: r.Ler<int>("n")), Acesso.Param(u));
        return l.ToDictionary(x => x.Status, x => x.N);
    }
}
