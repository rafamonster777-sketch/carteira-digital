using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CarteiraDigital.Api.Migrations
{
    /// <inheritdoc />
    public partial class EtapasTresACinco : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Tipo",
                table: "movimentacoes",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<Guid>(
                name: "TransferenciaId",
                table: "movimentacoes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "BloqueadaAte",
                table: "contas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SenhaHash",
                table: "contas",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "TentativasLoginFalhas",
                table: "contas",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "eventos_auditoria",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    ContaId = table.Column<Guid>(type: "uuid", nullable: true),
                    Tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Detalhes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_eventos_auditoria", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "transferencias",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ContaOrigemId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContaDestinoId = table.Column<Guid>(type: "uuid", nullable: false),
                    Valor = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ChaveIdempotencia = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    HashRequisicao = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    CriadaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transferencias", x => x.Id);
                    table.CheckConstraint("ck_transf_contas_diferentes", "\"ContaOrigemId\" <> \"ContaDestinoId\"");
                    table.CheckConstraint("ck_transf_valor_positivo", "\"Valor\" > 0");
                    table.ForeignKey(
                        name: "FK_transferencias_contas_ContaDestinoId",
                        column: x => x.ContaDestinoId,
                        principalTable: "contas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transferencias_contas_ContaOrigemId",
                        column: x => x.ContaOrigemId,
                        principalTable: "contas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_movimentacoes_TransferenciaId",
                table: "movimentacoes",
                column: "TransferenciaId");

            migrationBuilder.CreateIndex(
                name: "IX_contas_Email",
                table: "contas",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_eventos_auditoria_ContaId_CriadoEm",
                table: "eventos_auditoria",
                columns: new[] { "ContaId", "CriadoEm" });

            migrationBuilder.CreateIndex(
                name: "IX_transferencias_ContaDestinoId",
                table: "transferencias",
                column: "ContaDestinoId");

            migrationBuilder.CreateIndex(
                name: "IX_transferencias_ContaOrigemId_ChaveIdempotencia",
                table: "transferencias",
                columns: new[] { "ContaOrigemId", "ChaveIdempotencia" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_movimentacoes_transferencias_TransferenciaId",
                table: "movimentacoes",
                column: "TransferenciaId",
                principalTable: "transferencias",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Auditoria só aceita INSERT: UPDATE e DELETE são recusados pelo próprio banco.
            migrationBuilder.Sql("""
                CREATE FUNCTION impedir_alteracao_auditoria() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'eventos_auditoria é somente inserção';
                END;
                $$ LANGUAGE plpgsql;

                CREATE TRIGGER trg_auditoria_somente_insercao
                    BEFORE UPDATE OR DELETE ON eventos_auditoria
                    FOR EACH ROW EXECUTE FUNCTION impedir_alteracao_auditoria();

                CREATE TRIGGER trg_auditoria_sem_truncate
                    BEFORE TRUNCATE ON eventos_auditoria
                    FOR EACH STATEMENT EXECUTE FUNCTION impedir_alteracao_auditoria();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS trg_auditoria_sem_truncate ON eventos_auditoria;
                DROP TRIGGER IF EXISTS trg_auditoria_somente_insercao ON eventos_auditoria;
                DROP FUNCTION IF EXISTS impedir_alteracao_auditoria();
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_movimentacoes_transferencias_TransferenciaId",
                table: "movimentacoes");

            migrationBuilder.DropTable(
                name: "eventos_auditoria");

            migrationBuilder.DropTable(
                name: "transferencias");

            migrationBuilder.DropIndex(
                name: "IX_movimentacoes_TransferenciaId",
                table: "movimentacoes");

            migrationBuilder.DropIndex(
                name: "IX_contas_Email",
                table: "contas");

            migrationBuilder.DropColumn(
                name: "TransferenciaId",
                table: "movimentacoes");

            migrationBuilder.DropColumn(
                name: "BloqueadaAte",
                table: "contas");

            migrationBuilder.DropColumn(
                name: "SenhaHash",
                table: "contas");

            migrationBuilder.DropColumn(
                name: "TentativasLoginFalhas",
                table: "contas");

            migrationBuilder.AlterColumn<string>(
                name: "Tipo",
                table: "movimentacoes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);
        }
    }
}
