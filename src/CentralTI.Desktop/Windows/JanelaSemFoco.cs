using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace CentralTI.Desktop.Windows;

/// <summary>
/// Janela que aparece sem roubar o foco (RN-31, CA-25, APP-06): o que o técnico digita continua indo para o programa
/// em uso. Também fica fora do Alt+Tab e da barra de tarefas. Os botões funcionam com o mouse normalmente.
/// </summary>
public static partial class JanelaSemFoco
{
    private const int EstiloEstendido = -20; // GWL_EXSTYLE
    private const long NaoAtivar = 0x08000000; // WS_EX_NOACTIVATE
    private const long JanelaDeFerramenta = 0x00000080; // WS_EX_TOOLWINDOW
    private static readonly nint SempreNoTopo = -1; // HWND_TOPMOST
    private const uint SemMover = 0x0002, SemRedimensionar = 0x0001, SemAtivar = 0x0010, Mostrar = 0x0040;
    private const int PreferenciaDeCantos = 33; // DWMWA_WINDOW_CORNER_PREFERENCE
    private const int CantosArredondados = 2; // DWMWCP_ROUND

    /// <summary>Chamar no SourceInitialized, antes de a janela aparecer. No Windows 11, também arredonda os cantos.</summary>
    public static void Preparar(Window janela)
    {
        var alca = new WindowInteropHelper(janela).Handle;
        var estilo = GetWindowLongPtrW(alca, EstiloEstendido);
        SetWindowLongPtrW(alca, EstiloEstendido, (nint)((long)estilo | NaoAtivar | JanelaDeFerramenta));

        // Sem efeito (e sem erro que importe) nas versões que não arredondam janelas.
        var arredondado = CantosArredondados;
        _ = DwmSetWindowAttribute(alca, PreferenciaDeCantos, ref arredondado, sizeof(int));
    }

    /// <summary>Traz para a frente das outras janelas sem ativar (RN-24).</summary>
    public static void TrazerParaFrente(Window janela)
    {
        var alca = new WindowInteropHelper(janela).Handle;
        SetWindowPos(alca, SempreNoTopo, 0, 0, 0, 0, SemMover | SemRedimensionar | SemAtivar | Mostrar);
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint janela, int atributo, ref int valor, int tamanho);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindowLongPtrW(nint janela, int indice);

    [LibraryImport("user32.dll")]
    private static partial nint SetWindowLongPtrW(nint janela, int indice, nint valor);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint janela, nint depoisDe, int x, int y, int largura, int altura, uint opcoes);
}
