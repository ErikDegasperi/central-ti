using System.Net;
using CentralTI.Contracts.Autenticacao;
using CentralTI.Contracts.Demandas;
using CentralTI.Contracts.TempoReal;
using CentralTI.Desktop.Alertas;
using CentralTI.Desktop.Servidor;

namespace CentralTI.Desktop.Atendimento;

public abstract record ResultadoDaEntrada
{
    public sealed record Entrou(SessaoDto Sessao) : ResultadoDaEntrada;

    /// <param name="SemResposta">
    /// A senha não foi recusada, e vale tentar de novo: o servidor não respondeu, ou pediu para esperar (muitas tentativas
    /// com senha errada deste PC, 429). A senha lembrada não deve ser esquecida.
    /// </param>
    public sealed record Recusada(string Mensagem, bool SemResposta = false) : ResultadoDaEntrada;
}

/// <summary>Um alerta para a tela apresentar: pop-up novo, ou o que já está aberto vindo para a frente (RN-24).</summary>
public sealed record ApresentacaoDoAlerta(AlertaDto Alerta, bool JaAberto, bool TocarSom);

/// <summary>
/// O núcleo do app, sem interface: o login do atendente, a conexão em tempo real, as regras dos alertas
/// (<see cref="CentralDeAlertas"/>), o silêncio e as ações dos pop-ups. O servidor é a fonte da verdade (RN-44): o
/// app só mostra o que ele avisa e o que ele responde.
/// <para>
/// Os eventos são disparados pelo <c>despachar</c> (no app, a thread da interface), um de cada vez; os métodos
/// também são chamados dela.
/// </para>
/// </summary>
public sealed class SessaoDeAtendimento : IAsyncDisposable
{
    public const string SomenteAtendentes =
        "Este aplicativo é para quem atende demandas. A recepção e o administrador que não atende usam o painel web.";

    public const string SemConexao = "Sem conexão";

    /// <summary>
    /// De quanto em quanto tempo o app confere a sessão enquanto está aberto. A conexão em tempo real não renova o
    /// prazo da sessão (12 h sem uso); a conferência renova, e descobre uma sessão encerrada antes do próximo clique.
    /// </summary>
    public static readonly TimeSpan IntervaloDaConferencia = TimeSpan.FromMinutes(30);

    /// <summary>Entre as tentativas de conferir uma ação sem resposta, enquanto o servidor não responde (RN-48).</summary>
    public static readonly TimeSpan EsperaDaConferenciaDaAcao = TimeSpan.FromSeconds(3);

    private readonly ClienteDaCentral _api;
    private readonly Func<ClienteDaCentral, ConexaoEmTempoReal> _criarConexao;
    private readonly Action<Action> _despachar;
    private readonly TimeProvider _relogio;
    private readonly CentralDeAlertas _alertas = new();
    private volatile ConexaoEmTempoReal? _conexao;
    private ITimer? _conferencia;
    private bool _jaConectou;

    /// <summary>Quantas sincronizações começaram: o resultado de uma que já foi superada por outra é descartado.</summary>
    private int _sincronizacoes;
    private volatile TaskCompletionSource _conectada = NovaEspera();

    public SessaoDeAtendimento(
        ClienteDaCentral api, Func<ClienteDaCentral, ConexaoEmTempoReal> criarConexao, Action<Action> despachar, TimeProvider relogio)
    {
        _api = api;
        _criarConexao = criarConexao;
        _despachar = despachar;
        _relogio = relogio;
        Silencio = new Silencio(relogio);
    }

    public event Action<ApresentacaoDoAlerta>? MostrarAlerta;

    /// <summary>
    /// A demanda saiu da fila, o técnico respondeu em outro PC (RN-23, RN-50), ou ele assumiu uma demanda e ficou
    /// ocupado (todos fecham): o pop-up dela fecha.
    /// </summary>
    public event Action<int>? FecharAlerta;

    public event Action<EstadoDaConexao>? EstadoMudou;

    /// <summary>Um único resumo a cada (re)conexão, inclusive a primeira depois do login (RN-45).</summary>
    public event Action<ResumoDaConexao>? MostrarResumo;

    /// <summary>A sessão acabou (com o motivo) ou o técnico saiu da conta (motivo nulo): todos os pop-ups fecham.</summary>
    public event Action<string?>? SessaoEncerrada;

