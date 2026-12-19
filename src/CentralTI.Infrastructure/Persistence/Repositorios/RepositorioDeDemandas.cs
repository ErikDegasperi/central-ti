using CentralTI.Application.Demandas;
using CentralTI.Application.Portas;
using CentralTI.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace CentralTI.Infrastructure.Persistence.Repositorios;

/// <summary>
/// Cada transição é um único <c>UPDATE ... WHERE</c> com o estado esperado. No PostgreSQL, duas transições
/// simultâneas na mesma demanda se enfileiram no bloqueio da linha; a segunda reavalia o WHERE sobre a
/// versão já gravada pela primeira e não altera nada. Assim, nunca há dois responsáveis (RN-09).
/// </summary>
internal sealed class RepositorioDeDemandas(CentralTIDbContext banco) : IRepositorioDeDemandas
{
    public void Adicionar(Demanda demanda) => banco.Add(demanda);

    public async Task<bool> AssumirAsync(int numero, int responsavelId, DateTimeOffset agora, CancellationToken cancelamento) =>
        await banco.Set<Demanda>()
            .Where(d => d.Id == numero && d.Status == StatusDemanda.AguardandoAtendimento)
            .ExecuteUpdateAsync(s => s
                .SetProperty(d => d.Status, StatusDemanda.EmAtendimento)
                .SetProperty(d => d.ResponsavelId, responsavelId)
                .SetProperty(d => d.AssumidaEm, agora)
                .SetProperty(d => d.ProximoAlertaEm, (DateTimeOffset?)null)
                .SetProperty(d => d.Versao, d => d.Versao + 1), cancelamento) == 1;

    public async Task<bool> ConcluirAsync(
        int numero, int versao, int executorId, DateTimeOffset agora, decimal? valor, string? solucao,
        CancellationToken cancelamento) =>
        await banco.Set<Demanda>()
            .Where(d => d.Id == numero && d.Status == StatusDemanda.EmAtendimento && d.Versao == versao)
            .ExecuteUpdateAsync(s => s
                .SetProperty(d => d.Status, StatusDemanda.Concluida)
                .SetProperty(d => d.EncerradaEm, agora)
                .SetProperty(d => d.EncerradaPorId, executorId)
                .SetProperty(d => d.Valor, valor)
                .SetProperty(d => d.Solucao, solucao)
                .SetProperty(d => d.Cobranca, EtapaDaCobranca.ACobrar)
                .SetProperty(d => d.Versao, d => d.Versao + 1), cancelamento) == 1;

    public async Task<bool> MudarCobrancaAsync(int numero, int versao, EtapaDaCobranca etapa, CancellationToken cancelamento) =>
        await banco.Set<Demanda>()
            .Where(d => d.Id == numero && d.Status == StatusDemanda.Concluida && d.Versao == versao)
            .ExecuteUpdateAsync(s => s
                .SetProperty(d => d.Cobranca, etapa)
                .SetProperty(d => d.Versao, d => d.Versao + 1), cancelamento) == 1;

    public async Task<bool> DevolverAsync(int numero, int versao, DateTimeOffset proximoAlertaEm, CancellationToken cancelamento)
    {
        var devolvida = await banco.Set<Demanda>()
            .Where(d => d.Id == numero && d.Status == StatusDemanda.EmAtendimento && d.Versao == versao)
            .ExecuteUpdateAsync(s => s
                .SetProperty(d => d.Status, StatusDemanda.AguardandoAtendimento)
                .SetProperty(d => d.ResponsavelId, (int?)null)
                .SetProperty(d => d.AssumidaEm, (DateTimeOffset?)null)
                .SetProperty(d => d.ProximoAlertaEm, proximoAlertaEm)
                .SetProperty(d => d.Versao, d => d.Versao + 1), cancelamento) == 1;

        if (devolvida)
        {
            // S13: a devolução descarta os "Lembrar em 1 hora" desta demanda; todos voltam a ser alertados.
            await banco.Set<AlertaTecnico>().Where(a => a.DemandaId == numero).ExecuteDeleteAsync(cancelamento);
        }

        return devolvida;
    }

    public async Task<bool> EditarAsync(int numero, int versao, DadosDaDemanda dados, CancellationToken cancelamento) =>
        await banco.Set<Demanda>()
            .Where(d => d.Id == numero
                && (d.Status == StatusDemanda.AguardandoAtendimento || d.Status == StatusDemanda.EmAtendimento)
                && d.Versao == versao)
            .ExecuteUpdateAsync(s => s
                .SetProperty(d => d.Titulo, dados.Titulo)
                .SetProperty(d => d.Descricao, dados.Descricao)
                .SetProperty(d => d.Solicitante, dados.Solicitante)
                .SetProperty(d => d.Empresa, dados.Empresa)
                .SetProperty(d => d.Local, dados.Local)
                .SetProperty(d => d.Contato, dados.Contato)
                .SetProperty(d => d.Versao, d => d.Versao + 1), cancelamento) == 1;

    public async Task<bool> CancelarAsync(int numero, int versao, int executorId, DateTimeOffset agora, CancellationToken cancelamento) =>
        await banco.Set<Demanda>()
            .Where(d => d.Id == numero
                && (d.Status == StatusDemanda.AguardandoAtendimento || d.Status == StatusDemanda.EmAtendimento)
                && d.Versao == versao)
            .ExecuteUpdateAsync(s => s
                .SetProperty(d => d.Status, StatusDemanda.Cancelada)
                .SetProperty(d => d.EncerradaEm, agora)
                .SetProperty(d => d.EncerradaPorId, executorId)
                .SetProperty(d => d.ProximoAlertaEm, (DateTimeOffset?)null)
                .SetProperty(d => d.Versao, d => d.Versao + 1), cancelamento) == 1;

    public async Task<bool> TravarAguardandoAsync(int numero, CancellationToken cancelamento)
    {
        // FOR SHARE: as transições (UPDATE) esperam o fim desta transação, mas outras respostas não. Se uma
        // transição gravou antes, o PostgreSQL relê a linha já alterada, e a resposta vê o estado novo.
        var status = await banco.Database
            .SqlQuery<string>($"SELECT status AS \"Value\" FROM demandas WHERE id = {numero} FOR SHARE")
            .ToListAsync(cancelamento);
        return status is [nameof(StatusDemanda.AguardandoAtendimento)];
    }
}
