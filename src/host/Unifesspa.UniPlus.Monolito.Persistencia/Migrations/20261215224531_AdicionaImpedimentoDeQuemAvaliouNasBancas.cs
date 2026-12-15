using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaImpedimentoDeQuemAvaliouNasBancas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "impede_quem_avaliou_de_julgar_o_recurso",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "boolean",
                nullable: true,
                comment: "Indica se quem avaliou fica impedido de julgar o recurso; ausente significa que o autor não declarou.");

            migrationBuilder.AddColumn<bool>(
                name: "impede_quem_avaliou_de_julgar_o_recurso",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "boolean",
                nullable: true,
                comment: "Indica se quem avaliou fica impedido de julgar o recurso; ausente significa que o autor não declarou.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "impede_quem_avaliou_de_julgar_o_recurso",
                schema: "selecao",
                table: "bancas_requeridas");

            migrationBuilder.DropColumn(
                name: "impede_quem_avaliou_de_julgar_o_recurso",
                schema: "selecao",
                table: "bancas_da_etapa");
        }
    }
}
