using CentralTI.Application.Demandas;
using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Historico;

/// <summary>
/// Um evento da linha do tempo da demanda (RN-42, RN-54): o autor com nome e perfil do momento, o horário do
/// servidor, o estado anterior e o novo, e os dados da ação. Os nomes citados nos dados também são os do momento.
/// </summary>
/// <param name="TecnicoAnterior">Na devolução à fila: quem era o responsável.</param>
/// <param name="Responsavel">Na conclusão e no cancelamento: quem era o responsável (no cancelamento, se havia).</param>
/// <param name="LembrarAte">No "Lembrar em 1 hora": até quando os alertas ficam suspensos para o autor.</param>
/// <param name="Cobranca">Na mudança da cobrança: a etapa nova (o nome de <see cref="EtapaDaCobranca"/>).</param>
/// <param name="Alteracoes">Na correção (EDICAO): os campos que mudaram, com o antes e o depois.</param>
public sealed record EventoDaDemanda(
    long Id,
    TipoEvento Tipo,
    DateTimeOffset OcorridoEm,
    Autor Autor,
    StatusDemanda? StatusAnterior,
    StatusDemanda? StatusNovo,
    string? Motivo,
    UsuarioResumo? TecnicoAnterior,
    UsuarioResumo? Responsavel,
    DateTimeOffset? LembrarAte,
    decimal? Valor = null,
    string? Solucao = null,
    string? Cobranca = null,
    IReadOnlyList<AlteracaoDeCampo>? Alteracoes = null);
