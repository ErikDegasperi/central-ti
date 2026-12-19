using System.Net;
using CentralTI.Contracts.Demandas;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Demandas;

/// <summary>
/// RN-48 / CA-29: o cliente que ficou sem resposta consulta pela chave de idempotência se a sua ação foi registrada,
/// em vez de reenviá-la (<c>GET /api/demandas/{n}/acoes/{chave}</c>).
/// </summary>
public sealed class ConsultaDeAcaoTests(BancoDeTestes banco) : IAsyncLifetime
{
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
        _sessoes.ForEach(s => s.Dispose());
        await _fabrica.DisposeAsync();
    }

    [Theory]
    [InlineData("assumir", "ACEITE")]
    [InlineData("nao-pegar", "NAO_PEGAR")]
    [InlineData("lembrar-em-1-hora", "LEMBRAR_1H")]
    public async Task A_acao_registrada_com_a_chave_aparece_para_quem_a_fez(string acao, string tipo)
    {
        var tecnico = await EntrarAsync(PerfilUsuario.Tecnico);
        var numero = await CriarDemandaAsync();
        var chave = Guid.NewGuid().ToString();
        using (var resposta = await tecnico.Cliente.PostarAsync($"{RotasDeDemandas.Demanda(numero)}/{acao}", new PedidoDeAssumir(chave)))
        {
            resposta.EnsureSuccessStatusCode();
        }

        using var consulta = await tecnico.Cliente.GetAsync(RotasDeDemandas.Acao(numero, chave));

        var registrada = await ClienteDaApi.LerAsync<AcaoRegistradaDto>(consulta);
        var evento = Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero), e => e.ChaveIdempotencia == chave);
        Assert.Equal(new AcaoRegistradaDto(tipo, evento.OcorridoEm), registrada);
    }

    [Fact]
    public async Task Sem_acao_registrada_com_a_chave_responde_404_e_nao_revela_a_acao_dos_outros()
    {
        var tecnico = await EntrarAsync(PerfilUsuario.Tecnico);
        var outro = await EntrarAsync(PerfilUsuario.Tecnico);
        var numero = await CriarDemandaAsync();
        var outraDemanda = await CriarDemandaAsync();
        var chave = Guid.NewGuid().ToString();
        using (var resposta = await tecnico.Cliente.PostarAsync(RotasDeDemandas.NaoPegar(numero), new PedidoDeRespostaAoAlerta(chave)))
        {
            resposta.EnsureSuccessStatusCode();
        }

        // A ação não chegou ao servidor (chave nunca usada), a chave é de outro usuário, ou é de outra demanda.
        string[] rotas = [RotasDeDemandas.Acao(numero, Guid.NewGuid().ToString()), RotasDeDemandas.Acao(outraDemanda, chave)];
        foreach (var rota in rotas)
        {
            using var resposta = await tecnico.Cliente.GetAsync(rota);
            Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        }

        using var doOutro = await outro.Cliente.GetAsync(RotasDeDemandas.Acao(numero, chave));
        Assert.Equal(HttpStatusCode.NotFound, doOutro.StatusCode);
        Assert.Equal("Nenhuma ação sua foi registrada nesta demanda com esta chave.", await DemandasDeTeste.MensagemAsync(doOutro));
    }

    [Fact]
    public async Task Sem_sessao_responde_401()
    {
        using var anonimo = ClienteDaApi.Criar(_fabrica);
        using var resposta = await anonimo.GetAsync(RotasDeDemandas.Acao(1, "qualquer"));
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    private async Task<SessaoDeTeste> EntrarAsync(PerfilUsuario perfil)
    {
        var sessao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil);
        _sessoes.Add(sessao);
        return sessao;
    }

    private async Task<int> CriarDemandaAsync()
    {
        var criador = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
        return await DemandasDeTeste.CriarAsync(_conexao, criador.Id);
    }
}
