using System.Net;
using CentralTI.Contracts.Demandas;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Demandas;

/// <summary>T2 — Assumir, pela API real, com PostgreSQL real. As disputas simultâneas estão em <see cref="ConcorrenciaTests"/>.</summary>
public sealed class AssumirTests(BancoDeTestes banco) : IAsyncLifetime
{
    private string _conexao = "";
    private FabricaApi _fabrica = null!;
    private Usuario _recepcao = null!;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao);
        _recepcao = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();

    [Theory]
    [InlineData(PerfilUsuario.Tecnico, false)]
    [InlineData(PerfilUsuario.Administrador, true)]
    public async Task Atendente_assume_e_fica_responsavel_com_o_evento_de_aceite(PerfilUsuario perfil, bool atendeDemandas)
    {
        var numero = await NovaAsync();
        using var atendente = await EntrarComoAsync(perfil, atendeDemandas);
        var antes = DateTimeOffset.UtcNow;

        using var resposta = await atendente.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), corpo: null);

        var assumida = await ClienteDaApi.LerAsync<DemandaDto>(resposta);
        Assert.Equal("EmAtendimento", assumida.Status);
        Assert.Equal(new UsuarioResumoDto(atendente.Usuario.Id, atendente.Usuario.Nome), assumida.Responsavel);
        Assert.InRange(assumida.AssumidaEm!.Value, antes.AddSeconds(-5), DateTimeOffset.UtcNow.AddSeconds(5));
        Assert.Equal(2, assumida.Versao);

        var evento = Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));
        Assert.Equal(TipoEvento.Aceite, evento.Tipo);
        Assert.Equal((atendente.Usuario.Id, atendente.Usuario.Nome, perfil), (evento.UsuarioId, evento.UsuarioNome, evento.UsuarioPerfil));
        Assert.Equal((StatusDemanda.AguardandoAtendimento, StatusDemanda.EmAtendimento), (evento.StatusAnterior, evento.StatusNovo));
        Assert.Equal(assumida.AssumidaEm, evento.OcorridoEm);
    }

    [Theory]
    [InlineData(PerfilUsuario.Recepcao, false)]
    [InlineData(PerfilUsuario.Administrador, false)]
    public async Task Recepcao_e_administrador_que_nao_atende_nao_assumem(PerfilUsuario perfil, bool atendeDemandas)
    {
        // CA-03 (recepção) e RN-02 (administrador sem "Atende demandas")
        var numero = await NovaAsync();
        using var sessao = await EntrarComoAsync(perfil, atendeDemandas);

        using var resposta = await sessao.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), corpo: null);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.Equal(StatusDemanda.AguardandoAtendimento, (await DemandasDeTeste.LerAsync(_conexao, numero)).Status);
        Assert.Empty(await DemandasDeTeste.EventosAsync(_conexao, numero));
    }

    [Fact]
    public async Task Quem_chega_depois_ve_quem_assumiu_e_nada_muda()
    {
        // RN-22, CONC-01 (em sequência; a versão simultânea está nos testes de concorrência)
        var numero = await NovaAsync();
        using var primeiro = await EntrarComoAsync(PerfilUsuario.Tecnico, nome: "Primeiro Técnico");
        using var segundo = await EntrarComoAsync(PerfilUsuario.Tecnico);
        using (var aceite = await primeiro.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), corpo: null))
        {
            aceite.EnsureSuccessStatusCode();
        }

        using var resposta = await segundo.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), corpo: null);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal("Esta demanda já foi assumida por Primeiro Técnico.", await DemandasDeTeste.MensagemAsync(resposta));
        Assert.Equal(primeiro.Usuario.Id, (await DemandasDeTeste.LerAsync(_conexao, numero)).ResponsavelId);
        Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));
    }

    [Fact]
    public async Task Assumir_de_novo_sem_chave_responde_que_ja_e_sua()
    {
        // CONC-06: "a segunda resposta é igual (mesma chave) ou 'já é sua'"
        var numero = await NovaAsync();
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        using (var aceite = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), corpo: null))
        {
            aceite.EnsureSuccessStatusCode();
        }

        using var resposta = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), corpo: null);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal("Esta demanda já está com você.", await DemandasDeTeste.MensagemAsync(resposta));
        Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));
    }

    [Fact]
    public async Task Mesma_chave_reenviada_e_aplicada_uma_vez_e_a_resposta_se_repete()
    {
        // CA-15, CONC-08 (em sequência)
        var numero = await NovaAsync();
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        var pedido = new PedidoDeAssumir(Guid.NewGuid().ToString());

        using var primeira = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), pedido);
        using var segunda = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), pedido);

        Assert.Equal(await ClienteDaApi.LerAsync<DemandaDto>(primeira), await ClienteDaApi.LerAsync<DemandaDto>(segunda));
        var evento = Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));
        Assert.Equal(pedido.ChaveIdempotencia, evento.ChaveIdempotencia);
    }

    [Fact]
    public async Task Chave_ja_usada_em_outra_acao_ou_por_outro_usuario_e_recusada()
    {
        var primeira = await NovaAsync();
        var segunda = await NovaAsync();
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        using var outro = await EntrarComoAsync(PerfilUsuario.Tecnico);
        var pedido = new PedidoDeAssumir(Guid.NewGuid().ToString());
        using (var aceite = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Assumir(primeira), pedido))
        {
            aceite.EnsureSuccessStatusCode();
        }

        using var outraDemanda = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Assumir(segunda), pedido);
        using var outroUsuario = await outro.Cliente.PostarAsync(RotasDeDemandas.Assumir(primeira), pedido);

        foreach (var resposta in new[] { outraDemanda, outroUsuario })
        {
            Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
            Assert.Equal("Esta chave de idempotência já foi usada em outra ação.", await DemandasDeTeste.MensagemAsync(resposta));
        }

        Assert.Equal(StatusDemanda.AguardandoAtendimento, (await DemandasDeTeste.LerAsync(_conexao, segunda)).Status);
    }

    [Theory]
    [InlineData(StatusDemanda.Concluida)]
    [InlineData(StatusDemanda.Cancelada)]
    public async Task Demanda_encerrada_nao_esta_mais_disponivel(StatusDemanda status)
    {
        // RN-26
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, _recepcao.Id, status,
            responsavelId: status == StatusDemanda.Concluida ? tecnico.Usuario.Id : null);

        using var resposta = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), corpo: null);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal("Esta demanda não está mais disponível.", await DemandasDeTeste.MensagemAsync(resposta));
        Assert.Equal(status, (await DemandasDeTeste.LerAsync(_conexao, numero)).Status);
    }

    [Fact]
    public async Task Demanda_inexistente_responde_404()
    {
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);

        using var resposta = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Assumir(int.MaxValue), corpo: null);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    private Task<SessaoDeTeste> EntrarComoAsync(PerfilUsuario perfil, bool atendeDemandas = false, string? nome = null) =>
        ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil, atendeDemandas, nome);

    private Task<int> NovaAsync() => DemandasDeTeste.CriarAsync(_conexao, _recepcao.Id);
}
