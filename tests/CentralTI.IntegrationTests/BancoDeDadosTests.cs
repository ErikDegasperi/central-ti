using CentralTI.Infrastructure.Persistence;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CentralTI.IntegrationTests;

public sealed class BancoDeDadosTests(BancoDeTestes banco) : IAsyncDisposable
{
    private readonly FabricaApi _fabrica = new(banco.Conexao);

    [Fact]
    public async Task Contexto_do_EF_Core_conecta_no_PostgreSQL_pelo_provedor_Npgsql()
    {
        using var escopo = _fabrica.Services.CreateScope();
        var contexto = escopo.ServiceProvider.GetRequiredService<CentralTIDbContext>();

        Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", contexto.Database.ProviderName);
        Assert.True(await contexto.Database.CanConnectAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Banco_de_testes_e_PostgreSQL_18_ou_superior_e_esta_isolado()
    {
        await using var conexao = new NpgsqlConnection(banco.Conexao);
        await conexao.OpenAsync(TestContext.Current.CancellationToken);

        await using var comando = new NpgsqlCommand(
            "select current_setting('server_version_num')::int, current_database()", conexao);
        await using var leitor = await comando.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        Assert.True(await leitor.ReadAsync(TestContext.Current.CancellationToken));

        Assert.True(leitor.GetInt32(0) >= 180000, $"Versão do servidor: {leitor.GetInt32(0)}");
        Assert.Equal(banco.NomeBanco, leitor.GetString(1));
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();
}
