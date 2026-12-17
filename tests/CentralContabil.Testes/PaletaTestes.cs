using System.Text.RegularExpressions;

namespace CentralContabil.Testes;

/// <summary>
/// Guarda a identidade visual (DESIGN_SYSTEM.md): o aplicativo só usa as cores da paleta,
/// todas definidas num único lugar (App.xaml), e os pares de texto/fundo usados têm
/// contraste de pelo menos 4,5:1 (WCAG AA).
/// </summary>
public class PaletaTestes
{
    private static readonly Dictionary<string, string> Paleta = new()
    {
        ["0A0A0B"] = "Fundo",
        ["141416"] = "Superficie",
        ["1E1E21"] = "SuperficieElevada",
        ["2C2C31"] = "Borda",
        ["EDEDEF"] = "Texto",
        ["A1A1A8"] = "TextoSecundario",
        ["6FA8BA"] = "Destaque",
        ["CFEAE0"] = "Mint",
        ["5FBF8A"] = "Sucesso",
        ["E3B341"] = "Atencao",
        ["EF6B63"] = "Erro",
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

    private static readonly Regex Hex = new(@"#([0-9A-Fa-f]{8}|[0-9A-Fa-f]{6})\b");

    [Fact] public void SoUsaAsCoresDaPaleta()
    {
        var foraDaPaleta = new List<string>();
        foreach (var (arquivo, texto) in ArquivosDoApp())
        {
            foreach (Match m in Hex.Matches(texto))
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
        Assert.True(foraDaPaleta.Count == 0, "Cores fora da paleta:\n" + string.Join("\n", foraDaPaleta));
    }

    [Fact] public void CoresSoSaoDefinidasNoAppXaml()
    {
        var foraDoLugar = ArquivosDoApp()
            .Where(a => a.Arquivo != "App.xaml" && Hex.IsMatch(a.Texto))
            .Select(a => a.Arquivo).ToList();
        Assert.True(foraDoLugar.Count == 0, "Cor escrita direto fora do App.xaml:\n" + string.Join("\n", foraDoLugar));
    }

    [Fact] public void TodaCorDaPaletaTemNomeNoAppXaml()
    {
        var app = File.ReadAllText(Path.Combine(PastaApp(), "App.xaml"));
        foreach (var (hex, nome) in Paleta)
        {
            Assert.Contains($"<Color x:Key=\"Cor{nome}\">#{hex}</Color>", app);
            Assert.Contains($"<SolidColorBrush x:Key=\"{nome}\" Color=\"{{StaticResource Cor{nome}}}\"", app);
        }
    }

    public static TheoryData<string, string> ParesDeTexto()
    {
        var pares = new TheoryData<string, string>();
        // Todo texto possível sobre todo fundo onde texto aparece.
        foreach (var texto in new[] { "Texto", "TextoSecundario", "Destaque", "Mint", "Sucesso", "Atencao", "Erro" })
            foreach (var fundo in new[] { "Fundo", "Superficie", "SuperficieElevada" })
                pares.Add(texto, fundo);
        pares.Add("Fundo", "Destaque"); // texto do botão principal
        pares.Add("Fundo", "Mint");     // botão principal com o mouse em cima
        return pares;
    }

    [Theory]
    [MemberData(nameof(ParesDeTexto))]
    public void ParesUsadosTemContrasteSuficiente(string frente, string fundo)
    {
        var razao = Contraste(Cor(frente), Cor(fundo));
        Assert.True(razao >= 4.5, $"{frente} sobre {fundo}: {razao:0.00}:1 (mínimo 4,5:1)");
    }

    private static string Cor(string nome) => Paleta.Single(p => p.Value == nome).Key;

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
