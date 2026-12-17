using Npgsql;

namespace CentralContabil.Servidor.Infra;

public sealed record UsuarioLogado(Guid Id, string Nome, string Email, string Perfil)
{
    public bool EhAdmin => Perfil == "admin";
}

/// <summary>
/// REGRA CENTRAL DE ACESSO POR EMPRESA.
///  - admin: vê e gerencia tudo.
///  - colaborador: só as empresas da carteira dele ou liberadas a ele (tabela empresa_acessos).
/// Toda consulta de empresas, documentos, obrigações e atividades usa estes filtros.
/// Os filtros usam o parâmetro @acesso_usuario — passe sempre <see cref="Param"/>.
/// </summary>
public static class Acesso
{
    public const string ParametroUsuario = "acesso_usuario";

    /// <summary>Condição SQL para uma coluna de empresa (ex.: "o.empresa_id").</summary>
    public static string FiltroEmpresa(UsuarioLogado u, string colunaEmpresa) =>
        u.EhAdmin ? "true"
            : $"{colunaEmpresa} IN (SELECT ea.empresa_id FROM empresa_acessos ea WHERE ea.usuario_id = @{ParametroUsuario})";

    /// <summary>Documentos: os das empresas acessíveis; os SEM empresa só para admin ou para quem enviou.</summary>
    public static string FiltroDocumento(UsuarioLogado u, string alias = "d") =>
        u.EhAdmin ? "true"
            : $"({FiltroEmpresa(u, alias + ".empresa_id")} OR ({alias}.empresa_id IS NULL AND {alias}.criado_por = @{ParametroUsuario}))";

    /// <summary>Atividades: das empresas acessíveis e dos documentos sem empresa que o próprio usuário enviou.</summary>
    public static string FiltroAtividade(UsuarioLogado u, string alias = "a") =>
        u.EhAdmin ? "true"
            : $"({FiltroEmpresa(u, alias + ".empresa_id")} OR ({alias}.empresa_id IS NULL AND {alias}.documento_id IN " +
              $"(SELECT dd.id FROM documentos dd WHERE dd.empresa_id IS NULL AND dd.criado_por = @{ParametroUsuario})))";

    public static Dictionary<string, object?> Param(UsuarioLogado u) => new() { [ParametroUsuario] = u.Id };

    public static async Task<bool> PodeAcessarEmpresaAsync(NpgsqlConnection c, UsuarioLogado u, Guid empresaId, NpgsqlTransaction? tx = null) =>
        u.EhAdmin || await c.EscalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM empresa_acessos WHERE usuario_id = @u AND empresa_id = @e)",
            new { u = u.Id, e = empresaId }, tx);

    public static async Task ExigirEmpresaAsync(NpgsqlConnection c, UsuarioLogado u, Guid empresaId, NpgsqlTransaction? tx = null)
    {
        if (!await PodeAcessarEmpresaAsync(c, u, empresaId, tx)) throw new ErroAcesso();
    }

    public static void ExigirAdmin(UsuarioLogado u)
    {
        if (!u.EhAdmin) throw new ErroAcesso("Somente administradores podem fazer isso.");
    }
}
