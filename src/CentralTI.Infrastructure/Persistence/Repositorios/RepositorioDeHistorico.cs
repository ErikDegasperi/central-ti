using CentralTI.Application.Portas;
using CentralTI.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace CentralTI.Infrastructure.Persistence.Repositorios;

internal sealed class RepositorioDeHistorico(CentralTIDbContext banco) : IRepositorioDeHistorico
{
    public void Adicionar(HistoricoEvento evento) => banco.Add(evento);

    public Task<HistoricoEvento?> ObterPorChaveAsync(string chaveIdempotencia, CancellationToken cancelamento) =>
        banco.Set<HistoricoEvento>().AsNoTracking()
            .SingleOrDefaultAsync(e => e.ChaveIdempotencia == chaveIdempotencia, cancelamento);
}
