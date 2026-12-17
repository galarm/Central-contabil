using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CentralContabil.Servidor.Infra;

/// <summary>Uma linha lida da planilha: número da linha no arquivo (1 = cabeçalho) e o texto de cada célula.</summary>
public sealed record LinhaPlanilha(int Numero, string[] Celulas);

/// <summary>Uma aba para escrever num .xlsx.</summary>
public sealed record AbaXlsx(string Nome, IReadOnlyList<object?[]> Linhas)
{
    public double[]? Larguras { get; init; }
    /// <summary>Estilo de cada coluna: "texto" (mantém zeros à esquerda) ou "data" (dd/mm/aaaa).</summary>
    public string?[]? FormatoColunas { get; init; }
    public bool CabecalhoEmNegrito { get; init; } = true;
    /// <summary>Lista de valores aceitos numa coluna (ex.: regimes), com o índice da coluna (0 = A).</summary>
    public (int Coluna, string[] Valores)? Lista { get; init; }
}

/// <summary>
/// Leitura de planilhas .xlsx e .csv e escrita de .xlsx simples, sem bibliotecas de terceiros.
/// Só texto e números: fórmulas valem pelo último valor salvo pelo Excel.
/// </summary>
public static class Planilhas
{
    private const long MaxDescompactado = 50L * 1024 * 1024;

    public static List<LinhaPlanilha> Ler(string nomeArquivo, byte[] conteudo, string? abaPreferida = null)
    {
        var ext = Path.GetExtension(nomeArquivo ?? "").ToLowerInvariant();
        return ext switch
        {
            ".xlsx" => LerXlsx(conteudo, abaPreferida),
            ".csv" or ".txt" => LerCsv(conteudo),
            ".xls" => throw new ErroValidacao("Arquivo .xls (Excel antigo) não é aceito. No Excel, use Salvar como > Pasta de Trabalho do Excel (.xlsx)."),
            ".ods" => throw new ErroValidacao("Arquivo .ods não é aceito. Salve como .xlsx ou .csv."),
            _ => throw new ErroValidacao("Envie uma planilha .xlsx ou .csv."),
        };
    }

    // ------------------------------------------------------------------ CSV
    public static List<LinhaPlanilha> LerCsv(byte[] bytes)
    {
        var texto = Decodificar(bytes);
        var primeira = texto.Split('\n', 2)[0];
        var sep = new[] { ';', ',', '\t' }.OrderByDescending(c => primeira.Count(x => x == c)).First();
        var linhas = new List<LinhaPlanilha>();
        var celulas = new List<string>();
        var atual = new StringBuilder();
        var aspas = false;
        var numero = 1;
        var inicioDaLinha = 1;
        for (var i = 0; i < texto.Length; i++)
        {
            var ch = texto[i];
            if (aspas)
            {
                if (ch == '"' && i + 1 < texto.Length && texto[i + 1] == '"') { atual.Append('"'); i++; }
                else if (ch == '"') aspas = false;
                else { if (ch == '\n') numero++; atual.Append(ch); }
                continue;
            }
            if (ch == '"' && atual.Length == 0) aspas = true;
            else if (ch == sep) { celulas.Add(atual.ToString()); atual.Clear(); }
            else if (ch == '\r') { }
            else if (ch == '\n')
            {
                celulas.Add(atual.ToString()); atual.Clear();
                linhas.Add(new LinhaPlanilha(inicioDaLinha, celulas.Select(c => c.Trim()).ToArray()));
                celulas = [];
                numero++;
                inicioDaLinha = numero;
            }
            else atual.Append(ch);
        }
        if (atual.Length > 0 || celulas.Count > 0)
        {
            celulas.Add(atual.ToString());
            linhas.Add(new LinhaPlanilha(inicioDaLinha, celulas.Select(c => c.Trim()).ToArray()));
        }
        return linhas;
    }

    /// <summary>UTF-8 (com ou sem BOM); se não for UTF-8 válido, Windows-1252 (o "CSV separado por ;" do Excel em português).</summary>
    private static string Decodificar(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        try { return new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(1252).GetString(bytes);
        }
    }

