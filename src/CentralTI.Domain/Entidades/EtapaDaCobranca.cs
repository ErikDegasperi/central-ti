namespace CentralTI.Domain.Entidades;

/// <summary>
/// A cobrança da demanda concluída (pedido do usuário em 27/10/2026): toda concluída entra em <see cref="ACobrar"/>;
/// a recepção marca quando a cobrança foi realizada. Só a concluída tem. A etapa "Fiz cobrança" (CobrancaFeita) saiu
/// a pedido do usuário no mesmo dia; ela continua só nos eventos antigos do histórico.
/// </summary>
public enum EtapaDaCobranca
{
    ACobrar,
    CobrancaRealizada,
}
