using CentralTI.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CentralTI.Infrastructure.Persistence.Mapeamento;

internal sealed class HistoricoEventoMapeamento : IEntityTypeConfiguration<HistoricoEvento>
{
    public void Configure(EntityTypeBuilder<HistoricoEvento> evento)
    {
        var codigos = CodigosDeEvento.PorTipo;
        var reverso = codigos.ToDictionary(par => par.Value, par => par.Key);
        var conversorTipo = new ValueConverter<TipoEvento, string>(t => codigos[t], s => reverso[s]);

        evento.ToTable("historico_eventos", t =>
        {
            t.HasCheckConstraint("ck_historico_tipo", $"tipo IN ({SqlRestricoes.Lista(codigos.Values)})");
            t.HasCheckConstraint("ck_historico_perfil",
                $"usuario_perfil IS NULL OR usuario_perfil IN ({SqlRestricoes.Lista<PerfilUsuario>()})");
            t.HasCheckConstraint("ck_historico_status_anterior",
                $"status_anterior IS NULL OR status_anterior IN ({SqlRestricoes.Lista<StatusDemanda>()})");
            t.HasCheckConstraint("ck_historico_status_novo",
                $"status_novo IS NULL OR status_novo IN ({SqlRestricoes.Lista<StatusDemanda>()})");
            t.HasCheckConstraint("ck_historico_autor", "usuario_id IS NOT NULL OR usuario_perfil IS NULL");
            t.HasCheckConstraint("ck_historico_dados", "jsonb_typeof(dados) = 'object'");
            t.HasCheckConstraint("ck_historico_chave", "chave_idempotencia IS NULL OR char_length(chave_idempotencia) > 0");
        });

        evento.HasKey(e => e.Id);
        evento.Property(e => e.Tipo).HasConversion(conversorTipo).HasMaxLength(30);
        evento.Property(e => e.UsuarioNome).HasMaxLength(120);
        evento.Property(e => e.UsuarioPerfil).HasConversion<string>().HasMaxLength(20);
        evento.Property(e => e.StatusAnterior).HasConversion<string>().HasMaxLength(30);
        evento.Property(e => e.StatusNovo).HasConversion<string>().HasMaxLength(30);
        evento.Property(e => e.Dados).HasColumnType("jsonb");
        evento.Property(e => e.ChaveIdempotencia).HasMaxLength(100);

        evento.HasOne<Demanda>().WithMany().HasForeignKey(e => e.DemandaId).OnDelete(DeleteBehavior.Restrict);
        evento.HasOne<Usuario>().WithMany().HasForeignKey(e => e.UsuarioId).OnDelete(DeleteBehavior.Restrict);

        evento.HasIndex(e => new { e.DemandaId, e.OcorridoEm, e.Id });
        evento.HasIndex(e => e.ChaveIdempotencia).IsUnique();

        // O bloqueio de UPDATE, DELETE e TRUNCATE (trigger) é criado por SQL na migração.
    }
}
