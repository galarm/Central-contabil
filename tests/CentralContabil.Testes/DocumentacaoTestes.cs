using System.Text.RegularExpressions;
using Xunit;

namespace CentralContabil.Testes;

/// <summary>O README precisa descrever a versão .NET e todos os .bat que existem na pasta.</summary>
public class DocumentacaoTestes
{
    private static string Raiz()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "CentralContabil.slnx"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("Pasta do projeto não encontrada.");
    }

    private static string Readme() => File.ReadAllText(Path.Combine(Raiz(), "README.md"));

    [Fact] public void ReadmeNaoFalaDeNpmNemNext()
    {
        var proibidas = new Regex(@"\bnpm\b|\bnpx\b|next\.?js|\bnode(\.js)?\b|package\.json|vitest|drizzle", RegexOptions.IgnoreCase);
        var achadas = proibidas.Matches(Readme()).Select(m => m.Value).Distinct().ToList();
        Assert.True(achadas.Count == 0, "README ainda cita: " + string.Join(", ", achadas));
    }

    [Fact] public void ReadmeCitaTodosOsBat()
    {
        var readme = Readme();
        var faltando = Directory.GetFiles(Raiz(), "*.bat")
            .Select(Path.GetFileName)
            .Where(n => n is not null && GitVersiona(n) && !readme.Contains(n, StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.True(faltando.Count == 0, "README não explica: " + string.Join(", ", faltando));
    }

    [Fact] public void ReadmeCobreInstalacaoCalculadoraTestesEBackup()
    {
        var readme = Readme();
        foreach (var trecho in new[] { ".NET 10", "PostgreSQL 19", "Java 25", ".env.example", "compilar.bat",
                                       "preparar-banco.bat", "testar.bat", "backup.bat", "restaurar.bat",
                                       "preparar-calculadora.bat", "fora deste computador", "agendar-backup.bat", "BACKUP_COPIA_DIR" })
            Assert.Contains(trecho, readme);
        // A ordem da primeira vez: compilar -> preparar banco -> testar -> abrir.
        var ordem = new[] { "| 1 | `compilar.bat`", "| 2 | `preparar-banco.bat`", "| 3 | `testar.bat`", "| 4 | `atualizar-e-abrir.bat`" }
            .Select(t => readme.IndexOf(t, StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, ordem);
        Assert.Equal(ordem.OrderBy(i => i), ordem);
    }

    // .bat locais de manutenção que não vão para o Git (ex.: aplicar-atualizacao.bat) não precisam estar no README.
    private static bool GitVersiona(string nome) =>
        !nome.Equals("aplicar-atualizacao.bat", StringComparison.OrdinalIgnoreCase);
}
