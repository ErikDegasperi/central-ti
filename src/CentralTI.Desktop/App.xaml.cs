using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using CentralTI.Desktop.Atendimento;
using CentralTI.Desktop.Servidor;
using CentralTI.Desktop.Telas;
using CentralTI.Desktop.Windows;

namespace CentralTI.Desktop;

/// <summary>
/// Monta o app: instância única (RN-29), configuração, sessão, pop-ups, janela e bandeja. Começa pela janela de
/// login: sem sessão, os alertas não chegam. Fechar a janela deixa o app na bandeja; "Sair" encerra (RN-28).
/// </summary>
public partial class App : Application
{
    private InstanciaUnica? _instancia;
    private SessaoDeAtendimento? _sessao;
    private JanelaPrincipal? _janela;
    private Bandeja? _bandeja;
    private Som? _som;
    private DispatcherTimer? _relogioDaTela;
    private JanelaDeResumo? _resumo;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        RegistroDeErros.Instalar(this);

        _instancia = InstanciaUnica.Tentar(InstanciaUnica.NomeDoUsuarioAtual());
        if (_instancia is null)
        {
            Shutdown(); // a instância que já existe foi avisada e aparece
            return;
        }

        ConfiguracaoDoApp configuracao;
        try
        {
            configuracao = ConfiguracaoDoApp.Ler(AppContext.BaseDirectory);
        }
        catch (ConfiguracaoInvalidaException erro)
        {
            MessageBox.Show(erro.Message, "Central TI", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        var preferencias = Preferencias.DoUsuarioAtual();
        var inicioComWindows = InicioComWindows.DoUsuarioAtual(preferencias, Environment.ProcessPath!);
        inicioComWindows.Aplicar();

        var transporte = new Transporte(configuracao.Servidor);
        var api = new ClienteDaCentral(transporte.CriarHttpClient());
        _sessao = new SessaoDeAtendimento(
            api,
            cliente => new ConexaoEmTempoReal(configuracao.Servidor, transporte.ConfigurarTempoReal, cancelamento => cliente.SessaoValidaAsync(cancelamento)),
            acao => Dispatcher.InvokeAsync(acao),
            TimeProvider.System);

        _som = new Som();
        _ = new GerenciadorDePopups(_sessao, configuracao, _som);
        _janela = new JanelaPrincipal(_sessao, configuracao, preferencias);
        _bandeja = new Bandeja(
            abrir: _janela.Mostrar,
            alternarSilencio: AlternarSilencio,
            alternarInicioComWindows: () =>
            {
                inicioComWindows.Alternar();
                _bandeja!.MostrarInicioComWindows(inicioComWindows.Ligado);
            },
            sair: () => _ = SairAsync());
        _bandeja.MostrarInicioComWindows(inicioComWindows.Ligado);

        _sessao.EstadoMudou += _ => AtualizarBandeja();

        // Um único resumo a cada (re)conexão (RN-45): o novo substitui o anterior.
        _sessao.MostrarResumo += resumo =>
        {
            if (_resumo is null || _resumo.Fechada)
            {
                _resumo = new JanelaDeResumo(configuracao, _sessao!);
            }

            _resumo.Mostrar(resumo);
            _janela.MostrarResumo(resumo);
        };
        _sessao.SessaoEncerrada += _ =>
        {
            if (_resumo is { Fechada: false })
            {
                _resumo.Close();
            }
        };

        // REC-06: ao voltar da suspensão, a conexão antiga pode estar morta sem o app saber.
        SystemEvents.PowerModeChanged += AoMudarAEnergia;
        _sessao.SessaoEncerrada += _ => AtualizarBandeja();
        _instancia.AoPedirParaMostrar(() => Dispatcher.InvokeAsync(_janela.Mostrar));

        // O silêncio acaba sozinho depois de 1 hora (RN-34): a bandeja e a janela acompanham.
        _relogioDaTela = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _relogioDaTela.Tick += (_, _) => AtualizarSilencio();
        _relogioDaTela.Start();

        _janela.Mostrar();
    }

    /// <summary>Chega numa thread do sistema.</summary>
    private void AoMudarAEnergia(object? remetente, PowerModeChangedEventArgs evento)
    {
        if (evento.Mode == PowerModes.Resume)
        {
            Dispatcher.InvokeAsync(() => _sessao?.AoRetomarDaSuspensao());
        }
    }

    private void AlternarSilencio()
    {
        if (_sessao!.Silencio.Ativo)
        {
            _sessao.Silencio.Desligar();
        }
        else
        {
            _sessao.Silencio.SilenciarPor1Hora();
        }

        AtualizarSilencio();
    }

    private void AtualizarSilencio()
    {
        _bandeja!.MostrarSilencio(_sessao!.Silencio.Ate);
        _janela!.AtualizarSom();
    }

    private void AtualizarBandeja() =>
        _bandeja!.MostrarSituacao(_sessao!.Usuario is null
            ? SituacaoDoIcone.SemSessao
            : _sessao.Estado == EstadoDaConexao.Conectado ? SituacaoDoIcone.Conectado : SituacaoDoIcone.SemConexao);

    private async Task SairAsync()
    {
        _relogioDaTela?.Stop();
        SystemEvents.PowerModeChanged -= AoMudarAEnergia;
        _janela!.Encerrando = true;
        _janela.Close();
        _bandeja!.Dispose();
        await _sessao!.DisposeAsync();
        _som?.Dispose();
        _instancia?.Dispose();
        Shutdown();
    }
}
