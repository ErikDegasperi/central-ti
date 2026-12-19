using CentralTI.Api.Autenticacao;
using CentralTI.Api.Comum;
using CentralTI.Application.Configuracoes;
using CentralTI.Contracts.Configuracao;

namespace CentralTI.Api.Configuracoes;

/// <summary>Configuração do sistema (§2: só o administrador define o intervalo de repetição dos alertas).</summary>
public static class EndpointsDeConfiguracao
{
    public static IEndpointRouteBuilder MapearConfiguracao(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup(RotasDeConfiguracao.Base).RequireAuthorization(Politicas.Administrar);
        grupo.MapGet("", ObterAsync);
        grupo.MapPut("", AlterarAsync);
        return rotas;
    }

    private static async Task<IResult> ObterAsync(ServicoDeConfiguracao configuracao, CancellationToken cancelamento) =>
        Results.Ok(new ConfiguracaoDto(await configuracao.ObterIntervaloAsync(cancelamento)));

    private static async Task<IResult> AlterarAsync(
        PedidoDeConfiguracao pedido, UsuarioDaSessao autor, ServicoDeConfiguracao configuracao, CancellationToken cancelamento) =>
        Respostas.De(await configuracao.AlterarIntervaloAsync(pedido.IntervaloRepeticaoMinutos, autor.ComoAutor(), cancelamento),
            minutos => Results.Ok(new ConfiguracaoDto(minutos)));
}
