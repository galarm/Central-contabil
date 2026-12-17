using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace CentralContabil.Servidor.Infra;

/// <summary>A calculadora da Receita está desligada, inalcançável ou sem configuração. Vira HTTP 503 com a mensagem.</summary>
public sealed class CalculadoraIndisponivel(string mensagem) : Exception(mensagem);

/// <summary>Resposta crua do cálculo: código HTTP, corpo JSON e versões informadas nos cabeçalhos.</summary>
public sealed record RespostaCalculadora(int Status, string Corpo, string? VersaoApp, string? VersaoBanco);

/// <summary>
/// Calculadora de CBS/IBS do Simples Nacional da Receita Federal
/// (github.com/ReceitaFederal/calculadora-rtc-simples-nacional). Ela roda SEPARADA da Central;
/// só o servidor fala com ela (nunca o aplicativo).
/// </summary>
public interface ICalculadoraSimples
{
    bool Configurada { get; }
    /// <summary>POST calculadora/observabilidade/simples-nacional/nao-assistido.</summary>
    Task<RespostaCalculadora> CalcularAsync(string operacaoJson);
    /// <summary>GET calculadora/observabilidade/simples-nacional/erros?codigo=VSN-…; null se o código não existe.</summary>
    Task<(string Titulo, string Descricao)?> DescreverErroAsync(string codigo);
    /// <summary>GET versao: versão do aplicativo e do banco da calculadora.</summary>
    Task<(string? App, string? Banco)> VersaoAsync();
}

public sealed class CalculadoraHttp : ICalculadoraSimples
{
    public const string MensagemDesligada =
        "A calculadora da Receita (CBS/IBS) não está respondendo. Peça para ligá-la no servidor com iniciar-calculadora.bat " +
        "e tente de novo. O resto da Central continua funcionando normalmente.";
    public const string MensagemSemConfiguracao =
        "A calculadora da Receita (CBS/IBS) não está configurada: falta CALCULADORA_URL no .env do servidor.";

    private const string Base = "calculadora/observabilidade/simples-nacional";
    private readonly HttpClient? _http;
    private readonly ConcurrentDictionary<string, (string, string)?> _descricoes = new(StringComparer.OrdinalIgnoreCase);

    public CalculadoraHttp(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        var handler = new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(3) };
        _http = new HttpClient(handler) { BaseAddress = new Uri(url.TrimEnd('/') + "/"), Timeout = TimeSpan.FromSeconds(30) };
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public bool Configurada => _http is not null;

    private async Task<HttpResponseMessage> EnviarAsync(Func<HttpClient, Task<HttpResponseMessage>> chamada)
    {
        if (_http is null) throw new CalculadoraIndisponivel(MensagemSemConfiguracao);
        HttpResponseMessage r;
        try { r = await chamada(_http); }
        catch (HttpRequestException) { throw new CalculadoraIndisponivel(MensagemDesligada); }
        catch (TaskCanceledException) { throw new CalculadoraIndisponivel("A calculadora da Receita demorou demais para responder. Tente de novo em instantes."); }
        // 502/503/504: a calculadora (ou o banco dela) está fora do ar.
        if ((int)r.StatusCode is 502 or 503 or 504) { r.Dispose(); throw new CalculadoraIndisponivel(MensagemDesligada); }
        return r;
    }

    private static string? Cabecalho(HttpResponseMessage r, string nome) =>
        r.Headers.TryGetValues(nome, out var v) ? v.FirstOrDefault() : null;

    public async Task<RespostaCalculadora> CalcularAsync(string operacaoJson)
    {
        using var r = await EnviarAsync(h => h.PostAsync($"{Base}/nao-assistido",
            new StringContent(operacaoJson, Encoding.UTF8, "application/json")));
        var corpo = await r.Content.ReadAsStringAsync();
        return new RespostaCalculadora((int)r.StatusCode, corpo, Cabecalho(r, "X-CALC-APP-VERSION"), Cabecalho(r, "X-CALC-DB-VERSION"));
    }

    public async Task<(string Titulo, string Descricao)?> DescreverErroAsync(string codigo)
    {
        if (_descricoes.TryGetValue(codigo, out var guardada)) return guardada;
        using var r = await EnviarAsync(h => h.GetAsync($"{Base}/erros?codigo={Uri.EscapeDataString(codigo)}"));
        (string, string)? d = null;
        if (r.IsSuccessStatusCode)
        {
            using var json = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
            d = (Texto(json.RootElement, "titulo") ?? codigo, Texto(json.RootElement, "descricao") ?? "");
        }
        if (r.IsSuccessStatusCode || (int)r.StatusCode == 404) _descricoes[codigo] = d;
        return d;
    }

    public async Task<(string? App, string? Banco)> VersaoAsync()
    {
        using var r = await EnviarAsync(h => h.GetAsync("versao"));
        if (!r.IsSuccessStatusCode) return (null, null);
        using var json = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return (Texto(json.RootElement, "versaoApp"), Texto(json.RootElement, "versaoDb"));
    }

    private static string? Texto(JsonElement e, string nome) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
