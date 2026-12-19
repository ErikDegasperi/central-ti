using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CentralTI.Contracts.TempoReal;
using CentralTI.Desktop.Alertas;
using CentralTI.Desktop.Atendimento;
using CentralTI.Desktop.Servidor;
using CentralTI.Desktop.Windows;

namespace CentralTI.Desktop.Telas;

/// <summary>
/// O pop-up de uma demanda (um por demanda: RN-24). Cada botão vai ao servidor, e o pop-up só mostra o resultado
/// depois da resposta (RN-36). Sem conexão, os botões ficam desativados com "Sem conexão".
/// </summary>
public partial class PopupDeAlerta : Window
{
    private readonly SessaoDeAtendimento _sessao;
    private readonly ConfiguracaoDoApp _configuracao;
    private readonly DispatcherTimer _fechamento;
    private bool _enviando;
    private bool _fecharAoTerminar;
    private bool _fechada;

    public PopupDeAlerta(AlertaDto alerta, SessaoDeAtendimento sessao, ConfiguracaoDoApp configuracao)
    {
        InitializeComponent();
        _sessao = sessao;
        _configuracao = configuracao;
        _fechamento = new DispatcherTimer { Interval = DesfechoDaAcao.TempoDaMensagem };
        _fechamento.Tick += (_, _) => Fechar();
        Alerta = alerta;
        Mostrar(alerta);
    }

    public AlertaDto Alerta { get; private set; }

    /// <summary>Mostra o alerta (o mais recente desta demanda) e volta aos botões, se estava mostrando um resultado.</summary>
    public void Mostrar(AlertaDto alerta)
    {
        Alerta = alerta;
        Cabecalho.Text = TextosDoAlerta.Cabecalho;
        Numero.Text = TextosDoAlerta.Numero(alerta.Numero);
        Titulo.Text = alerta.Titulo;
        Solicitante.Text = TextosDoAlerta.Solicitante(alerta);
        Empresa.Text = TextosDoAlerta.Empresa(alerta);
        LocalEContato.Text = TextosDoAlerta.LocalEContato(alerta) ?? "";
        LocalEContato.Visibility = TextosDoAlerta.LocalEContato(alerta) is null ? Visibility.Collapsed : Visibility.Visible;
        Situacao.Text = TextosDoAlerta.Situacao(alerta, TimeZoneInfo.Local);
        Descricao.Text = alerta.InicioDaDescricao ?? "";
        // Sem descrição, o espaço dela mostra que o conteúdo abre a demanda no navegador (RN-35).
        CaixaDaDescricao.Visibility = alerta.InicioDaDescricao is null ? Visibility.Collapsed : Visibility.Visible;
        DicaDeAbrir.Visibility = alerta.InicioDaDescricao is null ? Visibility.Visible : Visibility.Collapsed;

        if (!_enviando)
        {
            _fechamento.Stop();
            _fecharAoTerminar = false;
            Botoes.Visibility = Visibility.Visible;
            MostrarConexao(_sessao.Estado == EstadoDaConexao.Conectado);
        }
    }

    public void TrazerParaFrente() => JanelaSemFoco.TrazerParaFrente(this);

    /// <summary>
    /// A demanda saiu da fila ou foi respondida em outro PC. Com uma ação a caminho, espera a resposta para mostrar o
    /// resultado (ex.: "já foi assumida por {nome}"); mostrando um resultado, fecha no tempo dele.
    /// </summary>
    public void PedirFechamento()
    {
        if (_enviando)
        {
            _fecharAoTerminar = true;
        }
        else if (!_fechamento.IsEnabled)
        {
            Fechar();
        }
    }

    public void MostrarConexao(bool conectado)
    {
        if (_enviando || _fechamento.IsEnabled)
        {
            return;
        }

        Botoes.IsEnabled = conectado;
        MostrarMensagem(conectado ? null : SessaoDeAtendimento.SemConexao, "Erro");
    }

    public void Fechar()
    {
        _fechamento.Stop();
        if (!_fechada)
        {
            Close();
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        JanelaSemFoco.Preparar(this);
    }

    protected override void OnClosed(EventArgs e)
    {
        _fechada = true;
        _fechamento.Stop();
        base.OnClosed(e);
    }

    /// <summary>Uma ação desta demanda foi enviada (por um botão daqui ou pelo "Não pegar todos"): espera a resposta.</summary>
    public void IniciarEnvio()
    {
        _enviando = true;
        Botoes.IsEnabled = false;
        MostrarMensagem("Enviando…", "Texto");
    }

    /// <summary>Mostra o resultado que o servidor deu (RN-36) e fecha, ou volta aos botões, conforme o desfecho.</summary>
    public void AplicarDesfecho(DesfechoDaAcao desfecho)
    {
        _enviando = false;
        if (_fechada)
        {
            return;
        }

        var fim = desfecho.Fim == FimDoPopup.ManterAberto && _fecharAoTerminar ? FimDoPopup.FecharDepoisDaMensagem : desfecho.Fim;
        switch (fim)
        {
            case FimDoPopup.FecharJa:
                Fechar();
                break;

            case FimDoPopup.FecharDepoisDaMensagem:
                Botoes.Visibility = Visibility.Collapsed;
                MostrarMensagem(desfecho.Mensagem, desfecho.Aceita ? "Sucesso" : "Erro");
                _fechamento.Start();
                break;

            default:
                Botoes.IsEnabled = _sessao.Estado == EstadoDaConexao.Conectado;
                MostrarMensagem(desfecho.Mensagem, "Erro");
                break;
        }
    }

    private async void Responder(object sender, RoutedEventArgs e)
    {
        var acao = Enum.Parse<AcaoDoAlerta>((string)((Button)sender).Tag);
        IniciarEnvio();
        AplicarDesfecho(await _sessao.ExecutarAsync(Alerta.Numero, acao, () => MostrarMensagem(DesfechoDaAcao.Conferindo, "Texto")));
    }

    /// <param name="cor">Um dos pincéis do App.xaml: "Erro", "Sucesso" ou "Texto".</param>
    private void MostrarMensagem(string? texto, string cor)
    {
        Mensagem.Text = texto ?? "";
        Mensagem.Foreground = (Brush)FindResource(cor);
        Mensagem.Visibility = texto is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void AbrirNoNavegador(object sender, MouseButtonEventArgs e) =>
        Navegador.Abrir(await _sessao.EnderecoComEntradaAsync(_configuracao.EnderecoDaDemanda(Alerta.Numero)));
}
