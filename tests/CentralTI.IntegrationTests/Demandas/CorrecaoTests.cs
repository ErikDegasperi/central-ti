using System.Net;
using System.Net.Http.Json;
using CentralTI.Contracts.Demandas;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Http;

namespace CentralTI.IntegrationTests.Demandas;

/// <summary>
/// Pedido do usuário em 19/12/2026: local (onde atender) e contato (ramal ou telefone) opcionais na demanda, e a
/// correção dos dados pela recepção e pelo administrador enquanto a demanda está em aberto, sem cancelar e criar outra
/// (o que alertaria todos de novo). A correção sobe a versão, fica no histórico com o antes e o depois e não gera
/// alerta. A repetição com os dados novos está em <c>RepeticaoTests</c>; o técnico recusado, na matriz (SEG-01).
/// </summary>
public sealed class CorrecaoTests(BancoDeTestes banco) : IAsyncLifetime
{
    private readonly List<IAsyncDisposable> _conexoes = [];
    private readonly List<IDisposable> _sessoes = [];
    private string _conexao = "";
    private FabricaApi _fabrica = null!;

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

    // ---------- Local e contato ----------

    [Fact]
    public async Task Local_e_contato_chegam_na_demanda_na_fila_e_no_alerta()
    {
        var (_, tecnico) = await ConectarAsync(PerfilUsuario.Tecnico);
        var recepcao = await EntrarAsync(PerfilUsuario.Recepcao);

        var criada = await CriarAsync(recepcao, new PedidoDeNovaDemanda(
            "Impressora parada", null, "Maria", "Financeiro", Local: "  Sala 3, 2º andar ", Contato: " ramal 214 "));
        await ConexaoDeTeste.SincronizarAsync(_fabrica, tecnico);

        Assert.Equal(("Sala 3, 2º andar", "ramal 214"), (criada.Local, criada.Contato));
        using var resposta = await recepcao.Cliente.GetAsync(RotasDeDemandas.Fila);
        var fila = await ClienteDaApi.LerAsync<FilaDto>(resposta);
        var naFila = Assert.Single(fila.Aguardando, d => d.Numero == criada.Numero);
        Assert.Equal(("Sala 3, 2º andar", "ramal 214"), (naFila.Local, naFila.Contato));
        var alerta = Assert.Single(tecnico.AlertasDa(criada.Numero));
        Assert.Equal(("Sala 3, 2º andar", "ramal 214"), (alerta.Local, alerta.Contato));
    }

    [Fact]
    public async Task Fila_traz_o_horario_do_servidor_para_medir_a_espera()
    {
        // RN-07: o painel mede a espera pelo relógio do servidor, não pelo do PC.
        var relogio = new RelogioDeTeste(new DateTimeOffset(DateTimeOffset.UtcNow.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, TimeSpan.Zero));
        await using var fabrica = new FabricaApi(_conexao, relogio);
        using var recepcao = await ClienteDaApi.EntrarComoNovoAsync(fabrica, _conexao, PerfilUsuario.Recepcao);

        using var resposta = await recepcao.Cliente.GetAsync(RotasDeDemandas.Fila);

        Assert.Equal(relogio.Agora, (await ClienteDaApi.LerAsync<FilaDto>(resposta)).Agora);
    }

