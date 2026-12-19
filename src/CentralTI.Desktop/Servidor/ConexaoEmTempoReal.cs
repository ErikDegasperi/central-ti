using CentralTI.Contracts.TempoReal;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.AspNetCore.SignalR.Client;

namespace CentralTI.Desktop.Servidor;

public enum EstadoDaConexao
{
    Conectando,
    Conectado,
    Reconectando,
    Parada,
}

/// <summary>
/// A conexão em tempo real (SignalR) do app, aberta com o cookie da sessão. Ela só avisa: toda ação passa pela API.
/// Mantém-se conectada sozinha: se cair ou não abrir, tenta de novo sem fim (logo, depois em 2, 5, 10 e a cada 15 s).
/// Uma recusa não diz o motivo; quem diz se a sessão acabou é a API (<c>sessaoValida</c>): se acabou, a conexão
/// para e avisa <see cref="SessaoEncerrada"/>. Os eventos chegam em threads do SignalR.
/// </summary>
public sealed class ConexaoEmTempoReal : IAsyncDisposable
{
    private static readonly TimeSpan[] EsperasPadrao =
        [TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(15)];

    private readonly Func<CancellationToken, Task<bool>> _sessaoValida;
    private readonly IReadOnlyList<TimeSpan> _esperas;
    private readonly CancellationTokenSource _parada = new();
    private TaskCompletionSource _caiu = NovaQueda();
    private Task _laco = Task.CompletedTask;

    /// <param name="configurarTransporte">Cookies e certificado (no app) ou o servidor de teste.</param>
    /// <param name="esperas">Entre as tentativas; a última se repete (os testes usam esperas curtas).</param>
    public ConexaoEmTempoReal(
        Uri servidor,
        Action<HttpConnectionOptions> configurarTransporte,
        Func<CancellationToken, Task<bool>> sessaoValida,
        IReadOnlyList<TimeSpan>? esperas = null)
    {
        _sessaoValida = sessaoValida;
        _esperas = esperas is { Count: > 0 } ? esperas : EsperasPadrao;
        Hub = new HubConnectionBuilder()
            .WithUrl(new Uri(servidor, RotasDeTempoReal.Hub), opcoes =>
            {
                opcoes.Transports = HttpTransportType.WebSockets;
                configurarTransporte(opcoes);
            })
            .Build();

        Hub.On<AlertaDto>(EventosDeTempoReal.Alerta, alerta => AlertaRecebido?.Invoke(alerta));
        Hub.On<DemandaAlteradaDto>(EventosDeTempoReal.DemandaAlterada, alterada => DemandaAlterada?.Invoke(alterada));
        Hub.On<AlertaRespondidoDto>(EventosDeTempoReal.AlertaRespondido, respondido => AlertaRespondido?.Invoke(respondido));
        Hub.On<AtendenteOcupadoDto>(EventosDeTempoReal.AtendenteOcupado, ocupado => AtendenteOcupado?.Invoke(ocupado));
        Hub.Closed += _ =>
        {
            _caiu.TrySetResult();
            return Task.CompletedTask;
        };
    }

    public event Action<AlertaDto>? AlertaRecebido;

    public event Action<DemandaAlteradaDto>? DemandaAlterada;

    public event Action<AlertaRespondidoDto>? AlertaRespondido;

    public event Action<AtendenteOcupadoDto>? AtendenteOcupado;

    public event Action<EstadoDaConexao>? EstadoMudou;

    /// <summary>A API confirmou que a sessão acabou (ex.: usuário desativado, senha trocada, 12 h sem uso). A conexão parou.</summary>
    public event Action? SessaoEncerrada;

    public EstadoDaConexao Estado { get; private set; } = EstadoDaConexao.Parada;

    /// <summary>Para os testes de integração esperarem o servidor registrar a conexão.</summary>
    internal HubConnection Hub { get; }

    public void Iniciar() => _laco = Task.Run(ManterConectadaAsync);

    /// <summary>
    /// Derruba a conexão para ela se refazer logo (REC-06: o PC voltou da suspensão, e a conexão antiga pode estar
    /// morta sem o app saber). A reconexão traz o resumo (RN-45).
    /// </summary>
    public void ForcarReconexao()
    {
        if (Estado == EstadoDaConexao.Conectado)
        {
            _ = Hub.StopAsync();
        }
    }

    public async Task PararAsync()
    {
        if (!_parada.IsCancellationRequested)
        {
            await _parada.CancelAsync();
        }

        await Hub.StopAsync();
        await _laco;
        MudarEstado(EstadoDaConexao.Parada);
    }

    public async ValueTask DisposeAsync()
    {
        await PararAsync();
        await Hub.DisposeAsync();
        _parada.Dispose();
    }

    private async Task ManterConectadaAsync()
    {
        var cancelamento = _parada.Token;
        var jaConectou = false;
        var tentativa = 0;
        try
        {
            while (true)
            {
                await Task.Delay(_esperas[Math.Min(tentativa, _esperas.Count - 1)], cancelamento);
                MudarEstado(jaConectou ? EstadoDaConexao.Reconectando : EstadoDaConexao.Conectando);
                _caiu = NovaQueda();
                try
                {
                    await Hub.StartAsync(cancelamento);
                }
                catch (Exception) when (!cancelamento.IsCancellationRequested)
                {
                    if (!await _sessaoValida(cancelamento))
                    {
                        MudarEstado(EstadoDaConexao.Parada);
                        SessaoEncerrada?.Invoke();
                        return;
                    }

                    tentativa++;
                    continue;
                }

                jaConectou = true;
                tentativa = 0;
                MudarEstado(EstadoDaConexao.Conectado);
                await _caiu.Task.WaitAsync(cancelamento);
                MudarEstado(EstadoDaConexao.Reconectando);
            }
        }
        catch (Exception) when (cancelamento.IsCancellationRequested)
        {
            // Parada pedida. Se ela chegou no meio de uma tentativa, a tentativa pode falhar com o próprio erro (ex.:
            // sem rede) em vez do cancelamento; o laço termina do mesmo jeito.
        }
    }

    private void MudarEstado(EstadoDaConexao estado)
    {
        if (Estado != estado)
        {
            Estado = estado;
            EstadoMudou?.Invoke(estado);
        }
    }

    private static TaskCompletionSource NovaQueda() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
