using System.Globalization;
using System.Text;
using CentralContabil.Dominio;
using CentralContabil.Dominio.Contratos;
using CentralContabil.Servidor.Infra;
using Npgsql;

namespace CentralContabil.Servidor.Servicos;

/// <summary>
/// Importação de empresas a partir de planilha (.xlsx ou .csv), em dois passos:
/// 1) prévia: lê e valida TUDO, não grava nada;
/// 2) confirmação: grava só as linhas que o administrador marcou, depois de validar de novo.
/// </summary>
public sealed class ImportacaoEmpresasServico(Bd bd, Relogio relogio)
{
    public const int MaxLinhas = 2000;
    public const int MaxBytes = 5 * 1024 * 1024;
    public const string AbaEmpresas = "Empresas";

    public static readonly string[] Cabecalhos = ["Razão social", "CNPJ", "Regime", "Desde", "Código no Domínio", "Responsável"];

    private enum Coluna { Razao, Cnpj, Regime, Desde, Dominio, Responsavel }

    private static readonly Dictionary<string, Coluna> NomesDeColuna = new()
    {
        ["razaosocial"] = Coluna.Razao, ["razao"] = Coluna.Razao, ["empresa"] = Coluna.Razao, ["nomeempresarial"] = Coluna.Razao,
        ["cnpj"] = Coluna.Cnpj,
        ["regime"] = Coluna.Regime, ["regimetributario"] = Coluna.Regime,
        ["desde"] = Coluna.Desde, ["desdequando"] = Coluna.Desde, ["inicio"] = Coluna.Desde, ["iniciodoregime"] = Coluna.Desde,
        ["emvigordesde"] = Coluna.Desde, ["datainicio"] = Coluna.Desde, ["datadeinicio"] = Coluna.Desde,
        ["codigonodominio"] = Coluna.Dominio, ["codigodominio"] = Coluna.Dominio, ["dominio"] = Coluna.Dominio, ["coddominio"] = Coluna.Dominio,
        ["responsavel"] = Coluna.Responsavel, ["responsavelcarteira"] = Coluna.Responsavel, ["funcionario"] = Coluna.Responsavel,
    };

    private static readonly Dictionary<string, string> NomesDeRegime = new()
    {
        ["mei"] = "mei", ["microempreendedorindividual"] = "mei",
        ["simplesnacional"] = "simples_nacional", ["simples"] = "simples_nacional", ["sn"] = "simples_nacional",
        ["simpleshibrido"] = "simples_hibrido", ["hibrido"] = "simples_hibrido",
        ["lucropresumido"] = "lucro_presumido", ["presumido"] = "lucro_presumido", ["lp"] = "lucro_presumido",
        ["lucroreal"] = "lucro_real", ["real"] = "lucro_real", ["lr"] = "lucro_real",
    };

