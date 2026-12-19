using CentralTI.Contracts.Autenticacao;
using Microsoft.AspNetCore.Antiforgery;

namespace CentralTI.Api.Autenticacao;

/// <summary>
/// Exige o token anti-CSRF (cabeçalho X-CSRF-TOKEN, obtido em GET /api/autenticacao/csrf) em toda requisição
/// que altera estado na API: POST, PUT, PATCH e DELETE em /api, inclusive o login.
/// Fica depois da autorização: sem sessão, a resposta é 401; com sessão e sem token, 400.
/// </summary>
public sealed class ValidacaoAntiCsrf(RequestDelegate proximo, IAntiforgery antiforgery)
{
    public async Task InvokeAsync(HttpContext http)
    {
        if (ExigeToken(http.Request) && !await antiforgery.IsRequestValidAsync(http))
        {
            await Results.Problem(
                title: "Token anti-CSRF inválido",
                detail: $"Token anti-CSRF ausente ou inválido. Obtenha um novo em {RotasDeAutenticacao.Csrf} e tente de novo.",
                statusCode: StatusCodes.Status400BadRequest).ExecuteAsync(http);
            return;
        }

        await proximo(http);
    }

    private static bool ExigeToken(HttpRequest pedido) =>
        pedido.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
        && !(HttpMethods.IsGet(pedido.Method)
            || HttpMethods.IsHead(pedido.Method)
            || HttpMethods.IsOptions(pedido.Method)
            || HttpMethods.IsTrace(pedido.Method));
}
