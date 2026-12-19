using System.Globalization;
using System.Security.Cryptography;
using CentralTI.Application.Portas;

namespace CentralTI.Infrastructure.Seguranca;

/// <summary>
/// PBKDF2-HMAC-SHA256 com 600.000 iterações e sal aleatório de 16 bytes (recomendação da OWASP),
/// só com a biblioteca do .NET. Formato gravado: <c>pbkdf2-sha256$iteracoes$sal$hash</c> (Base64).
/// O número de iterações fica no próprio hash: o custo pode subir no futuro sem invalidar as senhas existentes.
/// </summary>
public sealed class HashDeSenhaPbkdf2 : IHashDeSenha
{
    private const string Algoritmo = "pbkdf2-sha256";
    private const int Iteracoes = 600_000;
    private const int TamanhoDoSal = 16;
    private const int TamanhoDoHash = 32;

    private readonly Lazy<string> _hashFicticio;

    public HashDeSenhaPbkdf2() =>
        _hashFicticio = new Lazy<string>(() => Gerar(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));

    public string HashFicticio => _hashFicticio.Value;

    public string Gerar(string senha)
    {
        ArgumentNullException.ThrowIfNull(senha);

        var sal = RandomNumberGenerator.GetBytes(TamanhoDoSal);
        var hash = Derivar(senha, sal, Iteracoes, TamanhoDoHash);
        return string.Join('$',
            Algoritmo,
            Iteracoes.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(sal),
            Convert.ToBase64String(hash));
    }

    public bool Verificar(string senha, string hash)
    {
        ArgumentNullException.ThrowIfNull(senha);

        if (string.IsNullOrEmpty(hash)
            || hash.Split('$') is not [Algoritmo, var textoIteracoes, var textoSal, var textoHash]
            || !int.TryParse(textoIteracoes, NumberStyles.None, CultureInfo.InvariantCulture, out var iteracoes)
            || iteracoes <= 0)
        {
            return false;
        }

        byte[] sal;
        byte[] esperado;
        try
        {
            sal = Convert.FromBase64String(textoSal);
            esperado = Convert.FromBase64String(textoHash);
        }
        catch (FormatException)
        {
            return false;
        }

        if (sal.Length == 0 || esperado.Length == 0)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Derivar(senha, sal, iteracoes, esperado.Length), esperado);
    }

    private static byte[] Derivar(string senha, byte[] sal, int iteracoes, int tamanho) =>
        Rfc2898DeriveBytes.Pbkdf2(senha, sal, iteracoes, HashAlgorithmName.SHA256, tamanho);
}
