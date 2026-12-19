namespace CentralTI.Domain.Entidades;

/// <summary>"Lembrar em 1 hora": suspende os alertas de uma demanda só para um técnico, até <see cref="LembrarAte"/>.</summary>
public class AlertaTecnico
{
    public int DemandaId { get; set; }

    public int TecnicoId { get; set; }

    public DateTimeOffset LembrarAte { get; set; }
}
