using System.Net;
using CentralTI.Api.Autenticacao;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace CentralTI.IntegrationTests.Autenticacao;

/// <summary>
/// As chaves das sessões numa pasta (Etapa 13): reiniciar o serviço não derruba quem está conectado (REC-05).
/// </summary>
public sealed class ProtecaoDeDadosTests(BancoDeTestes banco) : IAsyncLifetime
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), $"centralti-chaves-{Guid.NewGuid():N}");
    private readonly string _outraPasta = Path.Combine(Path.GetTempPath(), $"centralti-chaves-{Guid.NewGuid():N}");
    private string _conexao = "";

    public async ValueTask InitializeAsync() => _conexao = await banco.BancoMigradoCompartilhadoAsync();

    public ValueTask DisposeAsync()
    {
        foreach (var pasta in new[] { _pasta, _outraPasta }.Where(Directory.Exists))
        {
            Directory.Delete(pasta, recursive: true);
        }

        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Sessao_continua_valida_depois_de_reiniciar_o_servidor_com_a_mesma_pasta_de_chaves()
    {
        // REC-05: o cookie emitido antes do reinício continua aceito pelo servidor novo.
        var cookies = await EntrarEDesligarAsync(_pasta);

        await using var reiniciado = Fabrica(_pasta);
        using var cliente = ClienteCom(reiniciado, cookies);
        using var resposta = await cliente.ObterSessaoAsync();
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task Com_outra_pasta_de_chaves_o_cookie_nao_vale()
    {
        // Prova de que as chaves vêm mesmo da pasta configurada.
        var cookies = await EntrarEDesligarAsync(_pasta);

        await using var outro = Fabrica(_outraPasta);
        using var cliente = ClienteCom(outro, cookies);
        using var resposta = await cliente.ObterSessaoAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task As_chaves_ficam_cifradas_na_pasta()
    {
        await EntrarEDesligarAsync(_pasta);

        var arquivos = Directory.GetFiles(_pasta, "key-*.xml");
        Assert.NotEmpty(arquivos);
        foreach (var arquivo in arquivos)
        {
            var conteudo = await File.ReadAllTextAsync(arquivo, TestContext.Current.CancellationToken);
            Assert.Contains("<encryptedSecret", conteudo, StringComparison.Ordinal); // DPAPI: sem a chave em texto
            Assert.DoesNotContain("<masterKey", conteudo, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("Production", null, true)]
    [InlineData("Production", "C:\\CentralTI\\chaves", false)]
    [InlineData("Development", null, false)]
    public void Em_producao_o_servidor_nao_sobe_sem_a_pasta_de_chaves(string ambiente, string? pasta, bool recusa)
    {
        var configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [ProtecaoDeDados.ChaveDaPasta] = pasta })
            .Build();
        var hospedagem = new HostingEnvironment { EnvironmentName = ambiente };

        var erro = Record.Exception(() => ProtecaoDeDados.ExigirEmProducao(hospedagem, configuracao));

        Assert.Equal(recusa, erro is InvalidOperationException);
        if (recusa)
        {
            Assert.Contains(ProtecaoDeDados.ChaveDaPasta, erro!.Message, StringComparison.Ordinal);
        }
    }

    private FabricaApi Fabrica(string pasta) =>
        new(_conexao, outrasConfiguracoes: new Dictionary<string, string?> { [ProtecaoDeDados.ChaveDaPasta] = pasta });

    /// <summary>Entra num servidor com essa pasta de chaves, desliga o servidor e devolve os cookies da sessão.</summary>
    private async Task<CookieContainer> EntrarEDesligarAsync(string pasta)
    {
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        await using var fabrica = Fabrica(pasta);
        using var cliente = ClienteDaApi.Criar(fabrica);
        await cliente.EntrarComSucessoAsync(tecnico.Login);
        using var antes = await cliente.ObterSessaoAsync();
        Assert.Equal(HttpStatusCode.OK, antes.StatusCode);
        return cliente.Cookies;
    }

    private static ClienteDaApi ClienteCom(FabricaApi fabrica, CookieContainer cookies) =>
        new(fabrica.CreateDefaultClient(ClienteDaApi.Endereco, new CookieContainerHandler(cookies)), cookies);
}
