using CentralTI.Contracts.Demandas;
using CentralTI.Contracts.TempoReal;
using CentralTI.Desktop.Alertas;
using CentralTI.Desktop.Servidor;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Desktop;

/// <summary>
/// O app Windows com o agendador real (repetição e fim do "Lembrar"), com o relógio do servidor controlado pelo
/// teste. No grupo <see cref="AlertasDeTeste.Grupo"/>: a verificação processa todas as demandas do banco.
/// </summary>
[Collection(AlertasDeTeste.Grupo)]
public sealed class AppWindowsRepeticaoTests(BancoDeTestes banco) : IAsyncLifetime
{
    private static readonly DateTimeOffset Inicio =
        new(DateTimeOffset.UtcNow.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, TimeSpan.Zero);

    private readonly RelogioDeTeste _relogio = new(Inicio);
    private string _conexao = "";
    private FabricaApi _fabrica = null!;
    private SessaoDeTeste _recepcao = null!;
    private AppDeTeste? _app;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoDoGrupoAsync(AlertasDeTeste.Grupo);
        await AlertasDeTeste.DefinirIntervaloAsync(_conexao, 5);
        _fabrica = new FabricaApi(_conexao, _relogio);
        _recepcao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Recepcao);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }

        _recepcao.Dispose();
        await _fabrica.DisposeAsync();
    }

    [Fact]
    public async Task Repeticao_vem_no_mesmo_pop_up_com_som_e_o_silencio_corta_so_o_som()
    {
        // RN-24 / ALR-03 (o mesmo pop-up vem para a frente), RN-33 / APP-08 (som também na repetição),
        // RN-34 / CA-26 / APP-09 (silêncio por 1 hora: o pop-up aparece sem som; depois, o som volta),
        // CA-08 (depois de "Não pegar", a repetição seguinte abre o pop-up de novo).
        var relogioDoPc = new RelogioDeTeste(Inicio);
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        _app = AppDeTeste.Criar(_fabrica, relogioDoPc);
        await _app.EntrarAsync(tecnico.Login);
        _relogio.Agora = M(0);
        var numero = await CriarAsync();
        await AppDeTeste.EsperarAsync(() => _app.ApresentacoesDa(numero).Count == 1, "o alerta da criação");

        await RepetirAsync(M(5));
        _app.Sessao.Silencio.SilenciarPor1Hora();
        await RepetirAsync(M(10));
        relogioDoPc.Agora = Inicio + Silencio.Duracao;
        await RepetirAsync(M(15));

        Assert.Equal(
            [(OrigensDoAlerta.Criacao, false, true), (OrigensDoAlerta.Repeticao, true, true),
             (OrigensDoAlerta.Repeticao, true, false), (OrigensDoAlerta.Repeticao, true, true)],
            _app.ApresentacoesDa(numero).Select(a => (a.Alerta.Origem, a.JaAberto, a.TocarSom)));
        Assert.Equal(4, _app.ApresentacoesDa(numero).Select(a => a.Alerta.Id).Distinct().Count());

        var desfecho = await _app.Sessao.ExecutarAsync(numero, AcaoDoAlerta.NaoPegar);
        Assert.Equal(FimDoPopup.FecharJa, desfecho.Fim);
        _app.Sessao.AlertaFechado(numero); // a tela fechou o pop-up
        await RepetirAsync(M(20));

        var ultima = _app.ApresentacoesDa(numero)[^1];
        Assert.Equal((OrigensDoAlerta.Repeticao, false, true), (ultima.Alerta.Origem, ultima.JaAberto, ultima.TocarSom));
    }

    [Fact]
    public async Task Lembrar_que_vence_com_o_app_desconectado_nao_vira_pop_up_so_o_resumo()
    {
        // REC-09 (RN-45, RN-49): nada fica pendente para quando o app voltar; ele vê o resumo, e as repetições
        // seguintes chegam normalmente.
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        _app = AppDeTeste.Criar(_fabrica);
        await _app.EntrarAsync(tecnico.Login);
        _relogio.Agora = M(0);
        var numero = await CriarAsync();
        await AppDeTeste.EsperarAsync(() => _app.ApresentacoesDa(numero).Count == 1, "o alerta da criação");
        _relogio.Agora = M(1);
        Assert.True((await _app.Sessao.ExecutarAsync(numero, AcaoDoAlerta.LembrarEm1Hora)).Aceita);
        _app.Sessao.AlertaFechado(numero);

        _app.CairRede();
        await AlertasDeTeste.ProcessarAsync(_fabrica, _relogio, M(61)); // o "Lembrar" venceu: o alerta não chega a ninguém
        var resumosAntes = _app.Resumos.Count;
        await _app.VoltarRedeAsync();
        await _app.SincronizarAsync(_fabrica);

        Assert.Single(_app.ApresentacoesDa(numero));
        Assert.Equal(resumosAntes + 1, _app.Resumos.Count);

        await RepetirAsync(M(65));
        Assert.Equal((OrigensDoAlerta.Repeticao, false), (_app.ApresentacoesDa(numero)[^1].Alerta.Origem, _app.ApresentacoesDa(numero)[^1].JaAberto));
        Assert.Equal(2, _app.ApresentacoesDa(numero).Count);
    }

    private static DateTimeOffset M(int minutos) => Inicio.AddMinutes(minutos);

    private async Task RepetirAsync(DateTimeOffset agora)
    {
        await AlertasDeTeste.ProcessarAsync(_fabrica, _relogio, agora);
        await _app!.SincronizarAsync(_fabrica);
    }

    private async Task<int> CriarAsync()
    {
        using var resposta = await _recepcao.Cliente.PostarAsync(
            RotasDeDemandas.Base, new PedidoDeNovaDemanda("Monitor sem imagem", null, "João", "Contabilidade"));
        return (await ClienteDaApi.LerAsync<DemandaDto>(resposta)).Numero;
    }
}
