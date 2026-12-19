using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CentralTI.IntegrationTests.Infraestrutura;

/// <summary>
/// Sobe a API real no ambiente "Testes" (sem os user-secrets de desenvolvimento),
/// apontando para a string de conexão informada (ou para nenhuma, se nula).
/// Com <paramref name="relogio"/>, o relógio do servidor é o do teste.
/// O agendador de alertas fica desligado, e o teste chama a verificação quando quer
/// (<see cref="AlertasDeTeste.ProcessarAsync"/>); com <paramref name="agendador"/>, ele roda nesse intervalo.
/// Com <paramref name="raizWeb"/>, os arquivos do painel vêm dessa pasta (em vez do build em wwwroot).
/// Com <paramref name="outrasConfiguracoes"/>, outras chaves de configuração (ex.: a pasta das chaves das sessões).
/// </summary>
public sealed class FabricaApi(
    string? conexao,
    TimeProvider? relogio = null,
    TimeSpan? agendador = null,
    string? raizWeb = null,
    IReadOnlyDictionary<string, string?>? outrasConfiguracoes = null)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testes");
        if (raizWeb is not null)
        {
            builder.UseWebRoot(raizWeb);
        }

        builder.ConfigureAppConfiguration(configuracao =>
            configuracao.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:CentralTI"] = conexao,
                ["Agendador:Ativo"] = agendador is null ? "false" : "true",
                ["Agendador:Intervalo"] = agendador?.ToString("c", CultureInfo.InvariantCulture),
            }.Concat(outrasConfiguracoes ?? new Dictionary<string, string?>())));

        if (relogio is not null)
        {
            builder.ConfigureTestServices(servicos => servicos.AddSingleton(relogio));
        }
    }
}

/// <summary>Relógio do servidor parado no horário que o teste define (RN-07).</summary>
public sealed class RelogioDeTeste(DateTimeOffset agora) : TimeProvider
{
    public DateTimeOffset Agora { get; set; } = agora;

    public override DateTimeOffset GetUtcNow() => Agora;
}
