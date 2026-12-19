using System.Net;
using CentralTI.Api.Realtime;
using CentralTI.Contracts.Autenticacao;
using CentralTI.Contracts.Demandas;
using CentralTI.Contracts.TempoReal;
using CentralTI.Contracts.Usuarios;
using CentralTI.Desktop.Alertas;
using CentralTI.Desktop.Atendimento;
using CentralTI.Desktop.Servidor;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.Extensions.DependencyInjection;

namespace CentralTI.IntegrationTests.Desktop;

/// <summary>
/// O app Windows (Etapa 10) contra a API real, com PostgreSQL real: o mesmo cliente HTTP, a mesma conexão em tempo
/// real e as mesmas regras do app, sem as janelas. Bandeja, foco, som e "Não perturbe" são verificados à mão.
/// </summary>
public sealed class AppWindowsTests(BancoDeTestes banco) : IAsyncLifetime
{
    private readonly List<IAsyncDisposable> _apps = [];
    private readonly List<IDisposable> _sessoes = [];
    private string _conexao = "";
    private FabricaApi _fabrica = null!;
    private SessaoDeTeste _recepcao = null!;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao);
        _recepcao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Recepcao);
        _sessoes.Add(_recepcao);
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

    [Fact]
    public async Task Atendente_entra_recebe_o_alerta_com_som_e_assume_pelo_pop_up()
    {
        // CA-06 e CA-25 (o conteúdo do pop-up, RN-32), RN-33 (som), RN-21 (assumir pelo pop-up), RN-23 (o pop-up fecha).
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico, nome: "Técnico do App");
        var app = await AbrirAppAsync(tecnico.Login);
        Assert.Equal(tecnico.Id, app.Sessao.Usuario!.Id);

        var descricao = "<b>Texto</b> & <script>alert('x')</script> " + new string('a', 200);
        var demanda = await CriarAsync(descricao);

        await AppDeTeste.EsperarAsync(() => app.ApresentacoesDa(demanda.Numero).Count == 1, "o alerta da criação");
        var apresentacao = app.ApresentacoesDa(demanda.Numero)[0];
        Assert.False(apresentacao.JaAberto);
        Assert.True(apresentacao.TocarSom);
        Assert.Equal(
            new AlertaDto(Guid.Empty, OrigensDoAlerta.Criacao, demanda.Numero, 1, "Impressora parada", "Maria", "Financeiro",
                demanda.CriadaEm, descricao[..139] + "…"),
            apresentacao.Alerta with { Id = Guid.Empty }); // o texto chega literal; a tela o mostra como texto (RN-06)

        var desfecho = await app.Sessao.ExecutarAsync(demanda.Numero, AcaoDoAlerta.Assumir);

        Assert.Equal(new DesfechoDaAcao($"Você assumiu a demanda #{demanda.Numero}.", FimDoPopup.FecharDepoisDaMensagem, Aceita: true), desfecho);
        await AppDeTeste.EsperarAsync(() => app.FechamentosDa(demanda.Numero) == 1, "o pop-up fechar quando a demanda saiu da fila");
        var gravada = await DemandasDeTeste.LerAsync(_conexao, demanda.Numero);
        Assert.Equal((StatusDemanda.EmAtendimento, (int?)tecnico.Id), (gravada.Status, gravada.ResponsavelId));
    }

    [Fact]
    public async Task Abrir_no_navegador_entra_com_o_login_do_app_e_sem_rede_abre_o_endereco_comum()
    {
        // Ajuste de 27/10/2026: "Abrir o painel" e o clique no pop-up (RN-35) entram no navegador como o usuário do app.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var app = await AbrirAppAsync(tecnico.Login);
        var destino = new Uri(ClienteDaApi.Endereco, "/demandas/12");

        var endereco = await app.Sessao.EnderecoComEntradaAsync(destino);
        Assert.StartsWith(RotasDeAutenticacao.EntrarPorLink + "?codigo=", endereco.PathAndQuery, StringComparison.Ordinal);
        using var navegador = ClienteDaApi.Criar(_fabrica);
        using (var resposta = await navegador.GetAsync(endereco.PathAndQuery))
        {
            Assert.Equal("/demandas/12", resposta.Headers.Location?.OriginalString);
        }

        Assert.Equal(tecnico.Id, (await ClienteDaApi.LerAsync<SessaoDto>(await navegador.ObterSessaoAsync())).Id);

        app.CairRede();
        Assert.Equal(destino, await app.Sessao.EnderecoComEntradaAsync(destino)); // o painel pede o login
        await app.VoltarRedeAsync();
    }

    [Fact]
    public async Task Disputa_pelo_app_um_assume_e_o_outro_ve_quem_assumiu()
    {
        // CA-13 / CONC-01 pelos dois apps: exatamente um responsável; o outro vê "já foi assumida por {nome}" (RN-22),
        // e os dois pop-ups fecham.
        var t1 = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico, nome: "Ana Técnica");
        var t2 = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico, nome: "Bruno Técnico");
        var apps = new[] { await AbrirAppAsync(t1.Login), await AbrirAppAsync(t2.Login) };
        var numero = (await CriarAsync()).Numero;
        foreach (var app in apps)
        {
            await AppDeTeste.EsperarAsync(() => app.ApresentacoesDa(numero).Count == 1, "o alerta nos dois apps");
        }

        var desfechos = await Task.WhenAll(apps.Select(app =>
            Task.Run(() => app.Sessao.ExecutarAsync(numero, AcaoDoAlerta.Assumir))));

        var vencedor = Assert.Single(desfechos, d => d.Aceita);
        var perdedor = Assert.Single(desfechos, d => !d.Aceita);
        var responsavel = (await DemandasDeTeste.LerAsync(_conexao, numero)).ResponsavelId;
        var nome = responsavel == t1.Id ? t1.Nome : t2.Nome;
        Assert.Equal(new DesfechoDaAcao($"Esta demanda já foi assumida por {nome}.", FimDoPopup.FecharDepoisDaMensagem), perdedor);
        Assert.Equal(FimDoPopup.FecharDepoisDaMensagem, vencedor.Fim);
        foreach (var app in apps)
        {
            await AppDeTeste.EsperarAsync(() => app.FechamentosDa(numero) == 1, "o pop-up fechar nos dois apps");
        }

        var aceites = (await DemandasDeTeste.EventosAsync(_conexao, numero)).Count(e => e.Tipo == TipoEvento.Aceite);
        Assert.Equal(1, aceites);
    }

    [Theory]
    [InlineData(AcaoDoAlerta.NaoPegar, TipoEvento.NaoPegar)]
    [InlineData(AcaoDoAlerta.LembrarEm1Hora, TipoEvento.Lembrar1Hora)]
    public async Task Resposta_ao_alerta_fecha_o_pop_up_na_hora_e_nos_outros_pcs_do_tecnico(AcaoDoAlerta acao, TipoEvento tipo)
    {
        // RN-18 a RN-20 (fecha o pop-up e registra), RN-50 / DUP-05 (o técnico em 2 PCs: fecha no outro também).
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var pc1 = await AbrirAppAsync(tecnico.Login);
        var pc2 = await AbrirAppAsync(tecnico.Login);
        var numero = (await CriarAsync()).Numero;
        await AppDeTeste.EsperarAsync(() => pc1.ApresentacoesDa(numero).Count == 1 && pc2.ApresentacoesDa(numero).Count == 1, "o alerta nos 2 PCs");
        Assert.Equal(pc1.ApresentacoesDa(numero)[0].Alerta.Id, pc2.ApresentacoesDa(numero)[0].Alerta.Id);

        var desfecho = await pc1.Sessao.ExecutarAsync(numero, acao);

        Assert.Equal(new DesfechoDaAcao(null, FimDoPopup.FecharJa, Aceita: true), desfecho);
        await AppDeTeste.EsperarAsync(() => pc2.FechamentosDa(numero) == 1, "o pop-up fechar no outro PC");
        var eventos = await DemandasDeTeste.EventosAsync(_conexao, numero);
        Assert.Equal(tecnico.Id, Assert.Single(eventos, e => e.Tipo == tipo).UsuarioId);
    }

    [Fact]
    public async Task Resposta_a_demanda_que_saiu_da_fila_mostra_o_motivo_do_servidor_e_fecha()
    {
        // RN-26 / ALR-11: pop-up desatualizado; nada é registrado.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var app = await AbrirAppAsync(tecnico.Login);
        var numero = (await CriarAsync()).Numero;
        using var resposta = await _recepcao.Cliente.PostarAsync(RotasDeDemandas.Cancelar(numero), new PedidoDeCancelamento(1));
        resposta.EnsureSuccessStatusCode();

        var desfecho = await app.Sessao.ExecutarAsync(numero, AcaoDoAlerta.NaoPegar);

        Assert.Equal(new DesfechoDaAcao("Esta demanda não está mais disponível.", FimDoPopup.FecharDepoisDaMensagem), desfecho);
        Assert.DoesNotContain(await DemandasDeTeste.EventosAsync(_conexao, numero), e => e.Tipo == TipoEvento.NaoPegar);
    }

    [Theory]
    [InlineData(PerfilUsuario.Recepcao)]
    [InlineData(PerfilUsuario.Administrador)]
    public async Task Quem_nao_atende_nao_usa_o_app_e_a_sessao_aberta_no_login_e_encerrada(PerfilUsuario perfil)
    {
        // RN-04 (a recepção nunca recebe alertas) e RN-02 (o administrador só se "Atende demandas").
        var usuario = await UsuariosDeTeste.CriarAsync(_conexao, perfil, atendeDemandas: false);
        var app = Novo();

        var resultado = await app.Sessao.EntrarAsync(usuario.Login, UsuariosDeTeste.Senha);

        Assert.Equal(new ResultadoDaEntrada.Recusada(SessaoDeAtendimento.SomenteAtendentes), resultado);
        Assert.Null(app.Sessao.Usuario);
        Assert.Null(app.Sessao.Conexao);
        Assert.False(await app.Api.SessaoValidaAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Administrador_que_atende_usa_o_app()
    {
        // RN-02: o administrador com "Atende demandas" recebe os alertas como um técnico.
        var administrador = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Administrador, atendeDemandas: true);
        var app = await AbrirAppAsync(administrador.Login);

        var numero = (await CriarAsync()).Numero;

        await AppDeTeste.EsperarAsync(() => app.ApresentacoesDa(numero).Count == 1, "o alerta do administrador que atende");
    }

    [Fact]
    public async Task Login_recusado_mostra_a_mensagem_do_servidor()
    {
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var app = Novo();

        Assert.Equal(new ResultadoDaEntrada.Recusada("Login ou senha inválidos."), await app.Sessao.EntrarAsync(tecnico.Login, "senha-errada"));
        Assert.Equal(new ResultadoDaEntrada.Recusada("Informe o login. Informe a senha."), await app.Sessao.EntrarAsync("", ""));
        Assert.Null(app.Sessao.Conexao);
    }

    [Fact]
    public async Task Desativado_pelo_administrador_o_app_perde_a_sessao_e_volta_ao_login()
    {
        // O servidor derruba a conexão (ALR-12); o app tenta reconectar, a API diz que a sessão acabou, e ele para.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var app = await AbrirAppAsync(tecnico.Login);
        var numero = (await CriarAsync()).Numero;
        await AppDeTeste.EsperarAsync(() => app.ApresentacoesDa(numero).Count == 1, "o alerta");
        using var administrador = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Administrador);

        using var resposta = await administrador.Cliente.PostarAsync(RotasDeUsuarios.Desativar(tecnico.Id), corpo: null);
        resposta.EnsureSuccessStatusCode();

        await AppDeTeste.EsperarAsync(() => app.Encerramentos.Count == 1, "o app voltar ao login");
        Assert.Equal(DesfechoDaAcao.SessaoTerminou, app.Encerramentos[0]);
        Assert.Equal(EstadoDaConexao.Parada, app.Sessao.Estado);
        Assert.Null(app.Sessao.Usuario);
    }

    [Fact]
    public async Task Conexao_derrubada_volta_sozinha_e_os_alertas_continuam()
    {
        // RN-37 (o estado da conexão aparece na bandeja), REC-05 (reconecta sozinho) e o resumo da reconexão (RN-45).
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var app = await AbrirAppAsync(tecnico.Login);

        Assert.Equal(1, _fabrica.Services.GetRequiredService<RegistroDeConexoes>().Encerrar(tecnico.Id));

        await AppDeTeste.EsperarAsync(() => app.Estados.Contains(EstadoDaConexao.Reconectando), "o app perceber a queda");
        await app.EsperarConexaoProntaAsync();
        Assert.Equal(
            [EstadoDaConexao.Conectando, EstadoDaConexao.Conectado, EstadoDaConexao.Reconectando, EstadoDaConexao.Conectado],
            app.Estados);
        var numero = (await CriarAsync()).Numero;
        await AppDeTeste.EsperarAsync(() => app.ApresentacoesDa(numero).Count == 1, "o alerta depois da reconexão");
        Assert.Empty(app.Encerramentos);
        // O resumo da primeira conexão pode não aparecer: a queda veio antes da consulta dele responder, e a resposta
        // velha é descartada. O que vale é o da reconexão, e ele é o último.
        await AppDeTeste.EsperarAsync(() => app.Resumos.Any(r => r.Reconexao), "o resumo da reconexão (RN-45)");
        Assert.True(app.Resumos[^1].Reconexao);
    }

    [Fact]
    public async Task Resumo_de_uma_consulta_velha_que_responde_depois_da_reconexao_e_descartado()
    {
        // RN-45: um resumo só, e do estado atual. A consulta da primeira conexão responde depois da da reconexão: sem o
        // descarte, o resumo velho ("Conectado", com a fila de antes) substituiria o novo.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var app = Novo();
        var primeiraFila = app.Rede.SegurarAProximaResposta(p => p.RequestUri!.AbsolutePath == RotasDeDemandas.Fila);
        await app.EntrarAsync(tecnico.Login);

        _fabrica.Services.GetRequiredService<RegistroDeConexoes>().Encerrar(tecnico.Id);
        await AppDeTeste.EsperarAsync(() => app.Resumos.Count == 1, "o resumo da reconexão");
        primeiraFila.SetResult();
        await Task.Delay(500, TestContext.Current.CancellationToken); // tempo de sobra para a resposta velha chegar

        Assert.True(Assert.Single(app.Resumos).Reconexao);
    }

    [Fact]
    public async Task Acao_com_a_sessao_encerrada_no_servidor_volta_ao_login()
    {
        // Desativado direto no banco: a conexão continua aberta, mas a API confere a sessão a cada pedido (401).
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var app = await AbrirAppAsync(tecnico.Login);
        var numero = (await CriarAsync()).Numero;
        await UsuariosDeTeste.ExecutarAsync(_conexao, "update usuarios set ativo = false where id = $1", tecnico.Id);

        var desfecho = await app.Sessao.ExecutarAsync(numero, AcaoDoAlerta.Assumir);

        Assert.Equal(new DesfechoDaAcao(DesfechoDaAcao.SessaoTerminou, FimDoPopup.FecharJa), desfecho);
        Assert.Equal([DesfechoDaAcao.SessaoTerminou], app.Encerramentos);
        Assert.Null(app.Sessao.Conexao);
        Assert.Equal(StatusDemanda.AguardandoAtendimento, (await DemandasDeTeste.LerAsync(_conexao, numero)).Status);
    }

    [Fact]
    public async Task Sair_da_conta_encerra_a_sessao_no_servidor()
    {
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var app = await AbrirAppAsync(tecnico.Login);

        await app.Sessao.SairDaContaAsync();

        Assert.Null(Assert.Single(app.Encerramentos));
        Assert.Equal(EstadoDaConexao.Parada, app.Sessao.Estado);
        Assert.False(await app.Api.SessaoValidaAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Sem_conexao_o_app_nao_envia_nada()
    {
        // RN-36 / REC-07: os botões ficam desativados com "Sem conexão"; o núcleo também recusa sem enviar.
        var app = Novo();
        var numero = (await CriarAsync()).Numero;

        var desfecho = await app.Sessao.ExecutarAsync(numero, AcaoDoAlerta.Assumir);

        Assert.Equal(new DesfechoDaAcao(SessaoDeAtendimento.SemConexao, FimDoPopup.ManterAberto), desfecho);
        Assert.Equal(StatusDemanda.AguardandoAtendimento, (await DemandasDeTeste.LerAsync(_conexao, numero)).Status);
    }

    private AppDeTeste Novo()
    {
        var app = AppDeTeste.Criar(_fabrica);
        _apps.Add(app);
        return app;
    }

    private async Task<AppDeTeste> AbrirAppAsync(string login)
    {
        var app = Novo();
        await app.EntrarAsync(login);
        return app;
    }

    private async Task<DemandaDto> CriarAsync(string? descricao = null)
    {
        using var resposta = await _recepcao.Cliente.PostarAsync(
            RotasDeDemandas.Base, new PedidoDeNovaDemanda("Impressora parada", descricao, "Maria", "Financeiro"));
        return await ClienteDaApi.LerAsync<DemandaDto>(resposta);
    }
}
