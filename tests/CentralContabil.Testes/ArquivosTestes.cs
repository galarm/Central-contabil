using System.IO.Compression;
using CentralContabil.Dominio;
using CentralContabil.Servidor.Antivirus;

namespace CentralContabil.Testes;

public class TipoArquivoTestes
{
    private static readonly byte[] Pdf = "%PDF-1.4\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF\n"u8.ToArray();
    private static readonly byte[] Png = Convert.FromHexString("89504e470d0a1a0a0000000d49484452000000010000000108060000001f15c4890000000d4944415478da63f8ffff3f0005fe02fea7d6a0bc0000000049454e44ae426082");
    private static readonly byte[] Exe = [(byte)'M', (byte)'Z', .. new byte[200]];

    [Fact] public void AceitaArquivosLegitimos()
    {
        Assert.True(TipoArquivo.Validar("nota.pdf", Pdf).Ok);
        Assert.True(TipoArquivo.Validar("foto.PNG", Png).Ok);
        Assert.True(TipoArquivo.Validar("nfe.xml", "<?xml version=\"1.0\"?><nfeProc/>"u8.ToArray()).Ok);
        Assert.True(TipoArquivo.Validar("extrato.csv", "data;valor\n01/12/2026;10,00\n"u8.ToArray()).Ok);
    }

    [Fact] public void RecusaExtensaoFalsa() => Assert.False(TipoArquivo.Validar("nota.pdf", Png).Ok);

    [Fact] public void RecusaExecutavelRenomeado()
    {
        Assert.False(TipoArquivo.Validar("leia.txt", Exe).Ok);
        Assert.False(TipoArquivo.Validar("nota.pdf", Exe).Ok);
    }

    [Fact] public void RecusaExtensaoNaoAceitaEVazio()
    {
        Assert.False(TipoArquivo.Validar("programa.exe", Pdf).Ok);
        Assert.False(TipoArquivo.Validar("vazio.pdf", []).Ok);
    }

    [Fact] public void DistingueDocxDeZipComum()
    {
        byte[] Zip(params string[] nomes)
        {
            var ms = new MemoryStream();
            using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
                foreach (var n in nomes) z.CreateEntry(n);
            return ms.ToArray();
        }
        Assert.True(TipoArquivo.Validar("contrato.docx", Zip("[Content_Types].xml", "word/document.xml")).Ok);
        Assert.False(TipoArquivo.Validar("contrato.docx", Zip("virus.exe")).Ok);
    }
}

public class DefenderTestes
{
    private static readonly Func<string, bool> Existe = _ => true;

    [Fact] public async Task Codigo0Limpo()
    {
        var av = new DefenderAntivirus("MpCmdRun.exe", (_, _) => Task.FromResult<(int?, string)>((0, "found no threats")), Existe);
        Assert.Equal("limpo", (await av.VerificarAsync("x")).Status);
    }

    [Fact] public async Task Codigo2InfectadoComNomeDaAmeaca()
    {
        var av = new DefenderAntivirus("MpCmdRun.exe", (_, _) => Task.FromResult<(int?, string)>((2, "Threat                  : Virus:DOS/EICAR_Test_File")), Existe);
        var r = await av.VerificarAsync("x");
        Assert.Equal("infectado", r.Status);
        Assert.Contains("EICAR", r.Detalhe);
    }

    [Fact] public async Task FalhaOuSemDefenderEhIndisponivel()
    {
        Assert.Equal("indisponivel", (await new DefenderAntivirus("MpCmdRun.exe", (_, _) => Task.FromResult<(int?, string)>((1, "")), Existe).VerificarAsync("x")).Status);
        Assert.Equal("indisponivel", (await new DefenderAntivirus("MpCmdRun.exe", (_, _) => Task.FromResult<(int?, string)>((null, "timeout")), Existe).VerificarAsync("x")).Status);
        Assert.Equal("indisponivel", (await new DefenderAntivirus(null, null, Existe).VerificarAsync("x")).Status);
    }

    [Fact] public async Task ArquivoRemovidoEmTempoRealEhInfectado()
    {
        var av = new DefenderAntivirus("MpCmdRun.exe", (_, _) => Task.FromResult<(int?, string)>((0, "")), _ => false);
        Assert.Equal("infectado", (await av.VerificarAsync("x")).Status);
    }

    [Fact] public async Task ChamaComOsParametrosCertos()
    {
        IReadOnlyList<string> args = [];
        var av = new DefenderAntivirus("MpCmdRun.exe", (_, a) => { args = a; return Task.FromResult<(int?, string)>((0, "")); }, Existe);
        await av.VerificarAsync(@"C:\q\arquivo");
        Assert.Equal(new[] { "-Scan", "-ScanType", "3", "-File", @"C:\q\arquivo", "-DisableRemediation" }, args);
    }

    // Usa uma assinatura falsa: gravar o EICAR de verdade faria o Defender do PC disparar um alerta.
    [Fact] public async Task SimuladorDetectaAssinatura()
    {
        var f = Path.GetTempFileName();
        await File.WriteAllTextAsync(f, "xx " + Ameaca.Falsa + " xx");
        Assert.Equal("infectado", (await new TesteEicarAntivirus(assinatura: Ameaca.Falsa).VerificarAsync(f)).Status);
        await File.WriteAllTextAsync(f, "texto normal");
        Assert.Equal("limpo", (await new TesteEicarAntivirus(assinatura: Ameaca.Falsa).VerificarAsync(f)).Status);
        File.Delete(f);
    }
}

public static class Ameaca
{
    public const string Falsa = "AMEACA-FALSA-DE-TESTE-CENTRAL-CONTABIL";
}
