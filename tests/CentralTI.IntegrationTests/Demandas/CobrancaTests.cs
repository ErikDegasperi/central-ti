using System.Net;
using CentralTI.Contracts.Demandas;
using CentralTI.Contracts.TempoReal;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Demandas;

/// <summary>
/// Cobrança das concluídas (pedido do usuário em 27/10/2026): toda concluída entra em "A cobrar"; a recepção e o
/// administrador movem entre A cobrar e Cobrança realizada, e são avisados de cada nova cobrança.
/// </summary>
public sealed class CobrancaTests(BancoDeTestes banco) : IAsyncLifetime
{
    private readonly List<IAsyncDisposable> _conexoes = [];
    private readonly List<IDisposable> _sessoes = [];
    private string _conexao = "";
    private FabricaApi _fabrica = null!;
    private Usuario _criador = null!;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao);
        _criador = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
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

    [Fact]
    public async Task Concluida_entra_em_a_cobrar_e_so_a_recepcao_e_o_administrador_sao_avisados()
    {
        var (tecnico, doTecnico) = await ConectarAsync(PerfilUsuario.Tecnico);
        var (_, daRecepcao) = await ConectarAsync(PerfilUsuario.Recepcao);
        var (_, doAdministrador) = await ConectarAsync(PerfilUsuario.Administrador);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id, StatusDemanda.EmAtendimento, tecnico.Usuario.Id);

        var concluida = await PassoAsync(tecnico, RotasDeDemandas.Concluir(numero), new PedidoDeConclusao(1, Valor: 150m));
        await ConexaoDeTeste.SincronizarAsync(_fabrica, doTecnico, daRecepcao, doAdministrador);

        Assert.Equal("ACobrar", concluida.Cobranca);
        var esperado = new NovaCobrancaDto(numero, "Demanda de teste", "Financeiro", 150m, tecnico.Usuario.Id, tecnico.Usuario.Nome);
        Assert.Equal([esperado], daRecepcao.CobrancasDa(numero));
        Assert.Equal([esperado], doAdministrador.CobrancasDa(numero));
        Assert.Empty(doTecnico.CobrancasDa(numero));
    }

    [Fact]
    public async Task Recepcao_move_pelas_etapas_em_qualquer_direcao_e_cada_mudanca_fica_no_historico()
    {
        using var recepcao = await EntrarAsync(PerfilUsuario.Recepcao);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id, StatusDemanda.Concluida, _criador.Id);

        var realizada = await PassoAsync(recepcao, RotasDeDemandas.Cobranca(numero), new PedidoDeCobranca(1, "CobrancaRealizada"));
        var corrigida = await PassoAsync(recepcao, RotasDeDemandas.Cobranca(numero), new PedidoDeCobranca(2, "ACobrar"));
        var denovo = await PassoAsync(recepcao, RotasDeDemandas.Cobranca(numero), new PedidoDeCobranca(3, "CobrancaRealizada"));

        Assert.Equal([("CobrancaRealizada", 2), ("ACobrar", 3), ("CobrancaRealizada", 4)],
            [(realizada.Cobranca, realizada.Versao), (corrigida.Cobranca, corrigida.Versao), (denovo.Cobranca, denovo.Versao)]);
        Assert.Equal("Concluida", corrigida.Status);

        using var resposta = await recepcao.Cliente.GetAsync(RotasDeDemandas.Historico(numero));
        var linha = await ClienteDaApi.LerAsync<List<EventoDaDemandaDto>>(resposta);
        Assert.Equal(["CobrancaRealizada", "ACobrar", "CobrancaRealizada"],
            linha.Where(e => e.Tipo == "COBRANCA").Select(e => e.Cobranca));
        Assert.All(linha.Where(e => e.Tipo == "COBRANCA"), e => Assert.Equal(recepcao.Usuario.Id, e.Autor.Id));

        // A tela de cobranças consulta as concluídas por etapa.
        using var consulta = await recepcao.Cliente.GetAsync($"{RotasDeDemandas.Encerradas}?cobranca=CobrancaRealizada&busca=Demanda de teste");
        Assert.Contains((await ClienteDaApi.LerAsync<PaginaDeEncerradasDto>(consulta)).Demandas, d => d.Numero == numero);
    }

    [Fact]
    public async Task Recusas_explicam_o_motivo_e_nao_gravam_nada()
    {
        using var recepcao = await EntrarAsync(PerfilUsuario.Recepcao);
        var concluida = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id, StatusDemanda.Concluida, _criador.Id);
        var emAtendimento = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id, StatusDemanda.EmAtendimento, _criador.Id);

        await AssertRecusaAsync(recepcao, concluida, new PedidoDeCobranca(7, "CobrancaRealizada"), HttpStatusCode.Conflict,
            "Esta demanda mudou desde a última atualização. Atualize e tente de novo.");
        await AssertRecusaAsync(recepcao, concluida, new PedidoDeCobranca(1, "ACobrar"), HttpStatusCode.Conflict,
            "A cobrança desta demanda já está nesta etapa.");
        await AssertRecusaAsync(recepcao, emAtendimento, new PedidoDeCobranca(1, "CobrancaRealizada"), HttpStatusCode.Conflict,
            "Só demandas concluídas têm cobrança.");
        await AssertRecusaAsync(recepcao, concluida, new PedidoDeCobranca(1, "Paga"), HttpStatusCode.BadRequest, null);
        // "Fiz cobrança" saiu (27/10/2026): a etapa não é mais aceita
        await AssertRecusaAsync(recepcao, concluida, new PedidoDeCobranca(1, "CobrancaFeita"), HttpStatusCode.BadRequest, null);
        await AssertRecusaAsync(recepcao, concluida, new PedidoDeCobranca(1, null), HttpStatusCode.BadRequest, null);

        Assert.Empty(await DemandasDeTeste.EventosAsync(_conexao, concluida));
        Assert.Equal(1, (await DemandasDeTeste.LerAsync(_conexao, concluida)).Versao);
    }

    [Fact]
    public async Task Mesma_chave_reenviada_muda_uma_vez_so()
    {
        // RN-14
        using var recepcao = await EntrarAsync(PerfilUsuario.Recepcao);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id, StatusDemanda.Concluida, _criador.Id);
        var pedido = new PedidoDeCobranca(1, "CobrancaRealizada", Guid.NewGuid().ToString());

        var primeira = await PassoAsync(recepcao, RotasDeDemandas.Cobranca(numero), pedido);
        var repetida = await PassoAsync(recepcao, RotasDeDemandas.Cobranca(numero), pedido);

        Assert.Equal(primeira, repetida);
        Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));
    }

    private Task<SessaoDeTeste> EntrarAsync(PerfilUsuario perfil) => ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil);

    private async Task<(SessaoDeTeste Sessao, ConexaoDeTeste Conexao)> ConectarAsync(PerfilUsuario perfil)
    {
        var sessao = await EntrarAsync(perfil);
        _sessoes.Add(sessao);
        var conexao = await ConexaoDeTeste.AbrirAsync(_fabrica, sessao.Cliente);
        _conexoes.Add(conexao);
        return (sessao, conexao);
    }

    private static async Task<DemandaDto> PassoAsync(SessaoDeTeste sessao, string rota, object corpo)
    {
        using var resposta = await sessao.Cliente.PostarAsync(rota, corpo);
        return await ClienteDaApi.LerAsync<DemandaDto>(resposta);
    }

    private static async Task AssertRecusaAsync(
        SessaoDeTeste sessao, int numero, PedidoDeCobranca pedido, HttpStatusCode esperado, string? mensagem)
    {
        using var resposta = await sessao.Cliente.PostarAsync(RotasDeDemandas.Cobranca(numero), pedido);
        Assert.Equal(esperado, resposta.StatusCode);
        if (mensagem is not null)
        {
            Assert.Equal(mensagem, await DemandasDeTeste.MensagemAsync(resposta));
        }
    }
}
