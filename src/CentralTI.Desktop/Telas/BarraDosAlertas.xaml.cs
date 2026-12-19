using System.Windows;
using CentralTI.Desktop.Alertas;
using CentralTI.Desktop.Windows;

namespace CentralTI.Desktop.Telas;

/// <summary>
/// A barra acima da fileira de pop-ups (ajuste de 26/10/2026): quantos alertas estão abertos, quantos esperam espaço na
/// tela, e o botão "Não pegar todos". Aparece com dois ou mais alertas.
/// </summary>
public partial class BarraDosAlertas : Window
{
    public BarraDosAlertas() => InitializeComponent();

    public event Action? NaoPegarTodos;

    public void Mostrar(int abertos, int naEspera, Point posicao, bool botaoAtivo)
    {
        Contagem.Text = TextosDoAlerta.Abertos(abertos);
        Espera.Text = TextosDoAlerta.NaEspera(naEspera) ?? "";
        Espera.Visibility = naEspera > 0 ? Visibility.Visible : Visibility.Collapsed;
        BotaoNaoPegarTodos.IsEnabled = botaoAtivo;
        Left = posicao.X;
        Top = posicao.Y;
        if (!IsVisible)
        {
            Show();
        }

        JanelaSemFoco.TrazerParaFrente(this);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        JanelaSemFoco.Preparar(this);
    }

    private void AoClicarEmNaoPegarTodos(object sender, RoutedEventArgs e) => NaoPegarTodos?.Invoke();
}
