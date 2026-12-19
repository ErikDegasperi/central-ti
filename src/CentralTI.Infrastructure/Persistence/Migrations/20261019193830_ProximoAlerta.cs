using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CentralTI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProximoAlerta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Escrito à mão: até a Etapa 7 a repetição não era prevista. As demandas que já aguardam são alertadas
            // na primeira verificação do agendador; as demais não têm repetição.
            migrationBuilder.Sql(
                "UPDATE demandas SET proximo_alerta_em = now() " +
                "WHERE status = 'AguardandoAtendimento' AND proximo_alerta_em IS NULL;");
            migrationBuilder.Sql(
                "UPDATE demandas SET proximo_alerta_em = NULL " +
                "WHERE status <> 'AguardandoAtendimento' AND proximo_alerta_em IS NOT NULL;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_demandas_proximo_alerta",
                table: "demandas",
                sql: "(status = 'AguardandoAtendimento') = (proximo_alerta_em IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_demandas_proximo_alerta",
                table: "demandas");
        }
    }
}
