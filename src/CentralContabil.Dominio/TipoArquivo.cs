using System.IO.Compression;
using System.Text;

namespace CentralContabil.Dominio;

public sealed record ResultadoTipo(bool Ok, string? Mime, string? Motivo);

/// <summary>Valida o tipo REAL do arquivo pelo conteúdo (assinatura), não só pela extensão.</summary>
public static class TipoArquivo
{
    private static readonly Dictionary<string, string> Textos = new()
    {
        ["xml"] = "application/xml", ["csv"] = "text/csv", ["txt"] = "text/plain", ["ofx"] = "application/x-ofx",
    };

    public static readonly string[] ExtensoesAceitas = ["pdf", "png", "jpg", "jpeg", "docx", "xlsx", "xml", "csv", "txt", "ofx"];

    private static string Extensao(string nome)
    {
        var i = nome.LastIndexOf('.');
        return i < 0 ? "" : nome[(i + 1)..].ToLowerInvariant();
    }

    private static bool Comeca(byte[] b, params byte[] assinatura) =>
        b.Length >= assinatura.Length && b.AsSpan(0, assinatura.Length).SequenceEqual(assinatura);

    /// <summary>Tipo binário detectado: pdf, png, jpg, docx, xlsx, zip, exe… ou null.</summary>
    public static string? Detectar(byte[] b)
    {
        if (Comeca(b, "%PDF-"u8.ToArray())) return "pdf";
        if (Comeca(b, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)) return "png";
        if (Comeca(b, 0xFF, 0xD8, 0xFF)) return "jpg";
        if (Comeca(b, (byte)'M', (byte)'Z')) return "exe";
        if (Comeca(b, 0x7F, (byte)'E', (byte)'L', (byte)'F')) return "elf";
        if (Comeca(b, 0xD0, 0xCF, 0x11, 0xE0)) return "ole"; // .doc/.xls antigos
        if (Comeca(b, (byte)'R', (byte)'a', (byte)'r', (byte)'!')) return "rar";
        if (Comeca(b, (byte)'7', (byte)'z', 0xBC, 0xAF)) return "7z";
        if (Comeca(b, 0x50, 0x4B, 0x03, 0x04))
        {
            try
            {
                using var zip = new ZipArchive(new MemoryStream(b), ZipArchiveMode.Read);
                var nomes = zip.Entries.Select(e => e.FullName).ToList();
                if (nomes.Contains("[Content_Types].xml"))
                {
                    if (nomes.Any(n => n.StartsWith("word/"))) return "docx";
                    if (nomes.Any(n => n.StartsWith("xl/"))) return "xlsx";
                }
            }
            catch (InvalidDataException) { }
            return "zip";
        }
        return null;
    }

    private static bool PareceTexto(byte[] b)
    {
        var n = Math.Min(b.Length, 64 * 1024);
        var controles = 0;
        for (var i = 0; i < n; i++)
        {
            var c = b[i];
            if (c == 0) return false;
            if (c < 9 || (c > 13 && c < 32)) controles++;
        }
        return controles / (double)Math.Max(n, 1) < 0.01;
    }

    public static ResultadoTipo Validar(string nomeOriginal, byte[] conteudo)
    {
        if (conteudo.Length == 0) return new(false, null, "Arquivo vazio.");
        var ext = Extensao(nomeOriginal);
        if (!ExtensoesAceitas.Contains(ext))
            return new(false, null, $"Extensão \".{(ext == "" ? "(sem extensão)" : ext)}\" não é aceita.");

        var detectado = Detectar(conteudo);
        if (detectado is not null)
        {
            var (aceitas, mime) = detectado switch
            {
                "pdf" => (new[] { "pdf" }, "application/pdf"),
                "png" => (new[] { "png" }, "image/png"),
                "jpg" => (new[] { "jpg", "jpeg" }, "image/jpeg"),
                "docx" => (new[] { "docx" }, "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
                "xlsx" => (new[] { "xlsx" }, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
                _ => (Array.Empty<string>(), ""),
            };
            if (aceitas.Length == 0) return new(false, null, $"Conteúdo do tipo \"{detectado}\" não é aceito.");
            if (!aceitas.Contains(ext))
                return new(false, null, $"O nome diz \".{ext}\", mas o conteúdo é \"{detectado}\". Arquivo recusado.");
            return new(true, mime, null);
        }

        if (!Textos.TryGetValue(ext, out var mimeTexto))
            return new(false, null, $"O conteúdo não corresponde a um arquivo \".{ext}\".");
        if (!PareceTexto(conteudo)) return new(false, null, $"O conteúdo não é texto, mas o nome diz \".{ext}\".");
        if (ext == "xml")
        {
            var inicio = Encoding.UTF8.GetString(conteudo, 0, Math.Min(512, conteudo.Length)).TrimStart('\uFEFF').TrimStart();
            if (!inicio.StartsWith('<')) return new(false, null, "O conteúdo não parece um XML.");
        }
        return new(true, mimeTexto, null);
    }
}
