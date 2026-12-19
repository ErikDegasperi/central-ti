namespace CentralTI.Domain.Entidades;

public class Configuracao
{
    public required string Chave { get; set; }

    public required string Valor { get; set; }

    public int? AlteradoPorId { get; set; }

    public DateTimeOffset AlteradoEm { get; set; }
}

public static class ChavesConfiguracao
{
    /// <summary>Intervalo, em minutos, da repetição dos alertas (padrão 5; de 1 a 60).</summary>
    public const string IntervaloRepeticaoMinutos = "IntervaloRepeticaoMinutos";
}
