using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Security;
using System.Security.Cryptography;
using System.Text.Json;
using CentralContabil.Dominio.Contratos;

namespace CentralContabil.App.Infra;

/// <summary>Erro devolvido pelo servidor, com mensagem para mostrar ao usuário.</summary>
public sealed class ErroApi(string mensagem, HttpStatusCode? codigo = null) : Exception(mensagem)
{
    public HttpStatusCode? Codigo => codigo;
}

/// <summary>
/// Conversa com o servidor central por HTTPS. Só aceita o certificado cuja impressão digital
/// está no servidor.json — se alguém tentar se passar pelo servidor, a conexão é recusada.
/// </summary>
public sealed class Api
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;
    public event Action? SessaoExpirada;

    public Api(Configuracao cfg)
    {
        var handler = new SocketsHttpHandler
        {
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, cert, _, _) =>
                    cert is not null && string.Equals(Convert.ToHexString(SHA256.HashData(cert.GetRawCertData())), cfg.ImpressaoCertificado, StringComparison.OrdinalIgnoreCase),
            },
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
        _http = new HttpClient(handler) { BaseAddress = new Uri(cfg.Url + "/"), Timeout = TimeSpan.FromMinutes(3) };
    }

    public void DefinirToken(string? token) =>
        _http.DefaultRequestHeaders.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);

    private async Task<HttpResponseMessage> Enviar(Func<Task<HttpResponseMessage>> chamada)
    {
        HttpResponseMessage r;
        try { r = await chamada(); }
        catch (HttpRequestException e) when (e.InnerException is System.Security.Authentication.AuthenticationException)
        {
            throw new ErroApi("O certificado do servidor não confere com o arquivo servidor.json. Por segurança, a conexão foi recusada. " +
                              "Copie de novo o servidor.json do computador do servidor.");
        }
        catch (HttpRequestException e)
        {
            throw new ErroApi($"Não consegui falar com o servidor. Ele está ligado? ({e.Message})");
        }
        catch (TaskCanceledException) { throw new ErroApi("O servidor demorou demais para responder."); }
        if (r.IsSuccessStatusCode) return r;
        string msg;
        try { msg = (await r.Content.ReadFromJsonAsync<Erro>(Json))?.Mensagem ?? r.ReasonPhrase ?? "Erro."; }
        catch (Exception) { msg = $"Erro {(int)r.StatusCode} do servidor."; }
        if (r.StatusCode == HttpStatusCode.Unauthorized) SessaoExpirada?.Invoke();
        throw new ErroApi(msg, r.StatusCode);
    }

    private static string Q(string caminho, params (string Nome, object? Valor)[] ps)
    {
        var partes = ps.Where(p => p.Valor is not null && p.Valor.ToString() != "")
                       .Select(p => $"{p.Nome}={Uri.EscapeDataString(p.Valor!.ToString()!)}");
        var q = string.Join("&", partes);
        return q == "" ? caminho : $"{caminho}?{q}";
    }

    public async Task<T> Get<T>(string caminho, params (string, object?)[] ps)
    {
        var r = await Enviar(() => _http.GetAsync(Q(caminho, ps)));
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    public async Task<T> Post<T>(string caminho, object corpo)
    {
        var r = await Enviar(() => _http.PostAsJsonAsync(caminho, corpo, Json));
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    public Task Post(string caminho, object? corpo = null) => Enviar(() => _http.PostAsJsonAsync(caminho, corpo ?? new { }, Json));
    public Task Put(string caminho, object corpo) => Enviar(() => _http.PutAsJsonAsync(caminho, corpo, Json));
    public Task Delete(string caminho) => Enviar(() => _http.DeleteAsync(caminho));

    public async Task<T> Put<T>(string caminho, object corpo)
    {
        var r = await Enviar(() => _http.PutAsJsonAsync(caminho, corpo, Json));
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    public async Task<T> Delete<T>(string caminho)
    {
        var r = await Enviar(() => _http.DeleteAsync(caminho));
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    public async Task<ResultadoEnvio> EnviarArquivo(string caminhoArquivo, IDictionary<string, string?> campos)
    {
        using var form = new MultipartFormDataContent();
        var bytes = await System.IO.File.ReadAllBytesAsync(caminhoArquivo);
        var arq = new ByteArrayContent(bytes);
        arq.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(arq, "arquivo", System.IO.Path.GetFileName(caminhoArquivo));
        foreach (var (k, v) in campos) if (!string.IsNullOrEmpty(v)) form.Add(new StringContent(v), k);
        var r = await Enviar(() => _http.PostAsync("api/documentos", form));
        return (await r.Content.ReadFromJsonAsync<ResultadoEnvio>(Json))!;
    }

    public async Task<byte[]> Baixar(string caminho)
    {
        var r = await Enviar(() => _http.GetAsync(caminho));
        return await r.Content.ReadAsByteArrayAsync();
    }
}
