using System.Diagnostics;
using Npgsql;

namespace CentralContabil.Servidor.Infra;

/// <summary>
/// Backup e restauração: banco (pg_dump/pg_restore) + pasta de arquivos.
/// A senha do banco vai para os programas do PostgreSQL por variável de ambiente, nunca pela linha de comando.
/// </summary>
public static class Backup
{
    private static string Programa(Ambiente amb, string nome)
    {
        var exe = OperatingSystem.IsWindows() ? nome + ".exe" : nome;
        return amb.Valores.TryGetValue("PG_BIN_DIR", out var dir) && dir != "" ? Path.Combine(dir, exe) : exe;
    }

    private static int Rodar(Ambiente amb, string programa, IEnumerable<string> argumentos)
    {
        var b = new NpgsqlConnectionStringBuilder(amb.ConexaoBanco);
        var psi = new ProcessStartInfo(Programa(amb, programa)) { UseShellExecute = false };
        foreach (var a in argumentos) psi.ArgumentList.Add(a);
        psi.Environment["PGPASSWORD"] = b.Password ?? "";
        try
        {
            using var p = Process.Start(psi)!;
            p.WaitForExit();
            return p.ExitCode;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Console.Error.WriteLine($"✖ Não encontrei o {programa}. Confira PG_BIN_DIR no .env.");
            return -1;
        }
    }

    private static string[] Conexao(Ambiente amb)
    {
        var b = new NpgsqlConnectionStringBuilder(amb.ConexaoBanco);
        return ["-h", b.Host ?? "localhost", "-p", b.Port.ToString(), "-U", b.Username ?? "postgres", "-d", b.Database ?? ""];
    }

