using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace CentralContabil.Servidor.Infra;

/// <summary>
/// Certificado HTTPS próprio do servidor (autoassinado), criado na primeira vez que o servidor roda.
/// O aplicativo confia SOMENTE neste certificado, pela "impressão digital" SHA-256 guardada no
/// arquivo de configuração do aplicativo. Assim a senha e os dados viajam criptografados na rede.
/// </summary>
public static class Certificado
{
    public static X509Certificate2 ObterOuCriar(string pastaDados, int porta)
    {
        var pasta = Path.Combine(pastaDados, "certificado");
        Directory.CreateDirectory(pasta);
        var arqCert = Path.Combine(pasta, "servidor.pem");
        var arqChave = Path.Combine(pasta, "servidor-chave.pem");

        if (!File.Exists(arqCert) || !File.Exists(arqChave))
        {
            using var rsa = RSA.Create(3072);
            var nome = Environment.MachineName;
            var pedido = new CertificateRequest($"CN={nome}, O=Central Contabil", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            var san = new SubjectAlternativeNameBuilder();
            san.AddDnsName(nome);
            san.AddDnsName("localhost");
            san.AddIpAddress(IPAddress.Loopback);
            foreach (var ip in IpsLocais()) san.AddIpAddress(ip);
            pedido.CertificateExtensions.Add(san.Build());
            pedido.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
            pedido.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
            pedido.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
            using var cert = pedido.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(5));
            File.WriteAllText(arqCert, cert.ExportCertificatePem());
            File.WriteAllText(arqChave, rsa.ExportPkcs8PrivateKeyPem());
        }

        using var pem = X509Certificate2.CreateFromPemFile(arqCert, arqChave);
        // No Windows, a chave carregada de PEM precisa ser reimportada para o HTTPS funcionar.
        var final = X509CertificateLoader.LoadPkcs12(pem.Export(X509ContentType.Pkcs12), null);
        GravarConfiguracaoDoAplicativo(pastaDados, final, porta);
        return final;
    }

    public static string Impressao(X509Certificate2 cert) => cert.GetCertHashString(HashAlgorithmName.SHA256);

    private static IEnumerable<IPAddress> IpsLocais()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Select(a => a.Address)
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                .Distinct().ToList();
        }
        catch (NetworkInformationException) { return []; }
    }

    /// <summary>
    /// Escreve "dados-servidor/aplicativo/servidor.json": o arquivo que o aplicativo de cada PC
    /// precisa para encontrar e confiar neste servidor.
    /// </summary>
    private static void GravarConfiguracaoDoAplicativo(string pastaDados, X509Certificate2 cert, int porta)
    {
        var pasta = Path.Combine(pastaDados, "aplicativo");
        Directory.CreateDirectory(pasta);
        var config = new
        {
            url = $"https://{Environment.MachineName}:{porta}",
            urlNestePc = $"https://localhost:{porta}",
            impressaoCertificado = Impressao(cert),
        };
        File.WriteAllText(Path.Combine(pasta, "servidor.json"),
            JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));
    }
}
