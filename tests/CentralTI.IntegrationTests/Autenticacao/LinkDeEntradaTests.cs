using System.Net;
using System.Net.Http.Json;
using CentralTI.Contracts.Autenticacao;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Autenticacao;

/// <summary>
/// Link de entrada (ajuste de 27/10/2026): "Abrir o painel" e o clique no pop-up do app abrem o navegador já com o
/// login do app. O código é de uso único, vale 1 minuto e só funciona se a sessão do app ainda vale.
/// </summary>
public sealed class LinkDeEntradaTests(BancoDeTestes banco) : IAsyncLifetime
{
    private static readonly DateTimeOffset Inicio = new(2026, 10, 27, 13, 0, 0, TimeSpan.Zero);

    private readonly RelogioDeTeste _relogio = new(Inicio);
    private string _conexao = "";
    private FabricaApi _fabrica = null!;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao, _relogio);
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();

    [Fact]
    public async Task O_navegador_entra_como_o_usuario_do_app_e_vai_para_a_demanda()
    {
        using var app = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);
        var link = await CriarLinkAsync(app, "/demandas/7");

        using var navegador = ClienteDaApi.Criar(_fabrica); // outro "navegador": sem cookies
        using var resposta = await navegador.GetAsync(link);
        Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
        Assert.Equal("/demandas/7", resposta.Headers.Location?.OriginalString);

        var sessao = await ClienteDaApi.LerAsync<SessaoDto>(await navegador.ObterSessaoAsync());
        Assert.Equal(app.Usuario.Id, sessao.Id);
        // RN-53: a entrada fica no histórico, como qualquer outra, dizendo que veio do link do app.
        Assert.Equal(1, await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from historico_eventos where usuario_id = $1 and tipo = 'LOGIN_SUCESSO' and dados->>'via' = 'link_do_app'",
            app.Usuario.Id));
    }

    [Fact]
    public async Task O_link_vale_uma_vez_so()
    {
        using var app = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);
        var link = await CriarLinkAsync(app, "/");
        using (var primeiro = ClienteDaApi.Criar(_fabrica))
        using (var usado = await primeiro.GetAsync(link))
        {
            Assert.Equal("/", usado.Headers.Location?.OriginalString);
        }

        await AssertRecusadoAsync(link, "/entrar");
    }

    [Fact]
    public async Task O_link_vence_em_1_minuto()
    {
        using var app = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);
        var link = await CriarLinkAsync(app, "/demandas/3");
        _relogio.Agora = Inicio.AddMinutes(1);

        await AssertRecusadoAsync(link, "/entrar?volta=%2Fdemandas%2F3");
    }

    [Fact]
    public async Task Usuario_desativado_depois_de_pedir_o_link_nao_entra()
    {
        using var app = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);
        var link = await CriarLinkAsync(app, "/");
        await UsuariosDeTeste.ExecutarAsync(_conexao, "update usuarios set ativo = false where id = $1", app.Usuario.Id);

        await AssertRecusadoAsync(link, "/entrar");
    }

    [Theory]
    [InlineData("//exemplo.com")]
    [InlineData("/\\exemplo.com")]
    [InlineData("https://exemplo.com")]
    [InlineData("")]
    public async Task O_destino_e_sempre_um_caminho_do_painel(string volta)
    {
        using var app = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);
        var link = await CriarLinkAsync(app, volta);

        using var navegador = ClienteDaApi.Criar(_fabrica);
        using var resposta = await navegador.GetAsync(link);
        Assert.Equal("/", resposta.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Codigo_inventado_ou_ausente_leva_ao_login_sem_sessao()
    {
        await AssertRecusadoAsync($"{RotasDeAutenticacao.EntrarPorLink}?codigo=inventado", "/entrar");
        await AssertRecusadoAsync(RotasDeAutenticacao.EntrarPorLink, "/entrar");
    }

    [Fact]
    public async Task Sem_sessao_nao_se_pede_link()
    {
        using var anonimo = ClienteDaApi.Criar(_fabrica);
        using var resposta = await anonimo.PostarAsync(RotasDeAutenticacao.LinkDeEntrada, new PedidoDeLinkDeEntrada("/"));
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    private static async Task<string> CriarLinkAsync(SessaoDeTeste sessao, string volta)
    {
        using var resposta = await sessao.Cliente.PostarAsync(RotasDeAutenticacao.LinkDeEntrada, new PedidoDeLinkDeEntrada(volta));
        var link = await ClienteDaApi.LerAsync<LinkDeEntradaDto>(resposta);
        Assert.StartsWith($"{RotasDeAutenticacao.EntrarPorLink}?codigo=", link.Endereco, StringComparison.Ordinal);
        return link.Endereco;
    }

    private async Task AssertRecusadoAsync(string link, string destino)
    {
        using var navegador = ClienteDaApi.Criar(_fabrica);
        using var resposta = await navegador.GetAsync(link);
        Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
        Assert.Equal(destino, resposta.Headers.Location?.OriginalString);
        using var sessao = await navegador.ObterSessaoAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, sessao.StatusCode);
    }
}
