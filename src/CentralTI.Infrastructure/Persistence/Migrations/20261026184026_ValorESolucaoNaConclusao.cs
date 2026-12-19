using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CentralTI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ValorESolucaoNaConclusao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "solucao",
                table: "demandas",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "valor",
                table: "demandas",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_demandas_conclusao",
                table: "demandas",
                sql: "status = 'Concluida' OR (valor IS NULL AND solucao IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_demandas_solucao",
                table: "demandas",
                sql: "solucao IS NULL OR char_length(btrim(solucao)) BETWEEN 1 AND 2000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_demandas_valor",
                table: "demandas",
                sql: "valor IS NULL OR (valor >= 0 AND valor <= 9999999.99)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_demandas_conclusao",
                table: "demandas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_demandas_solucao",
                table: "demandas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_demandas_valor",
                table: "demandas");

            migrationBuilder.DropColumn(
                name: "solucao",
                table: "demandas");

            migrationBuilder.DropColumn(
                name: "valor",
                table: "demandas");
        }
    }
}
