using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CentralTI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "usuarios",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    login = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    senha_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    perfil = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    atende_demandas = table.Column<bool>(type: "boolean", nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuarios", x => x.id);
                    table.CheckConstraint("ck_usuarios_atende_so_administrador", "NOT atende_demandas OR perfil = 'Administrador'");
                    table.CheckConstraint("ck_usuarios_login", "char_length(login) BETWEEN 1 AND 60 AND login = btrim(login)");
                    table.CheckConstraint("ck_usuarios_nome", "char_length(btrim(nome)) BETWEEN 2 AND 120");
                    table.CheckConstraint("ck_usuarios_perfil", "perfil IN ('Recepcao', 'Tecnico', 'Administrador')");
                    table.CheckConstraint("ck_usuarios_senha_hash", "char_length(senha_hash) > 0");
                });

            migrationBuilder.CreateTable(
                name: "configuracoes",
                columns: table => new
                {
                    chave = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    valor = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    alterado_por_id = table.Column<int>(type: "integer", nullable: true),
                    alterado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_configuracoes", x => x.chave);
                    table.CheckConstraint("ck_configuracoes_chave", "char_length(btrim(chave)) > 0");
                    table.CheckConstraint("ck_configuracoes_valor", "char_length(btrim(valor)) > 0");
                    table.ForeignKey(
                        name: "FK_configuracoes_usuarios_alterado_por_id",
                        column: x => x.alterado_por_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "demandas",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    titulo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    descricao = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    solicitante = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    setor_local = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    responsavel_id = table.Column<int>(type: "integer", nullable: true),
                    criada_por_id = table.Column<int>(type: "integer", nullable: false),
                    criada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    assumida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    encerrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    encerrada_por_id = table.Column<int>(type: "integer", nullable: true),
                    proximo_alerta_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_demandas", x => x.id);
                    table.CheckConstraint("ck_demandas_descricao", "descricao IS NULL OR char_length(descricao) <= 2000");
                    table.CheckConstraint("ck_demandas_encerramento", "(status IN ('Concluida', 'Cancelada') AND encerrada_em IS NOT NULL AND encerrada_por_id IS NOT NULL) OR (status IN ('AguardandoAtendimento', 'EmAtendimento') AND encerrada_em IS NULL AND encerrada_por_id IS NULL)");
                    table.CheckConstraint("ck_demandas_responsavel", "(status = 'AguardandoAtendimento' AND responsavel_id IS NULL AND assumida_em IS NULL) OR (status = 'EmAtendimento' AND responsavel_id IS NOT NULL AND assumida_em IS NOT NULL) OR (status = 'Concluida' AND responsavel_id IS NOT NULL AND assumida_em IS NOT NULL) OR status = 'Cancelada'");
                    table.CheckConstraint("ck_demandas_setor_local", "char_length(btrim(setor_local)) BETWEEN 2 AND 120");
                    table.CheckConstraint("ck_demandas_solicitante", "char_length(btrim(solicitante)) BETWEEN 2 AND 120");
                    table.CheckConstraint("ck_demandas_status", "status IN ('AguardandoAtendimento', 'EmAtendimento', 'Concluida', 'Cancelada')");
                    table.CheckConstraint("ck_demandas_titulo", "char_length(btrim(titulo)) BETWEEN 3 AND 120");
                    table.ForeignKey(
                        name: "FK_demandas_usuarios_criada_por_id",
                        column: x => x.criada_por_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_demandas_usuarios_encerrada_por_id",
                        column: x => x.encerrada_por_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_demandas_usuarios_responsavel_id",
                        column: x => x.responsavel_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "alertas_tecnico",
                columns: table => new
                {
                    demanda_id = table.Column<int>(type: "integer", nullable: false),
                    tecnico_id = table.Column<int>(type: "integer", nullable: false),
                    lembrar_ate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_alertas_tecnico", x => new { x.demanda_id, x.tecnico_id });
                    table.ForeignKey(
                        name: "FK_alertas_tecnico_demandas_demanda_id",
                        column: x => x.demanda_id,
                        principalTable: "demandas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_alertas_tecnico_usuarios_tecnico_id",
                        column: x => x.tecnico_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "historico_eventos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    demanda_id = table.Column<int>(type: "integer", nullable: true),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    usuario_id = table.Column<int>(type: "integer", nullable: true),
                    usuario_nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    usuario_perfil = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ocorrido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status_anterior = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    status_novo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    dados = table.Column<string>(type: "jsonb", nullable: false),
                    chave_idempotencia = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_historico_eventos", x => x.id);
                    table.CheckConstraint("ck_historico_autor", "usuario_id IS NOT NULL OR usuario_perfil IS NULL");
                    table.CheckConstraint("ck_historico_chave", "chave_idempotencia IS NULL OR char_length(chave_idempotencia) > 0");
                    table.CheckConstraint("ck_historico_dados", "jsonb_typeof(dados) = 'object'");
                    table.CheckConstraint("ck_historico_perfil", "usuario_perfil IS NULL OR usuario_perfil IN ('Recepcao', 'Tecnico', 'Administrador')");
                    table.CheckConstraint("ck_historico_status_anterior", "status_anterior IS NULL OR status_anterior IN ('AguardandoAtendimento', 'EmAtendimento', 'Concluida', 'Cancelada')");
                    table.CheckConstraint("ck_historico_status_novo", "status_novo IS NULL OR status_novo IN ('AguardandoAtendimento', 'EmAtendimento', 'Concluida', 'Cancelada')");
                    table.CheckConstraint("ck_historico_tipo", "tipo IN ('CRIACAO', 'ACEITE', 'NAO_PEGAR', 'NAO_CONSIGO_PEGAR', 'LEMBRAR_1H', 'DEVOLUCAO', 'CONCLUSAO', 'CANCELAMENTO', 'LOGIN_SUCESSO', 'LOGIN_FALHA', 'USUARIO_CRIADO', 'USUARIO_ALTERADO', 'USUARIO_DESATIVADO', 'CONFIGURACAO_ALTERADA')");
                    table.ForeignKey(
                        name: "FK_historico_eventos_demandas_demanda_id",
                        column: x => x.demanda_id,
                        principalTable: "demandas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_historico_eventos_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "configuracoes",
                columns: new[] { "chave", "alterado_em", "alterado_por_id", "valor" },
                values: new object[] { "IntervaloRepeticaoMinutos", new DateTimeOffset(new DateTime(2026, 10, 19, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "5" });

            migrationBuilder.CreateIndex(
                name: "IX_alertas_tecnico_tecnico_id",
                table: "alertas_tecnico",
                column: "tecnico_id");

            migrationBuilder.CreateIndex(
                name: "IX_configuracoes_alterado_por_id",
                table: "configuracoes",
                column: "alterado_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_demandas_criada_por_id",
                table: "demandas",
                column: "criada_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_demandas_encerrada_por_id",
                table: "demandas",
                column: "encerrada_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_demandas_responsavel_id",
                table: "demandas",
                column: "responsavel_id");

            migrationBuilder.CreateIndex(
                name: "IX_demandas_status_criada_em",
                table: "demandas",
                columns: new[] { "status", "criada_em" });

            migrationBuilder.CreateIndex(
                name: "IX_demandas_status_encerrada_em",
                table: "demandas",
                columns: new[] { "status", "encerrada_em" });

            migrationBuilder.CreateIndex(
                name: "IX_historico_eventos_chave_idempotencia",
                table: "historico_eventos",
                column: "chave_idempotencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_historico_eventos_demanda_id_ocorrido_em_id",
                table: "historico_eventos",
                columns: new[] { "demanda_id", "ocorrido_em", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_historico_eventos_usuario_id",
                table: "historico_eventos",
                column: "usuario_id");

            // --- Acrescentado à mão (o EF Core não modela estes objetos) ---

            // Login único sem diferenciar maiúsculas de minúsculas.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ux_usuarios_login_minusculo ON usuarios (lower(login));");

            // Histórico somente acréscimo: nem a aplicação nem o dono do banco alteram ou apagam eventos
            // sem antes remover estes gatilhos (o que exige uma migração, e portanto fica registrado).
            migrationBuilder.Sql("""
                CREATE FUNCTION historico_eventos_somente_acrescimo() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'historico_eventos e somente acrescimo: % nao e permitido', TG_OP
                        USING ERRCODE = 'restrict_violation';
                END;
                $$;
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER trg_historico_eventos_imutavel
                BEFORE UPDATE OR DELETE ON historico_eventos
                FOR EACH ROW EXECUTE FUNCTION historico_eventos_somente_acrescimo();
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER trg_historico_eventos_sem_truncate
                BEFORE TRUNCATE ON historico_eventos
                FOR EACH STATEMENT EXECUTE FUNCTION historico_eventos_somente_acrescimo();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // O gatilho impede DELETE, mas não DROP TABLE; a função só pode ser removida depois da tabela.
            migrationBuilder.DropTable(
                name: "alertas_tecnico");

            migrationBuilder.DropTable(
                name: "configuracoes");

            migrationBuilder.DropTable(
                name: "historico_eventos");

            migrationBuilder.DropTable(
                name: "demandas");

            migrationBuilder.DropTable(
                name: "usuarios");

            migrationBuilder.Sql("DROP FUNCTION historico_eventos_somente_acrescimo();");
        }
    }
}
