using CentralTI.Application.Alertas;
using CentralTI.Application.Demandas;
using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Portas;

/// <summary>
/// Avisos aos apps e ao painel conectados (tempo real). Só avisam: o estado continua vindo da API. Quem não está
/// conectado não recebe nada agora; ao conectar, o cliente consulta o estado atual (RN-45).
/// </summary>
public interface IAvisosEmTempoReal
{
    /// <summary>Apresenta o alerta aos usuários indicados (os atendentes destinatários).</summary>
    Task AlertarAsync(AlertaDeDemanda alerta, IReadOnlyCollection<int> usuarios, CancellationToken cancelamento);

    /// <summary>A demanda foi criada ou mudou de estado: os painéis se atualizam e, fora de Aguardando, os pop-ups dela se fecham.</summary>
    Task DemandaAlteradaAsync(int numero, int versao, StatusDemanda status, CancellationToken cancelamento);

    /// <summary>
    /// A demanda foi concluída: a recepção e o administrador são avisados de que há uma nova cobrança (27/10/2026).
    /// Quem concluiu também recebe; o painel não mostra o aviso a quem concluiu.
    /// </summary>
    Task NovaCobrancaAsync(DemandaDetalhada demanda, CancellationToken cancelamento);

    /// <summary>O usuário respondeu ao alerta da demanda: o pop-up se fecha em todos os PCs dele (RN-50).</summary>
    Task AlertaRespondidoAsync(int numero, int usuarioId, CancellationToken cancelamento);

    /// <summary>O usuário assumiu a demanda: os outros pop-ups dele fecham em todos os PCs (ajuste de 26/10/2026).</summary>
    Task AtendenteOcupadoAsync(int numero, int usuarioId, CancellationToken cancelamento);

    /// <summary>
    /// Derruba as conexões do usuário (desativado ou com a senha trocada). A conexão só confere a sessão ao ser
    /// aberta; ao tentar reconectar, a sessão é conferida de novo.
    /// </summary>
    void EncerrarConexoes(int usuarioId);
}
