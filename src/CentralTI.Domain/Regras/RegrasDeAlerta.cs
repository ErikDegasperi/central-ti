namespace CentralTI.Domain.Regras;

/// <summary>Repetição dos alertas e "Lembrar em 1 hora" (especificação §5), sempre pelo relógio do servidor.</summary>
public static class RegrasDeAlerta
{
    // Intervalo de repetição, em minutos (§3.2, S1). Configuração única do sistema, só o administrador altera.
    public const int IntervaloMinimoMinutos = 1;
    public const int IntervaloMaximoMinutos = 60;
    public const int IntervaloPadraoMinutos = 5;

    /// <summary>O pop-up mostra só o início da descrição (RN-32).</summary>
    public const int TamanhoDoInicioDaDescricao = 140;

    /// <summary>"Lembrar em 1 hora" suspende os alertas da demanda para aquele técnico por 60 minutos (RN-20).</summary>
    public static readonly TimeSpan DuracaoDoLembrar = TimeSpan.FromMinutes(60);

    /// <summary>
    /// A repetição seguinte à que estava prevista (RN-17): conta a partir da entrada na fila, de intervalo em
    /// intervalo. Se o servidor ficou parado e várias repetições passaram, sai um alerta só e o compasso continua
    /// na primeira depois de agora.
    /// </summary>
    public static DateTimeOffset ProximaRepeticao(DateTimeOffset prevista, TimeSpan intervalo, DateTimeOffset agora)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(intervalo, TimeSpan.Zero);

        var proxima = prevista + intervalo;
        if (proxima <= agora)
        {
            proxima += intervalo * ((agora - proxima).Ticks / intervalo.Ticks + 1);
        }

        return proxima;
    }

    /// <summary>
    /// Até <see cref="TamanhoDoInicioDaDescricao"/> caracteres; o corte termina em "…". Nulo se não há descrição.
    /// </summary>
    public static string? InicioDaDescricao(string? descricao)
    {
        if (string.IsNullOrEmpty(descricao) || descricao.Length <= TamanhoDoInicioDaDescricao)
        {
            return string.IsNullOrEmpty(descricao) ? null : descricao;
        }

        var corte = TamanhoDoInicioDaDescricao - 1;
        if (char.IsHighSurrogate(descricao[corte - 1]))
        {
            corte--; // não separar um caractere formado por dois (ex.: emoji)
        }

        return string.Concat(descricao.AsSpan(0, corte).TrimEnd(), "…");
    }
}
