using CentralTI.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CentralTI.Infrastructure.Persistence.Mapeamento;

internal sealed class UsuarioMapeamento : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> usuario)
    {
        usuario.ToTable("usuarios", t =>
        {
            t.HasCheckConstraint("ck_usuarios_perfil", $"perfil IN ({SqlRestricoes.Lista<PerfilUsuario>()})");
            t.HasCheckConstraint("ck_usuarios_atende_so_administrador", "NOT atende_demandas OR perfil = 'Administrador'");
            t.HasCheckConstraint("ck_usuarios_nome", "char_length(btrim(nome)) BETWEEN 2 AND 120");
            t.HasCheckConstraint("ck_usuarios_login", "char_length(login) BETWEEN 1 AND 60 AND login = btrim(login)");
            t.HasCheckConstraint("ck_usuarios_senha_hash", "char_length(senha_hash) > 0");
        });

        usuario.HasKey(u => u.Id);
        usuario.Property(u => u.Nome).HasMaxLength(120);
        usuario.Property(u => u.Login).HasMaxLength(60);
        usuario.Property(u => u.SenhaHash).HasMaxLength(500);
        usuario.Property(u => u.Perfil).HasConversion<string>().HasMaxLength(20);

        // A unicidade do login sem diferenciar maiúsculas (índice sobre lower(login)) é criada
        // por SQL na migração, pois o EF Core não modela índices de expressão.
    }
}
