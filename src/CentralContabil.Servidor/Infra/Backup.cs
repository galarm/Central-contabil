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

    private static void CopiarPasta(string origem, string destino)
    {
        foreach (var dir in Directory.GetDirectories(origem, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(destino, Path.GetRelativePath(origem, dir)));
        Directory.CreateDirectory(destino);
        foreach (var f in Directory.GetFiles(origem, "*", SearchOption.AllDirectories))
            File.Copy(f, Path.Combine(destino, Path.GetRelativePath(origem, f)), overwrite: false);
    }
}
