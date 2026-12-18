using System.Globalization;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Infra;
using Npgsql;

namespace CentralContabil.Servidor.Servicos;

/// <summary>
/// Alíquotas efetivas de CBS e IBS por empresa (do Simples) e competência, usadas para preencher a simulação.
/// Quem tem a empresa na carteira (ou é administrador) consulta e guarda; guardar de novo substitui, com o antes e o depois no registro.
/// São valores informados pelo escritório: a Central não calcula a alíquota efetiva.
/// </summary>
public sealed class AliquotasServico(Bd bd)
{
    public static readonly string[] Anexos = ["anexoI", "anexoII", "anexoIII", "anexoIV", "anexoV"];
    private static readonly HashSet<string> AnexosComIss = ["anexoIII", "anexoIV", "anexoV"];

    public static string NomeAnexo(string chave) => chave switch
    {
        "anexoI" => "Anexo I", "anexoII" => "Anexo II", "anexoIII" => "Anexo III", "anexoIV" => "Anexo IV", "anexoV" => "Anexo V", _ => chave,
    };

    /// <summary>
    /// As alíquotas da competência pedida; se não houver, as da competência anterior mais recente (o aplicativo avisa).
    /// Nenhuma guardada até ali: null.
    /// </summary>
    public async Task<AliquotasEfetivasDto?> ObterAsync(UsuarioLogado u, Guid empresaId, string competencia)
    {
        if (!Vencimento.CompetenciaValida(competencia)) throw new ErroValidacao("Competência inválida (use AAAA-MM).");
        await using var c = await bd.AbrirAsync();
        await Acesso.ExigirEmpresaAsync(c, u, empresaId);
        return await LerAsync(c, empresaId, competencia, ateACompetencia: true, null);
    }

    public async Task<List<AliquotasEfetivasDto>> ListarAsync(UsuarioLogado u, Guid empresaId)
    {
        await using var c = await bd.AbrirAsync();
        await Acesso.ExigirEmpresaAsync(c, u, empresaId);
        var comps = await c.ListarAsync("SELECT competencia FROM aliquotas_efetivas WHERE empresa_id = @empresaId ORDER BY competencia DESC",
            r => r.GetString(0), new { empresaId });
        var l = new List<AliquotasEfetivasDto>();
        foreach (var comp in comps) l.Add((await LerAsync(c, empresaId, comp, false, null))!);
        return l;
    }

    private static async Task<AliquotasEfetivasDto?> LerAsync(NpgsqlConnection c, Guid empresaId, string competencia, bool ateACompetencia, NpgsqlTransaction? tx)
    {
        var cab = await c.PrimeiroAsync($"""
            SELECT id, competencia, fator_r, impedimento_sublimite, atualizado_por_nome, atualizado_em
            FROM aliquotas_efetivas
            WHERE empresa_id = @empresaId AND competencia {(ateACompetencia ? "<=" : "=")} @competencia
            ORDER BY competencia DESC LIMIT 1
            """, r => new Cabecalho(r.Ler<Guid>("id"), r.Ler<string>("competencia"), r.Ler<bool>("fator_r"), r.Ler<bool>("impedimento_sublimite"),
                r.Ler<string>("atualizado_por_nome"), r.Ler<DateTime>("atualizado_em")), new { empresaId, competencia }, tx);
        if (cab is null) return null;
        var anexos = await c.ListarAsync("""
            SELECT anexo, p_cbs, p_ibs, p_cbs_sem_iss, p_ibs_sem_iss FROM aliquotas_efetivas_anexos WHERE aliquotas_id = @id
            """, r => new AliquotaAnexo(r.Ler<string>("anexo"), r.IsDBNull(1) ? null : r.GetDecimal(1), r.IsDBNull(2) ? null : r.GetDecimal(2),
                r.IsDBNull(3) ? null : r.GetDecimal(3), r.IsDBNull(4) ? null : r.GetDecimal(4)), new { id = cab.Id }, tx);
        anexos = anexos.OrderBy(a => Array.IndexOf(Anexos, a.Anexo)).ToList();
        return new AliquotasEfetivasDto(empresaId, cab.Competencia.Trim(), cab.FatorR, cab.Sublimite, anexos, cab.Por, cab.Em);
    }

    private sealed record Cabecalho(Guid Id, string Competencia, bool FatorR, bool Sublimite, string Por, DateTime Em);

    private static List<AliquotaAnexo> Validar(AliquotasEfetivasDados d)
    {
        var lista = new List<AliquotaAnexo>();
        foreach (var a in d.Anexos ?? [])
        {
            if (!Anexos.Contains(a.Anexo)) throw new ErroValidacao($"Anexo desconhecido: {a.Anexo}.");
            if (lista.Any(x => x.Anexo == a.Anexo)) throw new ErroValidacao($"{NomeAnexo(a.Anexo)} repetido.");
            foreach (var (valor, campo) in new[] { (a.Cbs, "CBS"), (a.Ibs, "IBS"), (a.CbsSemIss, "CBS sem redistribuição do ISS"), (a.IbsSemIss, "IBS sem redistribuição do ISS") })
            {
                if (valor is null) continue;
                if (valor < 0 || valor > 100) throw new ErroValidacao($"{NomeAnexo(a.Anexo)}, {campo}: o percentual precisa ficar entre 0 e 100.");
                if (decimal.Round(valor.Value, 4) != valor.Value) throw new ErroValidacao($"{NomeAnexo(a.Anexo)}, {campo}: use no máximo 4 casas decimais.");
            }
            if (!AnexosComIss.Contains(a.Anexo) && (a.CbsSemIss is not null || a.IbsSemIss is not null))
                throw new ErroValidacao($"{NomeAnexo(a.Anexo)} não tem o par \"sem redistribuição do ISS\" (só os anexos III, IV e V).");
            if (a.Cbs is null && a.Ibs is null && a.CbsSemIss is null && a.IbsSemIss is null) continue;
            lista.Add(a);
        }
        if (lista.Count == 0) throw new ErroValidacao("Preencha a alíquota de CBS ou de IBS de pelo menos um anexo.");
        return lista.OrderBy(a => Array.IndexOf(Anexos, a.Anexo)).ToList();
    }

