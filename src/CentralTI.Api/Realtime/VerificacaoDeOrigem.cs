using CentralTI.Contracts.TempoReal;

namespace CentralTI.Api.Realtime;

/// <summary>
/// Recusa (403) conexões em tempo real vindas de uma página de outra origem. O cookie de sessão é SameSite=Strict,
/// mas outra porta ou outro nome do mesmo servidor contam como "mesmo site" e o receberiam. O navegador sempre
/// informa a origem (cabeçalho Origin) ao abrir um WebSocket; o app Windows não informa nenhuma e é aceito.
/// </summary>
public sealed class VerificacaoDeOrigem(RequestDelegate proximo)
{
    public async Task InvokeAsync(HttpContext http)
    {
        if (http.Request.Path.StartsWithSegments(RotasDeTempoReal.Hub, StringComparison.OrdinalIgnoreCase)
            && http.Request.Headers.Origin is [{ } origem]
            && !string.Equals(origem, $"{http.Request.Scheme}://{http.Request.Host}", StringComparison.OrdinalIgnoreCase))
        {
            await Results.Problem(
                title: "Origem recusada",
                detail: "Conexão em tempo real só a partir do próprio servidor.",
                statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(http);
            return;
        }

        await proximo(http);
    }
}
