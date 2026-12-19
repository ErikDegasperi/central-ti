using CentralTI.Application.Alertas;
using Microsoft.Extensions.DependencyInjection;

namespace CentralTI.IntegrationTests.Infraestrutura;

/// <summary>Apoio aos testes do agendador e da configuração do intervalo.</summary>
public static class AlertasDeTeste
{
    /// <summary>
    /// Grupo de testes que usa o banco exclusivo do agendador: a verificação processa todas as demandas do banco,
    /// e o intervalo de repetição é global. Os testes do grupo rodam um de cada vez.
    /// </summary>
    public const string Grupo = "Agendador";

    /// <summary>O intervalo de verificação do agendador em produção (padrão).</summary>
    public static readonly TimeSpan Verificacao = TimeSpan.FromSeconds(5);

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    /// <summary>Uma verificação do agendador, com o relógio do servidor em <paramref name="agora"/>.</summary>
    public static async Task<int> ProcessarAsync(FabricaApi fabrica, RelogioDeTeste relogio, DateTimeOffset agora)
    {
        relogio.Agora = agora;
        await using var escopo = fabrica.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<ServicoDeAlertas>().ProcessarVencidosAsync(Verificacao, Cancelamento);
    }

    /// <summary>Define o intervalo de repetição direto no banco (sem evento), para o teste começar de um valor conhecido.</summary>
    public static Task DefinirIntervaloAsync(string conexao, int minutos) =>
        UsuariosDeTeste.ExecutarAsync(conexao,
            "update configuracoes set valor = $1 where chave = 'IntervaloRepeticaoMinutos'",
            minutos.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static async Task<DateTimeOffset?> ProximoAlertaAsync(string conexao, int numero) =>
        (await DemandasDeTeste.LerAsync(conexao, numero)).ProximoAlertaEm;
}
