using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CentralTI.Api.Autenticacao;
using CentralTI.Contracts.Autenticacao;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CentralTI.IntegrationTests.Autenticacao;

/// <summary>
/// Login pela API real, com PostgreSQL real (banco compartilhado, logins únicos).
/// Única classe que gera falhas de login anônimas: as contagens delas não sofrem interferência.
/// </summary>
public sealed class LoginTests(BancoDeTestes banco) : IAsyncLifetime
{
    private const string MensagemDeRecusa = "Login ou senha inválidos.";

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
    public async Task Login_valido_abre_sessao_com_cookie_seguro_e_devolve_o_usuario_e_as_permissoes()
    {
        var recepcao = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
        using var cliente = ClienteDaApi.Criar(_fabrica);

        using var resposta = await cliente.EntrarAsync(recepcao.Login);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var cookie = ClienteDaApi.SetCookie(resposta, ConfiguracaoDeSeguranca.CookieDeSessao);
        Assert.NotNull(cookie);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);

        var esperado = new SessaoDto(recepcao.Id, recepcao.Nome, recepcao.Login, "Recepcao", false,
            new PermissoesDto(CriarDemanda: true, Atender: false, DevolverOuCancelar: true, Administrar: false, Editar: true));
        Assert.Equal(esperado, await LerSessaoAsync(resposta));

