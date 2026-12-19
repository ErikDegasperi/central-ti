using System.Collections.Concurrent;

namespace CentralTI.Api.Autenticacao;

/// <summary>
/// Limite de senhas erradas por endereço de rede (revisão de 19/12/2026). Não bloqueia a conta (decisão de 19/10/2026):
/// só faz o endereço que errou demais esperar. Depois de <see cref="MaximoDeFalhas"/> logins recusados em
/// <see cref="Janela"/>, o servidor responde 429 sem conferir a senha nem gravar no histórico. Assim, ninguém tenta senhas
/// em série nem enche o histórico, que só aceita acréscimos. Erro de preenchimento (campo vazio) não conta; quem acerta a
/// senha entra normalmente enquanto não estiver bloqueado.
/// </summary>
/// <remarks>
/// Na memória do servidor: um reinício zera as contagens. Sem endereço (servidor de testes em memória), não há limite.
/// </remarks>
public sealed class LimiteDeTentativasDeLogin(TimeProvider relogio)
{
    public const int MaximoDeFalhas = 10;
    public static readonly TimeSpan Janela = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, Queue<DateTimeOffset>> _falhas = new(StringComparer.Ordinal);

    /// <summary>Quanto falta para este endereço poder tentar de novo; nulo se ele pode tentar agora.</summary>
    public TimeSpan? Espera(string? endereco)
    {
        if (endereco is null || !_falhas.TryGetValue(endereco, out var falhas))
        {
            return null;
        }

        var agora = relogio.GetUtcNow();
        lock (falhas)
        {
            Descartar(falhas, agora);
            return falhas.Count >= MaximoDeFalhas ? falhas.Peek() + Janela - agora : null;
        }
    }

    public void RegistrarFalha(string? endereco)
    {
        if (endereco is null)
        {
            return;
        }

        var agora = relogio.GetUtcNow();
        var falhas = _falhas.GetOrAdd(endereco, _ => new Queue<DateTimeOffset>());
        lock (falhas)
        {
            Descartar(falhas, agora);
            falhas.Enqueue(agora);
        }

        // Limpeza dos endereços que pararam de errar (a rede é interna: a lista é curta).
        foreach (var (outro, dele) in _falhas)
        {
            lock (dele)
            {
                Descartar(dele, agora);
                if (dele.Count == 0)
                {
                    _falhas.TryRemove(new KeyValuePair<string, Queue<DateTimeOffset>>(outro, dele));
                }
            }
        }
    }

    private static void Descartar(Queue<DateTimeOffset> falhas, DateTimeOffset agora)
    {
        while (falhas.Count > 0 && falhas.Peek() <= agora - Janela)
        {
            falhas.Dequeue();
        }
    }
}
