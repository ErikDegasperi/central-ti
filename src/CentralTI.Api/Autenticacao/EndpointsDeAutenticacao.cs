using System.Globalization;
using System.Security.Claims;
using CentralTI.Api.Comum;
using CentralTI.Application.Autenticacao;
using CentralTI.Contracts.Autenticacao;
using CentralTI.Domain.Regras;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CentralTI.Api.Autenticacao;

public static class EndpointsDeAutenticacao
{
    public static IEndpointRouteBuilder MapearAutenticacao(this IEndpointRouteBuilder rotas)
    {
        rotas.MapGet(RotasDeAutenticacao.Csrf, ObterTokenCsrf).AllowAnonymous();
        rotas.MapPost(RotasDeAutenticacao.Entrar, EntrarAsync).AllowAnonymous();
        rotas.MapPost(RotasDeAutenticacao.Sair, SairAsync);
        rotas.MapGet(RotasDeAutenticacao.Sessao, ObterSessao);
        rotas.MapPost(RotasDeAutenticacao.LinkDeEntrada, CriarLinkDeEntrada);
        // Aberta: quem abre é o navegador, ainda sem sessão. Só entra quem tem um código válido, de uso único.
        rotas.MapGet(RotasDeAutenticacao.EntrarPorLink, EntrarPorLinkAsync).AllowAnonymous();
        return rotas;
    }

    /// <summary>Token para o cabeçalho X-CSRF-TOKEN. Vale para o usuário atual: peça outro depois de entrar ou sair.</summary>
    private static TokenCsrfDto ObterTokenCsrf(HttpContext http, IAntiforgery antiforgery) =>
        new(antiforgery.GetAndStoreTokens(http).RequestToken!);

    private static async Task<IResult> EntrarAsync(
        PedidoDeLogin pedido, HttpContext http, ServicoDeAutenticacao autenticacao, LimiteDeTentativasDeLogin limite,
        CancellationToken cancelamento)
    {
        var endereco = http.Connection.RemoteIpAddress?.ToString();
        if (limite.Espera(endereco) is { } espera)
        {
            var minutos = (int)Math.Ceiling(espera.TotalMinutes);
            http.Response.Headers.RetryAfter = ((int)Math.Ceiling(espera.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
            return Results.Problem(
                title: "Muitas tentativas",
                detail: minutos <= 1
                    ? "Muitas tentativas de login com senha errada. Aguarde 1 minuto e tente de novo."
                    : $"Muitas tentativas de login com senha errada. Aguarde {minutos} minutos e tente de novo.",
                statusCode: StatusCodes.Status429TooManyRequests);
        }

        var resultado = await autenticacao.EntrarAsync(pedido.Login ?? "", pedido.Senha ?? "", endereco, cancelamento);

        switch (resultado)
        {
            case ResultadoDoLogin.Sucesso sucesso:
                var principal = PrincipalDoUsuario.Criar(sucesso.Usuario);
                // Mantida: o cookie leva a data de expiração, e a renovação deslizante usa a mesma janela (início → fim).
                var agora = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
                await http.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    principal,
                    pedido.ManterConectado
                        ? new AuthenticationProperties
                        {
                            IsPersistent = true,
                            IssuedUtc = agora,
                            ExpiresUtc = agora + ConfiguracaoDeSeguranca.DuracaoDaSessaoMantida,
                        }
                        : new AuthenticationProperties { IsPersistent = false });
                return Results.Ok(ParaDto(PrincipalDoUsuario.Ler(principal)!));

            case ResultadoDoLogin.Invalido invalido:
                return Respostas.Invalido(invalido.Erros);

            default:
                limite.RegistrarFalha(endereco);
                return Results.Problem(
                    title: "Login recusado",
                    detail: "Login ou senha inválidos.",
                    statusCode: StatusCodes.Status401Unauthorized);
        }
    }

    private static IResult CriarLinkDeEntrada(PedidoDeLinkDeEntrada pedido, ClaimsPrincipal principal, LinksDeEntrada links)
    {
        var usuario = PrincipalDoUsuario.Ler(principal)!;
        var codigo = links.Criar(usuario.Id, PrincipalDoUsuario.Carimbo(principal)!, LinksDeEntrada.CaminhoDeVolta(pedido.Volta));
        return Results.Ok(new LinkDeEntradaDto($"{RotasDeAutenticacao.EntrarPorLink}?codigo={codigo}"));
    }

    /// <summary>
    /// Abre a sessão do navegador como o usuário que pediu o link, se a sessão dele ainda vale, e leva ao destino. A
    /// sessão é a comum (acaba ao fechar o navegador). Código inválido, usado ou vencido: o login do painel, com o destino.
    /// </summary>
    private static async Task<IResult> EntrarPorLinkAsync(
        string? codigo, HttpContext http, LinksDeEntrada links, ServicoDeAutenticacao autenticacao, CancellationToken cancelamento)
    {
        var pendente = links.Usar(codigo);
        var usuario = pendente is null or { Vencido: true }
            ? null
            : await autenticacao.EntrarPorLinkAsync(pendente.UsuarioId, pendente.Carimbo, http.Connection.RemoteIpAddress?.ToString(), cancelamento);
        if (pendente is null || usuario is null)
        {
            var volta = pendente?.Volta ?? "/";
            return Results.Redirect(volta == "/" ? "/entrar" : $"/entrar?volta={Uri.EscapeDataString(volta)}");
        }

        await http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            PrincipalDoUsuario.Criar(usuario),
            new AuthenticationProperties { IsPersistent = false });
        return Results.Redirect(pendente.Volta);
    }

    private static async Task SairAsync(HttpContext http)
    {
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        http.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    /// <summary>Quem está na sessão e o que pode fazer, exatamente como a autorização vê nesta requisição.</summary>
    private static IResult ObterSessao(ClaimsPrincipal principal) =>
        PrincipalDoUsuario.Ler(principal) is { } usuario
            ? Results.Ok(ParaDto(usuario))
            : Results.Unauthorized();

    private static SessaoDto ParaDto(UsuarioDaSessao usuario) => new(
        usuario.Id,
        usuario.Nome,
        usuario.Login,
        usuario.Perfil.ToString(),
        usuario.AtendeDemandas,
        new PermissoesDto(
            CriarDemanda: Permissoes.PodeCriarDemanda(usuario.Perfil),
            Atender: Permissoes.EhAtendente(usuario.Perfil, usuario.AtendeDemandas),
            DevolverOuCancelar: Permissoes.PodeDevolverOuCancelar(usuario.Perfil),
            Administrar: Permissoes.PodeAdministrar(usuario.Perfil),
            Editar: Permissoes.PodeEditar(usuario.Perfil)));
}