    public Silencio Silencio { get; }

    /// <summary>Quem está na sessão; nulo antes do login.</summary>
    public SessaoDto? Usuario { get; private set; }

    public EstadoDaConexao Estado { get; private set; } = EstadoDaConexao.Parada;

    /// <summary>Para os testes de integração esperarem o servidor registrar a conexão.</summary>
    internal ConexaoEmTempoReal? Conexao => _conexao;

    /// <summary>Entra e abre a conexão. Só atendentes usam o app: os outros perfis entram e saem em seguida (RN-04).</summary>
    public async Task<ResultadoDaEntrada> EntrarAsync(string login, string senha)
    {
        SessaoDto sessao;
        try
        {
            sessao = await _api.EntrarAsync(login, senha);
        }
        catch (ErroDaApi erro) when (erro.Status == (int)HttpStatusCode.TooManyRequests)
        {
            return new ResultadoDaEntrada.Recusada(erro.Message, SemResposta: true);
        }
        catch (ErroDaApi erro)
        {
            return new ResultadoDaEntrada.Recusada(erro.Erros.Count > 0
                ? string.Join(" ", erro.Erros.Values.SelectMany(mensagens => mensagens))
                : erro.Message);
        }
        catch (ErroDeRede erro)
        {
            return new ResultadoDaEntrada.Recusada(
                erro.CertificadoRecusado ? ErroDeRede.CertificadoNaoConfiavel : "Sem resposta do servidor. Confira a rede e tente de novo.",
                SemResposta: true);
        }

        if (!sessao.Permissoes.Atender)
        {
            await SairDaApiAsync();
            return new ResultadoDaEntrada.Recusada(SomenteAtendentes);
        }

        Usuario = sessao;
        Conectar();
        return new ResultadoDaEntrada.Entrou(sessao);
    }

    /// <summary>
    /// Envia a ação do pop-up, com uma chave de idempotência nova (RN-14), e diz o que fazer com a resposta. Sem
    /// conexão, nada é enviado (RN-36). Se a resposta não chegar, avisa <paramref name="aoFicarSemResposta"/> e
    /// <b>não reenvia</b>: quando houver conexão, confere pela chave se a ação foi registrada e devolve o resultado
    /// real (RN-48, CA-29).
    /// </summary>
    public async Task<DesfechoDaAcao> ExecutarAsync(int numero, AcaoDoAlerta acao, Action? aoFicarSemResposta = null)
    {
        if (Estado != EstadoDaConexao.Conectado)
        {
            return new DesfechoDaAcao(SemConexao, FimDoPopup.ManterAberto);
        }

        var chave = Guid.NewGuid().ToString();
        try
        {
            await _api.ExecutarAsync(numero, acao, chave);
            return DesfechoDaAcao.Sucesso(acao, numero);
        }
        catch (ErroDaApi erro)
        {
            return await RecusadaAsync(erro);
        }
        catch (ErroDeRede)
        {
            aoFicarSemResposta?.Invoke();
            return await ConferirAsync(numero, acao, chave);
        }
    }

    /// <summary>
    /// "Não pegar todos" (ajuste de 26/10/2026): responde Não pegar a cada pop-up aberto (inclusive os que esperam
    /// espaço na tela), um de cada vez, cada um com a sua chave. Devolve o desfecho de cada um, para a tela aplicar.
    /// </summary>
    public async Task<IReadOnlyList<(int Numero, DesfechoDaAcao Desfecho)>> NaoPegarTodosAsync()
    {
        var desfechos = new List<(int, DesfechoDaAcao)>();
        foreach (var numero in _alertas.Abertos.ToList())
        {
            desfechos.Add((numero, await ExecutarAsync(numero, AcaoDoAlerta.NaoPegar)));
        }

        return desfechos;
    }

    /// <summary>O PC voltou da suspensão (REC-06): a conexão é refeita, e com ela vem o resumo.</summary>
    public void AoRetomarDaSuspensao() => _conexao?.ForcarReconexao();

