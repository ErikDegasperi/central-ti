using CentralTI.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CentralTI.Infrastructure.Persistence.Mapeamento;

internal sealed class DemandaMapeamento : IEntityTypeConfiguration<Demanda>
{
    public void Configure(EntityTypeBuilder<Demanda> demanda)
    {
        demanda.ToTable("demandas", t =>
        {
            t.HasCheckConstraint("ck_demandas_status", $"status IN ({SqlRestricoes.Lista<StatusDemanda>()})");
            t.HasCheckConstraint("ck_demandas_titulo", "char_length(btrim(titulo)) BETWEEN 3 AND 120");
            t.HasCheckConstraint("ck_demandas_solicitante", "char_length(btrim(solicitante)) BETWEEN 2 AND 120");
            t.HasCheckConstraint("ck_demandas_empresa", "char_length(btrim(empresa)) BETWEEN 2 AND 120");
            t.HasCheckConstraint("ck_demandas_local", "local IS NULL OR char_length(btrim(local)) BETWEEN 1 AND 120");
            t.HasCheckConstraint("ck_demandas_contato", "contato IS NULL OR char_length(btrim(contato)) BETWEEN 1 AND 60");
            t.HasCheckConstraint("ck_demandas_descricao", "descricao IS NULL OR char_length(descricao) <= 2000");
            t.HasCheckConstraint("ck_demandas_versao", "versao >= 1");
            t.HasCheckConstraint("ck_demandas_valor", "valor IS NULL OR (valor >= 0 AND valor <= 9999999.99)");
            t.HasCheckConstraint("ck_demandas_solucao", "solucao IS NULL OR char_length(btrim(solucao)) BETWEEN 1 AND 2000");

            // Valor e "como foi resolvido" só na concluída (são informados ao concluir).
            t.HasCheckConstraint("ck_demandas_conclusao", "status = 'Concluida' OR (valor IS NULL AND solucao IS NULL)");

            // Cobrança (27/10/2026): toda concluída tem a etapa; as outras, nenhuma. O IS NOT NULL é necessário: um
            // NULL no IN dá "desconhecido", e o CHECK aceita "desconhecido".
            t.HasCheckConstraint("ck_demandas_cobranca",
                $"(status = 'Concluida' AND cobranca IS NOT NULL AND cobranca IN ({SqlRestricoes.Lista<EtapaDaCobranca>()})) " +
                "OR (status <> 'Concluida' AND cobranca IS NULL)");

            // Aguardando => sem responsável; Em atendimento e Concluída => com responsável; Cancelada => qualquer.
            t.HasCheckConstraint("ck_demandas_responsavel",
                "(status = 'AguardandoAtendimento' AND responsavel_id IS NULL AND assumida_em IS NULL) " +
                "OR (status = 'EmAtendimento' AND responsavel_id IS NOT NULL AND assumida_em IS NOT NULL) " +
                "OR (status = 'Concluida' AND responsavel_id IS NOT NULL AND assumida_em IS NOT NULL) " +
                "OR status = 'Cancelada'");

            // Estados finais => encerrada_em e encerrada_por preenchidos; os demais => ambos vazios.
            t.HasCheckConstraint("ck_demandas_encerramento",
                "(status IN ('Concluida', 'Cancelada') AND encerrada_em IS NOT NULL AND encerrada_por_id IS NOT NULL) " +
                "OR (status IN ('AguardandoAtendimento', 'EmAtendimento') AND encerrada_em IS NULL AND encerrada_por_id IS NULL)");

            // Aguardando <=> com repetição prevista (RN-17): nenhuma demanda na fila fica sem alerta, e nenhuma fora dela é alertada.
            t.HasCheckConstraint("ck_demandas_proximo_alerta",
                "(status = 'AguardandoAtendimento') = (proximo_alerta_em IS NOT NULL)");
        });

        demanda.HasKey(d => d.Id);
        demanda.Property(d => d.Titulo).HasMaxLength(120);
        demanda.Property(d => d.Descricao).HasMaxLength(2000);
        demanda.Property(d => d.Solicitante).HasMaxLength(120);
        demanda.Property(d => d.Empresa).HasMaxLength(120);
        demanda.Property(d => d.Local).HasMaxLength(120);
        demanda.Property(d => d.Contato).HasMaxLength(60);
        demanda.Property(d => d.Status).HasConversion<string>().HasMaxLength(30);
        demanda.Property(d => d.Valor).HasPrecision(12, 2);
        demanda.Property(d => d.Solucao).HasMaxLength(2000);
        demanda.Property(d => d.Cobranca).HasConversion<string>().HasMaxLength(30);

        demanda.HasOne<Usuario>().WithMany().HasForeignKey(d => d.ResponsavelId).OnDelete(DeleteBehavior.Restrict);
        demanda.HasOne<Usuario>().WithMany().HasForeignKey(d => d.CriadaPorId).OnDelete(DeleteBehavior.Restrict);
        demanda.HasOne<Usuario>().WithMany().HasForeignKey(d => d.EncerradaPorId).OnDelete(DeleteBehavior.Restrict);

        demanda.HasIndex(d => new { d.Status, d.CriadaEm });     // fila, por ordem de chegada
        demanda.HasIndex(d => new { d.Status, d.EncerradaEm });  // consulta de encerradas
    }
}
