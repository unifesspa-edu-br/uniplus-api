using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaPrazoDeRecurso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "prazos_de_recurso",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do prazo."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo a que o prazo pertence."),
                    ato_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Ato que publicou o resultado preliminar e abriu o prazo."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão da configuração do processo que rege o prazo."),
                    inicio_da_admissao = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Primeiro instante em que o recurso é aceito, igual ao da publicação do ato."),
                    inicio_da_contagem = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que a contagem do prazo começa."),
                    fim_exclusivo = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Primeiro instante em que o recurso não é mais aceito.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prazos_de_recurso", x => x.id);
                    table.UniqueConstraint("uq_prazos_de_recurso_id_processo", x => new { x.id, x.processo_seletivo_id });
                    table.CheckConstraint("ck_prazos_de_recurso_periodo", "inicio_da_admissao <= inicio_da_contagem AND inicio_da_contagem < fim_exclusivo");
                    table.ForeignKey(
                        name: "fk_prazos_de_recurso_ato",
                        column: x => x.ato_id,
                        principalSchema: "selecao",
                        principalTable: "atos_do_processo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prazos_de_recurso_versao_processo",
                        columns: x => new { x.versao_configuracao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Prazo de recurso aberto pela publicação de um resultado preliminar, gravado com o ato e nunca alterado nem apagado.");

            migrationBuilder.CreateIndex(
                name: "ix_prazos_de_recurso_processo",
                schema: "selecao",
                table: "prazos_de_recurso",
                column: "processo_seletivo_id");

            migrationBuilder.CreateIndex(
                name: "ix_prazos_de_recurso_versao_processo",
                schema: "selecao",
                table: "prazos_de_recurso",
                columns: new[] { "versao_configuracao_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_prazos_de_recurso_ato",
                schema: "selecao",
                table: "prazos_de_recurso",
                column: "ato_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "prazos_de_recurso",
                schema: "selecao");
        }
    }
}
