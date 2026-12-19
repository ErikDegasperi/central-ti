using System.Net;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests;

public sealed class SaudeTests(BancoDeTestes banco) : IAsyncDisposable
{
    private readonly FabricaApi _fabrica = new(banco.Conexao);

    [Fact]
    public async Task Saude_responde_ok_com_o_banco_acessivel()
    {
        using var cliente = _fabrica.CreateClient();

        var resposta = await cliente.GetAsync("/saude", TestContext.Current.CancellationToken);
        var corpo = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Contains("\"banco\":\"ok\"", corpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Saude_responde_503_quando_o_banco_esta_inacessivel()
    {
        // Porta 1 em localhost: conexão recusada imediatamente.
        await using var fabrica = new FabricaApi("Host=localhost;Port=1;Database=inexistente;Username=x;Password=x;Timeout=2");
        using var cliente = fabrica.CreateClient();

        var resposta = await cliente.GetAsync("/saude", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();
}
