using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace CentralTI.Desktop.Windows;

/// <summary>
/// O ícone na bandeja (RN-27) e o seu menu: abrir a janela, "Silenciar por 1 hora" (RN-34), "Iniciar com o Windows"
/// (RN-30) e "Sair", que encerra o app (RN-28). O ícone mostra se o app está conectado (RN-37).
/// </summary>
public sealed class Bandeja : IDisposable
{
    private readonly NotifyIcon _icone;
    private readonly Dictionary<SituacaoDoIcone, Icon> _icones =
        Enum.GetValues<SituacaoDoIcone>().ToDictionary(situacao => situacao, Icones.Criar);
    private readonly ToolStripMenuItem _silenciar;
    private readonly ToolStripMenuItem _iniciarComWindows;

    public Bandeja(Action abrir, Action alternarSilencio, Action alternarInicioComWindows, Action sair)
    {
        _silenciar = new ToolStripMenuItem("Silenciar por 1 hora", image: null, (_, _) => alternarSilencio());
        _iniciarComWindows = new ToolStripMenuItem("Iniciar com o Windows", image: null, (_, _) => alternarInicioComWindows());
        var abrirItem = new ToolStripMenuItem("Abrir o Central TI", image: null, (_, _) => abrir());
        abrirItem.Font = new Font(abrirItem.Font, System.Drawing.FontStyle.Bold);

        var menu = new ContextMenuStrip();
        menu.Items.AddRange([abrirItem, _silenciar, _iniciarComWindows, new ToolStripSeparator(),
            new ToolStripMenuItem("Sair", image: null, (_, _) => sair())]);

        _icone = new NotifyIcon { ContextMenuStrip = menu, Icon = _icones[SituacaoDoIcone.SemSessao], Text = "Central TI", Visible = true };
        _icone.MouseClick += (_, evento) =>
        {
            if (evento.Button == MouseButtons.Left)
            {
                abrir();
            }
        };
    }

    public void MostrarSituacao(SituacaoDoIcone situacao)
    {
        _icone.Icon = _icones[situacao];
        _icone.Text = situacao switch
        {
            SituacaoDoIcone.Conectado => "Central TI: conectado",
            SituacaoDoIcone.SemConexao => "Central TI: sem conexão (tentando reconectar)",
            _ => "Central TI: entre para receber os alertas",
        };
    }

    /// <summary>Marcado enquanto o som está cortado, com o horário em que ele volta; clicar de novo religa o som.</summary>
    public void MostrarSilencio(DateTimeOffset? ate)
    {
        _silenciar.Checked = ate is not null;
        _silenciar.Text = ate is { } fim
            ? string.Create(CultureInfo.GetCultureInfo("pt-BR"), $"Som silenciado até {fim.ToLocalTime():HH:mm} (clique para religar)")
            : "Silenciar por 1 hora";
    }

    public void MostrarInicioComWindows(bool ligado) => _iniciarComWindows.Checked = ligado;

    public void Dispose()
    {
        _icone.Visible = false;
        _icone.ContextMenuStrip?.Dispose();
        _icone.Dispose();
        foreach (var icone in _icones.Values)
        {
            icone.Dispose();
        }
    }
}
