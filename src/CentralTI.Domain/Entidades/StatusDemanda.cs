namespace CentralTI.Domain.Entidades;

/// <summary>Estados da demanda. Concluída e Cancelada são finais (sem reabertura).</summary>
public enum StatusDemanda
{
    AguardandoAtendimento,
    EmAtendimento,
    Concluida,
    Cancelada,
}
