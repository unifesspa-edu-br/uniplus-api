using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaAtribuicoesDaAvaliacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "atribuicao_vigente_id",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                type: "uuid",
                nullable: true,
                comment: "Atribuição que deu o cadastro a quem avalia agora, da mesma avaliação e da mesma designação.");

            migrationBuilder.AddColumn<Guid>(
                name: "designacao_id",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                type: "uuid",
                nullable: true,
                comment: "Designação de quem avalia agora, vazia enquanto ninguém recebeu o cadastro.");

            migrationBuilder.CreateTable(
                name: "atribuicoes_da_avaliacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da atribuição."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Avaliação atribuída."),
                    designacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação de quem recebeu o cadastro."),
                    atribuicao_anterior_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Atribuição da mesma avaliação que esta sucede, vazia na primeira."),
                    atribuida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem atribuiu ou assumiu."),
                    atribuida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem atribuiu ou assumiu."),
                    atribuida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que o cadastro foi atribuído ou assumido."),
                    justificativa_cifrada = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Justificativa de quem atribuiu, guardada cifrada, vazia quando a própria pessoa assumiu o cadastro.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_atribuicoes_da_avaliacao", x => x.id);
                    table.UniqueConstraint("uq_atribuicoes_da_avaliacao_avaliacao", x => new { x.id, x.avaliacao_id });
                    table.UniqueConstraint("uq_atribuicoes_da_avaliacao_avaliacao_designacao", x => new { x.id, x.avaliacao_id, x.designacao_id });
                    table.CheckConstraint("ck_atribuicoes_da_avaliacao_anterior", "atribuicao_anterior_id <> id");
                    table.CheckConstraint("ck_atribuicoes_da_avaliacao_cifra", "octet_length(justificativa_cifrada) > 0 AND octet_length(justificativa_cifrada) <= 2800");
                    table.CheckConstraint("ck_atribuicoes_da_avaliacao_justificativa", "atribuicao_anterior_id IS NULL OR justificativa_cifrada IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_atribuicoes_da_avaliacao_anterior",
                        columns: x => new { x.atribuicao_anterior_id, x.avaliacao_id },
                        principalSchema: "selecao",
                        principalTable: "atribuicoes_da_avaliacao",
                        principalColumns: new[] { "id", "avaliacao_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_atribuicoes_da_avaliacao_avaliacao",
                        column: x => x.avaliacao_id,
                        principalSchema: "selecao",
                        principalTable: "avaliacoes_da_convocacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_atribuicoes_da_avaliacao_designacao",
                        column: x => x.designacao_id,
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Pessoas designadas que receberam cada avaliação, na ordem em que a receberam. Só recebe inclusão.");

            migrationBuilder.CreateIndex(
                name: "ix_avaliacoes_da_convocacao_atribuicao_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                columns: new[] { "atribuicao_vigente_id", "id", "designacao_id" });

            migrationBuilder.CreateIndex(
                name: "ix_avaliacoes_da_convocacao_designacao",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                column: "designacao_id",
                filter: "designacao_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_avaliacoes_da_convocacao_quem_avalia",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                sql: "num_nonnulls(designacao_id, atribuicao_vigente_id) IN (0, 2)");

            migrationBuilder.CreateIndex(
                name: "ix_atribuicoes_da_avaliacao_avaliacao",
                schema: "selecao",
                table: "atribuicoes_da_avaliacao",
                column: "avaliacao_id");

            migrationBuilder.CreateIndex(
                name: "ix_atribuicoes_da_avaliacao_designacao",
                schema: "selecao",
                table: "atribuicoes_da_avaliacao",
                column: "designacao_id");

            migrationBuilder.CreateIndex(
                name: "ux_atribuicoes_da_avaliacao_anterior",
                schema: "selecao",
                table: "atribuicoes_da_avaliacao",
                columns: new[] { "atribuicao_anterior_id", "avaliacao_id" },
                unique: true,
                filter: "atribuicao_anterior_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_atribuicoes_da_avaliacao_primeira",
                schema: "selecao",
                table: "atribuicoes_da_avaliacao",
                column: "avaliacao_id",
                unique: true,
                filter: "atribuicao_anterior_id IS NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_avaliacoes_da_convocacao_atribuicao_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                columns: new[] { "atribuicao_vigente_id", "id", "designacao_id" },
                principalSchema: "selecao",
                principalTable: "atribuicoes_da_avaliacao",
                principalColumns: new[] { "id", "avaliacao_id", "designacao_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_avaliacoes_da_convocacao_designacao",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                column: "designacao_id",
                principalSchema: "selecao",
                principalTable: "designacoes_na_banca",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_avaliacoes_da_convocacao_atribuicao_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.DropForeignKey(
                name: "fk_avaliacoes_da_convocacao_designacao",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.DropTable(
                name: "atribuicoes_da_avaliacao",
                schema: "selecao");

            migrationBuilder.DropIndex(
                name: "ix_avaliacoes_da_convocacao_atribuicao_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.DropIndex(
                name: "ix_avaliacoes_da_convocacao_designacao",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_avaliacoes_da_convocacao_quem_avalia",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.DropColumn(
                name: "atribuicao_vigente_id",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.DropColumn(
                name: "designacao_id",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");
        }
    }
}
