using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class GravaASomaPonderadaEASomaDosPesosDaAvaliacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterTable(
                name: "avaliacoes_da_etapa",
                schema: "selecao",
                comment: "A nota da etapa de uma inscrição numa oferta de curso concorrida (1ª ou 2ª opção), apurada pelos pesos do grupo de área do curso quando o lote foi importado. Os registros não são alterados ou excluídos; a avaliação vale com o lote. A nota por área está nos lançamentos do mesmo lote. Guarda também a soma ponderada e a soma dos pesos das cinco áreas, com as quais a nota foi calculada; a nota é a divisão das duas, sem arredondar.",
                oldComment: "A nota da etapa de uma inscrição numa oferta de curso concorrida (1ª ou 2ª opção), apurada pelos pesos do grupo de área do curso quando o lote foi importado. Os registros não são alterados ou excluídos; a avaliação vale com o lote. A nota por área está nos lançamentos do mesmo lote.");

            migrationBuilder.AddColumn<decimal>(
                name: "soma_dos_pesos",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                type: "numeric",
                nullable: true,
                comment: "Soma dos pesos das cinco áreas do grupo de área que apurou a nota. Nula quando não há nota.");

            migrationBuilder.AddColumn<decimal>(
                name: "soma_ponderada",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                type: "numeric",
                nullable: true,
                comment: "Soma de (nota da área × peso da área) das cinco áreas do ENEM, sem arredondar. Nula quando não há nota. Não vai para log.");

            migrationBuilder.Sql(SqlDasSomasDaAvaliacao.Preencher);
            migrationBuilder.Sql(SqlDasSomasDaAvaliacao.Conferir);

            migrationBuilder.AddCheckConstraint(
                name: "ck_avaliacoes_da_etapa_somas",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                sql: "(nota IS NULL) = (soma_ponderada IS NULL) AND (nota IS NULL) = (soma_dos_pesos IS NULL) AND soma_dos_pesos > 0 AND soma_ponderada >= 0 AND soma_ponderada <= soma_dos_pesos * 1000");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_avaliacoes_da_etapa_somas",
                schema: "selecao",
                table: "avaliacoes_da_etapa");

            migrationBuilder.DropColumn(
                name: "soma_dos_pesos",
                schema: "selecao",
                table: "avaliacoes_da_etapa");

            migrationBuilder.DropColumn(
                name: "soma_ponderada",
                schema: "selecao",
                table: "avaliacoes_da_etapa");

            migrationBuilder.AlterTable(
                name: "avaliacoes_da_etapa",
                schema: "selecao",
                comment: "A nota da etapa de uma inscrição numa oferta de curso concorrida (1ª ou 2ª opção), apurada pelos pesos do grupo de área do curso quando o lote foi importado. Os registros não são alterados ou excluídos; a avaliação vale com o lote. A nota por área está nos lançamentos do mesmo lote.",
                oldComment: "A nota da etapa de uma inscrição numa oferta de curso concorrida (1ª ou 2ª opção), apurada pelos pesos do grupo de área do curso quando o lote foi importado. Os registros não são alterados ou excluídos; a avaliação vale com o lote. A nota por área está nos lançamentos do mesmo lote. Guarda também a soma ponderada e a soma dos pesos das cinco áreas, com as quais a nota foi calculada; a nota é a divisão das duas, sem arredondar.");
        }
    }
}
