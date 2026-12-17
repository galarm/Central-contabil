using System.Diagnostics;

namespace CentralContabil.Servidor.Antivirus;

public sealed record ResultadoVerificacao(string Status, string Detalhe); // limpo | infectado | indisponivel

/// <summary>Interface do antivírus — para trocar de antivírus, crie outra classe com este formato.</summary>
public interface IAntivirus
{
    string Nome { get; }
    Task<ResultadoVerificacao> VerificarAsync(string caminhoArquivo);
}

public delegate Task<(int? Codigo, string Saida)> ExecutarComando(string programa, IReadOnlyList<string> argumentos);

/// <summary>
/// Microsoft Defender pela linha de comando (MpCmdRun.exe).
/// Códigos: 0 = nenhuma ameaça; 2 = ameaça; outros = falha → "indisponível" (fica em quarentena).
/// </summary>
public sealed class DefenderAntivirus(string? caminhoMpCmdRun, ExecutarComando? executar = null, Func<string, bool>? arquivoExiste = null) : IAntivirus
{
    private readonly ExecutarComando _executar = executar ?? ExecutarPadrao;
    private readonly Func<string, bool> _existe = arquivoExiste ?? File.Exists;

    public string Nome => "Microsoft Defender";

    public static string? Localizar(string? configurado)
    {
        if (!string.IsNullOrEmpty(configurado)) return File.Exists(configurado) ? configurado : null;
        if (!OperatingSystem.IsWindows()) return null;
        const string plataforma = @"C:\ProgramData\Microsoft\Windows Defender\Platform";
        try
        {
            foreach (var v in Directory.GetDirectories(plataforma).OrderByDescending(x => x, StringComparer.Ordinal))
            {
                var c = Path.Combine(v, "MpCmdRun.exe");
                if (File.Exists(c)) return c;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        const string padrao = @"C:\Program Files\Windows Defender\MpCmdRun.exe";
        return File.Exists(padrao) ? padrao : null;
    }

    private static async Task<(int? Codigo, string Saida)> ExecutarPadrao(string programa, IReadOnlyList<string> argumentos)
    {
        var psi = new ProcessStartInfo(programa)
        {
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
        };
        foreach (var a in argumentos) psi.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(psi)!;
            var saida = p.StandardOutput.ReadToEndAsync();
            var erro = p.StandardError.ReadToEndAsync();
            using var limite = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            await p.WaitForExitAsync(limite.Token);
            return (p.ExitCode, await saida + await erro);
        }
        catch (Exception e) { return (null, e.Message); }
    }

    public async Task<ResultadoVerificacao> VerificarAsync(string caminhoArquivo)
    {
        // A proteção em tempo real do Defender pode remover o arquivo assim que ele é gravado.
        if (!_existe(caminhoArquivo)) return new("infectado", "Arquivo removido pela proteção em tempo real do Defender.");
        if (caminhoMpCmdRun is null) return new("indisponivel", "MpCmdRun.exe não encontrado (Defender indisponível).");

        var (codigo, saida) = await _executar(caminhoMpCmdRun, ["-Scan", "-ScanType", "3", "-File", caminhoArquivo, "-DisableRemediation"]);
        if (codigo == 0) return new("limpo", "Defender: nenhuma ameaça encontrada.");
        if (codigo == 2)
        {
            var m = System.Text.RegularExpressions.Regex.Match(saida, @"Threat\s*:\s*(.+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return new("infectado", m.Success ? $"Defender encontrou ameaça: {m.Groups[1].Value.Trim()}" : "Defender encontrou ameaça.");
        }
        if (!_existe(caminhoArquivo)) return new("infectado", "Arquivo removido pelo Defender durante a verificação.");
        return new("indisponivel", $"Defender não concluiu a verificação (código {(codigo?.ToString() ?? "desconhecido")}).");
    }
}

/// <summary>
/// SIMULADOR PARA TESTES — NÃO é um antivírus. Só reconhece o arquivo de teste EICAR.
/// O servidor recusa este modo em produção.
/// </summary>
/// Os testes automáticos usam uma assinatura falsa própria, para o Defender do PC não disparar alertas.
public sealed class TesteEicarAntivirus(bool simularIndisponivel = false, string? assinatura = null) : IAntivirus
{
    // Montado em partes para o próprio código não ser confundido com o arquivo de teste.
    public static readonly string Assinatura = string.Concat(@"X5O!P%@AP[4\PZX54(P^)7CC)7}$", "EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*");

    public string Nome => "Simulador de teste (EICAR)";

    public async Task<ResultadoVerificacao> VerificarAsync(string caminhoArquivo)
    {
        if (simularIndisponivel) return new("indisponivel", "Simulador: antivírus indisponível.");
        try
        {
            var texto = System.Text.Encoding.Latin1.GetString(await File.ReadAllBytesAsync(caminhoArquivo));
            return texto.Contains(assinatura ?? Assinatura)
                ? new("infectado", "Simulador: assinatura de teste EICAR encontrada.")
                : new("limpo", "Simulador de teste: nenhuma assinatura EICAR (não é antivírus real).");
        }
        catch (IOException) { return new("infectado", "Arquivo não pôde ser lido (removido ou bloqueado)."); }
    }
}
