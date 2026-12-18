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

/// <summary>A atualização pelo GitHub nunca pode deixar o escritório sem servidor.</summary>
public class AtualizacaoTestes
{
    private static string Bat()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "CentralContabil.slnx"))) d = d.Parent;
        return File.ReadAllText(Path.Combine(d!.FullName, "atualizar-do-github.bat"));
    }

    [Fact] public void TestaAVersaoNovaAParteAntesDeDesligarOServidor()
    {
        var bat = Bat();
        var testes = bat.IndexOf("dotnet test %VERIF%", StringComparison.Ordinal);
        var desliga = bat.IndexOf("taskkill /im CentralContabil.Servidor.exe", StringComparison.Ordinal);
        Assert.True(testes > 0 && desliga > testes, "Os testes precisam rodar na pasta separada ANTES de desligar o servidor.");
        Assert.Contains("git worktree add -q --detach %VERIF% %NOVA%", bat);
        Assert.Contains("copy /y .env %VERIF%\\.env", bat);
        Assert.Contains("if exist %VERIF%\\.env del /q %VERIF%\\.env", bat); // a cópia do .env não fica para trás
    }

    [Fact] public void SeCompilacaoOuBancoFalharemVoltaParaAVersaoAnteriorERelegaTudo()
    {
        var bat = Bat();
        var voltar = bat[bat.IndexOf(":voltar", StringComparison.Ordinal)..];
        Assert.Contains("git reset -q --hard %ANTIGA%", voltar);
        Assert.Contains("dotnet build", voltar);
        Assert.Contains("goto voltar", bat[bat.IndexOf("dotnet build CentralContabil.slnx", StringComparison.Ordinal)..]);
        Assert.Contains("migrar", bat);
        // Cópia do banco logo antes do "migrar" e volta do banco se o "migrar" falhar.
        var copia = bat.IndexOf("copiar-banco \"%COPIA_BANCO%\"", StringComparison.Ordinal);
        var migrar = bat.IndexOf("\"%SERVIDOR%\" migrar", StringComparison.Ordinal);
        Assert.True(copia > 0 && migrar > copia, "A cópia do banco precisa vir logo antes do migrar.");
        Assert.Contains("set \"VOLTAR_BANCO=1\" & goto voltar", bat[migrar..]);
        Assert.True(voltar.IndexOf("voltar-banco \"%COPIA_BANCO%\"", StringComparison.Ordinal) is > 0 and var v
                    && v < voltar.IndexOf("git reset", StringComparison.Ordinal), "O banco volta antes de voltar os arquivos (o comando só existe na versão nova).");
        var falhou = bat[bat.IndexOf(":falhou\r\n", StringComparison.Ordinal)..];
        Assert.Contains("call :ligar %APP_ABERTO%", falhou);
        Assert.Contains("ATUALIZAÇÃO NÃO FEITA", falhou);
        Assert.Contains("A versão anterior continua funcionando", falhou);
        // Retenção: depois de atualizar e depois de voltar o banco (antes de voltar os arquivos).
        Assert.Contains("limpar-copias", bat[migrar..bat.IndexOf("[5/5]", StringComparison.Ordinal)]);
        var limparNaVolta = voltar.IndexOf("limpar-copias", StringComparison.Ordinal);
        Assert.True(limparNaVolta > 0 && limparNaVolta < voltar.IndexOf("git reset", StringComparison.Ordinal));
        // Religar: liga o servidor se ele estiver desligado.
        var ligar = bat[bat.IndexOf(":ligar\r\n", StringComparison.Ordinal)..];
        Assert.Contains("call iniciar-servidor.bat", ligar);
    }
}

public class AtualizacaoProcessosTestes
{
    [Fact] public void SetAntesDeAmpersandUsaAspas()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "CentralContabil.slnx"))) d = d.Parent;
        var bat = File.ReadAllText(Path.Combine(d!.FullName, "atualizar-do-github.bat"));
        // "set X=1 & ..." guarda "1 " (com espaço) e o if "%X%"=="1" falha: sempre set "X=1" & ...
        var ruins = System.Text.RegularExpressions.Regex.Matches(bat, @"\bset [A-Z_]+=[^\r\n&]* &").Select(m => m.Value).ToList();
        Assert.True(ruins.Count == 0, "Sem aspas antes de &: " + string.Join(" | ", ruins));
    }

    [Fact] public void ConfereSeOServidorEstaLigadoSemCortarONome()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "CentralContabil.slnx"))) d = d.Parent;
        var bat = File.ReadAllText(Path.Combine(d!.FullName, "atualizar-do-github.bat"));
        // O tasklist em formato de tabela corta "CentralContabil.Servidor.exe"; em CSV o nome vem inteiro.
        foreach (var linha in bat.Split("\r\n").Where(l => l.Contains("tasklist")))
            Assert.Contains("/fo csv", linha);
    }
}
