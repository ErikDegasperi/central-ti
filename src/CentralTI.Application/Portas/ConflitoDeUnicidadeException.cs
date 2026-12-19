namespace CentralTI.Application.Portas;

/// <summary>Regras de unicidade garantidas pelo banco que os casos de uso tratam.</summary>
public enum Unicidade
{
    LoginDoUsuario,

    /// <summary>A mesma ação reenviada ao mesmo tempo, com a mesma chave (RN-14).</summary>
    ChaveDeIdempotencia,
}

/// <summary>
/// O banco recusou a gravação por unicidade (ex.: dois cadastros simultâneos com o mesmo login passaram
/// juntos pela conferência prévia). Nada foi gravado.
/// </summary>
public sealed class ConflitoDeUnicidadeException(Unicidade unicidade, Exception? causa = null)
    : Exception($"Violação de unicidade: {unicidade}.", causa)
{
    public Unicidade Unicidade { get; } = unicidade;
}
