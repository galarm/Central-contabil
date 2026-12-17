using System.Text.Json;
using CentralContabil.Dominio;
using Npgsql;

namespace CentralContabil.Servidor.Infra;

public sealed record NovaAtividade(
    string Acao, string Entidade, string Descricao,
    string? EntidadeId = null, Guid? EmpresaId = null, Guid? DocumentoId = null,
    IDictionary<string, object?>? Antes = null, IDictionary<string, object?>? Depois = null);

/// <summary>Registro de atividades (auditoria simples). Só insere — o banco bloqueia UPDATE e DELETE.</summary>
public static class Registro
{
    private static string? Json(IDictionary<string, object?>? d) =>
        d is null ? null : JsonSerializer.Serialize(Auditoria.Limpar(d));

    public static Task GravarAsync(NpgsqlConnection c, UsuarioLogado? u, NovaAtividade a, NpgsqlTransaction? tx = null) =>
        c.ExecutarAsync("""
            INSERT INTO atividades (usuario_id, usuario_nome, acao, entidade, entidade_id, empresa_id, documento_id, descricao, antes, depois)
            VALUES (@uid, @unome, @acao, @entidade, @eid, @empresa, @documento, @descricao, @antes::jsonb, @depois::jsonb)
            """,
            new Dictionary<string, object?>
            {
                ["uid"] = (object?)u?.Id ?? DBNull.Value,
                ["unome"] = u?.Nome ?? "Sistema",
                ["acao"] = a.Acao,
                ["entidade"] = a.Entidade,
                ["eid"] = a.EntidadeId,
                ["empresa"] = (object?)a.EmpresaId ?? DBNull.Value,
                ["documento"] = (object?)a.DocumentoId ?? DBNull.Value,
                ["descricao"] = a.Descricao,
                ["antes"] = Json(a.Antes),
                ["depois"] = Json(a.Depois),
            }, tx);

    /// <summary>Converte a linha atual de um leitor em dicionário (para "antes/depois").</summary>
    public static Dictionary<string, object?> Linha(NpgsqlDataReader r)
    {
        var d = new Dictionary<string, object?>();
        for (var i = 0; i < r.FieldCount; i++) d[ParaCamel(r.GetName(i))] = r.IsDBNull(i) ? null : r.GetValue(i);
        return d;
    }

    private static string ParaCamel(string snake)
    {
        var partes = snake.Split('_');
        return partes[0] + string.Concat(partes.Skip(1).Select(p => p.Length == 0 ? "" : char.ToUpperInvariant(p[0]) + p[1..]));
    }
}
