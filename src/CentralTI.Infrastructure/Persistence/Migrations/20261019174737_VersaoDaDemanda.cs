using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CentralTI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VersaoDaDemanda : Migration
    {
        /// <inheritdoc />
        // Controle de concorrência da demanda (especificação §3.1): sobe a cada transição.
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "versao",
                table: "demandas",
                type: "integer",
                nullable: false,
                defaultValue: 1); // demandas já existentes começam na versão 1 (ck_demandas_versao: versao >= 1)

            migrationBuilder.AddCheckConstraint(
                name: "ck_demandas_versao",
                table: "demandas",
                sql: "versao >= 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_demandas_versao",
                table: "demandas");

            migrationBuilder.DropColumn(
                name: "versao",
                table: "demandas");
        }
    }
}