    public static int Fazer(Ambiente amb, string? destinoBase)
    {
        var pasta = Path.Combine(Path.GetFullPath(destinoBase ?? "backups"), DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(pasta);
        Console.WriteLine("→ Copiando o banco...");
        if (Rodar(amb, "pg_dump", [.. Conexao(amb), "-F", "c", "-f", Path.Combine(pasta, "banco.dump")]) != 0)
        {
            Console.Error.WriteLine("✖ pg_dump falhou.");
            return 1;
        }
        if (Directory.Exists(amb.PastaArmazenamento))
        {
            Console.WriteLine("→ Copiando a pasta de arquivos (quarentena e definitivo)...");
            CopiarPasta(amb.PastaArmazenamento, Path.Combine(pasta, "arquivos"));
        }
        File.WriteAllText(Path.Combine(pasta, "LEIA-ME.txt"),
            $"Backup da Central Contábil em {DateTime.Now:dd/MM/yyyy HH:mm}\r\nPara restaurar: restaurar.bat \"{pasta}\"\r\n" +
            "ATENÇÃO: contém dados de clientes. Guarde em local protegido e faça uma cópia fora deste computador.\r\n");
        Console.WriteLine($"✔ Backup concluído em: {pasta}");
        return 0;
    }

    public static int Restaurar(Ambiente amb, string pasta)
    {
        var dump = Path.Combine(pasta, "banco.dump");
        if (!File.Exists(dump)) { Console.Error.WriteLine($"✖ Não achei {dump}"); return 1; }
        Console.WriteLine($"Vai SUBSTITUIR o banco e a pasta {amb.PastaArmazenamento} pelo backup de:\n  {pasta}");
        Console.WriteLine("Desligue o servidor antes de continuar.");
        Console.Write("Digite RESTAURAR para confirmar: ");
        if (Console.ReadLine()?.Trim() != "RESTAURAR") { Console.WriteLine("Cancelado. Nada foi alterado."); return 0; }
        if (Rodar(amb, "pg_restore", [.. Conexao(amb), "--clean", "--if-exists", "--no-owner", "--single-transaction", dump]) != 0)
        {
            Console.Error.WriteLine("✖ pg_restore falhou. O banco não foi alterado (restauração em transação única).");
            return 1;
        }
        Console.WriteLine("✔ Banco restaurado.");
        var origem = Path.Combine(pasta, "arquivos");
        if (Directory.Exists(origem))
        {
            if (Directory.Exists(amb.PastaArmazenamento))
            {
                // Nada é apagado: a pasta atual é guardada ao lado, com outro nome.
                var guardada = $"{amb.PastaArmazenamento}_antes_da_restauracao_{DateTime.Now:yyyyMMdd_HHmmss}";
                Directory.Move(amb.PastaArmazenamento, guardada);
                Console.WriteLine($"- Pasta de arquivos atual guardada em: {guardada}");
            }
            CopiarPasta(origem, amb.PastaArmazenamento);
            Console.WriteLine("✔ Arquivos restaurados.");
        }
        return 0;
    }

    // ------------------------------------------------------------------ usado pelo atualizar-do-github.bat

    /// <summary>Cópia só do banco (pg_dump), feita logo antes de atualizar o banco para a versão nova.</summary>
    public static int CopiarBanco(Ambiente amb, string arquivo)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(arquivo))!);
        if (Rodar(amb, "pg_dump", [.. Conexao(amb), "-F", "c", "-f", arquivo]) != 0 || !File.Exists(arquivo) || new FileInfo(arquivo).Length == 0)
        {
            Console.Error.WriteLine("✖ Não consegui copiar o banco (pg_dump).");
            return 1;
        }
        Console.WriteLine($"✔ Cópia do banco antes da atualização: {arquivo}");
        return 0;
    }

    /// <summary>
    /// Volta o banco para a cópia feita antes da atualização, sem perguntar (o servidor já está desligado).
    /// Seguro: a cópia é restaurada num banco NOVO; só se der tudo certo os nomes são trocados.
    /// O banco com a atualização que falhou não é apagado: fica guardado com o nome {banco}_falhou_{data}.
    /// </summary>
    public static async Task<int> VoltarBancoAsync(Ambiente amb, string arquivo)
    {
        if (!File.Exists(arquivo)) { Console.Error.WriteLine($"✖ Não achei a cópia do banco: {arquivo}"); return 1; }
        var b = new NpgsqlConnectionStringBuilder(amb.ConexaoBanco);
        var banco = b.Database ?? throw new InvalidOperationException("Banco não informado.");
        var temporario = banco + "_restaurando";
        var guardado = $"{banco}_falhou_{DateTime.Now:yyyyMMdd_HHmmss}";
        var manutencao = new NpgsqlConnectionStringBuilder(amb.ConexaoBanco) { Database = "postgres", Pooling = false }.ConnectionString;

        await using (var c = new NpgsqlConnection(manutencao))
        {
            await c.OpenAsync();
            var (collate, ctype, encoding) = (await c.ListarAsync(
                "SELECT datcollate, datctype, pg_encoding_to_char(encoding) AS enc FROM pg_database WHERE datname = @banco",
                r => (r.GetString(0), r.GetString(1), r.GetString(2)), new { banco })).Single();
            await c.ExecutarAsync($"DROP DATABASE IF EXISTS {Id(temporario)}");
            await c.ExecutarAsync($"CREATE DATABASE {Id(temporario)} TEMPLATE template0 ENCODING '{encoding}' LC_COLLATE '{collate.Replace("'", "''")}' LC_CTYPE '{ctype.Replace("'", "''")}'");
        }

        var destino = new NpgsqlConnectionStringBuilder(amb.ConexaoBanco) { Database = temporario };
        var amTemp = new Ambiente { ConexaoBanco = destino.ConnectionString, PastaArmazenamento = amb.PastaArmazenamento, PastaDados = amb.PastaDados, Valores = amb.Valores };
        if (Rodar(amTemp, "pg_restore", [.. Conexao(amTemp), "--no-owner", "--single-transaction", "--exit-on-error", arquivo]) != 0)
        {
            Console.Error.WriteLine("✖ pg_restore falhou: o banco atual NÃO foi trocado.");
            await using var c = new NpgsqlConnection(manutencao);
            await c.OpenAsync();
            await c.ExecutarAsync($"DROP DATABASE IF EXISTS {Id(temporario)}");
            return 1;
        }

        await using (var c = new NpgsqlConnection(manutencao))
        {
            await c.OpenAsync();
            // Ninguém pode estar conectado para trocar o nome (o servidor da Central já foi desligado).
            await c.ExecutarAsync("SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = @banco AND pid <> pg_backend_pid()", new { banco });
            await c.ExecutarAsync($"ALTER DATABASE {Id(banco)} RENAME TO {Id(guardado)}");
            try { await c.ExecutarAsync($"ALTER DATABASE {Id(temporario)} RENAME TO {Id(banco)}"); }
            catch
            {
                await c.ExecutarAsync($"ALTER DATABASE {Id(guardado)} RENAME TO {Id(banco)}");
                throw;
            }
        }
        Console.WriteLine($"✔ Banco voltou para a cópia de antes da atualização. O banco com a atualização que falhou ficou guardado como \"{guardado}\".");
        return 0;
    }

    /// <summary>
    /// Retenção das cópias da atualização: mantém os <paramref name="manterBancos"/> bancos "{banco}_falhou_AAAAMMDD_HHMMSS"
    /// mais recentes e as <paramref name="manterArquivos"/> cópias .dump mais recentes da pasta; apaga o resto e escreve o que apagou.
    /// Só mexe em nomes exatamente nesse formato (nunca no banco principal nem em outros bancos).
    /// </summary>
    public static async Task<int> LimparCopiasAsync(Ambiente amb, string pastaCopias, int manterBancos = 3, int manterArquivos = 10)
    {
        var banco = new NpgsqlConnectionStringBuilder(amb.ConexaoBanco).Database ?? throw new InvalidOperationException("Banco não informado.");
        var padrao = new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(banco) + @"_falhou_\d{8}_\d{6}$");
        var manutencao = new NpgsqlConnectionStringBuilder(amb.ConexaoBanco) { Database = "postgres", Pooling = false }.ConnectionString;
        await using (var c = new NpgsqlConnection(manutencao))
        {
            await c.OpenAsync();
            var copias = (await c.ListarAsync("SELECT datname FROM pg_database WHERE datname LIKE @p", r => r.GetString(0), new { p = banco + "\\_falhou\\_%" }))
                .Where(n => padrao.IsMatch(n)).OrderByDescending(n => n, StringComparer.Ordinal).ToList();
            foreach (var velho in copias.Skip(Math.Max(0, manterBancos)))
            {
                await c.ExecutarAsync($"DROP DATABASE IF EXISTS {Id(velho)} WITH (FORCE)");
                Console.WriteLine($"🗑 Banco de atualização que falhou apagado: {velho}");
            }
            Console.WriteLine($"  Bancos de atualização que falhou mantidos ({Math.Min(copias.Count, Math.Max(0, manterBancos))}): " +
                              (copias.Count == 0 ? "nenhum" : string.Join(", ", copias.Take(Math.Max(0, manterBancos)))));
        }
        if (Directory.Exists(pastaCopias))
        {
            var dumps = Directory.GetFiles(pastaCopias, "*.dump").OrderByDescending(Path.GetFileName, StringComparer.Ordinal).ToList();
            foreach (var velho in dumps.Skip(Math.Max(0, manterArquivos)))
            {
                File.Delete(velho);
                Console.WriteLine($"🗑 Cópia de antes da atualização apagada: {Path.GetFileName(velho)}");
            }
            Console.WriteLine($"  Cópias de antes da atualização mantidas: {Math.Min(dumps.Count, Math.Max(0, manterArquivos))}");
        }
        return 0;
    }

    private static string Id(string nome) => "\"" + nome.Replace("\"", "\"\"") + "\"";

    private static void CopiarPasta(string origem, string destino)
    {
        foreach (var dir in Directory.GetDirectories(origem, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(destino, Path.GetRelativePath(origem, dir)));
        Directory.CreateDirectory(destino);
        foreach (var f in Directory.GetFiles(origem, "*", SearchOption.AllDirectories))
            File.Copy(f, Path.Combine(destino, Path.GetRelativePath(origem, f)), overwrite: false);
    }
}
