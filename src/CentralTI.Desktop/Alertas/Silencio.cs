namespace CentralTI.Desktop.Alertas;

/// <summary>
/// "Silenciar por 1 hora" (RN-34): corta só o som; os pop-ups continuam aparecendo. O som volta sozinho depois de
/// 1 hora, ou antes, se o técnico desligar o silêncio. Vale só neste PC (relógio do PC).
/// </summary>
public sealed class Silencio(TimeProvider relogio)
{
    public static readonly TimeSpan Duracao = TimeSpan.FromHours(1);

    private DateTimeOffset? _ate;

    /// <summary>Até quando o som está cortado; nulo se não está.</summary>
    public DateTimeOffset? Ate => _ate > relogio.GetUtcNow() ? _ate : null;

    public bool Ativo => Ate is not null;

    public void SilenciarPor1Hora() => _ate = relogio.GetUtcNow() + Duracao;

    public void Desligar() => _ate = null;
}
