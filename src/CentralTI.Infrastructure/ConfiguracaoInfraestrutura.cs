using CentralTI.Application.Portas;
using CentralTI.Infrastructure.Persistence;
using CentralTI.Infrastructure.Persistence.Consultas;
using CentralTI.Infrastructure.Persistence.Repositorios;
using CentralTI.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CentralTI.Infrastructure;

public static class ConfiguracaoInfraestrutura
{
    /// <summary>
    /// Registra os serviços de infraestrutura. A string de conexão é obtida no momento em que o
    /// contexto é criado, para respeitar a configuração final do host (inclusive nos testes).
    /// </summary>
    public static IServiceCollection AdicionarInfraestrutura(
        this IServiceCollection services,
        Func<IServiceProvider, string> obterConexao)
    {
        ArgumentNullException.ThrowIfNull(obterConexao);

        services.AddDbContext<CentralTIDbContext>((provedor, opcoes) =>
            opcoes.UseNpgsql(obterConexao(provedor)));

        // Relógio do servidor (RN-07); substituível nos testes.
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IHashDeSenha, HashDeSenhaPbkdf2>();
        services.AddScoped<IRepositorioDeUsuarios, RepositorioDeUsuarios>();
        services.AddScoped<IRepositorioDeDemandas, RepositorioDeDemandas>();
        services.AddScoped<IRepositorioDeHistorico, RepositorioDeHistorico>();
        services.AddScoped<IRepositorioDeAlertas, RepositorioDeAlertas>();
        services.AddScoped<IRepositorioDeConfiguracao, RepositorioDeConfiguracao>();
        services.AddScoped<IConsultasDeDemandas, ConsultasDeDemandas>();
        services.AddScoped<IUnidadeDeTrabalho, UnidadeDeTrabalho>();

        return services;
    }
}
