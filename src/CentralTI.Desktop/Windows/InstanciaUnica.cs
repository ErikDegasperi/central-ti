using System.Security.Principal;

namespace CentralTI.Desktop.Windows;

/// <summary>
/// Uma instância por usuário do Windows (RN-29, CA-23): o nome leva o SID do usuário, então outro usuário na mesma
/// máquina abre a sua normalmente. Uma segunda execução do mesmo usuário só pede que a existente apareça e encerra.
/// O objeto do Windows existe enquanto a primeira instância o mantém aberto; ele some quando ela termina, mesmo
/// que termine de forma abrupta.
/// </summary>
public sealed class InstanciaUnica : IDisposable
{
    private readonly Mutex _marca;
    private readonly EventWaitHandle _pedidoParaMostrar;
    private RegisteredWaitHandle? _espera;

    private InstanciaUnica(Mutex marca, EventWaitHandle pedidoParaMostrar)
    {
        _marca = marca;
        _pedidoParaMostrar = pedidoParaMostrar;
    }

    /// <summary>"CentralTI.Desktop.{SID}" do usuário do Windows atual.</summary>
    public static string NomeDoUsuarioAtual() =>
        $"CentralTI.Desktop.{WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName}";

    /// <summary>
    /// Tenta ser a instância com este nome. Se já existir uma, pede que ela apareça e devolve nulo.
    /// "Global\": vale para todas as sessões do Windows do mesmo usuário (ex.: área de trabalho remota).
    /// </summary>
    public static InstanciaUnica? Tentar(string nome)
    {
        var marca = new Mutex(initiallyOwned: false, $@"Global\{nome}", out var criada);
        var pedido = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, $@"Global\{nome}.Mostrar");
        if (criada)
        {
            return new InstanciaUnica(marca, pedido);
        }

        pedido.Set();
        pedido.Dispose();
        marca.Dispose();
        return null;
    }

    /// <summary><paramref name="mostrar"/> é chamada (numa thread do sistema) quando outra execução pede para aparecer.</summary>
    public void AoPedirParaMostrar(Action mostrar) =>
        _espera = ThreadPool.RegisterWaitForSingleObject(
            _pedidoParaMostrar, (_, _) => mostrar(), state: null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _espera?.Unregister(null);
        _pedidoParaMostrar.Dispose();
        _marca.Dispose();
    }
}
