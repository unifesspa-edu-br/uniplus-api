using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaALigacaoDoAtoComOCalculo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "uq_calculos_da_classificacao_id_processo",
                schema: "selecao",
                table: "calculos_da_classificacao",
                columns: new[] { "id", "processo_seletivo_id" });

            migrationBuilder.AddUniqueConstraint(
                name: "uq_atos_do_processo_id_processo",
                schema: "selecao",
                table: "atos_do_processo",
                columns: new[] { "id", "processo_seletivo_id" });

            migrationBuilder.CreateTable(
                name: "publicacoes_do_calculo",
                schema: "selecao",
                columns: table => new
                {
                    ato_do_processo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Ato que publicou o cálculo; cada ato publica no máximo um."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo do ato e do cálculo."),
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Cálculo da classificação publicado pelo ato.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_publicacoes_do_calculo", x => x.ato_do_processo_id);
                    table.ForeignKey(
                        name: "fk_publicacoes_do_calculo_ato",
                        columns: x => new { x.ato_do_processo_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "atos_do_processo",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_publicacoes_do_calculo_calculo",
                        columns: x => new { x.calculo_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "calculos_da_classificacao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Cálculo da classificação que cada ato de resultado publicou, gravado com o ato. Só recebe linhas: a correção do ato repete o cálculo em linha própria.");

            migrationBuilder.CreateIndex(
                name: "ix_publicacoes_do_calculo_ato",
                schema: "selecao",
                table: "publicacoes_do_calculo",
                columns: new[] { "ato_do_processo_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_publicacoes_do_calculo_calculo",
                schema: "selecao",
                table: "publicacoes_do_calculo",
                columns: new[] { "calculo_id", "processo_seletivo_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "publicacoes_do_calculo",
                schema: "selecao");

            migrationBuilder.DropUniqueConstraint(
                name: "uq_calculos_da_classificacao_id_processo",
                schema: "selecao",
                table: "calculos_da_classificacao");

            migrationBuilder.DropUniqueConstraint(
                name: "uq_atos_do_processo_id_processo",
                schema: "selecao",
                table: "atos_do_processo");
        }
    }
}
