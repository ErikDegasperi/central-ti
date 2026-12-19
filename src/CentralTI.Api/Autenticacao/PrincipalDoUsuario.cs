using System.Globalization;
using System.Security.Claims;
using CentralTI.Application.Autenticacao;
using CentralTI.Application.Historico;
using CentralTI.Domain.Entidades;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CentralTI.Api.Autenticacao;

/// <summary>
/// Usuário autenticado, como a autorização o vê nesta requisição. Pode ser parâmetro de um endpoint
/// (preenchido por <see cref="BindAsync"/>) em rotas que exigem login.
/// </summary>
public sealed record UsuarioDaSessao(int Id, string Nome, string Login, PerfilUsuario Perfil, bool AtendeDemandas)
{
    public static ValueTask<UsuarioDaSessao?> BindAsync(HttpContext http) =>
        ValueTask.FromResult(PrincipalDoUsuario.Ler(http.User));

    /// <summary>Autor dos eventos do histórico: nome e perfil de agora (RN-54).</summary>
    public Autor ComoAutor() => new(Id, Nome, Perfil);
}

/// <summary>
/// Monta e lê a identidade guardada no cookie de sessão (cifrado pelo ASP.NET Core).
/// A cada requisição ela é remontada a partir do banco (ver <see cref="ConfiguracaoDeSeguranca"/>).
/// </summary>
public static class PrincipalDoUsuario
{
    public const string TipoLogin = "centralti:login";
    public const string TipoAtendeDemandas = "centralti:atende_demandas";
    public const string TipoCarimbo = "centralti:carimbo";

    public static ClaimsPrincipal Criar(Usuario usuario) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString(CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, usuario.Nome),
                new Claim(TipoLogin, usuario.Login),
                new Claim(ClaimTypes.Role, usuario.Perfil.ToString()),
                new Claim(TipoAtendeDemandas, usuario.AtendeDemandas ? "true" : "false"),
                new Claim(TipoCarimbo, CarimboDeSessao.De(usuario)),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme));

    /// <summary>O usuário da sessão, ou nulo se não houver sessão (ou se a identidade estiver incompleta).</summary>
    public static UsuarioDaSessao? Ler(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true
            || !int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            || principal.FindFirstValue(ClaimTypes.Name) is not { } nome
            || principal.FindFirstValue(TipoLogin) is not { } login
            || !Enum.TryParse<PerfilUsuario>(principal.FindFirstValue(ClaimTypes.Role), ignoreCase: false, out var perfil)
            || !Enum.IsDefined(perfil))
        {
            return null;
        }

        return new UsuarioDaSessao(id, nome, login, perfil, principal.FindFirstValue(TipoAtendeDemandas) == "true");
    }

    public static string? Carimbo(ClaimsPrincipal principal) =>
        principal.FindFirstValue(TipoCarimbo);
}