    // ------------------------------------------------------------------ XLSX (leitura)
    public static List<LinhaPlanilha> LerXlsx(byte[] bytes, string? abaPreferida = null)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
            var workbook = Xml(zip, "xl/workbook.xml") ?? throw new ErroValidacao("A planilha .xlsx está danificada (sem xl/workbook.xml).");
            var rels = Xml(zip, "xl/_rels/workbook.xml.rels");
            var abas = workbook.Descendants().Where(e => e.Name.LocalName == "sheet")
                .Select(e => (Nome: (string?)e.Attribute("name") ?? "",
                              Rid: e.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value ?? ""))
                .ToList();
            if (abas.Count == 0) throw new ErroValidacao("A planilha não tem nenhuma aba.");
            var aba = abas.FirstOrDefault(a => abaPreferida is not null && string.Equals(a.Nome.Trim(), abaPreferida, StringComparison.OrdinalIgnoreCase));
            if (aba.Nome is null || aba.Rid == "") aba = abas[0];
            var alvo = rels?.Descendants().Where(e => e.Name.LocalName == "Relationship")
                .FirstOrDefault(e => (string?)e.Attribute("Id") == aba.Rid)?.Attribute("Target")?.Value
                ?? throw new ErroValidacao("A planilha .xlsx está danificada (aba sem arquivo).");
            var caminho = alvo.StartsWith('/') ? alvo.TrimStart('/') : "xl/" + alvo;
            var compartilhados = Xml(zip, "xl/sharedStrings.xml")?.Root?.Elements().Where(e => e.Name.LocalName == "si")
                .Select(TextoDe).ToList() ?? [];
            var folha = Xml(zip, caminho) ?? throw new ErroValidacao("A planilha .xlsx está danificada (aba não encontrada).");

