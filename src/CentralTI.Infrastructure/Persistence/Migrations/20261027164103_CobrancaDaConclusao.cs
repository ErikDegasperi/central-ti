using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CentralTI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CobrancaDaConclusao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_historico_tipo",
                table: "historico_eventos");

            migrationBuilder.AddColumn<string>(
                name: "cobranca",
                table: "demandas",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_historico_tipo",
                table: "historico_eventos",
                sql: "tipo IN ('CRIACAO', 'ACEITE', 'NAO_PEGAR', 'NAO_CONSIGO_PEGAR', 'LEMBRAR_1H', 'DEVOLUCAO', 'CONCLUSAO', 'CANCELAMENTO', 'COBRANCA', 'LOGIN_SUCESSO', 'LOGIN_FALHA', 'USUARIO_CRIADO', 'USUARIO_ALTERADO', 'USUARIO_DESATIVADO', 'CONFIGURACAO_ALTERADA')");

            // As concluídas que já existem entram na cobrança como as novas: "A cobrar" (antes da restrição).
            migrationBuilder.Sql("UPDATE demandas SET cobranca = 'ACobrar' WHERE status = 'Concluida';");

            migrationBuilder.AddCheckConstraint(
                name: "ck_demandas_cobranca",
                table: "demandas",
                sql: "(status = 'Concluida' AND cobranca IS NOT NULL AND cobranca IN ('ACobrar', 'CobrancaFeita', 'CobrancaRealizada')) OR (status <> 'Concluida' AND cobranca IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_historico_tipo",
                table: "historico_eventos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_demandas_cobranca",
                table: "demandas");

            migrationBuilder.DropColumn(
                name: "cobranca",
                table: "demandas");

            migrationBuilder.AddCheckConstraint(
                name: "ck_historico_tipo",
                table: "historico_eventos",
                sql: "tipo IN ('CRIACAO', 'ACEITE', 'NAO_PEGAR', 'NAO_CONSIGO_PEGAR', 'LEMBRAR_1H', 'DEVOLUCAO', 'CONCLUSAO', 'CANCELAMENTO', 'LOGIN_SUCESSO', 'LOGIN_FALHA', 'USUARIO_CRIADO', 'USUARIO_ALTERADO', 'USUARIO_DESATIVADO', 'CONFIGURACAO_ALTERADA')");
        }
    }
}
