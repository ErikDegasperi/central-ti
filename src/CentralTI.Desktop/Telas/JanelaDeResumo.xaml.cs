using System.Windows;
using CentralTI.Desktop.Alertas;
using CentralTI.Desktop.Atendimento;
using CentralTI.Desktop.Servidor;
using CentralTI.Desktop.Windows;

namespace CentralTI.Desktop.Telas;

/// <summary>
/// O resumo de cada (re)conexão (RN-45, CA-28), no canto superior direito, longe da pilha de pop-ups. Há um só: o
/// resumo seguinte substitui o anterior. Sem som e sem tirar o foco (RN-31).
/// </summary>
public partial class JanelaDeResumo : Window
{
    private const double Margem = 12;

    private readonly ConfiguracaoDoApp _configuracao;
    private readonly SessaoDeAtendimento _sessao;

    public JanelaDeResumo(ConfiguracaoDoApp configuracao, SessaoDeAtendimento sessao)
    {
        InitializeComponent();
        _configuracao = configuracao;
        _sessao = sessao;
    }

    public bool Fechada { get; private set; }

    public void Mostrar(ResumoDaConexao resumo)
    {
        Titulo.Text = resumo.Titulo.ToUpperInvariant();
        Texto.Text = resumo.Texto;
        Horario.Text = resumo.Horario(TimeZoneInfo.Local);
        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - Margem;
        Top = area.Top + Margem;
        JanelaSemFoco.TrazerParaFrente(this);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        JanelaSemFoco.Preparar(this);
    }

    protected override void OnClosed(EventArgs e)
    {
        Fechada = true;
        base.OnClosed(e);
    }

    private async void AbrirPainel(object sender, RoutedEventArgs e)
    {
        Close();
        Navegador.Abrir(await _sessao.EnderecoComEntradaAsync(_configuracao.Servidor));
    }

    private void Fechar(object sender, RoutedEventArgs e) => Close();
}
