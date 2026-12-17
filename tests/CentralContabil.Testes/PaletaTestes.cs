using System.Text.RegularExpressions;

namespace CentralContabil.Testes;

/// <summary>
/// Guarda a identidade visual (DESIGN_SYSTEM.md): o aplicativo só pode usar as 4 cores
/// oficiais, e os pares de texto/fundo usados precisam ter contraste suficiente (WCAG AA).
/// </summary>
public class PaletaTestes
{
    private static readonly Dictionary<string, string> Paleta = new()
    {
        ["131B2B"] = "Navy", ["2F4A63"] = "Slate", ["5B91A3"] = "Teal", ["CFEAE0"] = "Mint",
    };

    private static string PastaApp()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "CentralContabil.slnx"))) d = d.Parent;
        Assert.NotNull(d);
        return Path.Combine(d!.FullName, "src", "CentralContabil.App");
    }

    private static IEnumerable<(string Arquivo, string Texto)> ArquivosDoApp() =>
        Directory.EnumerateFiles(PastaApp(), "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".xaml") || f.EndsWith(".cs"))
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Select(f => (Path.GetRelativePath(PastaApp(), f), File.ReadAllText(f)));

    [Fact] public void SoUsaAsQuatroCoresDaPaleta()
    {
        var foraDaPaleta = new List<string>();
        foreach (var (arquivo, texto) in ArquivosDoApp())
        {
            foreach (Match m in Regex.Matches(texto, @"#([0-9A-Fa-f]{8}|[0-9A-Fa-f]{6})\b"))
            {
                var hex = m.Groups[1].Value.ToUpperInvariant();
                if (hex.Length == 8) hex = hex[2..]; // ignora o canal alfa
                if (!Paleta.ContainsKey(hex)) foraDaPaleta.Add($"{arquivo}: {m.Value}");
            }
            // Cores escritas por nome ou montadas no código também ficam de fora.
            foreach (Match m in Regex.Matches(texto, @"(?:Foreground|Background|BorderBrush|Fill|Stroke)=""([A-Za-z]+)"""))
                if (m.Groups[1].Value != "Transparent") foraDaPaleta.Add($"{arquivo}: {m.Value}");
            foreach (Match m in Regex.Matches(texto, @"Color\.FromRgb|Color\.FromArgb|Colors\.[A-Z]|Brushes\.(?!Transparent)[A-Z]"))
                foraDaPaleta.Add($"{arquivo}: {m.Value}");
        }
        Assert.True(foraDaPaleta.Count == 0, "Cores fora da paleta oficial:\n" + string.Join("\n", foraDaPaleta));
    }

    [Theory]
    [InlineData("CFEAE0", "131B2B", 4.5)] // texto principal (Mint) no fundo (Navy)
    [InlineData("5B91A3", "131B2B", 4.5)] // texto secundário (Teal) no fundo
    [InlineData("CFEAE0", "2F4A63", 4.5)] // texto Mint sobre seleção/realce (Slate)
    [InlineData("131B2B", "CFEAE0", 4.5)] // texto do botão principal (Navy sobre Mint)
    [InlineData("131B2B", "5B91A3", 4.5)] // botão principal com o mouse em cima (Navy sobre Teal)
    [InlineData("5B91A3", "131B2B", 3.0)] // borda dos campos contra o fundo (componente de interface)
    [InlineData("CFEAE0", "131B2B", 3.0)] // contorno de foco do teclado
    public void ParesUsadosTemContrasteSuficiente(string frente, string fundo, double minimo)
    {
        var razao = Contraste(frente, fundo);
        Assert.True(razao >= minimo, $"{Paleta[frente]} sobre {Paleta[fundo]}: {razao:0.00}:1 (mínimo {minimo}:1)");
    }

    /// <summary>Teal sobre Slate NÃO tem contraste: por isso nenhuma tela põe texto Teal em fundo Slate.</summary>
    [Fact] public void TealSobreSlateEhInsuficienteEPorIssoNaoEhUsado() => Assert.True(Contraste("5B91A3", "2F4A63") < 4.5);

    private static double Contraste(string a, string b)
    {
        double l1 = Luminancia(a), l2 = Luminancia(b);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    private static double Luminancia(string hex)
    {
        double Canal(int i)
        {
            var c = Convert.ToInt32(hex.Substring(i, 2), 16) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Canal(0) + 0.7152 * Canal(2) + 0.0722 * Canal(4);
    }
}
