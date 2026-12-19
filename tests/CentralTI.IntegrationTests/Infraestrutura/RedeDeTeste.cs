using System.Collections.Concurrent;

namespace CentralTI.IntegrationTests.Infraestrutura;

/// <summary>
/// A rede entre um "PC" de teste (<see cref="AppDeTeste"/>) e o servidor: pode cair e voltar, perder o próximo pedido
/// que se encaixa num filtro (ele não chega ao servidor) ou perder a resposta dele (o servidor aplica a ação, mas a
/// resposta não volta). Registra todos os pedidos, para provar que nada foi reenviado (RN-48).
/// </summary>
public sealed class RedeDeTeste(Action aoCair)
{
    private readonly Lock _trava = new();
    private Func<HttpRequestMessage, bool>? _perderPedido;
    private (Func<HttpRequestMessage, bool> Filtro, bool CairJunto)? _perderResposta;
    private (Func<HttpRequestMessage, bool> Filtro, TaskCompletionSource Liberar)? _segurarResposta;

    public bool Caida { get; private set; }

    /// <summary>Método e caminho de cada pedido que saiu do PC (inclusive os que a rede caída perdeu).</summary>
    public ConcurrentQueue<string> Pedidos { get; } = new();

    public void Cair()
    {
        Caida = true;
        aoCair();
    }

    public void Voltar() => Caida = false;

    /// <summary>O próximo pedido que se encaixa em <paramref name="filtro"/> se perde antes de chegar ao servidor.</summary>
    public void PerderOProximoPedido(Func<HttpRequestMessage, bool> filtro)
    {
        lock (_trava)
        {
            _perderPedido = filtro;
        }
    }

    /// <summary>
    /// O próximo pedido que se encaixa em <paramref name="filtro"/> chega ao servidor, mas a resposta se perde; com
    /// <paramref name="cairJunto"/>, a rede cai nesse instante (CA-29: "a rede caiu antes da resposta").
    /// </summary>
    public void PerderAProximaResposta(Func<HttpRequestMessage, bool> filtro, bool cairJunto)
    {
        lock (_trava)
        {
            _perderResposta = (filtro, cairJunto);
        }
    }

    /// <summary>
    /// A resposta do próximo pedido que se encaixa em <paramref name="filtro"/> fica presa na rede até o teste a
    /// liberar (uma resposta atrasada, que chega depois de outras mais novas).
    /// </summary>
    public TaskCompletionSource SegurarAProximaResposta(Func<HttpRequestMessage, bool> filtro)
    {
        var liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_trava)
        {
            _segurarResposta = (filtro, liberar);
        }

        return liberar;
    }

    public int ContarPedidos(string metodoECaminho) => Pedidos.Count(p => p == metodoECaminho);

    public DelegatingHandler Manipulador(HttpMessageHandler? interno = null)
    {
        var manipulador = new ManipuladorDaRede(this);
        if (interno is not null)
        {
            manipulador.InnerHandler = interno;
        }

        return manipulador;
    }

    internal void ConferirSeEstaNoAr()
    {
        if (Caida)
        {
            throw new HttpRequestException("Rede caída (teste).");
        }
    }

    private bool Tirar(ref Func<HttpRequestMessage, bool>? filtro, HttpRequestMessage pedido)
    {
        lock (_trava)
        {
            if (filtro is null || !filtro(pedido))
            {
                return false;
            }

            filtro = null;
            return true;
        }
    }

    private TaskCompletionSource? TirarSegurada(HttpRequestMessage pedido)
    {
        lock (_trava)
        {
            if (_segurarResposta is not { } segurar || !segurar.Filtro(pedido))
            {
                return null;
            }

            _segurarResposta = null;
            return segurar.Liberar;
        }
    }

    private (bool Perder, bool CairJunto) TirarResposta(HttpRequestMessage pedido)
    {
        lock (_trava)
        {
            if (_perderResposta is not { } perder || !perder.Filtro(pedido))
            {
                return (false, false);
            }

            _perderResposta = null;
            return (true, perder.CairJunto);
        }
    }

    private sealed class ManipuladorDaRede(RedeDeTeste rede) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken cancelamento)
        {
            rede.Pedidos.Enqueue($"{pedido.Method} {pedido.RequestUri!.AbsolutePath}");
            rede.ConferirSeEstaNoAr();
            if (rede.Tirar(ref rede._perderPedido, pedido))
            {
                throw new HttpRequestException("Pedido perdido na rede (teste).");
            }

            var resposta = await base.SendAsync(pedido, cancelamento);
            if (rede.TirarSegurada(pedido) is { } liberar)
            {
                await liberar.Task;
            }

            var (perder, cairJunto) = rede.TirarResposta(pedido);
            if (!perder)
            {
                return resposta;
            }

            resposta.Dispose();
            if (cairJunto)
            {
                rede.Cair();
            }

            throw new HttpRequestException("Resposta perdida na rede (teste).");
        }
    }
}
