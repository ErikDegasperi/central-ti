using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CentralTI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LocalContatoECorrecao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_historico_tipo",
                table: "historico_eventos");

            migrationBuilder.AddColumn<string>(
                name: "contato",
                table: "demandas",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "local",
                table: "demandas",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_historico_tipo",
                table: "historico_eventos",
                sql: "tipo IN ('CRIACAO', 'ACEITE', 'NAO_PEGAR', 'NAO_CONSIGO_PEGAR', 'LEMBRAR_1H', 'DEVOLUCAO', 'CONCLUSAO', 'CANCELAMENTO', 'COBRANCA', 'EDICAO', 'LOGIN_SUCESSO', 'LOGIN_FALHA', 'USUARIO_CRIADO', 'USUARIO_ALTERADO', 'USUARIO_DESATIVADO', 'CONFIGURACAO_ALTERADA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_demandas_contato",
                table: "demandas",
                sql: "contato IS NULL OR char_length(btrim(contato)) BETWEEN 1 AND 60");

            migrationBuilder.AddCheckConstraint(
                name: "ck_demandas_local",
                table: "demandas",
                sql: "local IS NULL OR char_length(btrim(local)) BETWEEN 1 AND 120");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_historico_tipo",
                table: "historico_eventos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_demandas_contato",
                table: "demandas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_demandas_local",
                table: "demandas");

            migrationBuilder.DropColumn(
                name: "contato",
                table: "demandas");

            migrationBuilder.DropColumn(
                name: "local",
                table: "demandas");

            migrationBuilder.AddCheckConstraint(
                name: "ck_historico_tipo",
                table: "historico_eventos",
                sql: "tipo IN ('CRIACAO', 'ACEITE', 'NAO_PEGAR', 'NAO_CONSIGO_PEGAR', 'LEMBRAR_1H', 'DEVOLUCAO', 'CONCLUSAO', 'CANCELAMENTO', 'COBRANCA', 'LOGIN_SUCESSO', 'LOGIN_FALHA', 'USUARIO_CRIADO', 'USUARIO_ALTERADO', 'USUARIO_DESATIVADO', 'CONFIGURACAO_ALTERADA')");
        }
    }
}
