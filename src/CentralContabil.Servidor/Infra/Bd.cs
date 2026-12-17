using System.Collections;
using Npgsql;

namespace CentralContabil.Servidor.Infra;

/// <summary>Acesso ao PostgreSQL com SQL explícito (Npgsql), sem mágica.</summary>
public sealed class Bd(NpgsqlDataSource fonte)
{
    public NpgsqlDataSource Fonte => fonte;
    public async Task<NpgsqlConnection> AbrirAsync() => await fonte.OpenConnectionAsync();
}

public static class ExtensoesBd
{
    /// <summary>Adiciona parâmetros a partir de um objeto anônimo ou de um dicionário.</summary>
    private static void Parametros(NpgsqlCommand cmd, object? args)
    {
        if (args is null) return;
        if (args is IDictionary dic)
        {
            foreach (DictionaryEntry e in dic) cmd.Parameters.AddWithValue((string)e.Key, e.Value ?? DBNull.Value);
            return;
        }
        foreach (var p in args.GetType().GetProperties())
            cmd.Parameters.AddWithValue(p.Name, p.GetValue(args) ?? DBNull.Value);
    }

    private static NpgsqlCommand Comando(NpgsqlConnection c, string sql, object? args, NpgsqlTransaction? tx)
    {
        var cmd = new NpgsqlCommand(sql, c, tx);
        Parametros(cmd, args);
        return cmd;
    }

    public static async Task<List<T>> ListarAsync<T>(this NpgsqlConnection c, string sql, Func<NpgsqlDataReader, T> mapa,
        object? args = null, NpgsqlTransaction? tx = null)
    {
        await using var cmd = Comando(c, sql, args, tx);
        await using var r = await cmd.ExecuteReaderAsync();
        var lista = new List<T>();
        while (await r.ReadAsync()) lista.Add(mapa(r));
        return lista;
    }

    public static async Task<T?> PrimeiroAsync<T>(this NpgsqlConnection c, string sql, Func<NpgsqlDataReader, T> mapa,
        object? args = null, NpgsqlTransaction? tx = null) where T : class
    {
        var l = await c.ListarAsync(sql, mapa, args, tx);
        return l.Count > 0 ? l[0] : null;
    }

    public static async Task<int> ExecutarAsync(this NpgsqlConnection c, string sql, object? args = null, NpgsqlTransaction? tx = null)
    {
        await using var cmd = Comando(c, sql, args, tx);
        return await cmd.ExecuteNonQueryAsync();
    }

    public static async Task<T?> EscalarAsync<T>(this NpgsqlConnection c, string sql, object? args = null, NpgsqlTransaction? tx = null)
    {
        await using var cmd = Comando(c, sql, args, tx);
        var v = await cmd.ExecuteScalarAsync();
        return v is null or DBNull ? default : (T)v;
    }

    // ---------------- leitura de colunas por nome
    public static T Ler<T>(this NpgsqlDataReader r, string coluna) => r.GetFieldValue<T>(r.GetOrdinal(coluna));

    public static string? Texto(this NpgsqlDataReader r, string coluna)
    {
        var i = r.GetOrdinal(coluna);
        return r.IsDBNull(i) ? null : r.GetFieldValue<string>(i);
    }

    public static Guid? GuidOuNulo(this NpgsqlDataReader r, string coluna)
    {
        var i = r.GetOrdinal(coluna);
        return r.IsDBNull(i) ? null : r.GetGuid(i);
    }

    public static DateTime? MomentoOuNulo(this NpgsqlDataReader r, string coluna)
    {
        var i = r.GetOrdinal(coluna);
        return r.IsDBNull(i) ? null : r.GetFieldValue<DateTime>(i);
    }
}
