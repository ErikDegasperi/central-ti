using CentralTI.Domain.Regras;
using Microsoft.AspNetCore.Authorization;

namespace CentralTI.Api.Autenticacao;

/// <summary>
/// Políticas de autorização por perfil, aplicadas pelo servidor (RN-03). Cada uma delega a regra a
/// <see cref="Permissoes"/>, no domínio. Sem política explícita, toda rota exige usuário autenticado;
/// as rotas abertas são marcadas com AllowAnonymous. "Concluir" depende da demanda e é conferido no caso de uso.
/// </summary>
public static class Politicas
{
    public const string CriarDemanda = nameof(CriarDemanda);
    public const string Atender = nameof(Atender);
    public const string DevolverOuCancelar = nameof(DevolverOuCancelar);
    public const string Administrar = nameof(Administrar);
    public const string Cobrar = nameof(Cobrar);
    public const string Editar = nameof(Editar);

    internal static void Registrar(AuthorizationBuilder autorizacao) =>
        autorizacao
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(CriarDemanda, Exigir(u => Permissoes.PodeCriarDemanda(u.Perfil)))
            .AddPolicy(Atender, Exigir(u => Permissoes.EhAtendente(u.Perfil, u.AtendeDemandas)))
            .AddPolicy(DevolverOuCancelar, Exigir(u => Permissoes.PodeDevolverOuCancelar(u.Perfil)))
            .AddPolicy(Administrar, Exigir(u => Permissoes.PodeAdministrar(u.Perfil)))
            .AddPolicy(Cobrar, Exigir(u => Permissoes.PodeCobrar(u.Perfil)))
            .AddPolicy(Editar, Exigir(u => Permissoes.PodeEditar(u.Perfil)));

    private static Action<AuthorizationPolicyBuilder> Exigir(Func<UsuarioDaSessao, bool> regra) =>
        politica => politica
            .RequireAuthenticatedUser()
            .RequireAssertion(contexto => PrincipalDoUsuario.Ler(contexto.User) is { } usuario && regra(usuario));
}
