namespace CentralContabil.Servidor.Infra;

/// <summary>
/// Pastas de arquivos — nunca expostas diretamente:
///   quarentena → recém-chegados, ainda não liberados
///   definitivo → liberados pelo antivírus
/// Os arquivos são gravados com um nome interno (id), nunca com o nome enviado.
/// </summary>
public sealed class Armazenamento(string raiz)
{
    public string Caminho(string local, string nomeInterno)
    {
        if (!Guid.TryParseExact(nomeInterno, "D", out _)) throw new InvalidOperationException("Nome interno de arquivo inválido.");
        if (local is not ("quarentena" or "definitivo")) throw new InvalidOperationException("Local inválido.");
        return Path.Combine(raiz, local, nomeInterno);
    }

    public async Task GravarNaQuarentenaAsync(string nomeInterno, byte[] conteudo)
    {
        Directory.CreateDirectory(Path.Combine(raiz, "quarentena"));
        await using var f = new FileStream(Caminho("quarentena", nomeInterno), FileMode.CreateNew, FileAccess.Write);
        await f.WriteAsync(conteudo);
    }

    public void MoverParaDefinitivo(string nomeInterno)
    {
        Directory.CreateDirectory(Path.Combine(raiz, "definitivo"));
        File.Move(Caminho("quarentena", nomeInterno), Caminho("definitivo", nomeInterno));
    }

    public Task<byte[]> LerDefinitivoAsync(string nomeInterno) => File.ReadAllBytesAsync(Caminho("definitivo", nomeInterno));
    public Task<byte[]> LerQuarentenaAsync(string nomeInterno) => File.ReadAllBytesAsync(Caminho("quarentena", nomeInterno));
}
