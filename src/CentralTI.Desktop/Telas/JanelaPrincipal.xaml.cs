using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CentralTI.Desktop.Alertas;
using CentralTI.Desktop.Atendimento;
using CentralTI.Desktop.Servidor;
using CentralTI.Desktop.Windows;

namespace CentralTI.Desktop.Telas;

/// <summary>
/// A janela do app: o login e, depois dele, a situação (conexão e som). Fechar a janela só a esconde: o app continua
/// na bandeja e os alertas continuam chegando (RN-28, CA-22). Com "Lembrar a senha" (ajuste de 26/10/2026), entra
/// sozinho ao abrir e quando a sessão acaba; sem resposta do servidor (ex.: o PC acabou de ligar), tenta de novo a
/// cada 15 segundos. A senha que deixou de valer é esquecida; "Sair da conta" também a esquece.
/// </summary>
public partial class JanelaPrincipal : Window
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private readonly SessaoDeAtendimento _sessao;
    private readonly ConfiguracaoDoApp _configuracao;
    private readonly Preferencias _preferencias;
    private readonly SenhaLembrada _senhaLembrada;
    private readonly DispatcherTimer _novaTentativa = new() { Interval = TimeSpan.FromSeconds(15) };

    public JanelaPrincipal(SessaoDeAtendimento sessao, ConfiguracaoDoApp configuracao, Preferencias preferencias)
    {
        InitializeComponent();
        _sessao = sessao;
        _configuracao = configuracao;
        _preferencias = preferencias;
        _senhaLembrada = new SenhaLembrada(preferencias);
        _novaTentativa.Tick += (_, _) => EntrarComASenhaLembrada();
        Icon = Icones.ParaJanela();
        TextoServidor.Text = $"Servidor: {configuracao.Servidor.Authority}";
        CampoLogin.Text = preferencias.UltimoLogin ?? "";
        sessao.EstadoMudou += _ => AtualizarConexao();
        sessao.SessaoEncerrada += AoEncerrarSessao;
        Loaded += (_, _) =>
        {
            FocarCampo();
            EntrarComASenhaLembrada();
        };
    }

    /// <summary>Verdadeiro quando o app está saindo: a janela fecha de verdade.</summary>
    public bool Encerrando { get; set; }

    public void Mostrar()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        FocarCampo();
    }

    /// <summary>O último resumo da conexão (RN-45).</summary>
    public void MostrarResumo(ResumoDaConexao resumo) =>
        TextoResumo.Text = $"{resumo.Horario(TimeZoneInfo.Local)}: {resumo.Texto}.";

    public void AtualizarSom() =>
        TextoSom.Text = _sessao.Silencio.Ate is { } ate
            ? string.Create(PtBr, $"Som silenciado até {ate.ToLocalTime():HH:mm}. Os pop-ups continuam aparecendo.")
            : "Som ligado.";

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!Encerrando)
        {
            e.Cancel = true;
            Hide();
        }

        base.OnClosing(e);
    }

    private void Entrar(object sender, RoutedEventArgs e) => _ = EntrarAsync(automatica: false);

    /// <summary>Com a senha lembrada, preenche os campos e entra sozinho.</summary>
    private void EntrarComASenhaLembrada()
    {
        _novaTentativa.Stop();
        if (_sessao.Usuario is not null || !BotaoEntrar.IsEnabled || _senhaLembrada.Ler() is not { } guardada)
        {
            return;
        }

        CampoLogin.Text = guardada.Login;
        CampoSenha.Password = guardada.Senha;
        CaixaLembrarSenha.IsChecked = true;
        _ = EntrarAsync(automatica: true);
    }

    private async Task EntrarAsync(bool automatica)
    {
        _novaTentativa.Stop();
        var login = CampoLogin.Text.Trim();
        var senha = CampoSenha.Password;
        var lembrar = CaixaLembrarSenha.IsChecked == true;
        BotaoEntrar.IsEnabled = false;
        BotaoEntrar.Content = "Entrando…";
        MostrarMensagem(null);
        try
        {
            var resultado = await _sessao.EntrarAsync(login, senha);
            CampoSenha.Clear();
            switch (resultado)
            {
                case ResultadoDaEntrada.Entrou entrou:
                    _preferencias.UltimoLogin = login;
                    if (lembrar)
                    {
                        _senhaLembrada.Guardar(login, senha);
                    }
                    else
                    {
                        _senhaLembrada.Esquecer();
                    }

                    Saudacao.Text = $"Olá, {entrou.Sessao.Nome}";
                    PainelEntrada.Visibility = Visibility.Collapsed;
                    PainelConectado.Visibility = Visibility.Visible;
                    AtualizarConexao();
                    AtualizarSom();
                    break;

                case ResultadoDaEntrada.Recusada { SemResposta: true } semResposta when automatica:
                    MostrarMensagem($"{semResposta.Mensagem} Tentando de novo a cada 15 segundos…");
                    _novaTentativa.Start();
                    break;

                case ResultadoDaEntrada.Recusada recusada when automatica:
                    // A senha guardada deixou de valer (trocada, usuário desativado...): esquecida.
                    _senhaLembrada.Esquecer();
                    CaixaLembrarSenha.IsChecked = false;
                    MostrarMensagem($"{recusada.Mensagem} A senha guardada foi esquecida: entre de novo.");
                    FocarCampo();
                    break;

                case ResultadoDaEntrada.Recusada recusada:
                    MostrarMensagem(recusada.Mensagem);
                    FocarCampo();
                    break;
            }
        }
        finally
        {
            BotaoEntrar.IsEnabled = true;
            BotaoEntrar.Content = "Entrar";
        }
    }

    /// <summary>
    /// Volta ao login. Se a sessão acabou sozinha (com motivo), a janela reaparece sem tirar o foco do que o técnico
    /// está fazendo: sem login, os alertas não chegam.
    /// </summary>
    private void AoEncerrarSessao(string? motivo)
    {
        PainelConectado.Visibility = Visibility.Collapsed;
        PainelEntrada.Visibility = Visibility.Visible;
        MostrarMensagem(motivo);
        if (motivo is not null && !IsVisible)
        {
            ShowActivated = false;
            Show();
            ShowActivated = true;
        }

        if (motivo is not null)
        {
            EntrarComASenhaLembrada(); // a sessão acabou sozinha: com a senha lembrada, volta sem o técnico digitar
        }
    }

    private async void SairDaConta(object sender, RoutedEventArgs e)
    {
        _senhaLembrada.Esquecer(); // quem sai da conta não quer entrar sozinho da próxima vez
        CaixaLembrarSenha.IsChecked = false;
        await _sessao.SairDaContaAsync();
        FocarCampo();
    }

    private async void AbrirPainel(object sender, RoutedEventArgs e) =>
        Navegador.Abrir(await _sessao.EnderecoComEntradaAsync(_configuracao.Servidor));

    private void AtualizarConexao()
    {
        var (cor, texto) = _sessao.Estado switch
        {
            EstadoDaConexao.Conectado => ("Sucesso", "Conectado: os alertas chegam a este computador."),
            EstadoDaConexao.Conectando => ("TextoSuave", "Conectando…"),
            EstadoDaConexao.Reconectando => ("Erro", "Sem conexão com o servidor. Tentando reconectar…"),
            _ => ("TextoSuave", "Desconectado."),
        };
        IndicadorDeConexao.Fill = (Brush)FindResource(cor);
        TextoConexao.Text = texto;
    }

    private void MostrarMensagem(string? mensagem)
    {
        MensagemEntrada.Text = mensagem ?? "";
        MensagemEntrada.Visibility = mensagem is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void FocarCampo()
    {
        if (PainelEntrada.Visibility == Visibility.Visible)
        {
            if (CampoLogin.Text.Length == 0)
            {
                CampoLogin.Focus();
            }
            else
            {
                CampoSenha.Focus();
            }
        }
    }
}