    private static string P(decimal? v) => v is null ? "—" : v.Value.ToString("0.####", new CultureInfo("pt-BR")) + "%";

    private static string Resumo(IEnumerable<AliquotaAnexo> anexos) => string.Join("; ", anexos.Select(a =>
        $"{NomeAnexo(a.Anexo)} CBS {P(a.Cbs)} IBS {P(a.Ibs)}" + (a.CbsSemIss is not null || a.IbsSemIss is not null ? $" (sem ISS: CBS {P(a.CbsSemIss)} IBS {P(a.IbsSemIss)})" : "")));

    private static Dictionary<string, object?> Mapa(AliquotasEfetivasDto x) => new()
    {
        ["fatorR"] = x.FatorR, ["impedimentoSublimite"] = x.ImpedimentoSublimite,
        ["anexos"] = x.Anexos.ToDictionary(a => a.Anexo, a => (object?)new { cbs = a.Cbs, ibs = a.Ibs, cbsSemIss = a.CbsSemIss, ibsSemIss = a.IbsSemIss }),
    };

    public async Task<AliquotasEfetivasDto> SalvarAsync(UsuarioLogado u, Guid empresaId, string competencia, AliquotasEfetivasDados d)
    {
        if (!Vencimento.CompetenciaValida(competencia)) throw new ErroValidacao("Competência inválida (use AAAA-MM).");
        var anexos = Validar(d);
        await using var c = await bd.AbrirAsync();
        await using var tx = await c.BeginTransactionAsync();
        await Acesso.ExigirEmpresaAsync(c, u, empresaId, tx);

        // Só empresas do Simples (em algum dia da competência) usam alíquota efetiva de CBS/IBS do Simples.
        var historico = await c.ListarAsync("SELECT regime, inicio::text AS inicio, fim::text AS fim FROM empresa_regimes WHERE empresa_id = @empresaId",
            r => new PeriodoRegime(r.Ler<string>("regime"), r.Ler<string>("inicio"), r.Texto("fim")), new { empresaId }, tx);
        var primeiro = competencia + "-01";
        var ultimo = DateOnly.ParseExact(primeiro, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddMonths(1).AddDays(-1).ToString("yyyy-MM-dd");
        if (!new[] { Regimes.NaData(historico, primeiro), Regimes.NaData(historico, ultimo) }.Any(r => r is not null && SimulacoesServico.RegimesDoSimples.Contains(r)))
            throw new ErroValidacao($"Em {Rotulos.Competencia(competencia)} a empresa não estava no Simples Nacional: alíquota efetiva de CBS/IBS do Simples não se aplica.");

        var antes = await LerAsync(c, empresaId, competencia, false, tx);
        var id = await c.EscalarAsync<Guid>("""
            INSERT INTO aliquotas_efetivas (empresa_id, competencia, fator_r, impedimento_sublimite, atualizado_por, atualizado_por_nome)
            VALUES (@empresaId, @competencia, @fatorR, @sublimite, @usuario, @nome)
            ON CONFLICT (empresa_id, competencia) DO UPDATE SET fator_r = EXCLUDED.fator_r, impedimento_sublimite = EXCLUDED.impedimento_sublimite,
              atualizado_por = EXCLUDED.atualizado_por, atualizado_por_nome = EXCLUDED.atualizado_por_nome, atualizado_em = now()
            RETURNING id
            """, new Dictionary<string, object?>
            {
                ["empresaId"] = empresaId, ["competencia"] = competencia, ["fatorR"] = d.FatorR, ["sublimite"] = d.ImpedimentoSublimite,
                ["usuario"] = u.Id, ["nome"] = u.Nome,
            }, tx);
        await c.ExecutarAsync("DELETE FROM aliquotas_efetivas_anexos WHERE aliquotas_id = @id", new { id }, tx);
        foreach (var a in anexos)
            await c.ExecutarAsync("""
                INSERT INTO aliquotas_efetivas_anexos (aliquotas_id, anexo, p_cbs, p_ibs, p_cbs_sem_iss, p_ibs_sem_iss)
                VALUES (@id, @anexo, @cbs, @ibs, @cbsSem, @ibsSem)
                """, new Dictionary<string, object?>
                {
                    ["id"] = id, ["anexo"] = a.Anexo, ["cbs"] = a.Cbs, ["ibs"] = a.Ibs, ["cbsSem"] = a.CbsSemIss, ["ibsSem"] = a.IbsSemIss,
                }, tx);
        var depois = (await LerAsync(c, empresaId, competencia, false, tx))!;
        await Registro.GravarAsync(c, u, new("aliquotas.salvas", "empresa",
            $"Alíquotas efetivas de CBS/IBS de {Rotulos.Competencia(competencia)} {(antes is null ? "guardadas" : "alteradas")}: {Resumo(depois.Anexos)}" +
            (d.FatorR ? "; fator r ≥ 28%" : "") + (d.ImpedimentoSublimite ? "; impedida pelo sublimite" : "") + ".",
            id.ToString(), empresaId, Antes: antes is null ? null : Mapa(antes), Depois: Mapa(depois)), tx);
        await tx.CommitAsync();
        return depois;
    }
}