    [Fact]
    public async Task Local_e_contato_sao_opcionais_e_tem_tamanho_maximo()
    {
        var recepcao = await EntrarAsync(PerfilUsuario.Recepcao);

        var semNenhum = await CriarAsync(recepcao, new PedidoDeNovaDemanda("Sem local", null, "Maria", "TI", Local: "   ", Contato: ""));
        Assert.Equal((null, null), (semNenhum.Local, semNenhum.Contato));

        using var longo = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base, new PedidoDeNovaDemanda(
            "Longo demais", null, "Maria", "TI", Local: new string('l', 121), Contato: new string('c', 61)));
        Assert.Equal(HttpStatusCode.BadRequest, longo.StatusCode);
        var erros = (await longo.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(TestContext.Current.CancellationToken))!.Errors;
        Assert.Equal(["O local tem no máximo 120 caracteres."], erros["local"]);
        Assert.Equal(["O contato tem no máximo 60 caracteres."], erros["contato"]);
    }

    // ---------- Correção ----------

    [Fact]
    public async Task Recepcao_corrige_a_demanda_aguardando_sem_alertar_ninguem_e_o_historico_guarda_o_antes_e_o_depois()
    {
        var (_, tecnico) = await ConectarAsync(PerfilUsuario.Tecnico);
        var (recepcao, painel) = await ConectarAsync(PerfilUsuario.Recepcao);
        var criada = await CriarAsync(recepcao, new PedidoDeNovaDemanda("Impresora parada", "Não liga", "Maria", "Financeiro", Contato: "214"));
        await ConexaoDeTeste.SincronizarAsync(_fabrica, tecnico, painel);
        var proximoAlerta = (await DemandasDeTeste.LerAsync(_conexao, criada.Numero)).ProximoAlertaEm;

        var corrigida = await EditarAsync(recepcao, criada.Numero, new PedidoDeEdicao(
            1, "Impressora parada", "Não liga", "Maria Souza", "Financeiro", "Sala 3", null));
        await ConexaoDeTeste.SincronizarAsync(_fabrica, tecnico, painel);

        Assert.Equal(("Impressora parada", "Maria Souza", "Sala 3", (string?)null, 2, "AguardandoAtendimento"),
            (corrigida.Titulo, corrigida.Solicitante, corrigida.Local, corrigida.Contato, corrigida.Versao, corrigida.Status));
        // Nenhum alerta novo (só o da criação); a repetição prevista continua a mesma.
        Assert.Single(tecnico.AlertasDa(criada.Numero));
        Assert.Equal(proximoAlerta, (await DemandasDeTeste.LerAsync(_conexao, criada.Numero)).ProximoAlertaEm);
        // Os painéis se atualizam.
        Assert.Contains(painel.AlteracoesDa(criada.Numero), a => a.Versao == 2 && a.Status == "AguardandoAtendimento");

        var edicao = Assert.Single(await HistoricoAsync(recepcao, criada.Numero), e => e.Tipo == "EDICAO");
        Assert.Equal((recepcao.Usuario.Id, "AguardandoAtendimento", "AguardandoAtendimento"),
            (edicao.Autor.Id, edicao.StatusAnterior, edicao.StatusNovo));
        Assert.Equal(
            [
                new AlteracaoDto("titulo", "Impresora parada", "Impressora parada"),
                new AlteracaoDto("solicitante", "Maria", "Maria Souza"),
                new AlteracaoDto("local", null, "Sala 3"),
                new AlteracaoDto("contato", "214", null),
            ],
            edicao.Alteracoes!);
    }

    [Fact]
    public async Task Administrador_corrige_a_demanda_em_atendimento_e_o_responsavel_continua()
    {
        var administrador = await EntrarAsync(PerfilUsuario.Administrador);
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, administrador.Usuario.Id, StatusDemanda.EmAtendimento, tecnico.Id);

        var corrigida = await EditarAsync(administrador, numero, new PedidoDeEdicao(
            1, "Demanda de teste", "Trocar o toner", "Maria", "Financeiro", null, "ramal 300"));

        Assert.Equal(("EmAtendimento", tecnico.Id, "Trocar o toner", "ramal 300", 2),
            (corrigida.Status, corrigida.Responsavel?.Id, corrigida.Descricao, corrigida.Contato, corrigida.Versao));
    }

    [Fact]
    public async Task Recusas_explicam_o_motivo_e_nao_gravam_nada()
    {
        var recepcao = await EntrarAsync(PerfilUsuario.Recepcao);
        var aguardando = await DemandasDeTeste.CriarAsync(_conexao, recepcao.Usuario.Id);
        var concluida = await DemandasDeTeste.CriarAsync(_conexao, recepcao.Usuario.Id, StatusDemanda.Concluida, recepcao.Usuario.Id);
        var cancelada = await DemandasDeTeste.CriarAsync(_conexao, recepcao.Usuario.Id, StatusDemanda.Cancelada);
        PedidoDeEdicao Pedido(int? versao, string? titulo = "Título corrigido") =>
            new(versao, titulo, null, "Maria", "Financeiro", null, null);

        await AssertRecusaAsync(recepcao, concluida, Pedido(1), HttpStatusCode.Conflict,
            "Esta demanda já foi concluída e não pode mais ser corrigida.");
        await AssertRecusaAsync(recepcao, cancelada, Pedido(1), HttpStatusCode.Conflict,
            "Esta demanda já foi cancelada e não pode mais ser corrigida.");
        // Alguém mudou a demanda depois que a tela foi carregada.
        await AssertRecusaAsync(recepcao, aguardando, Pedido(7), HttpStatusCode.Conflict,
            "Esta demanda mudou desde a última atualização. Atualize e tente de novo.");
        // Os mesmos dados: nada a corrigir.
        await AssertRecusaAsync(recepcao, aguardando, Pedido(1, "Demanda de teste"), HttpStatusCode.Conflict, "Nenhum dado foi alterado.");
        // As regras da abertura valem na correção.
        await AssertRecusaAsync(recepcao, aguardando, Pedido(1, "  "), HttpStatusCode.BadRequest, null);
        await AssertRecusaAsync(recepcao, aguardando, Pedido(null), HttpStatusCode.BadRequest, null);
        using var semDemanda = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Editar(int.MaxValue), Pedido(1));
        Assert.Equal(HttpStatusCode.NotFound, semDemanda.StatusCode);

        foreach (var numero in new[] { aguardando, concluida, cancelada })
        {
            Assert.Empty(await DemandasDeTeste.EventosAsync(_conexao, numero));
            Assert.Equal(1, (await DemandasDeTeste.LerAsync(_conexao, numero)).Versao);
        }
    }

    [Fact]
    public async Task Mesma_chave_reenviada_corrige_uma_vez_so()
    {
        // RN-14
        var recepcao = await EntrarAsync(PerfilUsuario.Recepcao);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, recepcao.Usuario.Id);
        var pedido = new PedidoDeEdicao(1, "Título corrigido", null, "Maria", "Financeiro", "Sala 1", null, Guid.NewGuid().ToString());

        var primeira = await EditarAsync(recepcao, numero, pedido);
        var repetida = await EditarAsync(recepcao, numero, pedido);

        Assert.Equal(primeira, repetida);
        Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));
    }

    // ---------- Apoio ----------

    private async Task<SessaoDeTeste> EntrarAsync(PerfilUsuario perfil)
    {
        var sessao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil);
        _sessoes.Add(sessao);
        return sessao;
    }

    private async Task<(SessaoDeTeste Sessao, ConexaoDeTeste Conexao)> ConectarAsync(PerfilUsuario perfil)
    {
        var sessao = await EntrarAsync(perfil);
        var conexao = await ConexaoDeTeste.AbrirAsync(_fabrica, sessao.Cliente);
        _conexoes.Add(conexao);
        return (sessao, conexao);
    }

    private static async Task<DemandaDto> CriarAsync(SessaoDeTeste sessao, PedidoDeNovaDemanda pedido)
    {
        using var resposta = await sessao.Cliente.PostarAsync(RotasDeDemandas.Base, pedido);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return await ClienteDaApi.LerAsync<DemandaDto>(resposta);
    }

    private static async Task<DemandaDto> EditarAsync(SessaoDeTeste sessao, int numero, PedidoDeEdicao pedido)
    {
        using var resposta = await sessao.Cliente.PostarAsync(RotasDeDemandas.Editar(numero), pedido);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return await ClienteDaApi.LerAsync<DemandaDto>(resposta);
    }

    private static async Task<List<EventoDaDemandaDto>> HistoricoAsync(SessaoDeTeste sessao, int numero)
    {
        using var resposta = await sessao.Cliente.GetAsync(RotasDeDemandas.Historico(numero));
        return await ClienteDaApi.LerAsync<List<EventoDaDemandaDto>>(resposta);
    }

    private static async Task AssertRecusaAsync(
        SessaoDeTeste sessao, int numero, PedidoDeEdicao pedido, HttpStatusCode esperado, string? mensagem)
    {
        using var resposta = await sessao.Cliente.PostarAsync(RotasDeDemandas.Editar(numero), pedido);
        Assert.Equal(esperado, resposta.StatusCode);
        if (mensagem is not null)
        {
            Assert.Equal(mensagem, await DemandasDeTeste.MensagemAsync(resposta));
        }
    }
}