            var linhas = new List<LinhaPlanilha>();
            var proximaLinha = 1;
            foreach (var row in folha.Descendants().Where(e => e.Name.LocalName == "row"))
            {
                var numero = int.TryParse((string?)row.Attribute("r"), out var n) ? n : proximaLinha;
                proximaLinha = numero + 1;
                var celulas = new SortedDictionary<int, string>();
                var proximaColuna = 0;
                foreach (var c in row.Elements().Where(e => e.Name.LocalName == "c"))
                {
                    var col = ColunaDe((string?)c.Attribute("r")) ?? proximaColuna;
                    proximaColuna = col + 1;
                    var tipo = (string?)c.Attribute("t");
                    var v = c.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value;
                    var texto = tipo switch
                    {
                        "s" => int.TryParse(v, out var i) && i >= 0 && i < compartilhados.Count ? compartilhados[i] : "",
                        "inlineStr" => c.Elements().FirstOrDefault(e => e.Name.LocalName == "is") is { } isEl ? TextoDe(isEl) : "",
                        "b" => v == "1" ? "VERDADEIRO" : "FALSO",
                        "e" => "",
                        _ => v ?? "",
                    };
                    celulas[col] = texto.Trim();
                }
                if (celulas.Count == 0) continue;
                var arr = new string[celulas.Keys.Max() + 1];
                for (var i = 0; i < arr.Length; i++) arr[i] = celulas.TryGetValue(i, out var t) ? t : "";
                linhas.Add(new LinhaPlanilha(numero, arr));
            }
            return linhas;
        }
        catch (InvalidDataException) { throw new ErroValidacao("O arquivo não é uma planilha .xlsx válida (ou está protegido por senha)."); }
        catch (XmlException) { throw new ErroValidacao("A planilha .xlsx está danificada."); }
    }

    private static XDocument? Xml(ZipArchive zip, string caminho)
    {
        var e = zip.GetEntry(caminho) ?? zip.Entries.FirstOrDefault(x => string.Equals(x.FullName, caminho, StringComparison.OrdinalIgnoreCase));
        if (e is null) return null;
        if (e.Length > MaxDescompactado) throw new ErroValidacao("A planilha é grande demais.");
        using var s = e.Open();
        using var r = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(r);
    }

    /// <summary>Texto de um &lt;si&gt; ou &lt;is&gt;: junta os &lt;t&gt; (inclusive texto com formatação), ignorando a pronúncia (rPh).</summary>
    private static string TextoDe(XElement e) =>
        string.Concat(e.Descendants().Where(x => x.Name.LocalName == "t" && x.Parent?.Name.LocalName != "rPh").Select(x => x.Value));

    private static int? ColunaDe(string? referencia)
    {
        if (string.IsNullOrEmpty(referencia)) return null;
        var col = 0;
        var achou = false;
        foreach (var ch in referencia)
        {
            if (ch is >= 'A' and <= 'Z') { col = col * 26 + (ch - 'A' + 1); achou = true; }
            else break;
        }
        return achou ? col - 1 : null;
    }

    // ------------------------------------------------------------------ XLSX (escrita)
    public static byte[] EscreverXlsx(IReadOnlyList<AbaXlsx> abas)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            void Grava(string caminho, string conteudo)
            {
                using var w = new StreamWriter(zip.CreateEntry(caminho, CompressionLevel.Optimal).Open(), new UTF8Encoding(false));
                w.Write(conteudo);
            }
            var tipos = new StringBuilder("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>""");
            for (var i = 1; i <= abas.Count; i++)
                tipos.Append($"""<Override PartName="/xl/worksheets/sheet{i}.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>""");
            tipos.Append("</Types>");
            Grava("[Content_Types].xml", tipos.ToString());
            Grava("_rels/.rels", """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>""");

            var wb = new StringBuilder("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>""");
            var wbRels = new StringBuilder("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">""");
            for (var i = 1; i <= abas.Count; i++)
            {
                wb.Append($"""<sheet name="{X(abas[i - 1].Nome)}" sheetId="{i}" r:id="rId{i}"/>""");
                wbRels.Append($"""<Relationship Id="rId{i}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet{i}.xml"/>""");
            }
            wb.Append("</sheets></workbook>");
            wbRels.Append($"""<Relationship Id="rId{abas.Count + 1}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>""");
            Grava("xl/workbook.xml", wb.ToString());
            Grava("xl/_rels/workbook.xml.rels", wbRels.ToString());
            // Estilos: 0 normal, 1 negrito, 2 texto (@), 3 data dd/mm/aaaa, 4 negrito com quebra de linha.
            Grava("xl/styles.xml", """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><numFmts count="1"><numFmt numFmtId="164" formatCode="dd/mm/yyyy"/></numFmts><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border/></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="5"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/><xf numFmtId="49" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1" applyAlignment="1"><alignment wrapText="1"/></xf></cellXfs></styleSheet>""");
            for (var i = 0; i < abas.Count; i++) Grava($"xl/worksheets/sheet{i + 1}.xml", Folha(abas[i]));
        }
        return ms.ToArray();
    }

    private static string Folha(AbaXlsx aba)
    {
        int Estilo(int col) => aba.FormatoColunas is { } f && col < f.Length ? f[col] switch { "texto" => 2, "data" => 3, _ => 0 } : 0;
        var sb = new StringBuilder("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">""");
        if (aba.CabecalhoEmNegrito) sb.Append("""<sheetViews><sheetView workbookViewId="0"><pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews>""");
        var ncol = Math.Max(aba.Larguras?.Length ?? 0, aba.Linhas.Count == 0 ? 0 : aba.Linhas.Max(l => l.Length));
        if (ncol > 0)
        {
            sb.Append("<cols>");
            for (var c = 0; c < ncol; c++)
            {
                var larg = aba.Larguras is { } l && c < l.Length ? l[c] : 14;
                sb.Append(CultureInfo.InvariantCulture, $"""<col min="{c + 1}" max="{c + 1}" width="{larg}" customWidth="1" style="{Estilo(c)}"/>""");
            }
            sb.Append("</cols>");
        }
        sb.Append("<sheetData>");
        for (var r = 0; r < aba.Linhas.Count; r++)
        {
            sb.Append($"""<row r="{r + 1}">""");
            var linha = aba.Linhas[r];
            for (var c = 0; c < linha.Length; c++)
            {
                var v = linha[c];
                if (v is null) continue;
                var refCel = $"{Letra(c)}{r + 1}";
                var estilo = r == 0 && aba.CabecalhoEmNegrito ? 1 : Estilo(c);
                switch (v)
                {
                    case DateOnly d:
                        sb.Append(CultureInfo.InvariantCulture, $"""<c r="{refCel}" s="3"><v>{d.ToDateTime(TimeOnly.MinValue).ToOADate()}</v></c>""");
                        break;
                    case int or long or double or decimal:
                        sb.Append(CultureInfo.InvariantCulture, $"""<c r="{refCel}" s="{estilo}"><v>{Convert.ToString(v, CultureInfo.InvariantCulture)}</v></c>""");
                        break;
                    default:
                        sb.Append($"""<c r="{refCel}" s="{estilo}" t="inlineStr"><is><t xml:space="preserve">{X(v.ToString() ?? "")}</t></is></c>""");
                        break;
                }
            }
            sb.Append("</row>");
        }
        sb.Append("</sheetData>");
        if (aba.Lista is { } lista)
        {
            var formula = X("\"" + string.Join(",", lista.Valores) + "\"");
            var col = Letra(lista.Coluna);
            sb.Append($"""<dataValidations count="1"><dataValidation type="list" allowBlank="1" showErrorMessage="1" errorTitle="Regime" error="Escolha um regime da lista." sqref="{col}2:{col}5000"><formula1>{formula}</formula1></dataValidation></dataValidations>""");
        }
        sb.Append("</worksheet>");
        return sb.ToString();
    }

    private static string Letra(int col)
    {
        var s = "";
        col++;
        while (col > 0) { var m = (col - 1) % 26; s = (char)('A' + m) + s; col = (col - 1) / 26; }
        return s;
    }

    private static string X(string s) => SecurityElement.Escape(new string(s.Where(XmlConvert.IsXmlChar).ToArray())) ?? "";
}
