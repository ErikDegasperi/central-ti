using System.Net;
using CentralTI.Api.Painel;
using CentralTI.Contracts.Demandas;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Painel;

/// <summary>
/// O painel web servido pela própria API (Etapa 9): a página e os arquivos sem login (não têm dados), com cache certo,
/// e os cabeçalhos de segurança em toda resposta. Usa uma pasta de painel do próprio teste, sem depender do build.
/// </summary>
public sealed class PainelTests(BancoDeTestes banco) : IAsyncLifetime
{
    private const string Pagina = "<!doctype html><title>Central TI</title><div id=\"root\"></div>";

    private readonly string _raiz = Path.Combine(Path.GetTempPath(), "centralti-painel-" + Guid.NewGuid().ToString("N"));
    private FabricaApi _fabrica = null!;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(Path.Combine(_raiz, "assets"));
        await File.WriteAllTextAsync(Path.Combine(_raiz, "index.html"), Pagina, Cancelamento);
        await File.WriteAllTextAsync(Path.Combine(_raiz, "assets", "index-abc123.js"), "console.log('painel');", Cancelamento);
        _fabrica = new FabricaApi(await banco.BancoMigradoCompartilhadoAsync(), raizWeb: _raiz);
    }

    public async ValueTask DisposeAsync()
    {
        await _fabrica.DisposeAsync();
        Directory.Delete(_raiz, recursive: true);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/entrar")]
    [InlineData("/demandas/42")]   // o link do pop-up do app Windows abre a demanda aqui (RN-35)
    [InlineData("/encerradas")]
    [InlineData("/cobrancas")]
    [InlineData("/usuarios")]
    [InlineData("/configuracao")]
    public async Task Rotas_do_painel_entregam_a_pagina_sem_login_e_sem_cache(string rota)
    {
        using var anonimo = ClienteDaApi.Criar(_fabrica);

        using var resposta = await anonimo.GetAsync(rota);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("text/html", resposta.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Pagina, await resposta.Content.ReadAsStringAsync(Cancelamento));
        Assert.True(resposta.Headers.CacheControl?.NoCache);
    }

    [Fact]
    public async Task Arquivos_do_painel_sao_servidos_sem_login_e_ficam_em_cache()
    {
        // O nome leva um código que muda a cada build: o arquivo nunca muda com o mesmo nome.
        using var anonimo = ClienteDaApi.Criar(_fabrica);

        using var resposta = await anonimo.GetAsync("/assets/index-abc123.js");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("public, max-age=31536000, immutable", resposta.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData("/api/qualquer")]
    [InlineData("/api/demandas/1/historico/2")]
    [InlineData("/qualquer-coisa")]
    [InlineData("/demandas/abc")]
    public async Task Fora_das_rotas_do_painel_nao_ha_pagina(string rota)
    {
        // Não há "pega-tudo": a API inexistente continua 404 (e não a página do painel com 200).
        using var tecnico = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, await banco.BancoMigradoCompartilhadoAsync(),
            Domain.Entidades.PerfilUsuario.Tecnico);

        using var resposta = await tecnico.Cliente.GetAsync(rota);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.NotEqual(Pagina, await resposta.Content.ReadAsStringAsync(Cancelamento));
    }

    [Theory]
    [InlineData("/")]                   // a página
    [InlineData("/saude")]              // a API
    [InlineData(RotasDeDemandas.Fila)]  // a API, recusada sem sessão (401)
    public async Task Toda_resposta_traz_os_cabecalhos_de_seguranca(string rota)
    {
        using var anonimo = ClienteDaApi.Criar(_fabrica);

        using var resposta = await anonimo.GetAsync(rota);

        Assert.Equal("nosniff", Assert.Single(resposta.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(resposta.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("no-referrer", Assert.Single(resposta.Headers.GetValues("Referrer-Policy")));
        Assert.Equal(CabecalhosDeSeguranca.PoliticaDeConteudo, Assert.Single(resposta.Headers.GetValues("Content-Security-Policy")));
    }

    [Fact]
    public async Task Sem_o_build_do_painel_a_pagina_explica_o_que_falta()
    {
        await using var semPainel = new FabricaApi(await banco.BancoMigradoCompartilhadoAsync(), raizWeb: Path.Combine(_raiz, "assets"));
        using var anonimo = ClienteDaApi.Criar(semPainel);

        using var resposta = await anonimo.GetAsync("/");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Contains("npm run build", await DemandasDeTeste.MensagemAsync(resposta), StringComparison.Ordinal);
    }
}
