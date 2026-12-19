using CentralTI.Application.Alertas;
using CentralTI.Application.Portas;
using CentralTI.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace CentralTI.Infrastructure.Persistence.Repositorios;

internal sealed class RepositorioDeAlertas(CentralTIDbContext banco) : IRepositorioDeAlertas
{
    public async Task<IReadOnlyList<int>> DestinatariosAsync(int numero, DateTimeOffset agora, CancellationToken cancelamento) =>
        await banco.Set<Usuario>().AsNoTracking()
            // Atendente (RN-02), como em Permissoes.EhAtendente, escrito aqui para o banco filtrar.
            .Where(u => u.Ativo && (u.Perfil == PerfilUsuario.Tecnico || (u.Perfil == PerfilUsuario.Administrador && u.AtendeDemandas)))
            .Where(u => !banco.Set<AlertaTecnico>().Any(a => a.DemandaId == numero && a.TecnicoId == u.Id && a.LembrarAte > agora))
            // Ocupado = tem demanda em atendimento: não recebe alertas (ajuste de 26/10/2026). Volta a receber na
            // repetição seguinte depois de concluir, ou quando a demanda dele é devolvida ou cancelada.
            .Where(u => !banco.Set<Demanda>().Any(d => d.Status == StatusDemanda.EmAtendimento && d.ResponsavelId == u.Id))
            .Select(u => u.Id)
            .ToListAsync(cancelamento);

    public async Task<IReadOnlyList<RepeticaoVencida>> RepeticoesVencidasAsync(DateTimeOffset agora, CancellationToken cancelamento) =>
        await banco.Set<Demanda>().AsNoTracking()
            .Where(d => d.Status == StatusDemanda.AguardandoAtendimento && d.ProximoAlertaEm <= agora)
            .OrderBy(d => d.ProximoAlertaEm).ThenBy(d => d.Id)
            .Select(d => new RepeticaoVencida(
                new DemandaParaAlerta(d.Id, d.Versao, d.Titulo, d.Solicitante, d.Empresa, d.CriadaEm, d.Descricao, d.Local, d.Contato),
                d.ProximoAlertaEm!.Value))
            .ToListAsync(cancelamento);

    public async Task<bool> ReagendarAsync(int numero, DateTimeOffset prevista, DateTimeOffset proxima, CancellationToken cancelamento) =>
        // A repetição prevista basta: sair da fila a apaga (só a demanda aguardando tem uma, ck_demandas_proximo_alerta),
        // e voltar a ela ou mudar o intervalo a troca. Se ainda é a mesma, a demanda não mudou desde a leitura.
        await banco.Set<Demanda>()
            .Where(d => d.Id == numero && d.ProximoAlertaEm == prevista)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.ProximoAlertaEm, proxima), cancelamento) == 1;

    public async Task<IReadOnlyList<LembreteVencido>> LembretesVencidosAsync(DateTimeOffset agora, CancellationToken cancelamento) =>
        await (
            from a in banco.Set<AlertaTecnico>().AsNoTracking()
            join d in banco.Set<Demanda>().AsNoTracking() on a.DemandaId equals d.Id
            where a.LembrarAte <= agora
            orderby a.LembrarAte, a.DemandaId, a.TecnicoId
            select new LembreteVencido(
                a.TecnicoId,
                a.LembrarAte,
                new DemandaParaAlerta(d.Id, d.Versao, d.Titulo, d.Solicitante, d.Empresa, d.CriadaEm, d.Descricao, d.Local, d.Contato),
                d.Status,
                d.ProximoAlertaEm))
            .ToListAsync(cancelamento);

    public async Task<bool> EncerrarLembreteAsync(int numero, int tecnicoId, DateTimeOffset lembrarAte, CancellationToken cancelamento) =>
        await banco.Set<AlertaTecnico>()
            .Where(a => a.DemandaId == numero && a.TecnicoId == tecnicoId && a.LembrarAte == lembrarAte)
            .ExecuteDeleteAsync(cancelamento) == 1;

    public Task LembrarAsync(int numero, int tecnicoId, DateTimeOffset ate, CancellationToken cancelamento) =>
        banco.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO alertas_tecnico (demanda_id, tecnico_id, lembrar_ate) VALUES ({numero}, {tecnicoId}, {ate})
             ON CONFLICT (demanda_id, tecnico_id) DO UPDATE SET lembrar_ate = EXCLUDED.lembrar_ate
             """,
            cancelamento);
}
