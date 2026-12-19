using CentralTI.Contracts.TempoReal;

namespace CentralTI.Desktop.Alertas;

public enum DecisaoDoAlerta
{
    /// <summary>Já apresentado, ou mais antigo que a última mudança da demanda: nada aparece e nada toca.</summary>
    Ignorar,

    /// <summary>Pop-up novo, com som.</summary>
    Abrir,

    /// <summary>O pop-up da demanda já está aberto: vem para a frente e o som toca de novo (RN-24).</summary>
    TrazerParaFrente,
}

/// <summary>
/// As regras do app para as mensagens de tempo real (as do <see cref="AlertaDto"/>), sem interface:
/// <list type="bullet">
/// <item>cada <see cref="AlertaDto.Id"/> é apresentado uma vez só (RN-47, CA-30);</item>
/// <item>um pop-up por demanda (RN-24);</item>
/// <item>todas as origens aparecem, inclusive a repetição e o fim do "Lembrar em 1 hora" (RN-33); o painel web só mostra
/// a criação e a devolução;</item>
/// <item>o alerta com versão menor que a da última mudança da demanda é descartado: cruzou com o aceite ou o
/// cancelamento (CONC-09);</item>
/// <item>a demanda que sai de "Aguardando" fecha o pop-up (RN-23), e a resposta dada em outro PC também (RN-50);</item>
/// <item>na (re)conexão, fecham os pop-ups das demandas que saíram da fila enquanto o app não ouvia (RN-46);</item>
/// <item>quem assume fica ocupado: todos os pop-ups fecham (ajuste de 26/10/2026).</item>
/// </list>
/// Usada numa thread só (a da interface).
/// </summary>
public sealed class CentralDeAlertas
{
    public const string Aguardando = "AguardandoAtendimento";

    private readonly HashSet<Guid> _vistos = [];
    private readonly Dictionary<int, int> _versoes = [];

    /// <summary>Os pop-ups abertos e a ordem de chegada do último alerta de cada um.</summary>
    private readonly Dictionary<int, long> _abertos = [];
    private long _recebidos;

    /// <summary>As demandas com pop-up aberto.</summary>
    public IReadOnlyCollection<int> Abertos => _abertos.Keys;

    public DecisaoDoAlerta Receber(AlertaDto alerta)
    {
        if (!_vistos.Add(alerta.Id))
        {
            return DecisaoDoAlerta.Ignorar;
        }

        if (_versoes.TryGetValue(alerta.Numero, out var versao) && alerta.Versao < versao)
        {
            return DecisaoDoAlerta.Ignorar;
        }

        var jaAberto = _abertos.ContainsKey(alerta.Numero);
        _abertos[alerta.Numero] = ++_recebidos;
        return jaAberto ? DecisaoDoAlerta.TrazerParaFrente : DecisaoDoAlerta.Abrir;
    }

    /// <summary>Marca o início de uma consulta da fila; passe o valor para <see cref="FecharForaDaFila"/>.</summary>
    public long MarcarConsulta() => _recebidos;

    /// <summary>
    /// RN-46: fecha os pop-ups cujas demandas não estão em <paramref name="aguardando"/> (a fila consultada na
    /// reconexão) e devolve os números. Só os que já estavam abertos quando a consulta começou: um alerta que chegou
    /// depois é mais novo que a fila consultada (ex.: demanda criada ou devolvida nesse meio-tempo) e fica.
    /// </summary>
    public IReadOnlyList<int> FecharForaDaFila(long marca, IReadOnlySet<int> aguardando)
    {
        var fora = _abertos.Where(a => a.Value <= marca && !aguardando.Contains(a.Key)).Select(a => a.Key).ToList();
        fora.ForEach(numero => _abertos.Remove(numero));
        return fora;
    }

    /// <summary>Guarda a versão mais nova da demanda; devolve verdadeiro se o pop-up dela deve fechar.</summary>
    public bool DemandaAlterada(DemandaAlteradaDto alterada)
    {
        _versoes[alterada.Numero] = Math.Max(alterada.Versao, _versoes.GetValueOrDefault(alterada.Numero));
        return alterada.Status != Aguardando && _abertos.Remove(alterada.Numero);
    }

    /// <summary>O usuário respondeu a este alerta (neste ou noutro PC); devolve verdadeiro se o pop-up dela deve fechar.</summary>
    public bool AlertaRespondido(int numero) => _abertos.Remove(numero);

    /// <summary>O atendente ficou ocupado (assumiu uma demanda): todos os pop-ups fecham; devolve os números.</summary>
    public IReadOnlyList<int> FecharTodos()
    {
        var todos = _abertos.Keys.ToList();
        _abertos.Clear();
        return todos;
    }

    /// <summary>O pop-up se fechou (depois de uma ação, ou porque a sessão acabou).</summary>
    public void Fechado(int numero) => _abertos.Remove(numero);
}
