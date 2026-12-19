using CentralTI.Application.Demandas;
using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Portas;

/// <summary>Leituras de demandas para as telas (sem rastrear alterações).</summary>
public interface IConsultasDeDemandas
{
    Task<DemandaDetalhada?> ObterAsync(int numero, CancellationToken cancelamento);

    /// <summary>As demandas em aberto (Aguardando atendimento e Em atendimento), por ordem de chegada.</summary>
    Task<IReadOnlyList<DemandaDetalhada>> EmAbertoAsync(CancellationToken cancelamento);

    /// <summary>
    /// As encerradas que passam no filtro (os textos já aparados e não vazios): o total, a soma dos valores e a fatia
    /// pedida, das mais recentes para as mais antigas.
    /// </summary>
    Task<(int Total, decimal SomaDoValor, IReadOnlyList<DemandaDetalhada> Demandas)> EncerradasAsync(
        FiltroDeEncerradas filtro, int pular, int quantidade, CancellationToken cancelamento);

    /// <summary>Quem já foi responsável por alguma demanda encerrada, por nome (o filtro da consulta).</summary>
    Task<IReadOnlyList<UsuarioResumo>> ResponsaveisDeEncerradasAsync(CancellationToken cancelamento);

    /// <summary>Os eventos da demanda, na ordem em que foram gravados; nulo se a demanda não existe.</summary>
    Task<IReadOnlyList<HistoricoEvento>?> HistoricoAsync(int numero, CancellationToken cancelamento);
}
