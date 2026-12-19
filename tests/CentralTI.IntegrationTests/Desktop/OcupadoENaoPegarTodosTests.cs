using CentralTI.Contracts.Demandas;
using CentralTI.Desktop.Alertas;
using CentralTI.Desktop.Atendimento;
using CentralTI.Desktop.Servidor;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Desktop;

/// <summary>
/// Ajustes pedidos pelo usuário em 26/10/2026, no núcleo do app contra a API real: ao assumir, os outros pop-ups do
/// técnico fecham (ele fica ocupado e não recebe alertas até concluir), e "Não pegar todos" responde a cada um.
/// </summary>
public sealed class OcupadoENaoPegarTodosTests(BancoDeTestes banco) : IAsyncLifetime
{
    private readonly List<IAsyncDisposable> _apps = [];
    private readonly List<IDisposable> _sessoes = [];
    private string _conexao = "";
    private FabricaApi _fabrica = null!;
    private SessaoDeTeste _recepcao = null!;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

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
    public async Task Ao_assumir_pelo_pop_up_os_outros_pop_ups_fecham()
    {
        var (tecnico, app) = await AbrirAppAsync();
        var (a, b, c) = (await CriarAsync(), await CriarAsync(), await CriarAsync());
        await EsperarAlertasAsync(app, a, b, c);

        var desfecho = await app.Sessao.ExecutarAsync(a, AcaoDoAlerta.Assumir);

        Assert.True(desfecho.Aceita);
        await AppDeTeste.EsperarAsync(() => app.FechamentosDa(b) == 1 && app.FechamentosDa(c) == 1, "os outros pop-ups fecharem");
        Assert.Equal(tecnico.Id, (await DemandasDeTeste.LerAsync(_conexao, a)).ResponsavelId);
    }

    [Fact]
    public async Task Ao_assumir_pelo_painel_os_pop_ups_do_app_fecham_e_nao_chega_alerta_novo()
    {
        // O mesmo técnico assume no navegador: o app dele também fica sem pop-ups, e a demanda nova não o alerta.
        var (tecnico, app) = await AbrirAppAsync();
        var (a, b) = (await CriarAsync(), await CriarAsync());
        await EsperarAlertasAsync(app, a, b);
        using var painel = ClienteDaApi.Criar(_fabrica);
        await painel.EntrarComSucessoAsync(tecnico.Login);

        using (var resposta = await painel.PostarAsync(RotasDeDemandas.Assumir(a), corpo: null))
        {
            resposta.EnsureSuccessStatusCode();
        }

        await AppDeTeste.EsperarAsync(() => app.FechamentosDa(b) == 1, "o pop-up da outra demanda fechar");
        var nova = await CriarAsync();
        await app.SincronizarAsync(_fabrica);
        Assert.Empty(app.ApresentacoesDa(nova));
    }

    [Fact]
    public async Task Nao_pegar_todos_responde_a_cada_pop_up_aberto_e_so_a_eles()
    {
        var (tecnico, app) = await AbrirAppAsync();
        var (a, b, c) = (await CriarAsync(), await CriarAsync(), await CriarAsync());
        await EsperarAlertasAsync(app, a, b, c);
        using var outro = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);
        using (var resposta = await outro.Cliente.PostarAsync(RotasDeDemandas.Assumir(b), corpo: null))
        {
            resposta.EnsureSuccessStatusCode();
        }

        await AppDeTeste.EsperarAsync(() => app.FechamentosDa(b) == 1, "o pop-up da demanda assumida por outro fechar");

        var desfechos = await app.Sessao.NaoPegarTodosAsync().WaitAsync(TimeSpan.FromSeconds(10), Cancelamento);

        Assert.Equal([a, c], desfechos.Select(d => d.Numero).Order());
        Assert.All(desfechos, d => Assert.Equal(new DesfechoDaAcao(null, FimDoPopup.FecharJa, Aceita: true), d.Desfecho));
        foreach (var numero in new[] { a, c })
        {
            Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero),
                e => e.Tipo == TipoEvento.NaoPegar && e.UsuarioId == tecnico.Id);
        }

        Assert.DoesNotContain(await DemandasDeTeste.EventosAsync(_conexao, b), e => e.Tipo == TipoEvento.NaoPegar);
    }

    [Fact]
    public async Task Nao_pegar_todos_sem_conexao_nao_envia_nada()
    {
        // RN-36: como em cada pop-up.
        var (_, app) = await AbrirAppAsync();
        var a = await CriarAsync();
        await EsperarAlertasAsync(app, a);
        app.CairRede();
        await AppDeTeste.EsperarAsync(() => app.Sessao.Estado != EstadoDaConexao.Conectado, "o app perceber a queda");

        var desfechos = await app.Sessao.NaoPegarTodosAsync();

        Assert.Equal([(a, new DesfechoDaAcao(SessaoDeAtendimento.SemConexao, FimDoPopup.ManterAberto))], desfechos);
        Assert.Equal(0, app.Rede.ContarPedidos($"POST {RotasDeDemandas.NaoPegar(a)}"));
    }

    // ---------- Apoio ----------

    private async Task<(Usuario Tecnico, AppDeTeste App)> AbrirAppAsync()
    {
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var app = AppDeTeste.Criar(_fabrica);
        _apps.Add(app);
        await app.EntrarAsync(tecnico.Login);
        return (tecnico, app);
    }

    private static Task EsperarAlertasAsync(AppDeTeste app, params int[] numeros) =>
        AppDeTeste.EsperarAsync(() => numeros.All(n => app.ApresentacoesDa(n).Count == 1), "os alertas");

    private async Task<int> CriarAsync()
    {
        using var resposta = await _recepcao.Cliente.PostarAsync(
            RotasDeDemandas.Base, new PedidoDeNovaDemanda("Impressora parada", null, "Maria", "Financeiro"));
        return (await ClienteDaApi.LerAsync<DemandaDto>(resposta)).Numero;
    }
}
