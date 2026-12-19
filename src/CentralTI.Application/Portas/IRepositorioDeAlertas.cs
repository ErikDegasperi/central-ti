using CentralTI.Application.Alertas;

namespace CentralTI.Application.Portas;

/// <summary>
/// O que o agendador precisa do banco: repetições e "Lembrar em 1 hora" vencidos, e quem recebe cada alerta.
/// O horário de cada um fica gravado no banco, e o processamento sobrevive a reinícios (RN-49).
/// </summary>
public interface IRepositorioDeAlertas
{
    /// <summary>
    /// Os destinatários do alerta da demanda (RN-15): os atendentes ativos (técnicos e administradores que atendem),
    /// exceto quem tem "Lembrar em 1 hora" ainda valendo nela (RN-17) e, desde 26/10/2026, quem está ocupado (tem
    /// alguma demanda em atendimento).
    /// </summary>
    Task<IReadOnlyList<int>> DestinatariosAsync(int numero, DateTimeOffset agora, CancellationToken cancelamento);

    /// <summary>As demandas aguardando cuja repetição está prevista até <paramref name="agora"/>.</summary>
    Task<IReadOnlyList<RepeticaoVencida>> RepeticoesVencidasAsync(DateTimeOffset agora, CancellationToken cancelamento);

    /// <summary>
    /// Marca a repetição como feita, prevendo a seguinte. Só vale se a demanda ainda tiver a mesma repetição prevista
    /// (ou seja, continua aguardando e não mudou desde a leitura): assim, cada repetição sai uma vez só, mesmo com
    /// duas verificações ao mesmo tempo ou depois de um reinício.
    /// </summary>
    Task<bool> ReagendarAsync(int numero, DateTimeOffset prevista, DateTimeOffset proxima, CancellationToken cancelamento);

    /// <summary>Os "Lembrar em 1 hora" que terminaram até <paramref name="agora"/>.</summary>
    Task<IReadOnlyList<LembreteVencido>> LembretesVencidosAsync(DateTimeOffset agora, CancellationToken cancelamento);

    /// <summary>Encerra o "Lembrar", se ainda for o mesmo (um novo pedido do técnico o substitui). Devolve se encerrou.</summary>
    Task<bool> EncerrarLembreteAsync(int numero, int tecnicoId, DateTimeOffset lembrarAte, CancellationToken cancelamento);

    /// <summary>Suspende os alertas da demanda para o técnico até <paramref name="ate"/>; um pedido novo substitui o anterior.</summary>
    Task LembrarAsync(int numero, int tecnicoId, DateTimeOffset ate, CancellationToken cancelamento);
}
