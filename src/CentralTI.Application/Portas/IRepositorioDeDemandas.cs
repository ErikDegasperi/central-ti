using CentralTI.Application.Demandas;
using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Portas;

/// <summary>
/// Gravação de demandas. Cada transição é uma única gravação condicional (RN-11): só vale se a demanda
/// ainda estiver no estado esperado (e, quando informada, na versão esperada); devolve se foi aplicada.
/// Toda transição sobe a <see cref="Demanda.Versao"/>. Só a demanda aguardando tem repetição prevista
/// (<see cref="Demanda.ProximoAlertaEm"/>): sair da fila a apaga, voltar a ela a define.
/// </summary>
public interface IRepositorioDeDemandas
{
    /// <summary>Acrescenta a demanda; ela é gravada em <see cref="IUnidadeDeTrabalho.SalvarAsync"/>.</summary>
    void Adicionar(Demanda demanda);

    /// <summary>T2: Aguardando → Em atendimento, com o responsável. O primeiro que gravar vence.</summary>
    Task<bool> AssumirAsync(int numero, int responsavelId, DateTimeOffset agora, CancellationToken cancelamento);

    /// <summary>T3: Em atendimento → Concluída, na versão informada, com o valor e a solução (opcionais).</summary>
    Task<bool> ConcluirAsync(
        int numero, int versao, int executorId, DateTimeOffset agora, decimal? valor, string? solucao,
        CancellationToken cancelamento);

    /// <summary>
    /// T4: Em atendimento → Aguardando, sem responsável, na versão informada, com a repetição prevista para
    /// <paramref name="proximoAlertaEm"/>. Descarta os "Lembrar em 1 hora" (S13).
    /// </summary>
    /// <summary>Muda a etapa da cobrança da concluída, se a versão ainda for a lida; sobe a versão.</summary>
    Task<bool> MudarCobrancaAsync(int numero, int versao, EtapaDaCobranca etapa, CancellationToken cancelamento);

    Task<bool> DevolverAsync(int numero, int versao, DateTimeOffset proximoAlertaEm, CancellationToken cancelamento);

    /// <summary>
    /// Correção dos dados (19/12/2026): só em Aguardando ou Em atendimento e na versão informada; sobe a versão. Não
    /// muda o estado, o responsável nem a repetição prevista.
    /// </summary>
    Task<bool> EditarAsync(int numero, int versao, DadosDaDemanda dados, CancellationToken cancelamento);

    /// <summary>T5: Aguardando ou Em atendimento → Cancelada, na versão informada.</summary>
    Task<bool> CancelarAsync(int numero, int versao, int executorId, DateTimeOffset agora, CancellationToken cancelamento);

    /// <summary>
    /// Dentro de uma transação: trava a demanda (as transições dela esperam o fim da transação) e devolve se ela
    /// está aguardando. Várias respostas ao alerta da mesma demanda não se esperam entre si.
    /// </summary>
    Task<bool> TravarAguardandoAsync(int numero, CancellationToken cancelamento);
}
