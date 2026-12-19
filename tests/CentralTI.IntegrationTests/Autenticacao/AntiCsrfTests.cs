using System.Net;
using CentralTI.Api.Autenticacao;
using CentralTI.Contracts.Autenticacao;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Autenticacao;

/// <summary>Toda requisição que altera estado em /api exige o token anti-CSRF, inclusive o login.</summary>
public sealed class AntiCsrfTests(BancoDeTestes banco) : IAsyncLifetime
{
    private string _conexao = "";
    private FabricaApi _fabrica = null!;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao);
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();

    [Fact]
    public async Task Cookie_do_token_anti_csrf_e_seguro()
    {
        using var cliente = ClienteDaApi.Criar(_fabrica);

        using var resposta = await cliente.Http.GetAsync(RotasDeAutenticacao.Csrf, Cancelamento);

        var cookie = ClienteDaApi.SetCookie(resposta, ConfiguracaoDeSeguranca.CookieAntiCsrf);
        Assert.NotNull(cookie);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_sem_token_e_recusado_e_nao_conta_como_tentativa()
    {
        var recepcao = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
        using var cliente = ClienteDaApi.Criar(_fabrica);

        using var resposta = await cliente.PostarAsync(
            RotasDeAutenticacao.Entrar, new PedidoDeLogin(recepcao.Login, UsuariosDeTeste.Senha), tokenCsrf: null);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Null(ClienteDaApi.SetCookie(resposta, ConfiguracaoDeSeguranca.CookieDeSessao));
        Assert.Equal(0, await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from historico_eventos where usuario_id = $1", recepcao.Id));
    }

    [Fact]
    public async Task Token_invalido_e_recusado()
    {
        var recepcao = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
        using var cliente = ClienteDaApi.Criar(_fabrica);
        _ = await cliente.ObterTokenCsrfAsync(); // o cookie existe; só o token do cabeçalho é falso

        using var resposta = await cliente.PostarAsync(
            RotasDeAutenticacao.Entrar, new PedidoDeLogin(recepcao.Login, UsuariosDeTeste.Senha), tokenCsrf: "falso");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Sair_sem_token_nao_encerra_a_sessao()
    {
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        using var cliente = ClienteDaApi.Criar(_fabrica);
        await cliente.EntrarComSucessoAsync(tecnico.Login);

        using var saida = await cliente.PostarAsync(RotasDeAutenticacao.Sair, corpo: null, tokenCsrf: null);
        using var sessao = await cliente.ObterSessaoAsync();

        Assert.Equal(HttpStatusCode.BadRequest, saida.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sessao.StatusCode);
    }

    [Fact]
    public async Task Token_obtido_antes_do_login_nao_vale_depois_dele()
    {
        // O token é ligado ao usuário da sessão: depois de entrar, o cliente precisa pedir outro.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        using var cliente = ClienteDaApi.Criar(_fabrica);
        var tokenAnonimo = await cliente.ObterTokenCsrfAsync();
        using (var login = await cliente.PostarAsync(
            RotasDeAutenticacao.Entrar, new PedidoDeLogin(tecnico.Login, UsuariosDeTeste.Senha), tokenAnonimo))
        {
            login.EnsureSuccessStatusCode();
        }

        using var comTokenAntigo = await cliente.PostarAsync(RotasDeAutenticacao.Sair, corpo: null, tokenAnonimo);
        using var comTokenNovo = await cliente.SairAsync();

        Assert.Equal(HttpStatusCode.BadRequest, comTokenAntigo.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, comTokenNovo.StatusCode);
    }
}
