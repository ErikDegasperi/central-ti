using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CentralTI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CobrancaSemFizCobranca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_demandas_cobranca",
                table: "demandas");

            // "Fiz cobrança" saiu (pedido do usuário, 27/10/2026): ainda não recebidas, essas voltam para "A cobrar".
            migrationBuilder.Sql("UPDATE demandas SET cobranca = 'ACobrar' WHERE cobranca = 'CobrancaFeita';");

            migrationBuilder.AddCheckConstraint(
                name: "ck_demandas_cobranca",
                table: "demandas",
                sql: "(status = 'Concluida' AND cobranca IS NOT NULL AND cobranca IN ('ACobrar', 'CobrancaRealizada')) OR (status <> 'Concluida' AND cobranca IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_demandas_cobranca",
                table: "demandas");

            migrationBuilder.AddCheckConstraint(
                name: "ck_demandas_cobranca",
                table: "demandas",
                sql: "(status = 'Concluida' AND cobranca IS NOT NULL AND cobranca IN ('ACobrar', 'CobrancaFeita', 'CobrancaRealizada')) OR (status <> 'Concluida' AND cobranca IS NULL)");
        }
    }
}
