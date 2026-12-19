using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Demandas;

/// <summary>
/// Filtros da consulta de encerradas (RN-43); nulo = sem aquele filtro. O período é pelo encerramento, com o início
/// incluído e o fim excluído (<c>[De, Ate)</c>): quem consulta manda os limites já no seu fuso. <see cref="Status"/>:
/// Concluída ou Cancelada. <see cref="Solicitante"/> e <see cref="Busca"/> procuram o trecho sem diferenciar
/// maiúsculas; a busca olha título, descrição, solicitante, empresa e como foi resolvido. <see cref="Cobranca"/>: só
/// as concluídas naquela etapa da cobrança (a tela de cobranças).
/// </summary>
public sealed record FiltroDeEncerradas(
    DateTimeOffset? De = null,
    DateTimeOffset? Ate = null,
    StatusDemanda? Status = null,
    int? ResponsavelId = null,
    string? Solicitante = null,
    string? Busca = null,
    int Pagina = 1,
    EtapaDaCobranca? Cobranca = null);

/// <summary>
/// Uma página da consulta, das encerradas mais recentes para as mais antigas, o total encontrado e a soma dos valores
/// informados ao concluir (de todas as encontradas, não só da página).
/// </summary>
public sealed record PaginaDeEncerradas(
    int Total, decimal SomaDoValor, int Pagina, int PorPagina, IReadOnlyList<DemandaDetalhada> Demandas);
