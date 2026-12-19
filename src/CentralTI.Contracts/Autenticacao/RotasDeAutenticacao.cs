namespace CentralTI.Contracts.Autenticacao;

/// <summary>
/// Rotas de autenticação, usadas pelo painel e pelo app Windows. Fluxo:
/// <list type="number">
/// <item>GET <see cref="Csrf"/> → token anti-CSRF (e o cookie correspondente);</item>
/// <item>POST <see cref="Entrar"/> com o token no cabeçalho <see cref="CabecalhoCsrf"/> → cookie de sessão;</item>
/// <item>GET <see cref="Csrf"/> de novo: o token vale para o usuário da sessão, então muda ao entrar e ao sair;</item>
/// <item>todo POST/PUT/PATCH/DELETE em /api leva o token no cabeçalho.</item>
/// </list>
/// </summary>
public static class RotasDeAutenticacao
{
    public const string Csrf = "/api/autenticacao/csrf";
    public const string Entrar = "/api/autenticacao/entrar";
    public const string Sair = "/api/autenticacao/sair";
    public const string Sessao = "/api/autenticacao/sessao";

    /// <summary>
    /// POST (com sessão): um link de uso único, válido por 1 minuto, que abre a sessão do mesmo usuário no navegador
    /// (ajuste de 27/10/2026: "Abrir o painel" e o clique no pop-up do app entram já com o login do app).
    /// </summary>
    public const string LinkDeEntrada = "/api/autenticacao/link-de-entrada";

    /// <summary>GET (sem sessão): usa o código do link, abre a sessão e leva ao destino; código inválido leva ao login.</summary>
    public const string EntrarPorLink = "/api/autenticacao/entrar-por-link";

    public const string CabecalhoCsrf = "X-CSRF-TOKEN";
}
