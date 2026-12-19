using System.Net.Http;
using CentralTI.Desktop.Servidor;

namespace CentralTI.Desktop.Tests;

/// <summary>
/// O laço de reconexão da <see cref="ConexaoEmTempoReal"/> sem servidor: as tentativas passam por uma fábrica de
/// WebSocket falsa (sem a negociação por HTTP), e o teste decide o que acontece em cada uma.
/// </summary>
public sealed class ConexaoEmTempoRealTests
{
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(10);

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Parar_no_meio_de_uma_tentativa_que_falha_por_falta_de_rede_encerra_sem_erro()
    {
        // Achado na Etapa 11 (uma falha que não se repetia): sem rede, sair da conta ou fechar o app no instante de uma
        // tentativa de reconectar fazia a tentativa falhar com o erro de rede, e esse erro escapava da parada.
        var parada = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        var tentativas = 0;
        ConexaoEmTempoReal? conexao = null;
        conexao = new ConexaoEmTempoReal(
            new Uri("https://localhost:1"),
            opcoes =>
            {
                opcoes.SkipNegotiation = true;
                opcoes.WebSocketFactory = (_, _) =>
                {
                    if (Interlocked.Increment(ref tentativas) == 2)
                    {
                        parada.TrySetResult(conexao!.PararAsync()); // a parada é pedida, e logo depois a tentativa falha
                    }

                    throw new HttpRequestException("Rede caída (teste).");
                };
            },
            sessaoValida: _ => Task.FromResult(true),
            esperas: [TimeSpan.Zero, TimeSpan.FromMilliseconds(10)]);

        conexao.Iniciar();
        await (await parada.Task.WaitAsync(Espera, Cancelamento)).WaitAsync(Espera, Cancelamento);

        Assert.Equal(EstadoDaConexao.Parada, conexao.Estado);
        await conexao.DisposeAsync();
    }
}
