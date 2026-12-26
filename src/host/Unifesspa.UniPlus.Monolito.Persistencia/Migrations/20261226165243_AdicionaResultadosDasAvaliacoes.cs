using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaResultadosDasAvaliacoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A tabela nova referencia tabelas em uso: passado o prazo do bloqueio, a migration falha sem mudar nada.
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");

            migrationBuilder.CreateTable(
                name: "resultados_das_avaliacoes",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do resultado."),
                    ato_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Ato que publicou o preliminar da chamada."),
                    origem = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, comment: "Se o resultado vem do parecer da banca ou da falta de envio no prazo. Códigos: PARECER, SEM_ENVIO."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Avaliação cujo resultado foi publicado, vazia quando a pessoa não concluiu o envio."),
                    parecer_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Parecer da mesma avaliação que valia na publicação, vazio quando a pessoa não concluiu o envio."),
                    convocacao_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Convocação do Ingresso de quem não concluiu o envio, sem chave estrangeira. Vazia quando há avaliação."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Inscrição de quem não concluiu o envio. Vazia quando há avaliação.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_resultados_das_avaliacoes", x => x.id);
                    table.CheckConstraint("ck_resultados_das_avaliacoes_avaliacao", "(origem = 'SEM_ENVIO') = (avaliacao_id IS NULL)");
                    table.CheckConstraint("ck_resultados_das_avaliacoes_convocacao", "num_nonnulls(avaliacao_id, convocacao_id) = 1 AND (convocacao_id IS NULL) = (inscricao_id IS NULL)");
                    table.CheckConstraint("ck_resultados_das_avaliacoes_origem", "origem IN ('PARECER', 'SEM_ENVIO')");
                    table.CheckConstraint("ck_resultados_das_avaliacoes_parecer", "(origem = 'PARECER') = (parecer_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_resultados_das_avaliacoes_ato",
                        column: x => x.ato_id,
                        principalSchema: "selecao",
                        principalTable: "atos_do_processo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_resultados_das_avaliacoes_avaliacao",
                        column: x => x.avaliacao_id,
                        principalSchema: "selecao",
                        principalTable: "avaliacoes_da_convocacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_resultados_das_avaliacoes_inscricao",
                        column: x => x.inscricao_id,
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_resultados_das_avaliacoes_parecer",
                        columns: x => new { x.parecer_id, x.avaliacao_id },
                        principalSchema: "selecao",
                        principalTable: "pareceres_da_banca",
                        principalColumns: new[] { "id", "avaliacao_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "O parecer ou a falta de envio que sustenta cada resultado em cada publicação do preliminar da chamada. Só recebe inclusão.");

            migrationBuilder.CreateIndex(
                name: "ix_resultados_das_avaliacoes_avaliacao",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                column: "avaliacao_id");

            migrationBuilder.CreateIndex(
                name: "ix_resultados_das_avaliacoes_inscricao",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                column: "inscricao_id",
                filter: "inscricao_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_resultados_das_avaliacoes_parecer",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                columns: new[] { "parecer_id", "avaliacao_id" },
                filter: "parecer_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_resultados_das_avaliacoes_ato_avaliacao",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                columns: new[] { "ato_id", "avaliacao_id" },
                unique: true,
                filter: "avaliacao_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_resultados_das_avaliacoes_ato_convocacao",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                columns: new[] { "ato_id", "convocacao_id" },
                unique: true,
                filter: "convocacao_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_resultados_das_avaliacoes_ato_inscricao",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                columns: new[] { "ato_id", "inscricao_id" },
                unique: true,
                filter: "inscricao_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "resultados_das_avaliacoes",
                schema: "selecao");
        }
    }
}
