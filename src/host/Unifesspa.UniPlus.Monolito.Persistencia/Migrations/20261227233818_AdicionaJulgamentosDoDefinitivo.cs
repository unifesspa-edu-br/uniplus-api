using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaJulgamentosDoDefinitivo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "julgamentos_do_definitivo",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do registro."),
                    ato_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Ato que publicou o resultado definitivo."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da publicação e do julgamento."),
                    chamada_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Chamada da publicação e do julgamento; nula quando não há chamada."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição de quem recorreu."),
                    julgamento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Julgamento que compõe o resultado."),
                    papel = table.Column<string>(type: "text", nullable: true, computedColumnSql: "'DEFINITIVO'::text", stored: true, comment: "Papel definitivo exigido da publicação.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_julgamentos_do_definitivo", x => x.id);
                    table.ForeignKey(
                        name: "fk_julgamentos_do_definitivo_julgamento",
                        columns: x => new { x.julgamento_id, x.processo_seletivo_id, x.inscricao_id },
                        principalSchema: "selecao",
                        principalTable: "julgamentos_de_recurso",
                        principalColumns: new[] { "id", "processo_seletivo_id", "inscricao_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Julgamentos que compõem o resultado definitivo. Só recebe inclusão.");

            migrationBuilder.CreateIndex(
                name: "ix_julgamentos_do_definitivo_inscricao_ato",
                schema: "selecao",
                table: "julgamentos_do_definitivo",
                columns: new[] { "inscricao_id", "ato_id" });

            migrationBuilder.CreateIndex(
                name: "ix_julgamentos_do_definitivo_julgamento_ato",
                schema: "selecao",
                table: "julgamentos_do_definitivo",
                columns: new[] { "julgamento_id", "ato_id" });

            migrationBuilder.CreateIndex(
                name: "ix_julgamentos_do_definitivo_julgamento_processo_inscricao",
                schema: "selecao",
                table: "julgamentos_do_definitivo",
                columns: new[] { "julgamento_id", "processo_seletivo_id", "inscricao_id" });

            migrationBuilder.CreateIndex(
                name: "ux_julgamentos_do_definitivo_ato_julgamento",
                schema: "selecao",
                table: "julgamentos_do_definitivo",
                columns: new[] { "ato_id", "julgamento_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "julgamentos_do_definitivo",
                schema: "selecao");
        }
    }
}
