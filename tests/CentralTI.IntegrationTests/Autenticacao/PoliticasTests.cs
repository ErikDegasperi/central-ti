using System.Security.Claims;
using CentralTI.Api.Autenticacao;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CentralTI.IntegrationTests.Autenticacao;

/// <summary>
/// As políticas registradas na API, avaliadas pelo serviço de autorização real com a identidade que o login
/// monta. Os valores esperados são a tabela da especificação §2, escrita aqui à parte.
/// </summary>
public sealed class PoliticasTests(BancoDeTestes banco) : IAsyncLifetime
{
    private FabricaApi _fabrica = null!;

    public async ValueTask InitializeAsync() => _fabrica = new FabricaApi(await banco.BancoMigradoCompartilhadoAsync());

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();

    [Theory]
    //          perfil                      atende  criar  atender devolver/cancelar administrar
    [InlineData(PerfilUsuario.Recepcao,      false, true,  false,  true,             false)]
    [InlineData(PerfilUsuario.Tecnico,       false, false, true,   false,            false)]
    [InlineData(PerfilUsuario.Administrador, false, true,  false,  true,             true)]
    [InlineData(PerfilUsuario.Administrador, true,  true,  true,   true,             true)]
    public async Task Cada_perfil_passa_so_nas_politicas_permitidas(
        PerfilUsuario perfil, bool atendeDemandas, bool criar, bool atender, bool devolverOuCancelar, bool administrar)
    {
        var principal = PrincipalDoUsuario.Criar(new Usuario
        {
            Id = 1,
            Nome = "Usuário",
            Login = "usuario",
            SenhaHash = "hash",
            Perfil = perfil,
            AtendeDemandas = atendeDemandas,
        });

        Assert.Equal(criar, await PermiteAsync(principal, Politicas.CriarDemanda));
        Assert.Equal(atender, await PermiteAsync(principal, Politicas.Atender));
        Assert.Equal(devolverOuCancelar, await PermiteAsync(principal, Politicas.DevolverOuCancelar));
        Assert.Equal(administrar, await PermiteAsync(principal, Politicas.Administrar));
    }

    [Fact]
    public async Task Usuario_anonimo_nao_passa_em_nenhuma_politica()
    {
        var anonimo = new ClaimsPrincipal(new ClaimsIdentity());

        foreach (var politica in new[] { Politicas.CriarDemanda, Politicas.Atender, Politicas.DevolverOuCancelar, Politicas.Administrar })
        {
            Assert.False(await PermiteAsync(anonimo, politica), politica);
        }
    }

    [Fact]
    public async Task Toda_rota_exige_login_salvo_as_rotas_abertas_previstas()
    {
        var provedor = _fabrica.Services.GetRequiredService<IAuthorizationPolicyProvider>();
        var padrao = await provedor.GetFallbackPolicyAsync();
        Assert.NotNull(padrao);
        Assert.Contains(padrao.Requirements, r => r is DenyAnonymousAuthorizationRequirement);

        var abertas = _fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText)
            .Order(StringComparer.Ordinal);

        // O painel (Etapa 9): só a página, sem dados; os dados vêm da API, que exige login. O link de entrada do app
        // (27/10/2026): só entra quem tem um código válido, de uso único.
        Assert.Equal(
            ["/", "/api/autenticacao/csrf", "/api/autenticacao/entrar", "/api/autenticacao/entrar-por-link", "/cobrancas", "/configuracao", "/demandas/{numero:int}", "/encerradas", "/entrar", "/saude", "/usuarios"],
            abertas);
    }

    private async Task<bool> PermiteAsync(ClaimsPrincipal principal, string politica)
    {
        var autorizacao = _fabrica.Services.GetRequiredService<IAuthorizationService>();
        return (await autorizacao.AuthorizeAsync(principal, resource: null, politica)).Succeeded;
    }
}
