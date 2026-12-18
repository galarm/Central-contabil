using CentralContabil.Servidor.Infra;
using Npgsql;

namespace CentralContabil.Testes;

/// <summary>
/// A cópia feita antes de atualizar o banco e a volta para ela, num banco descartável só deste teste
/// (usa o mesmo servidor PostgreSQL do TEST_DATABASE_URL e o PG_BIN_DIR do .env).
/// </summary>
public class VoltarBancoTestes
{
    [FatoComBanco] public async Task CopiaAntesDeAtualizarVoltaOBancoExatamenteComoEstava()
    {
        var env = Ambiente.LerArquivoEnv(Ambiente.AcharEnv(AppContext.BaseDirectory)!);
        var nome = "central_teste_volta_banco";
        var conexao = new NpgsqlConnectionStringBuilder(BancoDeTeste.Conexao()!) { Database = nome, Pooling = false }.ConnectionString;
        var manutencao = new NpgsqlConnectionStringBuilder(conexao) { Database = "postgres" }.ConnectionString;
        var pasta = Path.Combine(Path.GetTempPath(), "central-volta-" + Guid.NewGuid().ToString("N"));
        var amb = new Ambiente { ConexaoBanco = conexao, PastaArmazenamento = pasta, PastaDados = pasta, Valores = env };

        async Task Sql(string cs, string sql) { await using var c = new NpgsqlConnection(cs); await c.OpenAsync(); await c.ExecutarAsync(sql); }
        async Task<List<string>> Bancos() { await using var c = new NpgsqlConnection(manutencao); await c.OpenAsync();
            return await c.ListarAsync($"SELECT datname FROM pg_database WHERE datname LIKE '{nome}%' ORDER BY 1", r => r.GetString(0)); }
        async Task Limpar() { foreach (var b in await Bancos()) await Sql(manutencao, $"DROP DATABASE IF EXISTS \"{b}\" WITH (FORCE)"); }

        await Limpar();
        try
        {
            await Sql(manutencao, $"CREATE DATABASE {nome}");
            await Sql(conexao, "CREATE TABLE antes (x int); INSERT INTO antes VALUES (1), (2);");
            var arquivo = Path.Combine(pasta, "antes.dump");
            Assert.Equal(0, Backup.CopiarBanco(amb, arquivo));

            // "Migração" que mexe no banco: muda dados e cria uma tabela nova.
            await Sql(conexao, "INSERT INTO antes VALUES (3); CREATE TABLE depois (y int);");

            Assert.Equal(0, await Backup.VoltarBancoAsync(amb, arquivo));

            await using (var c = new NpgsqlConnection(conexao))
            {
                await c.OpenAsync();
                Assert.Equal(2L, await c.EscalarAsync<long>("SELECT count(*) FROM antes"));
                Assert.True(await c.EscalarAsync<bool>("SELECT to_regclass('public.depois') IS NULL"));
            }
            // O banco com a atualização que falhou não é apagado: fica guardado com outro nome.
            var bancos = await Bancos();
            Assert.Contains(bancos, b => b.StartsWith(nome + "_falhou_", StringComparison.Ordinal));
            Assert.DoesNotContain(nome + "_restaurando", bancos);

            // Cópia inexistente: não mexe em nada.
            Assert.Equal(1, await Backup.VoltarBancoAsync(amb, Path.Combine(pasta, "nao-existe.dump")));
        }
        finally
        {
            await Limpar();
            try { Directory.Delete(pasta, true); } catch (IOException) { }
        }
    }
}
