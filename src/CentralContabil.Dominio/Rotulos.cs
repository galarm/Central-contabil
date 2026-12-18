namespace CentralContabil.Dominio;

/// <summary>Códigos guardados no banco e os textos mostrados na tela.</summary>
public static class Rotulos
{
    public static readonly IReadOnlyDictionary<string, string> Regimes = new Dictionary<string, string>
    {
        ["mei"] = "MEI",
        ["simples_nacional"] = "Simples Nacional",
        ["simples_hibrido"] = "Simples Híbrido",
        ["lucro_presumido"] = "Lucro Presumido",
        ["lucro_real"] = "Lucro Real",
    };

    public static readonly IReadOnlyDictionary<string, string> Situacoes = new Dictionary<string, string>
    {
        ["ativa"] = "Ativa", ["paralisada"] = "Paralisada", ["baixada"] = "Baixada",
    };

    public static readonly IReadOnlyDictionary<string, string> Areas = new Dictionary<string, string>
    {
        ["geral"] = "Geral", ["fiscal"] = "Fiscal", ["contabil"] = "Contábil", ["pessoal"] = "Pessoal (DP)",
    };

    public static readonly IReadOnlyDictionary<string, string> TiposAcesso = new Dictionary<string, string>
    {
        ["carteira"] = "Carteira (responsável)", ["liberado"] = "Só acesso liberado",
    };

    public static readonly IReadOnlyDictionary<string, string> TiposDocumento = new Dictionary<string, string>
    {
        ["nota_fiscal"] = "Nota fiscal",
        ["extrato_bancario"] = "Extrato bancário",
        ["folha_pagamento"] = "Folha / documentos de pessoal",
        ["guia_imposto"] = "Guia de imposto",
        ["comprovante"] = "Comprovante de pagamento",
        ["contrato"] = "Contrato / alteração contratual",
        ["relatorio"] = "Relatório",
        ["outro"] = "Outro",
    };

    public static readonly IReadOnlyDictionary<string, string> Canais = new Dictionary<string, string>
    {
        ["whatsapp"] = "WhatsApp", ["email"] = "E-mail", ["pessoalmente"] = "Entregue pessoalmente",
        ["correio"] = "Correio", ["outro"] = "Outro",
    };

    public static readonly IReadOnlyDictionary<string, string> Verificacoes = new Dictionary<string, string>
    {
        ["pendente"] = "Verificando",
        ["limpo"] = "Liberado",
        ["infectado"] = "Bloqueado (ameaça)",
        ["indisponivel"] = "Aguardando antivírus",
        ["rejeitado"] = "Recusado (tipo/tamanho)",
    };

    public static readonly IReadOnlyDictionary<string, string> TiposObrigacao = new Dictionary<string, string>
    {
        ["fiscal"] = "Fiscal", ["contabil"] = "Contábil", ["trabalhista"] = "Trabalhista",
    };

    public static readonly IReadOnlyDictionary<string, string> Ajustes = new Dictionary<string, string>
    {
        ["postergar"] = "Fim de semana → próximo dia útil",
        ["antecipar"] = "Fim de semana → dia útil anterior",
        ["manter"] = "Manter a data",
    };

    public static readonly IReadOnlyDictionary<string, string> Perfis = new Dictionary<string, string>
    {
        ["admin"] = "Administrador", ["colaborador"] = "Colaborador",
    };

    public static string De(IReadOnlyDictionary<string, string> mapa, string? codigo) =>
        codigo is not null && mapa.TryGetValue(codigo, out var t) ? t : codigo ?? "—";

    /// <summary>AAAA-MM → MM/AAAA</summary>
    public static string Competencia(string? c) => string.IsNullOrEmpty(c) || c.Length < 7 ? "—" : $"{c[5..7]}/{c[..4]}";

    /// <summary>AAAA-MM-DD → DD/MM/AAAA</summary>
    public static string Data(string? iso) =>
        string.IsNullOrEmpty(iso) || iso.Length < 10 ? "—" : $"{iso[8..10]}/{iso[5..7]}/{iso[..4]}";

    public static readonly IReadOnlyDictionary<string, string> Abrangencias = new Dictionary<string, string>
    {
        ["nacional"] = "Nacional", ["estadual"] = "Estadual", ["municipal"] = "Municipal",
    };
}
