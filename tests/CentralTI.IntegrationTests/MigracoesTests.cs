using CentralTI.Infrastructure.Persistence;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CentralTI.IntegrationTests;

public sealed class MigracoesTests(BancoDeTestes banco)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migrations_podem_ser_revertidas_por_completo_e_reaplicadas()
    {
        // Banco exclusivo: este teste desfaz o esquema.
        var conexao = await banco.CriarBancoMigradoAsync();
        await using var contexto = new CentralTIDbContext(
            new DbContextOptionsBuilder<CentralTIDbContext>().UseNpgsql(conexao).Options);
        var migrador = contexto.GetService<IMigrator>();

        await migrador.MigrateAsync(Migration.InitialDatabase, Cancelamento);
        Assert.Equal(0, await ContarAsync(contexto,
            $"select count(*)::int as \"Value\" from information_schema.tables where table_schema = 'public' and table_name <> '__EFMigrationsHistory'"));
        Assert.Equal(0, await ContarAsync(contexto,
            $"select count(*)::int as \"Value\" from pg_proc where proname = 'historico_eventos_somente_acrescimo'"));

        await migrador.MigrateAsync(cancellationToken: Cancelamento);
        Assert.Equal(5, await ContarAsync(contexto,
            $"select count(*)::int as \"Value\" from information_schema.tables where table_schema = 'public' and table_name <> '__EFMigrationsHistory'"));
        Assert.Equal(2, await ContarAsync(contexto,
            $"select count(*)::int as \"Value\" from pg_trigger where tgname like 'trg_historico_eventos_%'"));
    }

    private static Task<int> ContarAsync(CentralTIDbContext contexto, FormattableString sql) =>
        contexto.Database.SqlQuery<int>(sql).SingleAsync(Cancelamento);
}
