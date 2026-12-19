using System.Collections.Concurrent;
using System.Diagnostics;
using CentralTI.Contracts.Demandas;
using CentralTI.Contracts.TempoReal;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.SignalR.Client;

namespace CentralTI.IntegrationTests.Alertas;

/// <summary>
/// NF-01 (Etapa 13): latência do alerta com muitos atendentes conectados. O volume real (Q30) não foi informado;
/// o teste usa 50 atendentes, mais do que uma equipe interna de TI costuma ter. Mede do envio do pedido de criação
/// até a chegada do alerta em cada conexão (servidor, banco e WebSocket reais; rede local fora da conta).
/// </summary>
public sealed class LatenciaTests(BancoDeTestes banco) : IAsyncLifetime
{
    private const int Atendentes = 50;
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(2);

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

    [Fact]
    public async Task Com_50_atendentes_conectados_95_por_cento_recebem_o_alerta_em_ate_2_segundos()
    {
        var relogio = Stopwatch.StartNew();
        var chegadas = new ConcurrentDictionary<int, TimeSpan>();
        var numero = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var todos = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        for (var i = 0; i < Atendentes; i++)
        {
            var indice = i;
            var sessao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);
            _sessoes.Add(sessao);
            var conexao = await ConexaoDeTeste.AbrirAsync(_fabrica, sessao.Cliente);
            _conexoes.Add(conexao);
            conexao.Conexao.On<AlertaDto>(EventosDeTempoReal.Alerta, async alerta =>
            {
                if (alerta.Numero == await numero.Task && chegadas.TryAdd(indice, relogio.Elapsed) && chegadas.Count == Atendentes)
                {
                    todos.TrySetResult();
                }
            });
        }

        var recepcao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Recepcao);
        _sessoes.Add(recepcao);

        var envio = relogio.Elapsed;
        using var resposta = await recepcao.Cliente.PostarAsync(
            RotasDeDemandas.Base, new PedidoDeNovaDemanda("Teste de carga", null, "Carga", "Empresa de teste"));
        numero.SetResult((await ClienteDaApi.LerAsync<DemandaDto>(resposta)).Numero);
        await todos.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        var latencias = chegadas.Values.Select(c => c - envio).Order().ToList();
        var percentil95 = latencias[(int)Math.Ceiling(latencias.Count * 0.95) - 1];
        TestContext.Current.SendDiagnosticMessage(
            $"NF-01: {Atendentes} atendentes; mediana {latencias[latencias.Count / 2].TotalMilliseconds:0} ms; " +
            $"95% em até {percentil95.TotalMilliseconds:0} ms; máximo {latencias[^1].TotalMilliseconds:0} ms.");
        Assert.True(percentil95 <= Limite, $"95% dos alertas em {percentil95.TotalMilliseconds:0} ms (limite: 2 s).");
    }
}
