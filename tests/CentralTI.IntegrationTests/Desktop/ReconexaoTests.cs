using CentralTI.Contracts.Demandas;
using CentralTI.Desktop.Alertas;
using CentralTI.Desktop.Atendimento;
using CentralTI.Desktop.Servidor;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Desktop;

/// <summary>
/// Reconexão do app Windows (Etapa 11; §8 e testes REC), com o núcleo do app contra a API real e uma rede controlada
/// pelo teste (<see cref="RedeDeTeste"/>). Banco próprio do grupo: o resumo conta a fila inteira, e outros testes
/// mexendo na fila ao mesmo tempo mudariam os números.
/// </summary>
[Collection(Grupo)]
public sealed class ReconexaoTests(BancoDeTestes banco) : IAsyncLifetime
{
    public const string Grupo = "Reconexao";

    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(10);

    private readonly List<IAsyncDisposable> _apps = [];
    private readonly List<IDisposable> _sessoes = [];
    private string _conexao = "";
    private FabricaApi _fabrica = null!;
    private SessaoDeTeste _recepcao = null!;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoDoGrupoAsync(Grupo);
        _fabrica = new FabricaApi(_conexao);
        _recepcao = await EntrarAsync(PerfilUsuario.Recepcao);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var app in _apps)
        {
            await app.DisposeAsync();
        }

        _sessoes.ForEach(s => s.Dispose());
        await _fabrica.DisposeAsync();
    }

    // ---------- Resumo (RN-45) e pop-ups vencidos (RN-46) ----------

    [Fact]
    public async Task Ao_abrir_o_app_vem_um_resumo_da_fila_e_das_demandas_do_tecnico()
    {
        // RN-45: "em toda (re)conexão (abrir o app...)".
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        await DemandasDeTeste.CriarAsync(_conexao, _recepcao.Usuario.Id, StatusDemanda.EmAtendimento, tecnico.Id);
        await CriarAsync();

        var (app, _) = await AbrirAppAsync(tecnico);

        var resumo = Assert.Single(app.Resumos);
        Assert.False(resumo.Reconexao);
        Assert.Equal(await EsperadoAsync(tecnico.Id), (resumo.Aguardando, resumo.ComVoce));
        Assert.True(resumo.ComVoce >= 1);
    }

    [Theory]
    [InlineData(3, 1)] // REC-01 / CA-28: queda longa, 3 demandas criadas e 1 assumida
    [InlineData(1, 0)] // REC-02: queda curta, 1 demanda criada
    public async Task Depois_da_queda_so_um_resumo_e_nenhum_pop_up_do_que_aconteceu_nela(int criadas, int assumidasPorOutro)
    {
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var outro = await EntrarAsync(PerfilUsuario.Tecnico);
        var (app, antes) = await AbrirAppAsync(tecnico);

        app.CairRede();
        await AppDeTeste.EsperarAsync(() => app.Sessao.Estado != EstadoDaConexao.Conectado, "o app perceber a queda");
        var numeros = new List<int>();
        for (var i = 0; i < criadas; i++)
        {
            numeros.Add(await CriarAsync());
        }

        foreach (var numero in numeros.Take(assumidasPorOutro))
        {
            using var resposta = await outro.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), corpo: null);
            resposta.EnsureSuccessStatusCode();
        }

        await app.VoltarRedeAsync();
        await app.SincronizarAsync(_fabrica);

        Assert.Equal(2, app.Resumos.Count); // o da abertura e um só depois da queda
        var depois = app.Resumos[^1];
        Assert.True(depois.Reconexao);
        Assert.Equal((antes.Aguardando + criadas - assumidasPorOutro, 0), (depois.Aguardando, depois.ComVoce));
        Assert.Equal(await EsperadoAsync(tecnico.Id), (depois.Aguardando, depois.ComVoce));
        Assert.All(numeros, numero => Assert.Empty(app.ApresentacoesDa(numero)));

        // Depois do resumo, os alertas seguem normalmente.
        var nova = await CriarAsync();
        await AppDeTeste.EsperarAsync(() => app.ApresentacoesDa(nova).Count == 1, "o alerta depois da reconexão");
    }

    [Fact]
    public async Task Pop_up_da_demanda_que_saiu_da_fila_durante_a_queda_fecha_ao_reconectar()
    {
        // REC-03 / RN-46: #1 assumida por outro durante a queda fecha; #2, ainda aguardando, fica.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var outro = await EntrarAsync(PerfilUsuario.Tecnico);
        var (app, _) = await AbrirAppAsync(tecnico);
        var assumida = await CriarAsync();
        var aguardando = await CriarAsync();
        await AppDeTeste.EsperarAsync(
            () => app.ApresentacoesDa(assumida).Count == 1 && app.ApresentacoesDa(aguardando).Count == 1, "os dois alertas");

        app.CairRede();
        using (var resposta = await outro.Cliente.PostarAsync(RotasDeDemandas.Assumir(assumida), corpo: null))
        {
            resposta.EnsureSuccessStatusCode();
        }

        await app.VoltarRedeAsync();
        await app.SincronizarAsync(_fabrica);

        Assert.Equal(1, app.FechamentosDa(assumida));
        Assert.Equal(0, app.FechamentosDa(aguardando));
    }

    [Fact]
    public async Task Reconexao_com_demanda_em_atendimento_fecha_os_pop_ups()
    {
        // Ajuste de 26/10/2026: quem está ocupado não fica com pop-up de alerta. Aqui ele assumiu no navegador enquanto o
        // app estava sem rede (o aviso de "você assumiu" não chegou ao app).
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var (app, _) = await AbrirAppAsync(tecnico);
        var assumida = await CriarAsync();
        var aguardando = await CriarAsync();
        await AppDeTeste.EsperarAsync(
            () => app.ApresentacoesDa(assumida).Count == 1 && app.ApresentacoesDa(aguardando).Count == 1, "os dois alertas");

        app.CairRede();
        using var painel = ClienteDaApi.Criar(_fabrica);
        await painel.EntrarComSucessoAsync(tecnico.Login);
        using (var resposta = await painel.PostarAsync(RotasDeDemandas.Assumir(assumida), corpo: null))
        {
            resposta.EnsureSuccessStatusCode();
        }

        await app.VoltarRedeAsync();
        await app.SincronizarAsync(_fabrica);

        Assert.Equal((1, 1), (app.FechamentosDa(assumida), app.FechamentosDa(aguardando)));
        Assert.Equal(1, app.Resumos[^1].ComVoce);
    }

    [Fact]
    public async Task Reconexao_logo_depois_de_um_alerta_nao_repete_o_pop_up_nem_o_som()
    {
        // DUP-02 / RN-47: só o resumo aparece.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var (app, _) = await AbrirAppAsync(tecnico);
        var numero = await CriarAsync();
        await AppDeTeste.EsperarAsync(() => app.ApresentacoesDa(numero).Count == 1, "o alerta");

        app.CairRede();
        await app.VoltarRedeAsync();
        await app.SincronizarAsync(_fabrica);

        Assert.Single(app.ApresentacoesDa(numero));
        Assert.Equal(2, app.Resumos.Count);
    }

    [Fact]
    public async Task Ao_voltar_da_suspensao_reconecta_e_mostra_o_resumo()
    {
        // REC-06: a conexão antiga pode estar morta sem o app saber; ela é refeita.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var (app, _) = await AbrirAppAsync(tecnico);

        app.Sessao.AoRetomarDaSuspensao();

        await AppDeTeste.EsperarAsync(() => app.Resumos.Count == 2, "o resumo depois da suspensão");
        Assert.True(app.Resumos[^1].Reconexao);
        Assert.Equal(
            [EstadoDaConexao.Conectando, EstadoDaConexao.Conectado, EstadoDaConexao.Reconectando, EstadoDaConexao.Conectado],
            app.Estados);
    }

    // ---------- Ação sem resposta (RN-48 / CA-29) ----------

    [Fact]
    public async Task Assumir_e_a_rede_cair_antes_da_resposta_mostra_o_resultado_real_sem_reenviar()
    {
        // CA-29 / REC-04 / CONC-08: o servidor aplicou; a resposta se perdeu e a rede caiu. Ao voltar, o app consulta
        // pela chave e mostra "Você assumiu"; o pedido de assumir saiu uma vez só, e há um único aceite.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var (app, _) = await AbrirAppAsync(tecnico);
        var numero = await CriarAsync();
        var rota = $"POST {RotasDeDemandas.Assumir(numero)}";
        app.Rede.PerderAProximaResposta(p => $"{p.Method} {p.RequestUri!.AbsolutePath}" == rota, cairJunto: true);
        var semResposta = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var execucao = app.Sessao.ExecutarAsync(numero, AcaoDoAlerta.Assumir, () => semResposta.TrySetResult());
        await semResposta.Task.WaitAsync(Espera, Cancelamento);
        await Task.Delay(300, Cancelamento);
        Assert.False(execucao.IsCompleted); // sem rede, espera
        await app.VoltarRedeAsync();
        var desfecho = await execucao.WaitAsync(Espera, Cancelamento);

        Assert.Equal(new DesfechoDaAcao($"Você assumiu a demanda #{numero}.", FimDoPopup.FecharDepoisDaMensagem, Aceita: true), desfecho);
        Assert.Equal(1, app.Rede.ContarPedidos(rota));
        Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero), e => e.Tipo == TipoEvento.Aceite);
        Assert.Equal(tecnico.Id, (await DemandasDeTeste.LerAsync(_conexao, numero)).ResponsavelId);
    }

    [Theory]
    [InlineData(AcaoDoAlerta.NaoPegar, "nao-pegar", TipoEvento.NaoPegar)]
    [InlineData(AcaoDoAlerta.LembrarEm1Hora, "lembrar-em-1-hora", TipoEvento.Lembrar1Hora)]
    public async Task Resposta_ao_alerta_sem_resposta_e_conferida_pela_chave(AcaoDoAlerta acao, string caminho, TipoEvento tipo)
    {
        // RN-48: as respostas não mudam o estado da demanda; só a chave diz se foram registradas.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var (app, _) = await AbrirAppAsync(tecnico);
        var numero = await CriarAsync();
        var rota = $"POST {RotasDeDemandas.Demanda(numero)}/{caminho}";
        app.Rede.PerderAProximaResposta(p => $"{p.Method} {p.RequestUri!.AbsolutePath}" == rota, cairJunto: false);

        var desfecho = await app.Sessao.ExecutarAsync(numero, acao).WaitAsync(Espera, Cancelamento);

        Assert.Equal(new DesfechoDaAcao(null, FimDoPopup.FecharJa, Aceita: true), desfecho);
        Assert.Equal(1, app.Rede.ContarPedidos(rota));
        Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero), e => e.Tipo == tipo);
    }

    [Fact]
    public async Task Acao_que_nao_chegou_ao_servidor_nao_e_registrada_e_o_tecnico_pode_tentar_de_novo()
    {
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var (app, _) = await AbrirAppAsync(tecnico);
        var numero = await CriarAsync();
        var rota = $"POST {RotasDeDemandas.Assumir(numero)}";
        app.Rede.PerderOProximoPedido(p => $"{p.Method} {p.RequestUri!.AbsolutePath}" == rota);

        var desfecho = await app.Sessao.ExecutarAsync(numero, AcaoDoAlerta.Assumir).WaitAsync(Espera, Cancelamento);

        Assert.Equal(new DesfechoDaAcao(DesfechoDaAcao.NaoRegistrada, FimDoPopup.ManterAberto), desfecho);
        Assert.DoesNotContain(await DemandasDeTeste.EventosAsync(_conexao, numero), e => e.Tipo == TipoEvento.Aceite);
        Assert.True((await app.Sessao.ExecutarAsync(numero, AcaoDoAlerta.Assumir)).Aceita);
    }

    [Fact]
    public async Task Acao_sem_resposta_numa_demanda_que_outro_assumiu_mostra_quem_assumiu()
    {
        // O pedido se perdeu, e nesse meio-tempo outro técnico assumiu.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var outro = await EntrarAsync(PerfilUsuario.Tecnico, nome: "Bruna Carvalho");
        var (app, _) = await AbrirAppAsync(tecnico);
        var numero = await CriarAsync();
        using (var resposta = await outro.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), corpo: null))
        {
            resposta.EnsureSuccessStatusCode();
        }

        app.Rede.PerderOProximoPedido(p => p.Method == HttpMethod.Post && p.RequestUri!.AbsolutePath == RotasDeDemandas.Assumir(numero));
        var desfecho = await app.Sessao.ExecutarAsync(numero, AcaoDoAlerta.Assumir).WaitAsync(Espera, Cancelamento);

        Assert.Equal(new DesfechoDaAcao("Esta demanda já foi assumida por Bruna Carvalho.", FimDoPopup.FecharDepoisDaMensagem), desfecho);
    }

    [Fact]
    public async Task Sem_rede_nada_e_enviado()
    {
        // REC-07 / RN-36: os botões ficam desativados com "Sem conexão"; o núcleo também não envia.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var (app, _) = await AbrirAppAsync(tecnico);
        var numero = await CriarAsync();
        app.CairRede();
        await AppDeTeste.EsperarAsync(() => app.Sessao.Estado != EstadoDaConexao.Conectado, "o app perceber a queda");

        var desfecho = await app.Sessao.ExecutarAsync(numero, AcaoDoAlerta.Assumir);

        Assert.Equal(new DesfechoDaAcao(SessaoDeAtendimento.SemConexao, FimDoPopup.ManterAberto), desfecho);
        Assert.Equal(0, app.Rede.ContarPedidos($"POST {RotasDeDemandas.Assumir(numero)}"));
    }

    // ---------- Apoio ----------

    private async Task<(AppDeTeste App, ResumoDaConexao Resumo)> AbrirAppAsync(Usuario tecnico)
    {
        var app = AppDeTeste.Criar(_fabrica);
        _apps.Add(app);
        await app.EntrarAsync(tecnico.Login);
        await AppDeTeste.EsperarAsync(() => app.Resumos.Count == 1, "o resumo da abertura");
        return (app, app.Resumos[0]);
    }

    private async Task<SessaoDeTeste> EntrarAsync(PerfilUsuario perfil, string? nome = null)
    {
        var sessao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil, nome: nome);
        _sessoes.Add(sessao);
        return sessao;
    }

    private async Task<int> CriarAsync()
    {
        using var resposta = await _recepcao.Cliente.PostarAsync(
            RotasDeDemandas.Base, new PedidoDeNovaDemanda("Sem rede no setor", null, "Juliana", "Compras"));
        return (await ClienteDaApi.LerAsync<DemandaDto>(resposta)).Numero;
    }

    /// <summary>O que o resumo deve dizer agora, pela fila que a API devolve.</summary>
    private async Task<(int Aguardando, int ComVoce)> EsperadoAsync(int tecnicoId)
    {
        using var resposta = await _recepcao.Cliente.GetAsync(RotasDeDemandas.Fila);
        var fila = await ClienteDaApi.LerAsync<FilaDto>(resposta);
        return (fila.Aguardando.Count, fila.EmAtendimento.Count(d => d.Responsavel?.Id == tecnicoId));
    }
}
