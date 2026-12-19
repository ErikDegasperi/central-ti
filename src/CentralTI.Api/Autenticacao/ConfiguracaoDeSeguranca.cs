using CentralTI.Application.Autenticacao;
using CentralTI.Contracts.Autenticacao;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CentralTI.Api.Autenticacao;

/// <summary>Sessão por cookie, autorização por perfil e anti-CSRF.</summary>
public static class ConfiguracaoDeSeguranca
{
    public const string CookieDeSessao = "centralti.sessao";
    public const string CookieAntiCsrf = "centralti.csrf";

    /// <summary>
    /// A sessão expira depois deste tempo sem uso; cada uso renova o prazo (expiração deslizante).
    /// No navegador, o cookie também acaba ao fechar o navegador.
    /// </summary>
    public static readonly TimeSpan DuracaoDaSessao = TimeSpan.FromHours(12);

    /// <summary>
    /// Com "Manter conectado" (ajuste de 26/10/2026): o cookie sobrevive ao fechamento do navegador, e o prazo sem uso
    /// passa a ser este, também deslizante. A sessão continua conferida no banco a cada requisição.
    /// </summary>
    public static readonly TimeSpan DuracaoDaSessaoMantida = TimeSpan.FromDays(30);

    public static IServiceCollection AdicionarSeguranca(this IServiceCollection services)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(opcoes =>
            {
                opcoes.Cookie.Name = CookieDeSessao;
                opcoes.Cookie.HttpOnly = true;
                opcoes.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                opcoes.Cookie.SameSite = SameSiteMode.Strict;
                opcoes.ExpireTimeSpan = DuracaoDaSessao;
                opcoes.SlidingExpiration = true;
                opcoes.Events = new CookieAuthenticationEvents
                {
                    OnValidatePrincipal = ValidarSessaoAsync,
                    // API: responde 401/403 em JSON, sem redirecionar para uma página de login.
                    OnRedirectToLogin = contexto => Results.Problem(
                        title: "Não autenticado",
                        detail: "Sessão ausente ou expirada. Entre novamente.",
                        statusCode: StatusCodes.Status401Unauthorized).ExecuteAsync(contexto.HttpContext),
                    OnRedirectToAccessDenied = contexto => Results.Problem(
                        title: "Sem permissão",
                        detail: "Sem permissão para esta ação.",
                        statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(contexto.HttpContext),
                };
            });

        Politicas.Registrar(services.AddAuthorizationBuilder());
        services.AddSingleton<LinksDeEntrada>();
        services.AddSingleton<LimiteDeTentativasDeLogin>();

        services.AddAntiforgery(opcoes =>
        {
            opcoes.HeaderName = RotasDeAutenticacao.CabecalhoCsrf;
            opcoes.Cookie.Name = CookieAntiCsrf;
            opcoes.Cookie.HttpOnly = true;
            opcoes.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            opcoes.Cookie.SameSite = SameSiteMode.Strict;
        });

        return services;
    }

    /// <summary>
    /// A cada requisição, confere a sessão no banco: usuário desativado ou com a senha trocada perde a sessão
    /// na hora, e mudanças de perfil ou de "Atende demandas" valem já na requisição seguinte.
    /// </summary>
    private static async Task ValidarSessaoAsync(CookieValidatePrincipalContext contexto)
    {
        var principal = contexto.Principal;
        var daSessao = principal is null ? null : PrincipalDoUsuario.Ler(principal);
        var carimbo = principal is null ? null : PrincipalDoUsuario.Carimbo(principal);

        var autenticacao = contexto.HttpContext.RequestServices.GetRequiredService<ServicoDeAutenticacao>();
        var usuario = daSessao is null || carimbo is null
            ? null
            : await autenticacao.ValidarSessaoAsync(daSessao.Id, carimbo, contexto.HttpContext.RequestAborted);

        if (usuario is null)
        {
            contexto.RejectPrincipal();
            await contexto.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        contexto.ReplacePrincipal(PrincipalDoUsuario.Criar(usuario));
    }
}
