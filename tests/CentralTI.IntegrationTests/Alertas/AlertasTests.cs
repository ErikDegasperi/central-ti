using System.Net;
using CentralTI.Contracts.Demandas;
using CentralTI.Contracts.TempoReal;
using CentralTI.Contracts.Usuarios;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace CentralTI.IntegrationTests.Alertas;

/// <summary>
/// Alertas na hora (T1 e T4), fechamento dos pop-ups (T2, T3 e T5), respostas ao alerta e segurança da conexão em
/// tempo real, pela API real, por WebSocket e com PostgreSQL real. A repetição e o fim do "Lembrar em 1 hora"
/// (agendador) estão em <see cref="RepeticaoTests"/>.
/// </summary>
public sealed class AlertasTests(BancoDeTestes banco) : IAsyncLifetime
{
    private const string Aguardando = "AguardandoAtendimento";

    private readonly List<IAsyncDisposable> _conexoes = [];
    private readonly List<IDisposable> _sessoes = [];
    private string _conexao = "";
    private FabricaApi _fabrica = null!;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var conexao in _conexoes)
        {
            await conexao.DisposeAsync();
        }

        _sessoes.ForEach(s => s.Dispose());
        await _fabrica.DisposeAsync();
    }

    // ---------- Entrada na fila ----------

    [Fact]
    public async Task Criacao_alerta_na_hora_os_atendentes_ativos_e_livres_e_mais_ninguem()
    {
        // CA-06 / ALR-01 (RN-15, RN-16, RN-02, RN-04). Ajuste de 26/10/2026 (substitui o ALR-08): quem tem demanda em
        // atendimento está ocupado e não recebe.
        var tecnicos = new[] { await ConectarAsync(PerfilUsuario.Tecnico), await ConectarAsync(PerfilUsuario.Tecnico), await ConectarAsync(PerfilUsuario.Tecnico) };
        var administradorQueAtende = await ConectarAsync(PerfilUsuario.Administrador, atendeDemandas: true);
        var administrador = await ConectarAsync(PerfilUsuario.Administrador);
        var recepcao = await ConectarAsync(PerfilUsuario.Recepcao);
        var inativo = await ConectarAsync(PerfilUsuario.Tecnico);
        // Desativado direto no banco: a conexão continua aberta, mas ele deixa de ser destinatário.
        await UsuariosDeTeste.ExecutarAsync(_conexao, "update usuarios set ativo = false where id = $1", inativo.Sessao.Usuario.Id);
        for (var i = 0; i < 3; i++)
        {
            await DemandasDeTeste.CriarAsync(_conexao, recepcao.Sessao.Usuario.Id, StatusDemanda.EmAtendimento, tecnicos[0].Sessao.Usuario.Id);
        }

        var descricao = "<script>alert('x')</script> " + new string('a', 200);
        var demanda = await CriarAsync(recepcao.Sessao, descricao);
        var atendentes = tecnicos.Skip(1).Append(administradorQueAtende).ToList();
        var outros = new[] { administrador, recepcao, inativo, tecnicos[0] }; // tecnicos[0]: ocupado
        await SincronizarAsync([.. atendentes, .. outros]);

        // RN-32: o pop-up mostra solicitante, empresa, título, horário e o início da descrição, como texto.
        var esperado = new AlertaDto(Guid.Empty, OrigensDoAlerta.Criacao, demanda.Numero, 1,
            "Impressora parada", "Maria", "Financeiro", demanda.CriadaEm, descricao[..139] + "…");
        var alertas = atendentes.Select(a => Assert.Single(a.Conexao.AlertasDa(demanda.Numero))).ToList();
        Assert.All(alertas, alerta => Assert.Equal(esperado, alerta with { Id = Guid.Empty }));
        Assert.Single(alertas.Select(a => a.Id).Distinct()); // uma apresentação, um identificador (RN-47)
        Assert.All(outros, c => Assert.Empty(c.Conexao.AlertasDa(demanda.Numero)));

        // Todos os painéis são avisados da demanda nova; a repetição fica prevista para um intervalo depois (RN-17).
        Assert.All(atendentes.Concat(outros), c =>
            Assert.Equal([new DemandaAlteradaDto(demanda.Numero, 1, Aguardando)], c.Conexao.AlteracoesDa(demanda.Numero)));
        Assert.Equal(demanda.CriadaEm.AddMinutes(5), await AlertasDeTeste.ProximoAlertaAsync(_conexao, demanda.Numero));
    }

    [Fact]
    public async Task Assumir_concluir_e_cancelar_avisam_todos_os_paineis_fecham_os_pop_ups_e_param_a_repeticao()
    {
        // RN-23, CA-13 (os pop-ups se fecham), CA-19, ALR-06 e ALR-07 (sem repetição depois).
        var tecnico = await ConectarAsync(PerfilUsuario.Tecnico);
        var outro = await ConectarAsync(PerfilUsuario.Tecnico);
        var recepcao = await ConectarAsync(PerfilUsuario.Recepcao);
        var assumida = (await CriarAsync(recepcao.Sessao)).Numero;
        var cancelada = (await CriarAsync(recepcao.Sessao)).Numero;

        await PassoAsync(tecnico.Sessao, RotasDeDemandas.Assumir(assumida), null);
        await PassoAsync(tecnico.Sessao, RotasDeDemandas.Concluir(assumida), new PedidoDeConclusao(2));
        await PassoAsync(recepcao.Sessao, RotasDeDemandas.Cancelar(cancelada), new PedidoDeCancelamento(1));
        await SincronizarAsync(tecnico, outro, recepcao);

        Assert.All(new[] { tecnico, outro, recepcao }, c =>
        {
            Assert.Equal(
                [new(assumida, 1, Aguardando), new(assumida, 2, "EmAtendimento"), new(assumida, 3, "Concluida")],
                c.Conexao.AlteracoesDa(assumida));
            Assert.Equal([new(cancelada, 1, Aguardando), new(cancelada, 2, "Cancelada")], c.Conexao.AlteracoesDa(cancelada));
        });
        Assert.All(new[] { tecnico, outro }, c =>
        {
            Assert.Equal([OrigensDoAlerta.Criacao], c.Conexao.AlertasDa(assumida).Select(a => a.Origem));
            Assert.Equal([OrigensDoAlerta.Criacao], c.Conexao.AlertasDa(cancelada).Select(a => a.Origem));
        });
        Assert.Null(await AlertasDeTeste.ProximoAlertaAsync(_conexao, assumida));
        Assert.Null(await AlertasDeTeste.ProximoAlertaAsync(_conexao, cancelada));
    }

    [Fact]
    public async Task Devolucao_alerta_na_hora_todos_inclusive_o_tecnico_anterior_e_recomeca_a_repeticao()
    {
        // CA-16 / FIL-01 (T4, S13): quem tinha pedido "Lembrar em 1 hora" também é alertado.
        var anterior = await ConectarAsync(PerfilUsuario.Tecnico);
        var queLembrou = await ConectarAsync(PerfilUsuario.Tecnico);
        var recepcao = await ConectarAsync(PerfilUsuario.Recepcao);
        var numero = (await CriarAsync(recepcao.Sessao)).Numero;
        await PassoAsync(queLembrou.Sessao, RotasDeDemandas.LembrarEm1Hora(numero), null);
        await PassoAsync(anterior.Sessao, RotasDeDemandas.Assumir(numero), null);

        await PassoAsync(recepcao.Sessao, RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(2));
        await SincronizarAsync(anterior, queLembrou, recepcao);

        Assert.All(new[] { anterior, queLembrou }, c => Assert.Equal(
            [(OrigensDoAlerta.Criacao, 1), (OrigensDoAlerta.Devolucao, 3)],
            c.Conexao.AlertasDa(numero).Select(a => (a.Origem, a.Versao))));
        Assert.Empty(recepcao.Conexao.AlertasDa(numero));
        Assert.Equal(new DemandaAlteradaDto(numero, 3, Aguardando), recepcao.Conexao.AlteracoesDa(numero)[^1]);

        var devolucao = (await DemandasDeTeste.EventosAsync(_conexao, numero)).Single(e => e.Tipo == TipoEvento.Devolucao);
        Assert.Equal(devolucao.OcorridoEm.AddMinutes(5), await AlertasDeTeste.ProximoAlertaAsync(_conexao, numero));
        Assert.Equal(0, await ContarLembretesAsync(numero));
    }

    [Fact]
    public async Task Quem_assume_e_avisado_em_todos_os_PCs_para_fechar_os_outros_pop_ups()
    {
        // Ajuste de 26/10/2026: ao assumir, as outras notificações desaparecem (o atendente fica ocupado).
        var recepcao = await ConectarAsync(PerfilUsuario.Recepcao);
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var pc1 = await ConectarComoAsync(tecnico);
        var pc2 = await ConectarComoAsync(tecnico);
        var outro = await ConectarAsync(PerfilUsuario.Tecnico);
        var numero = (await CriarAsync(recepcao.Sessao)).Numero;

        await PassoAsync(pc1.Sessao, RotasDeDemandas.Assumir(numero), null);
        await SincronizarAsync(pc1, pc2, outro, recepcao);

        Assert.All(new[] { pc1, pc2 }, c => Assert.Equal([new AtendenteOcupadoDto(numero)], c.Conexao.Ocupado));
        Assert.Empty(outro.Conexao.Ocupado);
        Assert.Empty(recepcao.Conexao.Ocupado);
    }

    [Fact]
    public async Task Ocupado_nao_recebe_a_devolucao_de_outra_demanda()
    {
        // Ajuste de 26/10/2026: também na volta à fila, só os livres são alertados.
        var recepcao = await ConectarAsync(PerfilUsuario.Recepcao);
        var ocupado = await ConectarAsync(PerfilUsuario.Tecnico);
        var livre = await ConectarAsync(PerfilUsuario.Tecnico);
        await DemandasDeTeste.CriarAsync(_conexao, recepcao.Sessao.Usuario.Id, StatusDemanda.EmAtendimento, ocupado.Sessao.Usuario.Id);
        var outroTecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var devolvida = await DemandasDeTeste.CriarAsync(_conexao, recepcao.Sessao.Usuario.Id, StatusDemanda.EmAtendimento, outroTecnico.Id);

        await PassoAsync(recepcao.Sessao, RotasDeDemandas.Devolver(devolvida), new PedidoDeDevolucao(1));
        await SincronizarAsync(ocupado, livre, recepcao);

        Assert.Empty(ocupado.Conexao.AlertasDa(devolvida));
        Assert.Equal([OrigensDoAlerta.Devolucao], livre.Conexao.AlertasDa(devolvida).Select(a => a.Origem));
    }

    // ---------- Respostas ao alerta ----------

    [Theory]
    [InlineData(TipoEvento.NaoPegar)]
    [InlineData(TipoEvento.Lembrar1Hora)]
    public async Task Resposta_registra_o_evento_sem_mudar_a_demanda_e_fecha_o_pop_up_nos_outros_PCs(TipoEvento tipo)
    {
        // RN-18 e RN-20; RN-50 / DUP-05 (mesmo técnico em 2 PCs).
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var pc1 = await ConectarComoAsync(tecnico);
        var pc2 = await ConectarComoAsync(tecnico);
        var outro = await ConectarAsync(PerfilUsuario.Tecnico);
        var numero = (await CriarAsync(recepcao)).Numero;

        var depois = await PassoAsync(pc1.Sessao, Rota(tipo, numero), null);
        await SincronizarAsync(pc1, pc2, outro);

        Assert.Equal((Aguardando, 1), (depois.Status, depois.Versao));
        Assert.Equal([new AlertaRespondidoDto(numero)], pc1.Conexao.RespondidosDa(numero));
        Assert.Equal([new AlertaRespondidoDto(numero)], pc2.Conexao.RespondidosDa(numero));
        Assert.Empty(outro.Conexao.RespondidosDa(numero));
        Assert.Single(outro.Conexao.AlteracoesDa(numero)); // só a da criação: a resposta não muda a demanda

        var evento = (await DemandasDeTeste.EventosAsync(_conexao, numero)).Single(e => e.Tipo == tipo);
        Assert.Equal((tecnico.Id, tecnico.Nome, PerfilUsuario.Tecnico), (evento.UsuarioId, evento.UsuarioNome, evento.UsuarioPerfil));
        Assert.Equal((StatusDemanda.AguardandoAtendimento, StatusDemanda.AguardandoAtendimento), (evento.StatusAnterior, evento.StatusNovo));

        // Só o "Lembrar em 1 hora" suspende os alertas: por 60 minutos do relógio do servidor (RN-20), e a linha do tempo mostra até quando.
        var lembrete = await LembreteAsync(numero, tecnico.Id);
        var linha = await LinhaDoTempoAsync(pc1.Sessao, numero);
        if (tipo == TipoEvento.Lembrar1Hora)
        {
            Assert.Equal(evento.OcorridoEm.AddMinutes(60), lembrete);
            Assert.Equal(lembrete, linha[^1].LembrarAte);
        }
        else
        {
            Assert.Null(lembrete);
            Assert.Null(linha[^1].LembrarAte);
        }
    }

    [Theory]
    [InlineData(StatusDemanda.EmAtendimento)]
    [InlineData(StatusDemanda.Concluida)]
    [InlineData(StatusDemanda.Cancelada)]
    public async Task Resposta_a_demanda_que_saiu_da_fila_e_recusada_e_nada_e_registrado(StatusDemanda status)
    {
        // ALR-11, RN-26: pop-up desatualizado.
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        var responsavel = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, responsavel.Id, status, responsavel.Id);

        foreach (var tipo in new[] { TipoEvento.NaoPegar, TipoEvento.Lembrar1Hora })
        {
            using var resposta = await tecnico.Cliente.PostarAsync(Rota(tipo, numero), corpo: null);
            Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
            Assert.Equal("Esta demanda não está mais disponível.", await DemandasDeTeste.MensagemAsync(resposta));
        }

        Assert.Empty(await DemandasDeTeste.EventosAsync(_conexao, numero));
        Assert.Equal(0, await ContarLembretesAsync(numero));

        using var inexistente = await tecnico.Cliente.PostarAsync(RotasDeDemandas.NaoPegar(int.MaxValue), corpo: null);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    [Fact]
    public async Task Mesma_resposta_reenviada_com_a_mesma_chave_e_registrada_uma_vez()
    {
        // RN-14 nas respostas; a mesma chave em outra resposta é recusada.
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        var numero = (await CriarAsync(recepcao)).Numero;
        var pedido = new PedidoDeRespostaAoAlerta(Guid.NewGuid().ToString());

        var primeira = await PassoAsync(tecnico, RotasDeDemandas.NaoPegar(numero), pedido);
        var segunda = await PassoAsync(tecnico, RotasDeDemandas.NaoPegar(numero), pedido);
        using var outraAcao = await tecnico.Cliente.PostarAsync(RotasDeDemandas.LembrarEm1Hora(numero), pedido);

        Assert.Equal(primeira, segunda);
        Assert.Equal(HttpStatusCode.Conflict, outraAcao.StatusCode);
        Assert.Equal("Esta chave de idempotência já foi usada em outra ação.", await DemandasDeTeste.MensagemAsync(outraAcao));
        Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero), e => e.Tipo == TipoEvento.NaoPegar);
        Assert.Equal(0, await ContarLembretesAsync(numero));
    }

    [Fact]
    public async Task Resposta_simultanea_ao_aceite_nunca_fica_registrada_depois_dele()
    {
        // ALR-11 sob disputa: a resposta trava a demanda; ou é gravada antes do aceite, ou é recusada sem registro.
        const int Disputas = 20;
        var respondentes = new List<SessaoDeTeste>();
        for (var i = 0; i < 4; i++)
        {
            respondentes.Add(await EntrarComoAsync(PerfilUsuario.Tecnico));
        }

        var quemAssume = await EntrarComoAsync(PerfilUsuario.Tecnico);
        _sessoes.AddRange(respondentes.Append(quemAssume));
        var criador = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
        var tokens = new Dictionary<SessaoDeTeste, string>();
        foreach (var sessao in respondentes.Append(quemAssume))
        {
            tokens[sessao] = await sessao.Cliente.ObterTokenCsrfAsync();
        }

        for (var disputa = 0; disputa < Disputas; disputa++)
        {
            var numero = await DemandasDeTeste.CriarAsync(_conexao, criador.Id);
            var respostas = respondentes.Select(r => r.Cliente.PostarAsync(RotasDeDemandas.LembrarEm1Hora(numero), null, tokens[r])).ToList();
            var aceite = quemAssume.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), null, tokens[quemAssume]);
            using var respostaDoAceite = await aceite;
            var aceitas = 0;
            foreach (var tarefa in respostas)
            {
                using var resposta = await tarefa;
                Assert.Contains(resposta.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
                aceitas += resposta.StatusCode == HttpStatusCode.OK ? 1 : 0;
            }

            Assert.Equal(HttpStatusCode.OK, respostaDoAceite.StatusCode);
            var tipos = (await DemandasDeTeste.EventosAsync(_conexao, numero)).Select(e => e.Tipo).ToList();
            Assert.Equal([.. Enumerable.Repeat(TipoEvento.Lembrar1Hora, aceitas), TipoEvento.Aceite], tipos);
        }
    }

    // ---------- Segurança da conexão ----------

    [Fact]
    public async Task Conexao_exige_sessao_e_so_avisa()
    {
        using var anonimo = ClienteDaApi.Criar(_fabrica);
        await using var semSessao = ConexaoDeTeste.Construir(_fabrica, anonimo);
        var recusa = await Assert.ThrowsAsync<HttpRequestException>(() => semSessao.StartAsync(Cancelamento));
        Assert.Equal(HttpStatusCode.Unauthorized, recusa.StatusCode);

        // O cliente não chama nada pelo servidor em tempo real: toda ação passa pela API (sessão, anti-CSRF, regras).
        var tecnico = await ConectarAsync(PerfilUsuario.Tecnico);
        await Assert.ThrowsAsync<HubException>(() => tecnico.Conexao.Conexao.InvokeAsync("Assumir", 1, Cancelamento));
    }

    [Theory]
    [InlineData("https://outro.exemplo", false)]
    [InlineData("https://localhost:8443", false)] // mesmo nome, outra porta: outra origem
    [InlineData("http://localhost", false)]       // outro esquema
    [InlineData("https://localhost", true)]       // o próprio servidor (o painel)
    [InlineData(null, true)]                      // o app Windows não envia Origin
    public async Task Conexao_de_outra_origem_e_recusada(string? origem, bool aceita)
    {
        // Etapa 4 → 8: conferir o Origin do hub (o cookie SameSite=Strict vai também para outra porta do mesmo servidor).
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        await using var conexao = ConexaoDeTeste.Construir(_fabrica, tecnico.Cliente, origem);

        if (aceita)
        {
            await conexao.StartAsync(Cancelamento);
            Assert.Equal(HubConnectionState.Connected, conexao.State);
        }
        else
        {
            var recusa = await Assert.ThrowsAsync<HttpRequestException>(() => conexao.StartAsync(Cancelamento));
            Assert.Equal(HttpStatusCode.Forbidden, recusa.StatusCode);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Desativar_ou_trocar_a_senha_derruba_a_conexao_e_ela_nao_volta(bool trocarSenha)
    {
        // ALR-12; pendência da Etapa 4: a conexão só confere o cookie ao abrir.
        using var administrador = await EntrarComoAsync(PerfilUsuario.Administrador);
        var tecnico = await ConectarAsync(PerfilUsuario.Tecnico);
        var outro = await ConectarAsync(PerfilUsuario.Tecnico);
        var id = tecnico.Sessao.Usuario.Id;

        using var resposta = trocarSenha
            ? await administrador.Cliente.PutAsync(RotasDeUsuarios.Senha(id), new PedidoDeNovaSenha("outra-senha-boa-1"))
            : await administrador.Cliente.PostarAsync(RotasDeUsuarios.Desativar(id), corpo: null);
        resposta.EnsureSuccessStatusCode();

        await tecnico.Conexao.Encerrada.WaitAsync(TimeSpan.FromSeconds(10), Cancelamento);
        await using var reconexao = ConexaoDeTeste.Construir(_fabrica, tecnico.Sessao.Cliente);
        var recusa = await Assert.ThrowsAsync<HttpRequestException>(() => reconexao.StartAsync(Cancelamento));
        Assert.Equal(HttpStatusCode.Unauthorized, recusa.StatusCode);
        Assert.Equal(HubConnectionState.Connected, outro.Conexao.Conexao.State);
    }

    // ---------- Apoio ----------

    private async Task<SessaoDeTeste> EntrarComoAsync(PerfilUsuario perfil, bool atendeDemandas = false) =>
        await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil, atendeDemandas);

    /// <summary>Um usuário novo com a sessão e a conexão em tempo real abertas (descartadas no fim do teste).</summary>
    private async Task<(SessaoDeTeste Sessao, ConexaoDeTeste Conexao)> ConectarAsync(PerfilUsuario perfil, bool atendeDemandas = false)
    {
        var sessao = await EntrarComoAsync(perfil, atendeDemandas);
        _sessoes.Add(sessao);
        var conexao = await ConexaoDeTeste.AbrirAsync(_fabrica, sessao.Cliente);
        _conexoes.Add(conexao);
        return (sessao, conexao);
    }

    /// <summary>Mais uma sessão e conexão do mesmo usuário (outro PC).</summary>
    private async Task<(SessaoDeTeste Sessao, ConexaoDeTeste Conexao)> ConectarComoAsync(Usuario usuario)
    {
        var cliente = ClienteDaApi.Criar(_fabrica);
        await cliente.EntrarComSucessoAsync(usuario.Login);
        var sessao = new SessaoDeTeste(usuario, cliente);
        _sessoes.Add(sessao);
        var conexao = await ConexaoDeTeste.AbrirAsync(_fabrica, cliente);
        _conexoes.Add(conexao);
        return (sessao, conexao);
    }

    private Task SincronizarAsync(params (SessaoDeTeste Sessao, ConexaoDeTeste Conexao)[] conectados) =>
        ConexaoDeTeste.SincronizarAsync(_fabrica, conectados.Select(c => c.Conexao).ToArray());

    private static async Task<DemandaDto> CriarAsync(SessaoDeTeste sessao, string? descricao = null)
    {
        using var resposta = await sessao.Cliente.PostarAsync(
            RotasDeDemandas.Base, new PedidoDeNovaDemanda("Impressora parada", descricao, "Maria", "Financeiro"));
        return await ClienteDaApi.LerAsync<DemandaDto>(resposta);
    }

    private static async Task<DemandaDto> PassoAsync(SessaoDeTeste sessao, string rota, object? corpo)
    {
        using var resposta = await sessao.Cliente.PostarAsync(rota, corpo);
        return await ClienteDaApi.LerAsync<DemandaDto>(resposta);
    }

    private static string Rota(TipoEvento tipo, int numero) => tipo switch
    {
        TipoEvento.NaoPegar => RotasDeDemandas.NaoPegar(numero),
        TipoEvento.Lembrar1Hora => RotasDeDemandas.LembrarEm1Hora(numero),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo)),
    };

    private static async Task<List<EventoDaDemandaDto>> LinhaDoTempoAsync(SessaoDeTeste sessao, int numero)
    {
        using var resposta = await sessao.Cliente.GetAsync(RotasDeDemandas.Historico(numero));
        return await ClienteDaApi.LerAsync<List<EventoDaDemandaDto>>(resposta);
    }

    private Task<long> ContarLembretesAsync(int numero) =>
        UsuariosDeTeste.ContarAsync(_conexao, "select count(*) from alertas_tecnico where demanda_id = $1", numero);

    private async Task<DateTimeOffset?> LembreteAsync(int numero, int tecnicoId)
    {
        await using var contexto = UsuariosDeTeste.Contexto(_conexao);
        return (await contexto.Set<AlertaTecnico>().FindAsync([numero, tecnicoId], Cancelamento))?.LembrarAte;
    }
}
