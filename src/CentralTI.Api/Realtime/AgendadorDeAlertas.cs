using CentralTI.Application.Alertas;

namespace CentralTI.Api.Realtime;

/// <summary>
/// Verifica a cada poucos segundos (padrão 5 s) as repetições e os "Lembrar em 1 hora" vencidos (RN-17, RN-20, RN-49).
/// Os horários ficam no banco, então nada se perde num reinício. Um erro numa verificação é registrado e a seguinte
/// acontece normalmente.
/// </summary>
/// <remarks>
/// Configuração: <c>Agendador:Ativo</c> (padrão verdadeiro; os testes o desligam e chamam a verificação direto) e
/// <c>Agendador:Intervalo</c> (padrão 00:00:05). Lida ao iniciar, como a conexão do banco (configuração final do host).
/// </remarks>
public sealed class AgendadorDeAlertas(
    IServiceScopeFactory escopos, IConfiguration configuracao, ILogger<AgendadorDeAlertas> log) : BackgroundService
{
    public static readonly TimeSpan IntervaloPadrao = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken parada)
    {
        if (!configuracao.GetValue("Agendador:Ativo", defaultValue: true))
        {
            log.LogWarning("Agendador de alertas desligado pela configuração: não haverá repetição de alertas.");
            return;
        }

        var intervalo = configuracao.GetValue<TimeSpan?>("Agendador:Intervalo") ?? IntervaloPadrao;
        using var temporizador = new PeriodicTimer(intervalo);
        do
        {
            try
            {
                await using var escopo = escopos.CreateAsyncScope();
                await escopo.ServiceProvider.GetRequiredService<ServicoDeAlertas>().ProcessarVencidosAsync(intervalo, parada);
            }
            catch (Exception erro) when (!parada.IsCancellationRequested)
            {
                log.LogError(erro, "Falha ao processar os alertas vencidos; nova tentativa na próxima verificação.");
            }
        }
        while (await temporizador.WaitForNextTickAsync(parada));
    }
}
