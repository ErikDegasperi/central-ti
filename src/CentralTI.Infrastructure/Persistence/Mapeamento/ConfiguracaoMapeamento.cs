using CentralTI.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CentralTI.Infrastructure.Persistence.Mapeamento;

internal sealed class ConfiguracaoMapeamento : IEntityTypeConfiguration<Configuracao>
{
    public void Configure(EntityTypeBuilder<Configuracao> configuracao)
    {
        configuracao.ToTable("configuracoes", t =>
        {
            t.HasCheckConstraint("ck_configuracoes_chave", "char_length(btrim(chave)) > 0");
            t.HasCheckConstraint("ck_configuracoes_valor", "char_length(btrim(valor)) > 0");
        });

        configuracao.HasKey(c => c.Chave);
        configuracao.Property(c => c.Chave).HasMaxLength(100);
        configuracao.Property(c => c.Valor).HasMaxLength(500);

        configuracao.HasOne<Usuario>().WithMany().HasForeignKey(c => c.AlteradoPorId).OnDelete(DeleteBehavior.Restrict);

        // Valor inicial do intervalo de repetição dos alertas (data fixa: o seed precisa ser determinístico).
        configuracao.HasData(new Configuracao
        {
            Chave = ChavesConfiguracao.IntervaloRepeticaoMinutos,
            Valor = "5",
            AlteradoEm = new DateTimeOffset(2026, 10, 19, 0, 0, 0, TimeSpan.Zero),
        });
    }
}
