using Microsoft.Net.Http.Headers;

namespace CentralTI.Api.Painel;

/// <summary>
/// O painel web (build do React em wwwroot) servido pela própria API: mesma origem, sem CORS, e o cookie de sessão
/// serve aos dois. Os arquivos e as rotas do painel não exigem login: não trazem dados; os dados vêm da API, que exige.
/// </summary>
public static class ConfiguracaoDoPainel
{
    /// <summary>
    /// As rotas do painel (as do React Router, em src/centralti-web/src/App.tsx): todas entregam o mesmo index.html.
    /// É uma lista, e não um "pega-tudo": uma rota de API inexistente continua respondendo 404.
    /// </summary>
    public static readonly string[] Rotas = ["/", "/entrar", "/demandas/{numero:int}", "/encerradas", "/cobrancas", "/usuarios", "/configuracao"];

    private const string Pagina = "index.html";

    /// <summary>Os arquivos gerados pelo Vite levam um código no nome (mudam a cada versão): podem ficar em cache.</summary>
    public static WebApplication UsarArquivosDoPainel(this WebApplication app)
    {
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = contexto => contexto.Context.Response.Headers.CacheControl =
                contexto.Context.Request.Path.StartsWithSegments("/assets", StringComparison.Ordinal)
                    ? "public, max-age=31536000, immutable"
                    : "no-cache",
        });
        return app;
    }

    public static IEndpointRouteBuilder MapearPainel(this IEndpointRouteBuilder rotas)
    {
        foreach (var rota in Rotas)
        {
            rotas.MapGet(rota, EntregarPagina).AllowAnonymous().ExcludeFromDescription();
        }

        return rotas;
    }

    /// <summary>A página do painel, sempre conferida de novo pelo navegador (no-cache): aponta para os arquivos da versão atual.</summary>
    private static IResult EntregarPagina(IWebHostEnvironment ambiente, HttpContext http)
    {
        var pagina = ambiente.WebRootFileProvider.GetFileInfo(Pagina);
        if (!pagina.Exists)
        {
            return Results.Problem(
                title: "Painel não publicado",
                detail: "O painel web não foi gerado neste servidor (npm run build em src/centralti-web).",
                statusCode: StatusCodes.Status404NotFound);
        }

        http.Response.Headers.CacheControl = "no-cache";
        return Results.Stream(pagina.CreateReadStream(), "text/html; charset=utf-8");
    }
}

/// <summary>
/// Cabeçalhos de segurança em toda resposta (inclusive as de erro): o navegador não adivinha o tipo do conteúdo, não
/// exibe o painel dentro de outra página e só carrega scripts, estilos e conexões da própria origem.
/// </summary>
public static class CabecalhosDeSeguranca
{
    /// <summary>Política de conteúdo: tudo só da própria origem (inclui o WebSocket do tempo real).</summary>
    public const string PoliticaDeConteudo =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; font-src 'self'; " +
        "connect-src 'self'; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    public static WebApplication UsarCabecalhosDeSeguranca(this WebApplication app)
    {
        app.Use(async (http, proximo) =>
        {
            http.Response.OnStarting(() =>
            {
                var cabecalhos = http.Response.Headers;
                cabecalhos[HeaderNames.XContentTypeOptions] = "nosniff";
                cabecalhos[HeaderNames.XFrameOptions] = "DENY";
                cabecalhos["Referrer-Policy"] = "no-referrer";
                cabecalhos[HeaderNames.ContentSecurityPolicy] = PoliticaDeConteudo;
                return Task.CompletedTask;
            });
            await proximo(http);
        });
        return app;
    }
}
