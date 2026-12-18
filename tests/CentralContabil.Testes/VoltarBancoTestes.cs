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

    [FatoComBanco] public async Task LimpezaGuardaSoAsMaisRecentesENaoMexeEmOutrosBancos()
    {
        var env = Ambiente.LerArquivoEnv(Ambiente.AcharEnv(AppContext.BaseDirectory)!);
        var nome = "central_teste_limpeza";
        var conexao = new NpgsqlConnectionStringBuilder(BancoDeTeste.Conexao()!) { Database = nome, Pooling = false }.ConnectionString;
        var manutencao = new NpgsqlConnectionStringBuilder(conexao) { Database = "postgres" }.ConnectionString;
        var pasta = Path.Combine(Path.GetTempPath(), "central-limpeza-" + Guid.NewGuid().ToString("N"));
        var amb = new Ambiente { ConexaoBanco = conexao, PastaArmazenamento = pasta, PastaDados = pasta, Valores = env };

        async Task Sql(string sql) { await using var c = new NpgsqlConnection(manutencao); await c.OpenAsync(); await c.ExecutarAsync(sql); }
        async Task<List<string>> Bancos() { await using var c = new NpgsqlConnection(manutencao); await c.OpenAsync();
            return await c.ListarAsync($"SELECT datname FROM pg_database WHERE datname LIKE '{nome}%' ORDER BY 1", r => r.GetString(0)); }
        async Task Limpar() { foreach (var b in await Bancos()) await Sql($"DROP DATABASE IF EXISTS \"{b}\" WITH (FORCE)"); }

        string[] falhou = ["20270101_100000", "20270102_100000", "20270103_100000", "20270104_100000", "20270105_100000"];
        await Limpar();
        try
        {
            foreach (var f in falhou) await Sql($"CREATE DATABASE {nome}_falhou_{f}");
            await Sql($"CREATE DATABASE {nome}_falhou_manual");   // fora do formato: não pode ser apagado
            await Sql($"CREATE DATABASE {nome}x_falhou_20270101_000000"); // outro banco: não pode ser apagado
            Directory.CreateDirectory(pasta);
            for (var i = 1; i <= 12; i++) await File.WriteAllTextAsync(Path.Combine(pasta, $"202701{i:00}_100000_abc1234.dump"), "x");
            await File.WriteAllTextAsync(Path.Combine(pasta, "leia-me.txt"), "não é cópia");

            Assert.Equal(0, await Backup.LimparCopiasAsync(amb, pasta));

            var bancos = await Bancos();
            Assert.Equal([$"{nome}_falhou_20270103_100000", $"{nome}_falhou_20270104_100000", $"{nome}_falhou_20270105_100000", $"{nome}_falhou_manual"],
                bancos.Where(b => b.StartsWith(nome + "_", StringComparison.Ordinal)).ToArray());
            Assert.Contains($"{nome}x_falhou_20270101_000000", bancos);
            var dumps = Directory.GetFiles(pasta, "*.dump").Select(Path.GetFileName).OrderBy(n => n).ToList();
            Assert.Equal(10, dumps.Count);
            Assert.Equal("20270103_100000_abc1234.dump", dumps[0]); // as 2 mais antigas saíram
            Assert.True(File.Exists(Path.Combine(pasta, "leia-me.txt")));

            // --bancos 0 apaga todas as cópias no formato (o que você pediu para os bancos de teste de hoje).
            await Backup.LimparCopiasAsync(amb, pasta, 0, 10);
            Assert.DoesNotContain(await Bancos(), b => System.Text.RegularExpressions.Regex.IsMatch(b, $"^{nome}_falhou_\\d{{8}}_\\d{{6}}$"));
        }
        finally
        {
            await Sql($"DROP DATABASE IF EXISTS {nome}x_falhou_20270101_000000 WITH (FORCE)");
            await Limpar();
            try { Directory.Delete(pasta, true); } catch (IOException) { }
        }
    }
}
