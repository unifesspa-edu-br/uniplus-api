using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaASituacaoDasInscricoesNoCalculo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "inscricoes_no_calculo",
                schema: "selecao",
                columns: table => new
                {
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Cálculo da classificação."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição que participa de alguma oferta de curso."),
                    sentido = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, comment: "Desfavorável só para quem foi eliminado em todas as ofertas de curso em que participa. Códigos: FAVORAVEL, DESFAVORAVEL."),
                    resumo_da_situacao = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "SHA-256, em hexadecimal, da situação da inscrição; igual em dois cálculos em que ela não mudou."),
                    tem_vaga = table.Column<bool>(type: "boolean", nullable: false, comment: "Se a inscrição ocupou vaga em alguma oferta de curso.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inscricoes_no_calculo", x => new { x.calculo_id, x.inscricao_id });
                    table.CheckConstraint("ck_inscricoes_no_calculo_resumo", "resumo_da_situacao ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_inscricoes_no_calculo_sentido", "sentido IN ('FAVORAVEL', 'DESFAVORAVEL')");
                    table.CheckConstraint("ck_inscricoes_no_calculo_vaga", "NOT tem_vaga OR sentido = 'FAVORAVEL'");
                    table.ForeignKey(
                        name: "fk_inscricoes_no_calculo_calculo",
                        column: x => x.calculo_id,
                        principalSchema: "selecao",
                        principalTable: "calculos_da_classificacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_inscricoes_no_calculo_inscricao",
                        column: x => x.inscricao_id,
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "O que um cálculo da classificação concluiu sobre cada inscrição, juntando as ofertas de curso que ela escolheu. Só recebe linhas.");

            migrationBuilder.CreateIndex(
                name: "ix_inscricoes_no_calculo_inscricao",
                schema: "selecao",
                table: "inscricoes_no_calculo",
                column: "inscricao_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inscricoes_no_calculo",
                schema: "selecao");
        }
    }
}
