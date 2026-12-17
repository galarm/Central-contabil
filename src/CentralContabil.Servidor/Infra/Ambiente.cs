using Npgsql;

namespace CentralContabil.Servidor.Infra;

/// <summary>
/// Configuração lida do arquivo .env (que nunca vai para o Git).
/// Nenhum valor de senha é escrito em log.
/// </summary>
public sealed class Ambiente
{
    public required string ConexaoBanco { get; init; }
    public string? ConexaoBancoTeste { get; init; }
    public required string PastaArmazenamento { get; init; }
    public required string PastaDados { get; init; }
    public int MaxUploadMb { get; init; } = 25;
    public string Antivirus { get; init; } = "defender";
    public string? DefenderCaminho { get; init; }
    public string FusoHorario { get; init; } = "America/Sao_Paulo";
    public int Porta { get; init; } = 5443;
    public bool Producao { get; init; }
    /// <summary>Endereço da calculadora de CBS/IBS da Receita (ex.: http://127.0.0.1:8082/api). Vazio = não configurada.</summary>
    public string? CalculadoraUrl { get; init; }
    public IReadOnlyDictionary<string, string> Valores { get; init; } = new Dictionary<string, string>();

    /// <summary>Lê um .env simples: CHAVE=valor por linha; # inicia comentário.</summary>
    public static Dictionary<string, string> LerArquivoEnv(string caminho)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(caminho)) return d;
        foreach (var bruta in File.ReadAllLines(caminho))
        {
            var linha = bruta.Trim();
            if (linha.Length == 0 || linha.StartsWith('#')) continue;
            var i = linha.IndexOf('=');
            if (i <= 0) continue;
            var valor = linha[(i + 1)..].Trim();
            if (valor.Length >= 2 && valor[0] == '"' && valor[^1] == '"') valor = valor[1..^1];
            d[linha[..i].Trim()] = valor;
        }
        return d;
    }

    /// <summary>postgres://usuario:senha@servidor:porta/banco → texto de conexão do Npgsql.</summary>
    public static string ConverterUrl(string url)
    {
        var u = new Uri(url);
        var info = u.UserInfo.Split(':', 2);
        var b = new NpgsqlConnectionStringBuilder
        {
            Host = u.Host,
            Port = u.Port > 0 ? u.Port : 5432,
            Username = Uri.UnescapeDataString(info[0]),
            Password = info.Length > 1 ? Uri.UnescapeDataString(info[1]) : null,
            Database = Uri.UnescapeDataString(u.AbsolutePath.TrimStart('/')),
            MaxPoolSize = 20,
        };
        return b.ConnectionString;
    }

    /// <summary>Procura o .env na pasta atual e nas pastas acima (até 5 níveis).</summary>
    public static string? AcharEnv(string? inicio = null)
    {
        var dir = new DirectoryInfo(inicio ?? Directory.GetCurrentDirectory());
        for (var i = 0; i < 6 && dir is not null; i++, dir = dir.Parent)
        {
            var c = Path.Combine(dir.FullName, ".env");
            if (File.Exists(c)) return c;
        }
        return null;
    }

    public static Ambiente Carregar(string? caminhoEnv = null)
    {
        caminhoEnv ??= AcharEnv() ?? throw new InvalidOperationException(
            "Arquivo .env não encontrado. Copie o .env.example para .env e preencha.");
        var raiz = Path.GetDirectoryName(Path.GetFullPath(caminhoEnv))!;
        var v = LerArquivoEnv(caminhoEnv);
        foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables())
            if (e.Key is string k && !v.ContainsKey(k) && e.Value is string s) v[k] = s;

        string Obter(string chave, string padrao = "") => v.TryGetValue(chave, out var x) && x != "" ? x : padrao;
        var url = Obter("DATABASE_URL");
        if (url == "") throw new InvalidOperationException("DATABASE_URL não foi preenchida no .env");
        if (url.Contains("TROQUE_PELA_SUA_SENHA")) throw new InvalidOperationException("Preencha a senha do banco no .env (DATABASE_URL).");
        string Caminho(string x) => Path.IsPathRooted(x) ? x : Path.GetFullPath(Path.Combine(raiz, x));

        var producao = !Obter("AMBIENTE", "producao").Equals("desenvolvimento", StringComparison.OrdinalIgnoreCase);
        var antivirus = Obter("ANTIVIRUS", "defender").ToLowerInvariant();
        if (antivirus is not ("defender" or "teste-eicar"))
            throw new InvalidOperationException("ANTIVIRUS deve ser \"defender\" (ou \"teste-eicar\" só em testes).");
        if (antivirus == "teste-eicar" && producao)
            throw new InvalidOperationException("ANTIVIRUS=teste-eicar é só para testes e não pode ser usado em produção. Use ANTIVIRUS=defender.");

        var calculadoraUrl = Obter("CALCULADORA_URL");
        if (calculadoraUrl != "" && (!Uri.TryCreate(calculadoraUrl, UriKind.Absolute, out var uc) || uc.Scheme is not ("http" or "https")))
            throw new InvalidOperationException("CALCULADORA_URL deve ser um endereço http(s), por exemplo http://127.0.0.1:8082/api");

        return new Ambiente
        {
            ConexaoBanco = ConverterUrl(url),
            ConexaoBancoTeste = Obter("TEST_DATABASE_URL") is { Length: > 0 } t ? ConverterUrl(t) : null,
            PastaArmazenamento = Caminho(Obter("ARMAZENAMENTO_DIR", "./armazenamento")),
            PastaDados = Caminho(Obter("DADOS_DIR", "./dados-servidor")),
            MaxUploadMb = int.TryParse(Obter("MAX_UPLOAD_MB", "25"), out var mb) ? Math.Clamp(mb, 1, 200) : 25,
            Antivirus = antivirus,
            DefenderCaminho = Obter("DEFENDER_CAMINHO") is { Length: > 0 } dc ? dc : null,
            FusoHorario = Obter("FUSO_HORARIO", "America/Sao_Paulo"),
            Porta = int.TryParse(Obter("SERVIDOR_PORTA", "5443"), out var p) ? p : 5443,
            Producao = producao,
            CalculadoraUrl = calculadoraUrl == "" ? null : calculadoraUrl,
            Valores = v,
        };
    }
}
