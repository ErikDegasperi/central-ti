using CentralTI.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CentralTI.Infrastructure.Persistence.Mapeamento;

internal sealed class AlertaTecnicoMapeamento : IEntityTypeConfiguration<AlertaTecnico>
{
    public void Configure(EntityTypeBuilder<AlertaTecnico> alerta)
    {
        alerta.ToTable("alertas_tecnico");
        alerta.HasKey(a => new { a.DemandaId, a.TecnicoId });

        alerta.HasOne<Demanda>().WithMany().HasForeignKey(a => a.DemandaId).OnDelete(DeleteBehavior.Restrict);
        alerta.HasOne<Usuario>().WithMany().HasForeignKey(a => a.TecnicoId).OnDelete(DeleteBehavior.Restrict);
    }
}
