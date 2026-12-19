using System.Windows;
using CentralTI.Contracts.TempoReal;
using CentralTI.Desktop.Alertas;
using CentralTI.Desktop.Atendimento;
using CentralTI.Desktop.Servidor;
using CentralTI.Desktop.Windows;

namespace CentralTI.Desktop.Telas;

/// <summary>
/// Os pop-ups abertos, um por demanda (RN-24), numa fileira no canto da tela (<see cref="PosicoesDosPopups"/>): os que
/// não cabem esperam a vez, na ordem de chegada. Acima da fileira, com dois ou mais alertas, a barra com "Não pegar
/// todos" (ajuste de 26/10/2026). Toca o som quando a sessão manda (RN-33, RN-34). Quando a sessão acaba, todos fecham.
/// </summary>
public sealed class GerenciadorDePopups
{
    private static readonly Size Tamanho = new(380, 320);
    private static readonly Size TamanhoDaBarra = new(380, 48);

    private readonly SessaoDeAtendimento _sessao;
    private readonly ConfiguracaoDoApp _configuracao;
    private readonly Som _som;

    /// <summary>Os alertas abertos, na ordem de chegada: os primeiros que cabem têm pop-up; os outros esperam a vez.</summary>
    private readonly List<AlertaDto> _abertos = [];
    private readonly Dictionary<int, PopupDeAlerta> _popups = [];
    private readonly BarraDosAlertas _barra = new();
    private bool _respondendoTodos;

    public GerenciadorDePopups(SessaoDeAtendimento sessao, ConfiguracaoDoApp configuracao, Som som)
    {
        _sessao = sessao;
        _configuracao = configuracao;
        _som = som;
        _barra.NaoPegarTodos += () => _ = NaoPegarTodosAsync();
        sessao.MostrarAlerta += Mostrar;
        sessao.FecharAlerta += Fechar;
        sessao.EstadoMudou += estado =>
        {
            foreach (var popup in _popups.Values)
            {
                popup.MostrarConexao(estado == EstadoDaConexao.Conectado);
            }

            Atualizar();
        };
        sessao.SessaoEncerrada += _ =>
        {
            _abertos.Clear();
            foreach (var popup in _popups.Values.ToList())
            {
                popup.Fechar();
            }

            Atualizar();
        };
    }

    private void Mostrar(ApresentacaoDoAlerta apresentacao)
    {
        var alerta = apresentacao.Alerta;
        var indice = _abertos.FindIndex(a => a.Numero == alerta.Numero);
        if (indice < 0)
        {
            _abertos.Add(alerta);
        }
        else
        {
            _abertos[indice] = alerta; // a repetição: o mais recente desta demanda
            if (_popups.TryGetValue(alerta.Numero, out var popup))
            {
                popup.Mostrar(alerta);
                popup.TrazerParaFrente();
            }
        }

        Atualizar();
        if (apresentacao.TocarSom)
        {
            _som.Tocar();
        }
    }

    private void Fechar(int numero)
    {
        if (_popups.TryGetValue(numero, out var popup))
        {
            popup.PedirFechamento(); // o resto (a vez do próximo) acontece quando ele fecha
        }
        else if (_abertos.RemoveAll(a => a.Numero == numero) > 0)
        {
            Atualizar(); // estava esperando a vez
        }
    }

    /// <summary>Abre os pop-ups que agora cabem, arruma a fileira e a barra.</summary>
    private void Atualizar()
    {
        var area = SystemParameters.WorkArea;
        var visiveis = _abertos.Take(PosicoesDosPopups.Cabem(area, Tamanho, TamanhoDaBarra.Height)).ToList();
        var posicoes = PosicoesDosPopups.Calcular(area, Tamanho, visiveis.Count);
        for (var i = 0; i < visiveis.Count; i++)
        {
            var novo = !_popups.TryGetValue(visiveis[i].Numero, out var popup);
            popup ??= Abrir(visiveis[i]);
            popup.Left = posicoes[i].X;
            popup.Top = posicoes[i].Y;
            if (novo)
            {
                popup.Show();
            }
        }

        if (_abertos.Count >= 2)
        {
            _barra.Mostrar(_abertos.Count, _abertos.Count - visiveis.Count,
                PosicoesDosPopups.Barra(area, Tamanho, TamanhoDaBarra, visiveis.Count),
                botaoAtivo: !_respondendoTodos && _sessao.Estado == EstadoDaConexao.Conectado);
        }
        else
        {
            _barra.Hide();
        }
    }

    private PopupDeAlerta Abrir(AlertaDto alerta)
    {
        var popup = new PopupDeAlerta(alerta, _sessao, _configuracao);
        var numero = alerta.Numero;
        popup.Closed += (_, _) =>
        {
            _popups.Remove(numero);
            _abertos.RemoveAll(a => a.Numero == numero);
            _sessao.AlertaFechado(numero);
            Atualizar();
        };
        _popups[numero] = popup;
        if (_respondendoTodos)
        {
            popup.IniciarEnvio(); // entrou na fileira enquanto o "Não pegar todos" já cuida dele
        }

        return popup;
    }

    /// <summary>"Não pegar todos": o núcleo responde a cada um; cada pop-up mostra o seu desfecho.</summary>
    private async Task NaoPegarTodosAsync()
    {
        if (_respondendoTodos)
        {
            return;
        }

        _respondendoTodos = true;
        foreach (var popup in _popups.Values)
        {
            popup.IniciarEnvio();
        }

        Atualizar();
        try
        {
            foreach (var (numero, desfecho) in await _sessao.NaoPegarTodosAsync())
            {
                if (_popups.TryGetValue(numero, out var popup))
                {
                    popup.AplicarDesfecho(desfecho);
                }
                else if (desfecho.Fim != FimDoPopup.ManterAberto)
                {
                    Fechar(numero);
                }
            }
        }
        finally
        {
            _respondendoTodos = false;
            Atualizar();
        }
    }
}