    /// <summary>
    /// RN-48: a ação ficou sem resposta. Espera haver conexão e pergunta ao servidor se a ação com esta chave foi
    /// registrada; se não foi, o desfecho depende de como a demanda está agora. Tenta de novo enquanto o servidor
    /// não responder, e para se a sessão acabar.
    /// </summary>
    private async Task<DesfechoDaAcao> ConferirAsync(int numero, AcaoDoAlerta acao, string chave)
    {
        while (true)
        {
            await EsperarConexaoAsync();
            if (Usuario is null)
            {
                return new DesfechoDaAcao(DesfechoDaAcao.SessaoTerminou, FimDoPopup.FecharJa);
            }

            try
            {
                return await _api.ConsultarAcaoAsync(numero, chave) is not null
                    ? DesfechoDaAcao.Sucesso(acao, numero)
                    : DesfechoDaAcao.NaoRegistradaComADemanda(await _api.ObterDemandaAsync(numero));
            }
            catch (ErroDaApi erro)
            {
                return await RecusadaAsync(erro);
            }
            catch (ErroDeRede)
            {
                await Task.Delay(EsperaDaConferenciaDaAcao, _relogio);
            }
        }
    }

    private async Task<DesfechoDaAcao> RecusadaAsync(ErroDaApi erro)
    {
        if (erro.Status == (int)HttpStatusCode.Unauthorized)
        {
            await EncerrarAsync(DesfechoDaAcao.SessaoTerminou);
        }

        return DesfechoDaAcao.Recusa(erro);
    }

    /// <summary>Completa quando a conexão está aberta, ou quando a sessão acaba.</summary>
    private Task EsperarConexaoAsync() =>
        Estado == EstadoDaConexao.Conectado || Usuario is null ? Task.CompletedTask : _conectada.Task;

    /// <summary>O pop-up da demanda se fechou na tela.</summary>
    public void AlertaFechado(int numero) => _alertas.Fechado(numero);

    /// <summary>Sai da conta: fecha a conexão e encerra a sessão no servidor.</summary>
    /// <summary>
    /// O endereço para abrir <paramref name="destino"/> (o painel ou uma demanda) no navegador já com o login do app
    /// (ajuste de 27/10/2026): um link de uso único. Sem sessão ou sem resposta, o próprio destino (o painel pede o login).
    /// </summary>
    public async Task<Uri> EnderecoComEntradaAsync(Uri destino)
    {
        try
        {
            return await _api.CriarLinkDeEntradaAsync(destino.PathAndQuery);
        }
        catch (Exception erro) when (erro is ErroDaApi or ErroDeRede)
        {
            return destino;
        }
    }

    public async Task SairDaContaAsync()
    {
        await EncerrarAsync(motivo: null);
        await SairDaApiAsync();
    }

    public ValueTask DisposeAsync() => new(EncerrarAsync(motivo: null, avisar: false));

    private void Conectar()
    {
        var conexao = _criarConexao(_api);
        conexao.AlertaRecebido += alerta => Despachar(conexao, () => ReceberAlerta(alerta));
        conexao.DemandaAlterada += alterada => Despachar(conexao, () =>
        {
            if (_alertas.DemandaAlterada(alterada))
            {
                FecharAlerta?.Invoke(alterada.Numero);
            }
        });
        conexao.AlertaRespondido += respondido => Despachar(conexao, () =>
        {
            if (_alertas.AlertaRespondido(respondido.Numero))
            {
                FecharAlerta?.Invoke(respondido.Numero);
            }
        });
        conexao.AtendenteOcupado += _ => Despachar(conexao, FecharTodos);
        conexao.EstadoMudou += estado => Despachar(conexao, () =>
        {
            MudarEstado(estado);
            if (estado == EstadoDaConexao.Conectado)
            {
                _ = SincronizarAsync(conexao, _alertas.MarcarConsulta(), reconexao: _jaConectou, vez: ++_sincronizacoes);
                _jaConectou = true;
            }
        });
        conexao.SessaoEncerrada += () => Despachar(conexao, () => _ = EncerrarAsync(DesfechoDaAcao.SessaoTerminou));

        _conexao = conexao;
        _conferencia = _relogio.CreateTimer(
            _ => _ = ConferirSessaoAsync(conexao), state: null, IntervaloDaConferencia, IntervaloDaConferencia);
        conexao.Iniciar();
    }

    private void ReceberAlerta(AlertaDto alerta)
    {
        var decisao = _alertas.Receber(alerta);
        if (decisao != DecisaoDoAlerta.Ignorar)
        {
            // Som a cada apresentação: alerta novo, repetição, fim do "Lembrar" (RN-33), salvo o silêncio (RN-34).
            MostrarAlerta?.Invoke(new ApresentacaoDoAlerta(alerta, decisao == DecisaoDoAlerta.TrazerParaFrente, !Silencio.Ativo));
        }
    }

