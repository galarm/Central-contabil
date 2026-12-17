using System.Security.Cryptography;
using System.Text.Json;
using CentralContabil.Servidor.Infra;

namespace CentralContabil.Testes;

/// <summary>Instalação nos outros PCs e firewall do servidor.</summary>
public class InstalacaoTestes
{
    private static string Raiz()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "CentralContabil.slnx"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("Pasta do projeto não encontrada.");
    }

    private static string Ler(string relativo) => File.ReadAllText(Path.Combine(Raiz(), relativo));

    [Fact] public void ServidorJsonTemEnderecoEImpressaoDoCertificadoESemChave()
    {
        var pasta = Path.Combine(Path.GetTempPath(), "central-teste-cert-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var cert = Certificado.ObterOuCriar(pasta, 5999);
            var aplicativo = Path.Combine(pasta, "aplicativo");

            // A pasta que vai para os outros PCs tem SÓ o servidor.json — nunca a chave.
            Assert.Equal(["servidor.json"], Directory.GetFiles(aplicativo).Select(Path.GetFileName));
            var texto = File.ReadAllText(Path.Combine(aplicativo, "servidor.json"));
            Assert.DoesNotContain("PRIVATE KEY", texto);

            using var json = JsonDocument.Parse(texto);
            Assert.Equal($"https://{Environment.MachineName}:5999", json.RootElement.GetProperty("url").GetString());
            // É a mesma conta que o aplicativo faz para aceitar o certificado (Api.cs).
            Assert.Equal(Convert.ToHexString(SHA256.HashData(cert.GetRawCertData())),
                         json.RootElement.GetProperty("impressaoCertificado").GetString(), ignoreCase: true);

            // Rodar de novo não troca o certificado (os PCs já instalados continuam valendo).
            using var deNovo = Certificado.ObterOuCriar(pasta, 5999);
            Assert.Equal(cert.Thumbprint, deNovo.Thumbprint);
        }
        finally { try { Directory.Delete(pasta, true); } catch (IOException) { } }
    }

    [Fact] public void FirewallAbreSoAPortaDoServidorNaRedeLocal()
    {
        var ps = Ler("ferramentas/liberar-firewall.ps1");
        Assert.Contains("-Direction Inbound", ps);
        Assert.Contains("-Protocol TCP -LocalPort $porta", ps);
        Assert.Contains("-Profile Domain,Private", ps);
        Assert.Contains("-RemoteAddress LocalSubnet", ps);
        Assert.Contains("SERVIDOR_PORTA", ps);
        Assert.DoesNotContain("Public,", ps);
        Assert.DoesNotContain("-Profile Any", ps);
        // Banco e calculadora não são abertos.
        Assert.DoesNotContain("5432", ps.Replace("O banco (5432)", ""));
        Assert.DoesNotContain("-LocalPort 8082", ps);
        Assert.Contains("Remove-NetFirewallRule", ps); // rodar de novo não duplica a regra
    }

    [Fact] public void InstaladorNaoPedeAdministradorEInstalaSoParaOUsuario()
    {
        var bat = Ler("ferramentas/instalar-aplicativo.bat");
        var ps = Ler("ferramentas/instalar-aplicativo.ps1");
        Assert.DoesNotContain("RunAs", bat + ps);
        Assert.Contains("$env:LOCALAPPDATA", ps);
        Assert.Contains("servidor.json", ps);
        Assert.Contains("Central Contábil.lnk", ps);
    }

    [Fact] public void PublicarLevaInstaladorEServidorJson()
    {
        var bat = Ler("publicar-aplicativo.bat");
        Assert.Contains(@"publicado\aplicativo\instalar.bat", bat);
        Assert.Contains(@"publicado\aplicativo\instalar.ps1", bat);
        Assert.Contains(@"publicado\aplicativo\servidor.json", bat);
        Assert.Contains("CentralContabil-aplicativo.zip", bat);
        Assert.DoesNotContain("certificado", bat.ToLowerInvariant().Replace("impressão do certificado", ""));
    }

    [Fact] public void TodosOsBatTemFimDeLinhaDoWindows()
    {
        var raiz = Raiz();
        var ruins = Directory.GetFiles(raiz, "*.bat").Concat(Directory.GetFiles(Path.Combine(raiz, "ferramentas"), "*.bat"))
            .Where(f => { var t = File.ReadAllText(f); return t.Replace("\r\n", "").Contains('\n'); })
            .Select(Path.GetFileName).ToList();
        Assert.True(ruins.Count == 0, "Sem CRLF: " + string.Join(", ", ruins));
    }
}
