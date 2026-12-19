using System.Collections.Concurrent;
using CentralTI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

[assembly: AssemblyFixture(typeof(CentralTI.IntegrationTests.Infraestrutura.BancoDeTestes))]

namespace CentralTI.IntegrationTests.Infraestrutura;

/// <summary>
/// Cria bancos PostgreSQL temporários e exclusivos para a execução dos testes e os remove ao final.
/// A conexão-base (banco "postgres", usuário com CREATEDB) vem dos user-secrets "centralti-testes"
/// (deploy/dev/configurar-banco-dev.ps1) ou da variável de ambiente Testes__ConexaoBase.
/// </summary>
/// <remarks>
/// Criar e apagar bancos é caro no PostgreSQL (o DROP espera um checkpoint). Por isso há um banco migrado
/// <b>compartilhado</b>, criado uma vez: os testes que o usam isolam seus dados (ex.: logins únicos).
/// Use <see cref="CriarBancoMigradoAsync"/> só quando o teste precisar de um banco intocado.
/// </remarks>
public sealed class BancoDeTestes : IAsyncLifetime
{
    private const int TempoLimiteSegundos = 300;

    private readonly string _conexaoBase;
    private readonly ConcurrentBag<string> _criados = [];
    private readonly Lazy<Task<string>> _migradoCompartilhado;
    private readonly ConcurrentDictionary<string, Lazy<Task<string>>> _exclusivos = new(StringComparer.Ordinal);

    public BancoDeTestes()
    {
        var configuracao = new ConfigurationBuilder()
            .AddUserSecrets("centralti-testes")
            .AddEnvironmentVariables()
            .Build();

        _conexaoBase = configuracao["Testes:ConexaoBase"] is { Length: > 0 } valor
            ? valor
            : throw new InvalidOperationException(
                "Conexão-base dos testes não configurada. Execute deploy/dev/configurar-banco-dev.ps1 " +
                "ou defina a variável de ambiente Testes__ConexaoBase.");

        Conexao = ConexaoPara(NomeBanco);
        _migradoCompartilhado = new Lazy<Task<string>>(CriarBancoMigradoAsync);
    }

    /// <summary>Banco vazio (sem tabelas) desta execução.</summary>
    public string NomeBanco { get; } = NovoNome();

    /// <summary>String de conexão para o banco vazio desta execução.</summary>
    public string Conexao { get; }

    /// <summary>Banco com todas as migrations aplicadas, compartilhado pelos testes desta execução.</summary>
    public Task<string> BancoMigradoCompartilhadoAsync() => _migradoCompartilhado.Value;

    /// <summary>
    /// Banco migrado só de um grupo de testes, criado uma vez por execução. Para testes que mexem no banco inteiro
    /// (ex.: o agendador processa todas as demandas); eles devem estar na mesma coleção, para rodar um de cada vez.
    /// </summary>
    public Task<string> BancoMigradoDoGrupoAsync(string grupo) =>
        _exclusivos.GetOrAdd(grupo, _ => new Lazy<Task<string>>(CriarBancoMigradoAsync)).Value;

    /// <summary>Cria um banco novo e exclusivo, aplica todas as migrations e devolve a string de conexão.</summary>
    public async Task<string> CriarBancoMigradoAsync()
    {
        var nome = NovoNome();
        _criados.Add(nome);
        await ExecutarNoBancoBaseAsync($"CREATE DATABASE \"{nome}\"");

        var conexao = ConexaoPara(nome);
        var opcoes = new DbContextOptionsBuilder<CentralTIDbContext>().UseNpgsql(conexao).Options;
        await using var contexto = new CentralTIDbContext(opcoes);
        await contexto.Database.MigrateAsync();
        return conexao;
    }

    public async ValueTask InitializeAsync()
    {
        _criados.Add(NomeBanco);
        await ExecutarNoBancoBaseAsync($"CREATE DATABASE \"{NomeBanco}\"");
    }

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        foreach (var nome in _criados)
        {
            await ExecutarNoBancoBaseAsync($"DROP DATABASE IF EXISTS \"{nome}\" WITH (FORCE)");
        }
    }

    private static string NovoNome() => $"centralti_teste_{Guid.NewGuid():N}";

    private string ConexaoPara(string banco) =>
        new NpgsqlConnectionStringBuilder(_conexaoBase) { Database = banco }.ConnectionString;

    private async Task ExecutarNoBancoBaseAsync(string sql)
    {
        await using var conexao = new NpgsqlConnection(_conexaoBase);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, conexao) { CommandTimeout = TempoLimiteSegundos };
        await comando.ExecuteNonQueryAsync();
    }
}
