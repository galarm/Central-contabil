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

/// <summary>Backup diário: banco + arquivos, conferência da cópia e cópia fora do computador.</summary>
public class BackupDiarioTestes
{
    [FatoComBanco] public async Task FazConfereECopiaParaFora()
    {
        var env = Ambiente.LerArquivoEnv(Ambiente.AcharEnv(AppContext.BaseDirectory)!);
        var nome = "central_teste_backup_diario";
        var conexao = new NpgsqlConnectionStringBuilder(BancoDeTeste.Conexao()!) { Database = nome, Pooling = false }.ConnectionString;
        var manutencao = new NpgsqlConnectionStringBuilder(conexao) { Database = "postgres" }.ConnectionString;
        var raiz = Path.Combine(Path.GetTempPath(), "central-backup-" + Guid.NewGuid().ToString("N"));
        var armazenamento = Path.Combine(raiz, "armazenamento");
        Directory.CreateDirectory(Path.Combine(armazenamento, "definitivo", "empresa-x"));
        await File.WriteAllTextAsync(Path.Combine(armazenamento, "definitivo", "empresa-x", "nota.pdf"), "PDF FICTÍCIO");
        var amb = new Ambiente { ConexaoBanco = conexao, PastaArmazenamento = armazenamento, PastaDados = raiz, Valores = env };
        async Task Sql(string cs, string sql) { await using var c = new NpgsqlConnection(cs); await c.OpenAsync(); await c.ExecutarAsync(sql); }

        await Sql(manutencao, $"DROP DATABASE IF EXISTS {nome} WITH (FORCE)");
        try
        {
            await Sql(manutencao, $"CREATE DATABASE {nome}");
            await Sql(conexao, "CREATE TABLE t (x int); INSERT INTO t VALUES (42);");

            // Com cópia para fora: tudo igual nos dois lugares.
            var fora = Path.Combine(raiz, "hd-externo");
            Assert.Equal(0, Backup.BackupDiario(amb, Path.Combine(raiz, "diario"), fora));
            var local = Assert.Single(Directory.GetDirectories(Path.Combine(raiz, "diario")));
            Assert.True(new FileInfo(Path.Combine(local, "banco.dump")).Length > 0);
            Assert.True(File.Exists(Path.Combine(local, "arquivos", "definitivo", "empresa-x", "nota.pdf")));
            var copia = Path.Combine(fora, "CentralContabil-backups", Path.GetFileName(local));
            Assert.Equal(Directory.GetFiles(local, "*", SearchOption.AllDirectories).Length, Directory.GetFiles(copia, "*", SearchOption.AllDirectories).Length);
            Assert.Equal("PDF FICTÍCIO", await File.ReadAllTextAsync(Path.Combine(copia, "arquivos", "definitivo", "empresa-x", "nota.pdf")));

            // Destino de fora inacessível (é um arquivo, não uma pasta): backup local fica, resultado 2.
            await Task.Delay(1100); // pasta nova (o nome é por segundo)
            var bloqueado = Path.Combine(raiz, "nao-e-pasta");
            await File.WriteAllTextAsync(bloqueado, "x");
            Assert.Equal(2, Backup.BackupDiario(amb, Path.Combine(raiz, "diario"), bloqueado));
            Assert.Equal(2, Directory.GetDirectories(Path.Combine(raiz, "diario")).Length);

            // Sem pasta de fora configurada: só local, resultado 0.
            await Task.Delay(1100);
            Assert.Equal(0, Backup.BackupDiario(amb, Path.Combine(raiz, "diario"), null));
        }
        finally
        {
            await Sql(manutencao, $"DROP DATABASE IF EXISTS {nome} WITH (FORCE)");
            try { Directory.Delete(raiz, true); } catch (IOException) { }
        }
    }

    [Fact] public void AgendamentoDiarioRodaQuandoOComputadorLigarESemSenha()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "CentralContabil.slnx"))) d = d.Parent;
        var ps = File.ReadAllText(Path.Combine(d!.FullName, "ferramentas", "agendar-backup.ps1"));
        Assert.Contains("New-ScheduledTaskTrigger -Daily", ps);
        Assert.Contains("-StartWhenAvailable", ps);
        Assert.Contains("backup-diario.bat", ps);
        Assert.DoesNotContain("-Password", ps);
        Assert.DoesNotContain("-RunLevel Highest", ps);
        var bat = File.ReadAllText(Path.Combine(d.FullName, "backup-diario.bat"));
        Assert.Contains("backup-diario >> %LOG%", bat);
        Assert.Contains("BACKUP_FALHOU", bat);
    }
}
