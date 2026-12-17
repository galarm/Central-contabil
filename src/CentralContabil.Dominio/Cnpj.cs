namespace CentralContabil.Dominio;

/// <summary>
/// Validação de CNPJ — aceita o formato numérico e o alfanumérico
/// (emitido pela Receita Federal desde julho de 2026).
/// Regra: módulo 11, com cada caractere valendo (código ASCII − 48).
/// </summary>
public static class Cnpj
{
    private static readonly int[] PesosDv1 = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
    private static readonly int[] PesosDv2 = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];

    /// <summary>Remove pontos, barra, traço e espaços; coloca em maiúsculas.</summary>
    public static string Limpar(string? valor) =>
        new string((valor ?? "").Where(c => c is not ('.' or '/' or '-' or ' ')).ToArray()).ToUpperInvariant();

    private static int Digito(string corpo, int[] pesos)
    {
        var soma = 0;
        for (var i = 0; i < pesos.Length; i++) soma += (corpo[i] - 48) * pesos[i];
        var resto = soma % 11;
        return resto < 2 ? 0 : 11 - resto;
    }

    public static string CalcularDigitos(string base12)
    {
        var dv1 = Digito(base12, PesosDv1);
        var dv2 = Digito(base12 + dv1, PesosDv2);
        return $"{dv1}{dv2}";
    }

    public static bool Valido(string? valor)
    {
        var c = Limpar(valor);
        if (c.Length != 14) return false;
        for (var i = 0; i < 12; i++)
            if (!(char.IsAsciiDigit(c[i]) || (c[i] >= 'A' && c[i] <= 'Z'))) return false;
        if (!char.IsAsciiDigit(c[12]) || !char.IsAsciiDigit(c[13])) return false;
        if (c.All(ch => ch == c[0]) && char.IsAsciiDigit(c[0])) return false; // 000…, 111…
        return CalcularDigitos(c[..12]) == c[12..];
    }

    public static string Formatar(string? valor)
    {
        var c = Limpar(valor);
        return c.Length != 14 ? valor ?? "" : $"{c[..2]}.{c[2..5]}.{c[5..8]}/{c[8..12]}-{c[12..]}";
    }
}
