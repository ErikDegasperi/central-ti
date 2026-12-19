using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CentralTI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EmpresaNoLugarDoSetorLocal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_demandas_setor_local",
                table: "demandas");

            migrationBuilder.RenameColumn(
                name: "setor_local",
                table: "demandas",
                newName: "empresa");

            migrationBuilder.AddCheckConstraint(
                name: "ck_demandas_empresa",
                table: "demandas",
                sql: "char_length(btrim(empresa)) BETWEEN 2 AND 120");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_demandas_empresa",
                table: "demandas");

            migrationBuilder.RenameColumn(
                name: "empresa",
                table: "demandas",
                newName: "setor_local");

            migrationBuilder.AddCheckConstraint(
                name: "ck_demandas_setor_local",
                table: "demandas",
                sql: "char_length(btrim(setor_local)) BETWEEN 2 AND 120");
        }
    }
}
