using CentralTI.Application.Alertas;
using CentralTI.Application.Portas;
using CentralTI.Contracts.TempoReal;

namespace CentralTI.Api.Realtime;

/// <summary>Conexão em tempo real (SignalR), avisos e agendador de alertas.</summary>
public static class ConfiguracaoTempoReal
{
    public static IServiceCollection AdicionarTempoReal(this IServiceCollection services)
    {
        services.AddSignalR();
        services.AddSingleton<RegistroDeConexoes>();
        services.AddSingleton<IAvisosEmTempoReal, AvisosPorSignalR>();
        services.AddScoped<ServicoDeAlertas>();
        services.AddHostedService<AgendadorDeAlertas>();
        return services;
    }

    /// <summary>A origem é conferida antes da autenticação; o hub exige sessão, como toda rota.</summary>
    public static WebApplication UsarVerificacaoDeOrigem(this WebApplication app)
    {
        app.UseMiddleware<VerificacaoDeOrigem>();
        return app;
    }

    public static IEndpointRouteBuilder MapearTempoReal(this IEndpointRouteBuilder rotas)
    {
        rotas.MapHub<HubDaCentral>(RotasDeTempoReal.Hub).RequireAuthorization();
        return rotas;
    }
}
