namespace CentralTI.Contracts.Configuracao;

/// <summary>Configuração do sistema: só o administrador consulta e altera.</summary>
public static class RotasDeConfiguracao
{
    /// <summary>GET: a configuração atual. PUT <see cref="PedidoDeConfiguracao"/>: altera.</summary>
    public const string Base = "/api/configuracao";
}

/// <summary>Intervalo de repetição dos alertas, em minutos (1 a 60).</summary>
public sealed record ConfiguracaoDto(int IntervaloRepeticaoMinutos);

/// <summary>A mudança vale para as demandas que já aguardam: a próxima repetição acontece em até um novo intervalo.</summary>
public sealed record PedidoDeConfiguracao(int? IntervaloRepeticaoMinutos);
