using System.Net;
using System.Net.Http.Json;
using CentralTI.Contracts.Configuracao;
using CentralTI.Contracts.Demandas;
using CentralTI.Contracts.TempoReal;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;

namespace CentralTI.IntegrationTests.Alertas;

/// <summary>
/// O intervalo de repetição (§3.2, ALR-10): só o administrador altera (matriz em MatrizDePermissoesTests), de 1 a
/// 60 minutos, com evento no histórico administrativo. O intervalo é global: estes testes usam o banco do grupo
/// <see cref="AlertasDeTeste.Grupo"/>.
/// </summary>
[Collection(AlertasDeTeste.Grupo)]
public sealed class IntervaloDeRepeticaoTests(BancoDeTestes banco) : IAsyncLifetime
{
    private static readonly DateTimeOffset Inicio =
        new(DateTimeOffset.UtcNow.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, TimeSpan.Zero);

    private readonly RelogioDeTeste _relogio = new(Inicio);
    private string _conexao = "";
    private FabricaApi _fabrica = null!;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoDoGrupoAsync(AlertasDeTeste.Grupo);
        await AlertasDeTeste.DefinirIntervaloAsync(_conexao, 5);
        _fabrica = new FabricaApi(_conexao, _relogio);
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();

    [Fact]
    public async Task Administrador_altera_o_intervalo_com_evento_e_as_repeticoes_seguintes_seguem_o_novo()
    {
        // ALR-10, RN-53. A demanda já aguardando (repetição prevista para os 5:00) passa a repetir em até 2 minutos.
        using var administrador = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Administrador);
        using var tecnico = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);
        await using var conexao = await ConexaoDeTeste.AbrirAsync(_fabrica, tecnico.Cliente);
        Assert.Equal(new ConfiguracaoDto(5), await LerAsync(administrador));
        var numero = await CriarAsync(administrador, Inicio);

        _relogio.Agora = Inicio.AddMinutes(1);
        using var alteracao = await administrador.Cliente.PutAsync(RotasDeConfiguracao.Base, new PedidoDeConfiguracao(2));

        Assert.Equal(new ConfiguracaoDto(2), await ClienteDaApi.LerAsync<ConfiguracaoDto>(alteracao));
        Assert.Equal(new ConfiguracaoDto(2), await LerAsync(administrador));
        Assert.Equal(Inicio.AddMinutes(3), await AlertasDeTeste.ProximoAlertaAsync(_conexao, numero));
        var evento = Assert.Single(await EventosDeConfiguracaoAsync(administrador.Usuario.Id));
        Assert.Equal((PerfilUsuario.Administrador, Inicio.AddMinutes(1)), (evento.UsuarioPerfil!.Value, evento.OcorridoEm));
        Assert.Equal("""{"de": 5, "para": 2, "chave": "IntervaloRepeticaoMinutos"}""", evento.Dados);
        var gravada = await LerConfiguracaoAsync();
        Assert.Equal(("2", administrador.Usuario.Id, Inicio.AddMinutes(1)), (gravada.Valor, gravada.AlteradoPorId!.Value, gravada.AlteradoEm));

        foreach (var minuto in new[] { 3, 4, 5, 7 })
        {
            await AlertasDeTeste.ProcessarAsync(_fabrica, _relogio, Inicio.AddMinutes(minuto));
        }

        await ConexaoDeTeste.SincronizarAsync(_fabrica, conexao);
        Assert.Equal(3, conexao.AlertasDa(numero).Count(a => a.Origem == OrigensDoAlerta.Repeticao)); // 3:00, 5:00 e 7:00

        // Sem mudança, nada é gravado; aumentar o intervalo não adia a repetição já prevista (9:00).
        using var igual = await administrador.Cliente.PutAsync(RotasDeConfiguracao.Base, new PedidoDeConfiguracao(2));
        igual.EnsureSuccessStatusCode();
        Assert.Single(await EventosDeConfiguracaoAsync(administrador.Usuario.Id));
        using var maior = await administrador.Cliente.PutAsync(RotasDeConfiguracao.Base, new PedidoDeConfiguracao(30));
        maior.EnsureSuccessStatusCode();
        Assert.Equal(Inicio.AddMinutes(9), await AlertasDeTeste.ProximoAlertaAsync(_conexao, numero));
    }

    [Theory]
    [InlineData(0, "O intervalo de repetição vai de 1 a 60 minutos.")]
    [InlineData(61, "O intervalo de repetição vai de 1 a 60 minutos.")]
    [InlineData(-5, "O intervalo de repetição vai de 1 a 60 minutos.")]
    [InlineData(null, "Informe o intervalo de repetição, em minutos.")]
    public async Task Intervalo_fora_de_1_a_60_minutos_e_recusado_e_nada_muda(int? minutos, string mensagem)
    {
        using var administrador = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Administrador);

        using var resposta = await administrador.Cliente.PutAsync(RotasDeConfiguracao.Base, new PedidoDeConfiguracao(minutos));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var erros = await resposta.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ValidationProblemDetails>(Cancelamento);
        Assert.Equal([mensagem], erros!.Errors["intervaloRepeticaoMinutos"]);
        Assert.Equal(new ConfiguracaoDto(5), await LerAsync(administrador));
        Assert.Empty(await EventosDeConfiguracaoAsync(administrador.Usuario.Id));
    }

    [Fact]
    public async Task Valor_estragado_no_banco_faz_a_repeticao_usar_o_padrao_de_5_minutos()
    {
        // Só a aplicação grava o intervalo; se alguém o estragar direto no banco, a repetição não para.
        using var administrador = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Administrador);
        await UsuariosDeTeste.ExecutarAsync(_conexao, "update configuracoes set valor = 'cinco' where chave = 'IntervaloRepeticaoMinutos'");

        Assert.Equal(new ConfiguracaoDto(5), await LerAsync(administrador));
        var numero = await CriarAsync(administrador, Inicio);
        Assert.Equal(Inicio.AddMinutes(5), await AlertasDeTeste.ProximoAlertaAsync(_conexao, numero));
    }

    // ---------- Apoio ----------

    private static async Task<ConfiguracaoDto> LerAsync(SessaoDeTeste sessao)
    {
        using var resposta = await sessao.Cliente.GetAsync(RotasDeConfiguracao.Base);
        return await ClienteDaApi.LerAsync<ConfiguracaoDto>(resposta);
    }

    private async Task<int> CriarAsync(SessaoDeTeste sessao, DateTimeOffset em)
    {
        _relogio.Agora = em;
        using var resposta = await sessao.Cliente.PostarAsync(RotasDeDemandas.Base, new PedidoDeNovaDemanda("Monitor", null, "Rui", "Compras"));
        return (await ClienteDaApi.LerAsync<DemandaDto>(resposta)).Numero;
    }

    private async Task<List<HistoricoEvento>> EventosDeConfiguracaoAsync(int administradorId)
    {
        await using var contexto = UsuariosDeTeste.Contexto(_conexao);
        return await contexto.Set<HistoricoEvento>().AsNoTracking()
            .Where(e => e.Tipo == TipoEvento.ConfiguracaoAlterada && e.UsuarioId == administradorId)
            .OrderBy(e => e.Id)
            .ToListAsync(Cancelamento);
    }

    private async Task<Configuracao> LerConfiguracaoAsync()
    {
        await using var contexto = UsuariosDeTeste.Contexto(_conexao);
        return await contexto.Set<Configuracao>().AsNoTracking()
            .SingleAsync(c => c.Chave == ChavesConfiguracao.IntervaloRepeticaoMinutos, Cancelamento);
    }
}
