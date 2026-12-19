using System.Net;
using System.Net.Http.Json;
using CentralTI.Api.Autenticacao;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CentralTI.IntegrationTests.Autenticacao;

/// <summary>
/// Limite de senhas erradas por endereço de rede (revisão de 19/12/2026). O servidor de testes em memória não informa
/// o endereço: aqui ele vem de um cabeçalho do teste, aplicado antes de tudo.
/// </summary>
public sealed class LimiteDeTentativasTests(BancoDeTestes banco) : IAsyncLifetime
{
    private const string CabecalhoDoEndereco = "X-Endereco-De-Teste";

    private static readonly DateTimeOffset Inicio = new(2026, 12, 19, 14, 0, 0, TimeSpan.Zero);

    private readonly RelogioDeTeste _relogio = new(Inicio);
    private string _conexao = "";
    private FabricaApi _fabricaBase = null!;
    private WebApplicationFactory<Program> _fabrica = null!;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabricaBase = new FabricaApi(_conexao, _relogio);
        _fabrica = _fabricaBase.WithWebHostBuilder(construtor => construtor.ConfigureTestServices(servicos =>
            servicos.AddSingleton<IStartupFilter, EnderecoPeloCabecalho>()));
    }

    public async ValueTask DisposeAsync()
    {
        await _fabrica.DisposeAsync();
        await _fabricaBase.DisposeAsync();
    }

    [Fact]
    public async Task Depois_de_10_senhas_erradas_o_endereco_espera_sem_conferir_a_senha_nem_gravar_e_os_outros_seguem()
    {
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        using var atacante = Cliente("10.0.0.1");

        for (var i = 0; i < LimiteDeTentativasDeLogin.MaximoDeFalhas; i++)
        {
            using var recusa = await atacante.EntrarAsync(tecnico.Login, $"errada-{i}");
            Assert.Equal(HttpStatusCode.Unauthorized, recusa.StatusCode);
        }

        // Nem a senha certa entra deste endereço enquanto ele espera, e a tentativa não vai para o histórico.
        using var bloqueada = await atacante.EntrarAsync(tecnico.Login, UsuariosDeTeste.Senha);
        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueada.StatusCode);
        Assert.Equal(TimeSpan.FromMinutes(5), bloqueada.Headers.RetryAfter?.Delta);
        var problema = await bloqueada.Content.ReadFromJsonAsync<ProblemDetails>(Cancelamento);
        Assert.Equal("Muitas tentativas de login com senha errada. Aguarde 5 minutos e tente de novo.", problema?.Detail);
        Assert.Equal(LimiteDeTentativasDeLogin.MaximoDeFalhas, await FalhasAsync(tecnico.Id));
        Assert.Equal(0, await SucessosAsync(tecnico.Id));

        // A conta não é bloqueada: de outro PC, o técnico entra.
        using var outroPc = Cliente("10.0.0.2");
        using var entrou = await outroPc.EntrarAsync(tecnico.Login, UsuariosDeTeste.Senha);
        Assert.Equal(HttpStatusCode.OK, entrou.StatusCode);

        // Passada a janela da primeira falha, o endereço volta a tentar.
        _relogio.Agora = Inicio + LimiteDeTentativasDeLogin.Janela;
        using var depois = await atacante.EntrarAsync(tecnico.Login, UsuariosDeTeste.Senha);
        Assert.Equal(HttpStatusCode.OK, depois.StatusCode);
    }

    [Fact]
    public async Task Campos_vazios_e_logins_certos_nao_contam_como_falha()
    {
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        using var cliente = Cliente("10.0.0.3");

        for (var i = 0; i < LimiteDeTentativasDeLogin.MaximoDeFalhas - 1; i++)
        {
            using var recusa = await cliente.EntrarAsync(tecnico.Login, $"errada-{i}");
            Assert.Equal(HttpStatusCode.Unauthorized, recusa.StatusCode);
        }

        for (var i = 0; i < 5; i++)
        {
            using var vazio = await cliente.EntrarAsync(tecnico.Login, "");
            Assert.Equal(HttpStatusCode.BadRequest, vazio.StatusCode);
            using var certo = await cliente.EntrarAsync(tecnico.Login, UsuariosDeTeste.Senha);
            Assert.Equal(HttpStatusCode.OK, certo.StatusCode);
        }

        // Só agora a décima falha; a tentativa seguinte espera.
        using var decima = await cliente.EntrarAsync(tecnico.Login, "errada-final");
        Assert.Equal(HttpStatusCode.Unauthorized, decima.StatusCode);
        using var espera = await cliente.EntrarAsync(tecnico.Login, UsuariosDeTeste.Senha);
        Assert.Equal(HttpStatusCode.TooManyRequests, espera.StatusCode);
    }

    private ClienteDaApi Cliente(string endereco)
    {
        var cliente = ClienteDaApi.Criar(_fabrica);
        cliente.Http.DefaultRequestHeaders.Add(CabecalhoDoEndereco, endereco);
        return cliente;
    }

    private Task<int> FalhasAsync(int usuarioId) => ContarAsync(usuarioId, TipoEvento.LoginFalha);

    private Task<int> SucessosAsync(int usuarioId) => ContarAsync(usuarioId, TipoEvento.LoginSucesso);

    private async Task<int> ContarAsync(int usuarioId, TipoEvento tipo)
    {
        await using var contexto = UsuariosDeTeste.Contexto(_conexao);
        return await contexto.Set<HistoricoEvento>().CountAsync(e => e.UsuarioId == usuarioId && e.Tipo == tipo, Cancelamento);
    }

    /// <summary>Põe na conexão o endereço que o teste informou, como o Kestrel faria com o do PC.</summary>
    private sealed class EnderecoPeloCabecalho : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> proximo) => app =>
        {
            app.Use((http, seguinte) =>
            {
                if (http.Request.Headers[CabecalhoDoEndereco] is [{ } endereco])
                {
                    http.Connection.RemoteIpAddress = IPAddress.Parse(endereco);
                }

                return seguinte(http);
            });
            proximo(app);
        };
    }
}
