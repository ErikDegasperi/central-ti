using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests;

public sealed class ConfiguracaoTests
{
    [Fact]
    public async Task Servidor_nao_sobe_sem_conexao_configurada_e_a_mensagem_nao_expoe_credenciais()
    {
        await using var fabrica = new FabricaApi(conexao: null);

        var erro = Record.Exception(() => fabrica.CreateClient());

        Assert.NotNull(erro);
        var mensagens = string.Join(" | ", Encadeadas(erro).Select(e => e.Message));
        Assert.Contains("não está configurada", mensagens, StringComparison.Ordinal);
        Assert.DoesNotContain("Password", mensagens, StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<Exception> Encadeadas(Exception erro)
    {
        for (var atual = erro; atual is not null; atual = atual.InnerException)
        {
            yield return atual;
        }
    }
}