        using var sessao = await cliente.ObterSessaoAsync();
        Assert.Equal(HttpStatusCode.OK, sessao.StatusCode);
        Assert.Equal(esperado, await LerSessaoAsync(sessao));
    }

    [Fact]
    public async Task Manter_conectado_grava_o_cookie_por_30_dias_e_sem_ele_o_cookie_acaba_com_o_navegador()
    {
        // Ajuste de 26/10/2026 (painel): "Manter conectado". Sem ele, o cookie é de sessão do navegador (sem Expires).
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        using var mantido = ClienteDaApi.Criar(_fabrica);
        using var comum = ClienteDaApi.Criar(_fabrica);

        using var comManter = await mantido.PostarAsync(RotasDeAutenticacao.Entrar,
            new PedidoDeLogin(tecnico.Login, UsuariosDeTeste.Senha, ManterConectado: true));
        using var semManter = await comum.EntrarAsync(tecnico.Login);

        var cookie = ClienteDaApi.SetCookie(comManter, ConfiguracaoDeSeguranca.CookieDeSessao)!;
        var expira = DateTimeOffset.Parse(
            cookie.Split(';').Select(p => p.Trim()).Single(p => p.StartsWith("expires=", StringComparison.OrdinalIgnoreCase))[8..],
            System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(expira - DateTimeOffset.UtcNow, TimeSpan.FromDays(29.9), TimeSpan.FromDays(30.1));
        Assert.DoesNotContain("expires=", ClienteDaApi.SetCookie(semManter, ConfiguracaoDeSeguranca.CookieDeSessao)!,
            StringComparison.OrdinalIgnoreCase);

        using var sessao = await mantido.ObterSessaoAsync();
        Assert.Equal(HttpStatusCode.OK, sessao.StatusCode); // o cookie mantido abre a sessão como o comum
    }

    [Fact]
    public async Task Login_nao_diferencia_maiusculas_de_minusculas()
    {
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        using var cliente = ClienteDaApi.Criar(_fabrica);

        using var resposta = await cliente.EntrarAsync($"  {tecnico.Login.ToUpperInvariant()}  ");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(tecnico.Id, (await LerSessaoAsync(resposta)).Id);
    }

    [Fact]
    public async Task Login_com_sucesso_registra_evento_com_nome_perfil_e_horario_do_servidor()
    {
        var administrador = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Administrador, atendeDemandas: true);
        using var cliente = ClienteDaApi.Criar(_fabrica);
        var antes = DateTimeOffset.UtcNow;

        await cliente.EntrarComSucessoAsync(administrador.Login);

        var evento = Assert.Single(await EventosDeLoginAsync(administrador.Id));
        Assert.Equal(TipoEvento.LoginSucesso, evento.Tipo);
        Assert.Null(evento.DemandaId);
        Assert.Equal(administrador.Nome, evento.UsuarioNome);
        Assert.Equal(PerfilUsuario.Administrador, evento.UsuarioPerfil);
        Assert.InRange(evento.OcorridoEm, antes.AddSeconds(-5), DateTimeOffset.UtcNow.AddSeconds(5));
    }

    [Fact]
    public async Task Senha_errada_e_recusada_com_mensagem_generica_sem_sessao_e_registra_a_falha()
    {
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        using var cliente = ClienteDaApi.Criar(_fabrica);

        using var resposta = await cliente.EntrarAsync(tecnico.Login, "senha-errada-123");

        await AssertRecusaGenericaAsync(resposta);
        using var sessao = await cliente.ObterSessaoAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, sessao.StatusCode);

        var evento = Assert.Single(await EventosDeLoginAsync(tecnico.Id));
        Assert.Equal(TipoEvento.LoginFalha, evento.Tipo);
        Assert.Equal(PerfilUsuario.Tecnico, evento.UsuarioPerfil);
        Assert.Equal("senha_incorreta", Motivo(evento));
        Assert.DoesNotContain("senha-errada-123", evento.Dados, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Usuario_inativo_nao_entra_e_registra_a_falha()
    {
        // SEG-06
        var inativo = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico, ativo: false);
        using var cliente = ClienteDaApi.Criar(_fabrica);

        using var resposta = await cliente.EntrarAsync(inativo.Login);

        await AssertRecusaGenericaAsync(resposta);
        var evento = Assert.Single(await EventosDeLoginAsync(inativo.Id));
        Assert.Equal(TipoEvento.LoginFalha, evento.Tipo);
        Assert.Equal("usuario_inativo", Motivo(evento));
    }

    [Fact]
    public async Task Login_inexistente_e_recusado_igual_e_registra_falha_anonima_sem_o_texto_digitado()
    {
        var loginDigitado = UsuariosDeTeste.NovoLogin("inexistente");
        var antes = await ContarFalhasAnonimasAsync();
        using var cliente = ClienteDaApi.Criar(_fabrica);

        using var resposta = await cliente.EntrarAsync(loginDigitado);

        await AssertRecusaGenericaAsync(resposta);
        Assert.Equal(antes + 1, await ContarFalhasAnonimasAsync());
        Assert.Equal(0, await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from historico_eventos where strpos(dados::text, $1) > 0", loginDigitado));
    }

    [Fact]
    public async Task Campos_vazios_devolvem_erro_por_campo_e_nao_contam_como_tentativa()
    {
        var antes = await ContarFalhasAnonimasAsync();
        using var cliente = ClienteDaApi.Criar(_fabrica);

        using var resposta = await cliente.EntrarAsync("   ", "");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancelamento);
        Assert.NotNull(problema);
        Assert.Equal("Informe o login.", Assert.Single(problema.Errors["login"]));
        Assert.Equal("Informe a senha.", Assert.Single(problema.Errors["senha"]));
        Assert.Equal(antes, await ContarFalhasAnonimasAsync());
    }

    [Theory]
    [InlineData("{\"login\": \"x\", \"senha\": {\"valor\": \"y\"}}", false)]
    [InlineData("{ isto não é json", false)]
    [InlineData("{\"login\": \"x\", \"senha\": {\"valor\": \"y\"}}", true)]
    [InlineData("{ isto não é json", true)]
    public async Task Json_malformado_devolve_400(string corpo, bool comoEmDesenvolvimento)
    {
        // Em Desenvolvimento o ASP.NET lança o erro do pedido (ThrowOnBadRequest); o tratador de erros não pode virá-lo 500.
        await using var fabrica = _fabrica.WithWebHostBuilder(host => host.ConfigureServices(servicos =>
            servicos.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = comoEmDesenvolvimento)));
        using var cliente = ClienteDaApi.Criar(fabrica);
        using var pedido = new HttpRequestMessage(HttpMethod.Post, RotasDeAutenticacao.Entrar)
        {
            Content = new StringContent(corpo, System.Text.Encoding.UTF8, "application/json"),
        };
        pedido.Headers.Add(RotasDeAutenticacao.CabecalhoCsrf, await cliente.ObterTokenCsrfAsync());

        using var resposta = await cliente.Http.SendAsync(pedido, Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Sem_sessao_as_rotas_protegidas_respondem_401_em_json_sem_redirecionar()
    {
        using var cliente = ClienteDaApi.Criar(_fabrica);

        using var resposta = await cliente.ObterSessaoAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Null(resposta.Headers.Location);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Sair_encerra_a_sessao()
    {
        var recepcao = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
        using var cliente = ClienteDaApi.Criar(_fabrica);
        await cliente.EntrarComSucessoAsync(recepcao.Login);

        using var saida = await cliente.SairAsync();
        using var sessao = await cliente.ObterSessaoAsync();

        Assert.Equal(HttpStatusCode.NoContent, saida.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, sessao.StatusCode);
    }

    // ---------- Apoio ----------

    private static async Task<SessaoDto> LerSessaoAsync(HttpResponseMessage resposta) =>
        (await resposta.Content.ReadFromJsonAsync<SessaoDto>(Cancelamento))!;

    private static async Task AssertRecusaGenericaAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Null(ClienteDaApi.SetCookie(resposta, ConfiguracaoDeSeguranca.CookieDeSessao));
        var problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>(Cancelamento);
        Assert.Equal(MensagemDeRecusa, problema?.Detail);
    }

    private async Task<List<HistoricoEvento>> EventosDeLoginAsync(int usuarioId)
    {
        await using var contexto = UsuariosDeTeste.Contexto(_conexao);
        return await contexto.Set<HistoricoEvento>()
            .Where(e => e.UsuarioId == usuarioId && (e.Tipo == TipoEvento.LoginSucesso || e.Tipo == TipoEvento.LoginFalha))
            .ToListAsync(Cancelamento);
    }

    private Task<long> ContarFalhasAnonimasAsync() =>
        UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from historico_eventos where tipo = 'LOGIN_FALHA' and usuario_id is null " +
            "and usuario_nome = 'Anônimo' and usuario_perfil is null and dados->>'motivo' = 'login_inexistente'");

    private static string? Motivo(HistoricoEvento evento)
    {
        using var dados = JsonDocument.Parse(evento.Dados);
        return dados.RootElement.GetProperty("motivo").GetString();
    }
}
