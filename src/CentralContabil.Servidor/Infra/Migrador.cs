using System.Reflection;
using Npgsql;

namespace CentralContabil.Servidor.Infra;

/// <summary>Aplica as migrações SQL versionadas (pasta Banco/Migracoes), uma vez cada, em ordem.</summary>
public static class Migrador
{
    public static async Task<List<string>> AplicarAsync(string conexao)
    {
        await using var c = new NpgsqlConnection(conexao);
        await c.OpenAsync();
        await c.ExecutarAsync("""
            CREATE TABLE IF NOT EXISTS schema_migracoes (
              versao text PRIMARY KEY,
              aplicada_em timestamptz NOT NULL DEFAULT now())
            """);
        if (await c.EscalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM information_schema.schemata WHERE schema_name = 'drizzle')"))
            throw new InvalidOperationException(
                "Este banco ainda tem as tabelas da versão antiga (Next.js). Rode o limpar-versao-antiga.bat antes.");

        var aplicadas = (await c.ListarAsync("SELECT versao FROM schema_migracoes", r => r.GetString(0))).ToHashSet();
        var asm = Assembly.GetExecutingAssembly();
        var recursos = asm.GetManifestResourceNames().Where(n => n.EndsWith(".sql")).OrderBy(n => n, StringComparer.Ordinal);
        var novas = new List<string>();
        foreach (var nome in recursos)
        {
            var versao = nome.Split(".Migracoes.")[^1];
            if (aplicadas.Contains(versao)) continue;
            await using var s = asm.GetManifestResourceStream(nome)!;
            var sql = await new StreamReader(s).ReadToEndAsync();
            await using var tx = await c.BeginTransactionAsync();
            await c.ExecutarAsync(sql, null, tx);
            await c.ExecutarAsync("INSERT INTO schema_migracoes (versao) VALUES (@versao)", new { versao }, tx);
            await tx.CommitAsync();
            novas.Add(versao);
        }
        return novas;
    }

    /// <summary>Cria o banco se ele ainda não existir.</summary>
    public static async Task<bool> CriarBancoAsync(string conexao)
    {
        var b = new NpgsqlConnectionStringBuilder(conexao);
        var nome = b.Database ?? throw new InvalidOperationException("Banco sem nome.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(nome, "^[A-Za-z0-9_]+$")) throw new InvalidOperationException($"Nome de banco inválido: {nome}");
        b.Database = "postgres";
        await using var c = new NpgsqlConnection(b.ConnectionString);
        await c.OpenAsync();
        if (await c.EscalarAsync<int?>("SELECT 1 FROM pg_database WHERE datname = @nome", new { nome }) == 1) return false;
        await c.ExecutarAsync($"CREATE DATABASE \"{nome}\"");
        return true;
    }

    /// <summary>
    /// Remove as tabelas da versão antiga (Next.js), só se o esquema "drizzle" existir —
    /// é a marca de que o banco é daquela versão.
    /// </summary>
    public static async Task<bool> RemoverVersaoAntigaAsync(string conexao)
    {
        await using var c = new NpgsqlConnection(conexao);
        await c.OpenAsync();
        if (!await c.EscalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM information_schema.schemata WHERE schema_name = 'drizzle')"))
            return false;
        await c.ExecutarAsync("DROP SCHEMA public CASCADE; CREATE SCHEMA public; DROP SCHEMA drizzle CASCADE;");
        return true;
    }
}
