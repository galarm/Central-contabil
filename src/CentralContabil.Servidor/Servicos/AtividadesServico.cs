using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Infra;
using Npgsql;

namespace CentralContabil.Servidor.Servicos;

public sealed class AtividadesServico(Bd bd)
{
    /// <summary>Lê uma linha de "SELECT *, antes::text AS antes_t, depois::text AS depois_t FROM atividades".</summary>
    public static AtividadeDto Ler(NpgsqlDataReader r) =>
        new(r.Ler<long>("id"), r.Ler<DateTime>("criado_em"), r.Texto("usuario_nome"), r.Ler<string>("acao"), r.Ler<string>("entidade"),
            r.Ler<string>("descricao"), r.Texto("antes_t"), r.Texto("depois_t"));

    public static readonly string[] Entidades = ["empresa", "documento", "obrigacao", "regra_obrigacao", "usuario", "sessao", "simulacao", "feriado"];

    public async Task<List<AtividadeDto>> RecentesAsync(UsuarioLogado u, int limite, string? busca = null, string? entidade = null)
    {
        var p = Acesso.Param(u);
        p["limite"] = Math.Clamp(limite, 1, 1000);
        var cond = new List<string> { Acesso.FiltroAtividade(u, "a") };
        if (!string.IsNullOrWhiteSpace(busca)) { p["busca"] = $"%{busca.Trim()}%"; cond.Add("(a.descricao ILIKE @busca OR a.usuario_nome ILIKE @busca)"); }
        if (entidade is not null && Entidades.Contains(entidade)) { p["entidade"] = entidade; cond.Add("a.entidade = @entidade"); }
        await using var c = await bd.AbrirAsync();
        return await c.ListarAsync($"""
            SELECT a.*, a.antes::text AS antes_t, a.depois::text AS depois_t FROM atividades a
            WHERE {string.Join(" AND ", cond)} ORDER BY a.criado_em DESC, a.id DESC LIMIT @limite
            """, Ler, p);
    }
}