    /// <summary>Minúsculas, sem acentos, só letras e números ("Código no Domínio" → "codigonodominio").</summary>
    public static string Normalizar(string? s)
    {
        var d = (s ?? "").Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in d)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(ch))
                sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }

    public static string? RegimeDe(string? texto) => NomesDeRegime.GetValueOrDefault(Normalizar(texto));

    /// <summary>dd/mm/aaaa, aaaa-mm-dd ou número de data do Excel → aaaa-mm-dd.</summary>
    public static string? DataDe(string? texto)
    {
        var t = (texto ?? "").Trim();
        if (t == "") return null;
        string[] formatos = ["dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "dd.MM.yyyy", "yyyy-MM-dd", "dd/MM/yyyy HH:mm:ss", "yyyy-MM-ddTHH:mm:ss"];
        if (DateTime.TryParseExact(t, formatos, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return Ok(d);
        if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) && serial is >= 1 and < 2958466)
            return Ok(DateTime.FromOADate(Math.Floor(serial)));
        return null;
        static string? Ok(DateTime d) => d.Year is >= 1900 and <= 2100 ? d.ToString("yyyy-MM-dd") : null;
    }

    /// <summary>CNPJ como veio da planilha. Número do Excel perde os zeros da esquerda: "1222333000181" → "01222333000181".</summary>
    public static string CnpjDe(string? texto)
    {
        var t = (texto ?? "").Trim();
        if (t.Contains('E', StringComparison.OrdinalIgnoreCase) && decimal.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var dec))
            t = decimal.Truncate(dec).ToString(CultureInfo.InvariantCulture);
        if (t.EndsWith(".0", StringComparison.Ordinal)) t = t[..^2];
        var limpo = Cnpj.Limpar(t);
        return limpo.Length is >= 11 and < 14 && limpo.All(char.IsAsciiDigit) ? limpo.PadLeft(14, '0') : limpo;
    }

    // ------------------------------------------------------------------ modelo
    public static byte[] Modelo()
    {
        var regimes = Rotulos.Regimes.Values.ToArray();
        var empresas = new AbaXlsx(AbaEmpresas, [Cabecalhos.Cast<object?>().ToArray()])
        {
            Larguras = [46, 22, 20, 14, 20, 28],
            FormatoColunas = [null, "texto", null, "data", "texto", null],
            Lista = (2, regimes),
        };
        var instrucoes = new AbaXlsx("Instruções",
        [
            ["Como preencher a aba \"Empresas\""],
            [""],
            ["Uma empresa por linha. Não mude os títulos da primeira linha."],
            ["Razão social (obrigatória): como no cartão CNPJ."],
            ["CNPJ (obrigatório): com ou sem pontos; numérico ou alfanumérico. A coluna já está como texto para não perder zeros."],
            ["Regime (obrigatório): " + string.Join(", ", regimes) + "."],
            ["Desde (obrigatória): desde quando a empresa está nesse regime, em dd/mm/aaaa."],
            ["Código no Domínio (opcional): o código da empresa no sistema Domínio."],
            ["Responsável (opcional): nome ou e-mail de um usuário ativo da Central. A empresa entra na carteira dele."],
            [""],
            ["Ao importar, a Central mostra uma prévia com os erros ANTES de gravar e só grava as linhas que você confirmar."],
            ["Também pode ser enviado um .csv com as mesmas colunas (separado por ponto e vírgula)."],
            [""],
            ["Exemplo (FICTÍCIO, não copie para a aba Empresas):"],
            [.. Cabecalhos],
            ["Mercearia Exemplo LTDA", "11.444.777/0001-61", "Simples Nacional", "01/01/2020", "123", "Tony"],
        ])
        { Larguras = [110], CabecalhoEmNegrito = false };
        return Planilhas.EscreverXlsx([empresas, instrucoes]);
    }

    // ------------------------------------------------------------------ prévia
    public async Task<PreviaImportacao> PreviaAsync(UsuarioLogado u, PedidoPreviaImportacao p)
    {
        Acesso.ExigirAdmin(u);
        byte[] bytes;
        try { bytes = Convert.FromBase64String(p.ConteudoBase64 ?? ""); }
        catch (FormatException) { throw new ErroValidacao("Arquivo inválido."); }
        if (bytes.Length == 0) throw new ErroValidacao("O arquivo está vazio.");
        if (bytes.Length > MaxBytes) throw new ErroValidacao($"A planilha passa de {MaxBytes / 1024 / 1024} MB.");
        var nome = Path.GetFileName(p.NomeArquivo ?? "planilha");
        var tabela = Planilhas.Ler(nome, bytes, AbaEmpresas);
        var linhas = Interpretar(tabela);
        await using var c = await bd.AbrirAsync();
        return new PreviaImportacao(nome, await ValidarAsync(c, linhas, null));
    }

    private static List<LinhaImportacao> Interpretar(List<LinhaPlanilha> tabela)
    {
        var cabecalho = tabela.FirstOrDefault(l => l.Celulas.Any(c => c.Trim() != ""))
                        ?? throw new ErroValidacao("A planilha está vazia.");
        var mapa = new Dictionary<Coluna, int>();
        for (var i = 0; i < cabecalho.Celulas.Length; i++)
            if (NomesDeColuna.TryGetValue(Normalizar(cabecalho.Celulas[i]), out var col) && !mapa.ContainsKey(col)) mapa[col] = i;
        var faltando = new[] { Coluna.Razao, Coluna.Cnpj, Coluna.Regime, Coluna.Desde }.Where(c => !mapa.ContainsKey(c))
            .Select(c => Cabecalhos[(int)c]).ToList();
        if (faltando.Count > 0)
            throw new ErroValidacao($"A primeira linha precisa ter os títulos das colunas. Faltando: {string.Join(", ", faltando)}. Use a planilha-modelo.");

        string Cel(LinhaPlanilha l, Coluna c) => mapa.TryGetValue(c, out var i) && i < l.Celulas.Length ? l.Celulas[i].Trim() : "";
        var dados = tabela.Where(l => l.Numero > cabecalho.Numero && l.Celulas.Any(x => x.Trim() != "")).ToList();
        if (dados.Count == 0) throw new ErroValidacao("A planilha não tem nenhuma empresa abaixo dos títulos.");
        if (dados.Count > MaxLinhas) throw new ErroValidacao($"A planilha tem {dados.Count} linhas; o máximo é {MaxLinhas} por importação.");
        return dados.Select(l => new LinhaImportacao(l.Numero, Cel(l, Coluna.Razao), Cel(l, Coluna.Cnpj), Cel(l, Coluna.Regime), Cel(l, Coluna.Desde),
            Vazio(Cel(l, Coluna.Dominio)), Vazio(Cel(l, Coluna.Responsavel)), null, null, null, null, [], [])).ToList();
    }

    private static string? Vazio(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>Valida cada linha contra a própria planilha e contra o banco. Não grava nada.</summary>
    private async Task<List<LinhaImportacao>> ValidarAsync(NpgsqlConnection c, List<LinhaImportacao> entrada, NpgsqlTransaction? tx)
    {
        var cnpjsNoBanco = (await c.ListarAsync("SELECT cnpj, razao_social FROM empresas", r => (Cnpj: r.Ler<string>("cnpj").Trim(), Nome: r.Ler<string>("razao_social")), null, tx))
            .ToDictionary(x => x.Cnpj, x => x.Nome);
        var dominiosNoBanco = (await c.ListarAsync("SELECT codigo_dominio, razao_social FROM empresas WHERE codigo_dominio IS NOT NULL",
                r => (Codigo: r.Ler<string>("codigo_dominio"), Nome: r.Ler<string>("razao_social")), null, tx))
            .GroupBy(x => x.Codigo.Trim(), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Nome, StringComparer.OrdinalIgnoreCase);
        var usuarios = await c.ListarAsync("SELECT id, nome, email, ativo FROM usuarios",
            r => (Id: r.Ler<Guid>("id"), Nome: r.Ler<string>("nome"), Email: r.Ler<string>("email"), Ativo: r.Ler<bool>("ativo")), null, tx);
        var hoje = relogio.Hoje;
        var opcoesRegime = string.Join(", ", Rotulos.Regimes.Values.SkipLast(1)) + " ou " + Rotulos.Regimes.Values.Last();

        var primeiraDoCnpj = new Dictionary<string, int>();
        var primeiraDoDominio = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var saida = new List<LinhaImportacao>();
        foreach (var l in entrada)
        {
            var erros = new List<string>();
            var avisos = new List<string>();
            var razao = (l.RazaoSocial ?? "").Trim();
            if (razao.Length < 2) erros.Add("Razão social vazia.");
            else if (razao.Length > 200) erros.Add("Razão social longa demais (máximo 200 letras).");

            var cnpj = CnpjDe(l.Cnpj);
            if (cnpj == "") erros.Add("CNPJ vazio.");
            else if (!Cnpj.Valido(cnpj)) erros.Add($"CNPJ inválido: \"{l.Cnpj}\" (confira os dígitos).");
            else if (primeiraDoCnpj.TryGetValue(cnpj, out var outra)) erros.Add($"CNPJ repetido na planilha (já está na linha {outra}).");
            else if (cnpjsNoBanco.TryGetValue(cnpj, out var existente)) erros.Add($"Empresa já cadastrada na Central: {existente}.");
            if (cnpj != "" && Cnpj.Valido(cnpj)) primeiraDoCnpj.TryAdd(cnpj, l.Linha);

            var regime = RegimeDe(l.Regime);
            if (string.IsNullOrWhiteSpace(l.Regime)) erros.Add("Regime vazio.");
            else if (regime is null) erros.Add($"Regime desconhecido: \"{l.Regime}\". Use {opcoesRegime}.");

            var desde = DataDe(l.Desde);
            if (string.IsNullOrWhiteSpace(l.Desde)) erros.Add("\"Desde\" vazio: informe desde quando a empresa está nesse regime.");
            else if (desde is null) erros.Add($"Data inválida em \"Desde\": \"{l.Desde}\" (use dd/mm/aaaa).");
            else if (string.CompareOrdinal(desde, hoje) > 0) avisos.Add($"\"Desde\" é uma data futura ({Rotulos.Data(desde)}).");

            var dominio = Vazio(l.CodigoDominio);
            if (dominio is not null)
            {
                if (dominio.Length > 30) erros.Add("Código no Domínio longo demais.");
                else if (dominiosNoBanco.TryGetValue(dominio, out var dono)) avisos.Add($"Código no Domínio {dominio} já é usado por {dono}.");
                else if (primeiraDoDominio.TryGetValue(dominio, out var outraLinha)) avisos.Add($"Código no Domínio {dominio} repetido (linha {outraLinha}).");
                primeiraDoDominio.TryAdd(dominio, l.Linha);
            }

            Guid? respId = null;
            string? respNome = null;
            var resp = Vazio(l.Responsavel);
            if (resp is null) avisos.Add("Sem responsável: a empresa não entra na carteira de ninguém.");
            else
            {
                var achados = usuarios.Where(x => string.Equals(x.Email, resp, StringComparison.OrdinalIgnoreCase)).ToList();
                if (achados.Count == 0) achados = usuarios.Where(x => Normalizar(x.Nome) == Normalizar(resp)).ToList();
                if (achados.Count == 0) erros.Add($"Responsável não encontrado: \"{resp}\" (use o nome ou o e-mail de um usuário da Central).");
                else if (achados.Count > 1) erros.Add($"Há mais de um usuário chamado \"{resp}\": use o e-mail.");
                else if (!achados[0].Ativo) erros.Add($"O usuário \"{achados[0].Nome}\" está desativado.");
                else { respId = achados[0].Id; respNome = achados[0].Nome; }
            }

            saida.Add(new LinhaImportacao(l.Linha, razao, (l.Cnpj ?? "").Trim(), (l.Regime ?? "").Trim(), (l.Desde ?? "").Trim(), dominio, resp,
                regime, desde, respId, respNome, erros, avisos));
        }
        return saida;
    }

    // ------------------------------------------------------------------ confirmação
    public async Task<ResultadoImportacao> ConfirmarAsync(UsuarioLogado u, PedidoConfirmarImportacao p)
    {
        Acesso.ExigirAdmin(u);
        if (p.Linhas is null || p.Linhas.Count == 0) throw new ErroValidacao("Marque pelo menos uma empresa para importar.");
        if (p.Linhas.Count > MaxLinhas) throw new ErroValidacao($"O máximo é {MaxLinhas} empresas por importação.");
        var arquivo = Path.GetFileName(p.NomeArquivo ?? "planilha");
        // Só os textos da planilha valem: o que a Central "entendeu" é recalculado aqui.
        var entrada = p.Linhas.Select(l => new LinhaImportacao(l.Linha, l.RazaoSocial ?? "", l.Cnpj ?? "", l.Regime ?? "", l.Desde ?? "",
            l.CodigoDominio, l.Responsavel, null, null, null, null, [], [])).ToList();

        await using var c = await bd.AbrirAsync();
        await using var tx = await c.BeginTransactionAsync();
        // Uma importação por vez: evita duas pessoas importando a mesma empresa ao mesmo tempo.
        await c.ExecutarAsync("LOCK TABLE empresas IN SHARE ROW EXCLUSIVE MODE", null, tx);
        var linhas = await ValidarAsync(c, entrada, tx);
        var recusadas = linhas.Where(l => !l.Pronta).ToList();
        if (recusadas.Count > 0)
        {
            await tx.RollbackAsync();
            return new ResultadoImportacao(0, recusadas);
        }

        foreach (var l in linhas)
        {
            var cnpj = CnpjDe(l.Cnpj);
            var id = await c.EscalarAsync<Guid>("""
                INSERT INTO empresas (razao_social, cnpj, codigo_dominio, situacao) VALUES (@razao, @cnpj, @dominio, 'ativa') RETURNING id
                """, new Dictionary<string, object?> { ["razao"] = l.RazaoSocial, ["cnpj"] = cnpj, ["dominio"] = l.CodigoDominio }, tx);
            await c.ExecutarAsync("INSERT INTO empresa_regimes (empresa_id, regime, inicio) VALUES (@id, @regime, @inicio::date)",
                new { id, regime = l.RegimeCodigo, inicio = l.DesdeData }, tx);
            if (l.ResponsavelId is { } rid)
                await c.ExecutarAsync("INSERT INTO empresa_acessos (empresa_id, usuario_id, tipo, area) VALUES (@id, @rid, 'carteira', 'geral')",
                    new { id, rid }, tx);
            await Registro.GravarAsync(c, u, new("empresa.importada", "empresa",
                $"Cadastro importado da planilha {arquivo} (linha {l.Linha}): {l.RazaoSocial} ({Rotulos.De(Rotulos.Regimes, l.RegimeCodigo)} desde {Rotulos.Data(l.DesdeData)})" +
                (l.ResponsavelNome is null ? ", sem responsável." : $", responsável {l.ResponsavelNome}."),
                id.ToString(), id, Depois: new Dictionary<string, object?>
                {
                    ["razaoSocial"] = l.RazaoSocial, ["cnpj"] = cnpj, ["codigoDominio"] = l.CodigoDominio, ["situacao"] = "ativa",
                    ["regime"] = l.RegimeCodigo, ["regimeInicio"] = l.DesdeData, ["responsavel"] = l.ResponsavelNome,
                    ["planilha"] = arquivo, ["linha"] = l.Linha,
                }), tx);
        }
        await Registro.GravarAsync(c, u, new("empresas.importacao", "empresa",
            $"Importação da planilha {arquivo}: {linhas.Count} empresa(s) cadastrada(s).", null, null,
            Depois: new Dictionary<string, object?> { ["planilha"] = arquivo, ["empresas"] = linhas.Count }), tx);
        await tx.CommitAsync();
        return new ResultadoImportacao(linhas.Count, []);
    }
}
