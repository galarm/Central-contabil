using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Infra;

namespace CentralContabil.Servidor.Servicos;

/// <summary>Tudo o que o painel mostra — sempre filtrado pelo acesso do usuário.</summary>
public sealed class PainelServico(Bd bd, Relogio relogio, DocumentosServico docs, ObrigacoesServico obrig, EmpresasServico empresas, AtividadesServico atividades)
{
    public async Task<Painel> ObterAsync(UsuarioLogado u)
    {
        var atrasadas = await obrig.ListarAsync(u, situacao: "atrasadas", limite: 500);
        var semana = await obrig.ListarAsync(u, situacao: "semana", limite: 500);
        var porStatus = await docs.ContarPorStatusAsync(u);
        var recentes = await docs.ListarAsync(u, limite: 8);
        var triagemEProblemas = await docs.ListarAsync(u, limite: 12,
            extra: "d.status IN ('aguardando_identificacao','com_problema','pendente_resolucao')");
        var porResp = await obrig.ResumoPorResponsavelAsync(u);
        var semResp = await empresas.ContarSemResponsavelAsync(u);
        var ativ = await atividades.RecentesAsync(u, 15);

        var p = Acesso.Param(u);
        p["hoje"] = relogio.Hoje;
        p["semana"] = relogio.EmDias(7);
        await using var c = await bd.AbrirAsync();
        var pendencias = await c.ListarAsync($"""
            SELECT * FROM (
              SELECT e.id, e.razao_social,
                (SELECT count(*)::int FROM obrigacoes o WHERE o.empresa_id = e.id AND o.status = 'pendente' AND o.vencimento < @hoje::date) AS atrasadas,
                (SELECT count(*)::int FROM obrigacoes o WHERE o.empresa_id = e.id AND o.status = 'pendente' AND o.vencimento BETWEEN @hoje::date AND @semana::date) AS semana,
                (SELECT count(*)::int FROM documentos d WHERE d.empresa_id = e.id AND d.status IN ('com_problema','pendente_resolucao','aguardando_conferencia')) AS documentos
              FROM empresas e WHERE e.situacao = 'ativa' AND {Acesso.FiltroEmpresa(u, "e.id")}
            ) x WHERE atrasadas + semana + documentos > 0
            ORDER BY atrasadas DESC, semana DESC, documentos DESC LIMIT 10
            """, r => new EmpresaPendencia(r.Ler<Guid>("id"), r.Ler<string>("razao_social"), r.Ler<int>("atrasadas"), r.Ler<int>("semana"), r.Ler<int>("documentos")), p);

        return new Painel(atrasadas.Count, semana.Count, porStatus.GetValueOrDefault("aguardando_identificacao"),
            porStatus.GetValueOrDefault("com_problema") + porStatus.GetValueOrDefault("pendente_resolucao"), semResp,
            atrasadas.Take(10).ToList(), semana.Take(10).ToList(), recentes, triagemEProblemas, pendencias, porResp, ativ);
    }
}