    /// <summary>
    /// A cada (re)conexão (RN-45, RN-46): consulta a fila, fecha os pop-ups que deixaram de valer e mostra um único
    /// resumo. Nada do que aconteceu durante a queda vira pop-up; as repetições seguintes chegam normalmente.
    /// Sem resposta, a próxima conexão tenta de novo.
    /// </summary>
    private async Task SincronizarAsync(ConexaoEmTempoReal conexao, long marca, bool reconexao, int vez)
    {
        FilaDto fila;
        try
        {
            fila = await _api.ObterFilaAsync();
        }
        catch (ErroDaApi erro) when (erro.Status == (int)HttpStatusCode.Unauthorized)
        {
            Despachar(conexao, () => _ = EncerrarAsync(DesfechoDaAcao.SessaoTerminou));
            return;
        }
        catch (Exception erro) when (erro is ErroDaApi or ErroDeRede)
        {
            return;
        }

        Despachar(conexao, () =>
        {
            // A conexão caiu e voltou antes desta consulta responder: a da conexão nova é mais recente e vale; esta,
            // se chegasse depois, trocaria o resumo pelo de uma fila velha.
            if (vez != _sincronizacoes)
            {
                return;
            }

            var aguardando = fila.Aguardando.Select(d => d.Numero).ToHashSet();
            foreach (var numero in _alertas.FecharForaDaFila(marca, aguardando))
            {
                FecharAlerta?.Invoke(numero);
            }

            if (Usuario is { } usuario)
            {
                var resumo = ResumoDaConexao.De(fila, usuario.Id, reconexao, _relogio.GetUtcNow());
                if (resumo.ComVoce > 0)
                {
                    FecharTodos(); // ocupado: não fica pop-up de alerta (ex.: assumiu no painel enquanto o app não ouvia)
                }

                MostrarResumo?.Invoke(resumo);
            }
        });
    }

    /// <summary>O atendente ficou ocupado: os pop-ups de alerta fecham (ele não recebe alertas enquanto atende).</summary>
    private void FecharTodos()
    {
        foreach (var numero in _alertas.FecharTodos())
        {
            FecharAlerta?.Invoke(numero);
        }
    }

    private async Task ConferirSessaoAsync(ConexaoEmTempoReal conexao)
    {
        if (!await _api.SessaoValidaAsync())
        {
            Despachar(conexao, () => _ = EncerrarAsync(DesfechoDaAcao.SessaoTerminou));
        }
    }

    /// <summary>Só os avisos da conexão atual: os de uma conexão já encerrada (sessão anterior) são ignorados.</summary>
    private void Despachar(ConexaoEmTempoReal conexao, Action acao) => _despachar(() =>
    {
        if (ReferenceEquals(conexao, _conexao))
        {
            acao();
        }
    });

    private async Task EncerrarAsync(string? motivo, bool avisar = true)
    {
        var conexao = _conexao;
        if (conexao is null)
        {
            return;
        }

        _conexao = null;
        Usuario = null;
        _jaConectou = false;
        _conectada.TrySetResult(); // quem espera a conexão para conferir uma ação vê a sessão encerrada
        _conferencia?.Dispose();
        _conferencia = null;
        foreach (var numero in _alertas.Abertos.ToList())
        {
            _alertas.Fechado(numero);
        }

        if (avisar)
        {
            MudarEstado(EstadoDaConexao.Parada);
            SessaoEncerrada?.Invoke(motivo);
        }

        await conexao.DisposeAsync();
    }

    private void MudarEstado(EstadoDaConexao estado)
    {
        Estado = estado;
        if (estado == EstadoDaConexao.Conectado)
        {
            _conectada.TrySetResult();
        }
        else if (_conectada.Task.IsCompleted)
        {
            _conectada = NovaEspera();
        }

        EstadoMudou?.Invoke(estado);
    }

    private static TaskCompletionSource NovaEspera() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private async Task SairDaApiAsync()
    {
        try
        {
            await _api.SairAsync();
        }
        catch (Exception erro) when (erro is ErroDaApi or ErroDeRede)
        {
            // Sair sem resposta: o cookie da sessão fica só na memória deste app e acaba com ele.
        }
    }
}
