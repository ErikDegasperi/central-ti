using System.Net;
using CentralTI.Contracts.Demandas;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Demandas;

/// <summary>Fila do painel (RN-38): Aguardando atendimento e Em atendimento, por ordem de chegada.</summary>
public sealed class FilaTests(BancoDeTestes banco) : IAsyncLifetime
{
    private string _conexao = "";
    private FabricaApi _fabrica = null!;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao);
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();

    [Fact]
    public async Task Fila_separa_aguardando_e_em_atendimento_por_ordem_de_chegada_e_deixa_de_fora_as_encerradas()
    {
        var criador = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico, nome: "Técnico da Fila");
        var primeira = await DemandasDeTeste.CriarAsync(_conexao, criador.Id);
        var emAtendimento = await DemandasDeTeste.CriarAsync(_conexao, criador.Id, StatusDemanda.EmAtendimento, tecnico.Id);
        var terceira = await DemandasDeTeste.CriarAsync(_conexao, criador.Id);
        var concluida = await DemandasDeTeste.CriarAsync(_conexao, criador.Id, StatusDemanda.Concluida, tecnico.Id);
        var cancelada = await DemandasDeTeste.CriarAsync(_conexao, criador.Id, StatusDemanda.Cancelada);
        var minhas = new HashSet<int> { primeira, emAtendimento, terceira, concluida, cancelada };
        using var sessao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);

        using var resposta = await sessao.Cliente.GetAsync(RotasDeDemandas.Fila);
        var fila = await ClienteDaApi.LerAsync<FilaDto>(resposta);

        Assert.Equal([primeira, terceira], fila.Aguardando.Select(d => d.Numero).Where(minhas.Contains));
        var atendida = Assert.Single(fila.EmAtendimento, d => minhas.Contains(d.Numero));
        Assert.Equal((emAtendimento, "Técnico da Fila"), (atendida.Numero, atendida.Responsavel?.Nome));
        Assert.All(fila.Aguardando, d => Assert.Equal("AguardandoAtendimento", d.Status));
        Assert.All(fila.EmAtendimento, d => Assert.Equal("EmAtendimento", d.Status));
        Assert.Equal(fila.Aguardando.OrderBy(d => d.CriadaEm).ThenBy(d => d.Numero), fila.Aguardando);
    }

    [Theory]
    [InlineData(PerfilUsuario.Recepcao, false)]
    [InlineData(PerfilUsuario.Tecnico, false)]
    [InlineData(PerfilUsuario.Administrador, false)]
    [InlineData(PerfilUsuario.Administrador, true)]
    public async Task Todos_os_perfis_veem_a_fila(PerfilUsuario perfil, bool atendeDemandas)
    {
        using var sessao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil, atendeDemandas);

        using var resposta = await sessao.Cliente.GetAsync(RotasDeDemandas.Fila);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task Sem_sessao_nao_ve_a_fila()
    {
        using var cliente = ClienteDaApi.Criar(_fabrica);

        using var resposta = await cliente.GetAsync(RotasDeDemandas.Fila);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }
}
