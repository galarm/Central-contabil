namespace CentralContabil.Dominio;

/// <summary>Ciclo de vida dos documentos.</summary>
public static class StatusDocumento
{
    public static readonly IReadOnlyDictionary<string, string> Rotulos = new Dictionary<string, string>
    {
        ["recebido"] = "Recebido",
        ["aguardando_identificacao"] = "Aguardando identificação",
        ["identificado"] = "Identificado",
        ["vinculado"] = "Vinculado à empresa",
        ["aguardando_conferencia"] = "Aguardando conferência",
        ["processado"] = "Processado",
        ["com_problema"] = "Com problema",
        ["pendente_resolucao"] = "Pendente de resolução",
    };

    private static readonly Dictionary<string, string[]> Transicoes = new()
    {
        ["recebido"] = ["aguardando_identificacao", "vinculado", "com_problema"],
        ["aguardando_identificacao"] = ["identificado", "com_problema", "pendente_resolucao"],
        ["identificado"] = ["vinculado", "aguardando_identificacao", "com_problema", "pendente_resolucao"],
        ["vinculado"] = ["aguardando_conferencia", "com_problema", "pendente_resolucao"],
        ["aguardando_conferencia"] = ["processado", "vinculado", "com_problema", "pendente_resolucao"],
        ["processado"] = ["com_problema"],
        ["com_problema"] = ["pendente_resolucao", "aguardando_identificacao", "vinculado", "aguardando_conferencia"],
        ["pendente_resolucao"] = ["com_problema", "aguardando_identificacao", "vinculado", "aguardando_conferencia"],
    };

    private static readonly string[] ExigemEmpresa = ["identificado", "vinculado", "aguardando_conferencia", "processado"];

    public static bool Existe(string? s) => s is not null && Rotulos.ContainsKey(s);

    /// <summary>Para quais status o documento pode ir agora.</summary>
    public static IReadOnlyList<string> Proximos(string status, bool temEmpresa, string verificacao)
    {
        if (verificacao != "limpo" || !Transicoes.TryGetValue(status, out var t)) return [];
        return t.Where(s => !ExigemEmpresa.Contains(s) || temEmpresa).ToList();
    }

    /// <summary>Mensagem de erro, ou null se pode mudar.</summary>
    public static string? PodeMudar(string status, bool temEmpresa, string verificacao, string novo)
    {
        if (verificacao != "limpo")
            return "Este arquivo não foi liberado pela verificação de segurança e não pode mudar de status.";
        if (!Existe(novo)) return "Status inválido.";
        if (ExigemEmpresa.Contains(novo) && !temEmpresa) return "Vincule o documento a uma empresa antes (pela triagem).";
        if (!Transicoes.TryGetValue(status, out var t) || !t.Contains(novo))
            return $"Não é possível ir de \"{Rotulos[status]}\" para \"{Rotulos[novo]}\".";
        return null;
    }
}
