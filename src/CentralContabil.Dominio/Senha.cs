using System.Security.Cryptography;
using System.Text;

namespace CentralContabil.Dominio;

/// <summary>
/// Hash de senha com PBKDF2-SHA512 (embutido no .NET).
/// Formato guardado: pbkdf2-sha512$iteracoes$sal(base64)$hash(base64)
/// </summary>
public static class Senha
{
    public const int Minimo = 10;
    private const int Iteracoes = 210_000;
    private const int Tamanho = 64;

    public static string? Problema(string? senha)
    {
        if (senha is null || senha.Length < Minimo) return $"A senha precisa ter pelo menos {Minimo} caracteres.";
        if (senha.Length > 200) return "Senha longa demais.";
        return null;
    }

    public static string GerarHash(string senha)
    {
        var sal = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(senha.Normalize(NormalizationForm.FormKC)), sal, Iteracoes, HashAlgorithmName.SHA512, Tamanho);
        return $"pbkdf2-sha512${Iteracoes}${Convert.ToBase64String(sal)}${Convert.ToBase64String(hash)}";
    }

    public static bool Conferir(string senha, string guardado)
    {
        var p = guardado.Split('$');
        if (p.Length != 4 || p[0] != "pbkdf2-sha512" || !int.TryParse(p[1], out var it)) return false;
        try
        {
            var esperado = Convert.FromBase64String(p[3]);
            var calc = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(senha.Normalize(NormalizationForm.FormKC)),
                Convert.FromBase64String(p[2]), it, HashAlgorithmName.SHA512, esperado.Length);
            return CryptographicOperations.FixedTimeEquals(calc, esperado);
        }
        catch (FormatException) { return false; }
    }
}
