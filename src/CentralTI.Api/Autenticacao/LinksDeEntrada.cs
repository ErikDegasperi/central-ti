using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace CentralTI.Api.Autenticacao;

/// <summary>
/// Os códigos dos links de entrada (ajuste de 27/10/2026): o app pede um, com a sessão dele, e abre o navegador com
/// ele; o navegador entra como o mesmo usuário, sem digitar a senha. Cada código é aleatório (256 bits), vale uma vez
/// só e por <see cref="Validade"/>, e fica guardado só pelo hash. Na memória do servidor: um reinício invalida os
/// pendentes, e o app simplesmente pede outro no próximo clique.
/// </summary>
public sealed class LinksDeEntrada(TimeProvider relogio)
{
    public static readonly TimeSpan Validade = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, Pendente> _pendentes = new(StringComparer.Ordinal);

    public string Criar(int usuarioId, string carimbo, string volta)
    {
        var agora = relogio.GetUtcNow();
        foreach (var (hash, pendente) in _pendentes)
        {
            if (pendente.ExpiraEm <= agora)
            {
                _pendentes.TryRemove(hash, out _);
            }
        }

        var codigo = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        _pendentes[Hash(codigo)] = new Pendente(usuarioId, carimbo, volta, agora + Validade);
        return codigo;
    }

    /// <summary>
    /// Usa o código (uma vez só): quem pediu o link e para onde ele leva; nulo se não existe ou já foi usado. Vencido,
    /// ele é descartado e volta com <see cref="Pendente.Vencido"/>: não abre a sessão, mas o login ainda leva ao destino.
    /// </summary>
    public Pendente? Usar(string? codigo) =>
        !string.IsNullOrEmpty(codigo) && _pendentes.TryRemove(Hash(codigo), out var pendente)
            ? pendente with { Vencido = pendente.ExpiraEm <= relogio.GetUtcNow() }
            : null;

    /// <summary>Só caminhos internos do painel (as mesmas regras do painel): "//site" ou "/\site" levariam a outro site.</summary>
    public static string CaminhoDeVolta(string? volta) =>
        volta is { Length: > 0 } && volta[0] == '/' && !volta.StartsWith("//", StringComparison.Ordinal)
        && !volta.StartsWith("/\\", StringComparison.Ordinal) && !volta.Any(char.IsControl)
            ? volta
            : "/";

    private static string Hash(string codigo) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(codigo)));

    public sealed record Pendente(int UsuarioId, string Carimbo, string Volta, DateTimeOffset ExpiraEm, bool Vencido = false);
}
