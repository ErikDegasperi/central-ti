using System.Collections.Concurrent;
using System.Net;
using CentralTI.Api.Realtime;
using CentralTI.Desktop.Alertas;
using CentralTI.Desktop.Atendimento;
using CentralTI.Desktop.Servidor;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace CentralTI.IntegrationTests.Infraestrutura;

/// <summary>
/// O app Windows de um PC, sem as janelas: o núcleo do app (<see cref="SessaoDeAtendimento"/>, com o cliente HTTP e a
/// conexão em tempo real do próprio app) ligado à API de teste em vez do servidor real. Guarda o que o núcleo mandou a
/// tela fazer (apresentar, fechar, voltar ao login).
/// </summary>
public sealed class AppDeTeste : IAsyncDisposable
{
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(10);

    private readonly Lock _trava = new();
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource> _barreiras = new();
    private readonly ConcurrentQueue<ApresentacaoDoAlerta> _apresentacoes = new();
    private readonly ConcurrentQueue<int> _fechados = new();
    private readonly ConcurrentQueue<string?> _encerramentos = new();
    private readonly ConcurrentQueue<EstadoDaConexao> _estados = new();
    private readonly ConcurrentQueue<ResumoDaConexao> _resumos = new();
    private readonly FabricaApi _fabrica;

    private AppDeTeste(FabricaApi fabrica, TimeProvider relogio)
    {
        _fabrica = fabrica;
        Rede = new RedeDeTeste(DerrubarConexoes);
        var cookies = new CookieContainer();
        Api = new ClienteDaCentral(fabrica.CreateDefaultClient(ClienteDaApi.Endereco, new CookieContainerHandler(cookies), Rede.Manipulador()));
        var servidor = fabrica.Server;

        ConexaoEmTempoReal CriarConexao(ClienteDaCentral cliente) => new(
            ClienteDaApi.Endereco,
            opcoes =>
            {
                opcoes.HttpMessageHandlerFactory = _ => new CookieContainerHandler(cookies)
                {
                    InnerHandler = Rede.Manipulador(servidor.CreateHandler()),
                };
                opcoes.WebSocketFactory = async (contexto, cancelamento) =>
                {
                    Rede.ConferirSeEstaNoAr();
                    var websocket = servidor.CreateWebSocketClient();
                    websocket.ConfigureRequest = pedido => pedido.Headers.Cookie = cookies.GetCookieHeader(ClienteDaApi.Endereco);
                    return await websocket.ConnectAsync(contexto.Uri, cancelamento);
                };
            },
            cliente.SessaoValidaAsync,
            esperas: [TimeSpan.Zero, TimeSpan.FromMilliseconds(200)]);

        // Como a thread da interface: um aviso de cada vez.
        Sessao = new SessaoDeAtendimento(Api, CriarConexao, acao =>
        {
            lock (_trava)
            {
                acao();
            }
        }, relogio);
        Sessao.MostrarAlerta += _apresentacoes.Enqueue;
        Sessao.FecharAlerta += _fechados.Enqueue;
        Sessao.SessaoEncerrada += _encerramentos.Enqueue;
        Sessao.EstadoMudou += _estados.Enqueue;
        Sessao.MostrarResumo += _resumos.Enqueue;
    }

    public ClienteDaCentral Api { get; }

    /// <summary>A rede entre este "PC" e o servidor.</summary>
    public RedeDeTeste Rede { get; }

    /// <summary>Os resumos de (re)conexão, na ordem (RN-45).</summary>
    public IReadOnlyList<ResumoDaConexao> Resumos => _resumos.ToList();

    public SessaoDeAtendimento Sessao { get; }

    public IReadOnlyList<string?> Encerramentos => _encerramentos.ToList();

    /// <summary>Os estados da conexão por que o app passou, na ordem.</summary>
    public IReadOnlyList<EstadoDaConexao> Estados => _estados.ToList();

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public static AppDeTeste Criar(FabricaApi fabrica, TimeProvider? relogio = null) => new(fabrica, relogio ?? TimeProvider.System);

    public IReadOnlyList<ApresentacaoDoAlerta> ApresentacoesDa(int numero) =>
        _apresentacoes.Where(a => a.Alerta.Numero == numero).ToList();

    public int FechamentosDa(int numero) => _fechados.Count(n => n == numero);

    /// <summary>Entra pelo app (com a senha dos usuários de teste) e espera a conexão ficar pronta no servidor.</summary>
    public async Task EntrarAsync(string login)
    {
        var resultado = await Sessao.EntrarAsync(login, UsuariosDeTeste.Senha);
        Assert.IsType<ResultadoDaEntrada.Entrou>(resultado);
        Sessao.Conexao!.Hub.On<Guid>(ConexaoDeTeste.Barreira, id => BarreiraDe(id).TrySetResult());
        await EsperarConexaoProntaAsync();
    }

    /// <summary>Espera a conexão do app estar aberta e registrada no servidor (também depois de uma reconexão).</summary>
    public async Task EsperarConexaoProntaAsync()
    {
        await EsperarAsync(() => Sessao.Estado == EstadoDaConexao.Conectado, "a conexão do app abrir");

        // Como em ConexaoDeTeste: o servidor só lê as mensagens do cliente depois de registrar a conexão.
        try
        {
            await Sessao.Conexao!.Hub.InvokeAsync("Pronta", Cancelamento);
        }
        catch (HubException)
        {
            // esperado: o hub não tem métodos
        }
    }

    /// <summary>
    /// Espera chegar ao app uma barreira enviada agora pelo servidor: tudo o que ele enviou antes já foi tratado
    /// (para provar que algo <b>não</b> apareceu).
    /// </summary>
    public async Task SincronizarAsync(FabricaApi fabrica)
    {
        var id = Guid.NewGuid();
        var chegada = BarreiraDe(id).Task;
        await fabrica.Services.GetRequiredService<IHubContext<HubDaCentral>>().Clients.All.SendAsync(ConexaoDeTeste.Barreira, id, Cancelamento);
        await chegada.WaitAsync(Espera, Cancelamento);
    }

    /// <summary>Espera a condição valer (os avisos chegam por outra thread), ou falha dizendo o que faltou.</summary>
    public static async Task EsperarAsync(Func<bool> condicao, string oQue)
    {
        var limite = DateTime.UtcNow + Espera;
        while (!condicao())
        {
            if (DateTime.UtcNow > limite)
            {
                Assert.Fail($"Tempo esgotado esperando {oQue}.");
            }

            await Task.Delay(20, Cancelamento);
        }
    }

    /// <summary>A rede deste PC cai: os pedidos falham, e o servidor perde a conexão em tempo real dele.</summary>
    public void CairRede() => Rede.Cair();

    /// <summary>A rede volta; o app reconecta sozinho. Espera a conexão ficar pronta e o resumo chegar.</summary>
    public async Task VoltarRedeAsync()
    {
        var resumosAntes = _resumos.Count;
        Rede.Voltar();
        await EsperarAsync(() => _resumos.Count > resumosAntes, "o resumo da reconexão");
        await EsperarConexaoProntaAsync();
    }

    public ValueTask DisposeAsync() => Sessao.DisposeAsync();

    private void DerrubarConexoes()
    {
        if (Sessao.Usuario is { } usuario)
        {
            _fabrica.Services.GetRequiredService<RegistroDeConexoes>().Encerrar(usuario.Id);
        }
    }

    private TaskCompletionSource BarreiraDe(Guid id) =>
        _barreiras.GetOrAdd(id, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
}
