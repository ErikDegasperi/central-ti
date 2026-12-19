using System.Collections.Concurrent;
using CentralTI.Api.Realtime;
using CentralTI.Contracts.TempoReal;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace CentralTI.IntegrationTests.Infraestrutura;

/// <summary>
/// Uma conexão em tempo real (SignalR por WebSocket, como no app e no painel) aberta com a sessão de um cliente de
/// teste; guarda tudo o que recebe. Para conferir que algo <b>não</b> chegou, chame <see cref="SincronizarAsync"/>:
/// as mensagens de uma conexão chegam em ordem, então, quando a barreira chega, tudo o que foi enviado antes dela
/// já chegou.
/// </summary>
public sealed class ConexaoDeTeste : IAsyncDisposable
{
    internal const string Barreira = "BarreiraDeTeste";
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(10);

    private readonly ConcurrentQueue<AlertaDto> _alertas = new();
    private readonly ConcurrentQueue<DemandaAlteradaDto> _alteracoes = new();
    private readonly ConcurrentQueue<AlertaRespondidoDto> _respondidos = new();
    private readonly ConcurrentQueue<AtendenteOcupadoDto> _ocupado = new();
    private readonly ConcurrentQueue<NovaCobrancaDto> _cobrancas = new();
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource> _barreiras = new();
    private readonly TaskCompletionSource<Exception?> _encerrada = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private ConexaoDeTeste(HubConnection conexao)
    {
        Conexao = conexao;
        conexao.On<AlertaDto>(EventosDeTempoReal.Alerta, _alertas.Enqueue);
        conexao.On<DemandaAlteradaDto>(EventosDeTempoReal.DemandaAlterada, _alteracoes.Enqueue);
        conexao.On<AlertaRespondidoDto>(EventosDeTempoReal.AlertaRespondido, _respondidos.Enqueue);
        conexao.On<AtendenteOcupadoDto>(EventosDeTempoReal.AtendenteOcupado, _ocupado.Enqueue);
        conexao.On<NovaCobrancaDto>(EventosDeTempoReal.NovaCobranca, _cobrancas.Enqueue);
        conexao.On<Guid>(Barreira, id => BarreiraDe(id).TrySetResult());
        conexao.Closed += erro =>
        {
            _encerrada.TrySetResult(erro);
            return Task.CompletedTask;
        };
    }

    public HubConnection Conexao { get; }

    /// <summary>Completa quando o servidor encerra a conexão.</summary>
    public Task<Exception?> Encerrada => _encerrada.Task;

    public IReadOnlyList<AlertaDto> AlertasDa(int numero) => _alertas.Where(a => a.Numero == numero).ToList();

    public IReadOnlyList<DemandaAlteradaDto> AlteracoesDa(int numero) => _alteracoes.Where(a => a.Numero == numero).ToList();

    public IReadOnlyList<AlertaRespondidoDto> RespondidosDa(int numero) => _respondidos.Where(r => r.Numero == numero).ToList();

    /// <summary>Os avisos de "você assumiu" que chegaram (ajuste de 26/10/2026: os outros pop-ups fecham).</summary>
    public IReadOnlyList<AtendenteOcupadoDto> Ocupado => _ocupado.ToList();

    /// <summary>Os avisos de nova cobrança desta demanda (27/10/2026: só a recepção e o administrador recebem).</summary>
    public IReadOnlyList<NovaCobrancaDto> CobrancasDa(int numero) => _cobrancas.Where(c => c.Numero == numero).ToList();

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    /// <summary>
    /// Abre a conexão com os cookies (a sessão) do cliente; com <paramref name="origem"/>, envia o cabeçalho Origin.
    /// Só devolve quando o servidor terminou de registrá-la e de conferir a sessão (ver <see cref="EsperarProntaAsync"/>).
    /// </summary>
    public static async Task<ConexaoDeTeste> AbrirAsync(FabricaApi fabrica, ClienteDaApi cliente, string? origem = null)
    {
        var conexao = new ConexaoDeTeste(Construir(fabrica, cliente, origem));
        await conexao.Conexao.StartAsync(Cancelamento);
        await conexao.EsperarProntaAsync();
        return conexao;
    }

    /// <summary>A conexão ainda não aberta (para testar uma recusa na abertura).</summary>
    public static HubConnection Construir(FabricaApi fabrica, ClienteDaApi cliente, string? origem = null)
    {
        var servidor = fabrica.Server;
        var endereco = new Uri(ClienteDaApi.Endereco, RotasDeTempoReal.Hub);
        return new HubConnectionBuilder()
            .WithUrl(endereco, opcoes =>
            {
                opcoes.Transports = HttpTransportType.WebSockets;
                opcoes.HttpMessageHandlerFactory = _ => new CookieContainerHandler(cliente.Cookies) { InnerHandler = servidor.CreateHandler() };
                if (origem is not null)
                {
                    opcoes.Headers["Origin"] = origem;
                }

                opcoes.WebSocketFactory = async (contexto, cancelamento) =>
                {
                    var websocket = servidor.CreateWebSocketClient();
                    websocket.ConfigureRequest = pedido =>
                    {
                        pedido.Headers.Cookie = cliente.Cookies.GetCookieHeader(endereco);
                        if (origem is not null)
                        {
                            pedido.Headers.Origin = origem;
                        }
                    };
                    return await websocket.ConnectAsync(contexto.Uri, cancelamento);
                };
            })
            .Build();
    }

    /// <summary>Espera chegar, a cada conexão, uma barreira enviada agora pelo servidor (depois de tudo o que ele já enviou).</summary>
    public static async Task SincronizarAsync(FabricaApi fabrica, params ConexaoDeTeste[] conexoes)
    {
        var id = Guid.NewGuid();
        var chegadas = conexoes.Select(c => c.BarreiraDe(id).Task).ToList();
        await fabrica.Services.GetRequiredService<IHubContext<HubDaCentral>>().Clients.All.SendAsync(Barreira, id, Cancelamento);
        try
        {
            await Task.WhenAll(chegadas).WaitAsync(Espera, Cancelamento);
        }
        catch (TimeoutException)
        {
            var faltaram = conexoes.Select((c, i) => (c, i)).Where(x => !chegadas[x.i].IsCompleted)
                .Select(x => $"#{x.i} ({x.c.Conexao.State}, encerrada: {x.c.Encerrada.IsCompleted})");
            Assert.Fail($"A barreira não chegou às conexões {string.Join(", ", faltaram)} de {conexoes.Length}.");
        }
    }

    public ValueTask DisposeAsync() => Conexao.DisposeAsync();

    /// <summary>
    /// O StartAsync termina na resposta do handshake, antes de o servidor terminar o OnConnectedAsync do hub (que
    /// registra a conexão e confere a sessão de novo). O servidor só lê as mensagens do cliente depois disso: a
    /// resposta a uma chamada (um erro, porque o hub não tem métodos) mostra que a conexão está pronta.
    /// </summary>
    private async Task EsperarProntaAsync()
    {
        try
        {
            await Conexao.InvokeAsync("Pronta", Cancelamento);
        }
        catch (HubException)
        {
            // esperado
        }
    }

    private TaskCompletionSource BarreiraDe(Guid id) =>
        _barreiras.GetOrAdd(id, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
}
