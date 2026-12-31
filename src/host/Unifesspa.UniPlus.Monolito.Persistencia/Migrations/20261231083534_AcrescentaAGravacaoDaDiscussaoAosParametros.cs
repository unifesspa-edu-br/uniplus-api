using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AcrescentaAGravacaoDaDiscussaoAosParametros : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "discussao_gravada",
                schema: "selecao",
                table: "parametros_da_entrevista",
                type: "boolean",
                nullable: true,
                comment: "Escolha da unidade sobre a gravação da discussão; sem escolha, a discussão é gravada.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "discussao_gravada",
                schema: "selecao",
                table: "parametros_da_entrevista");
        }
    }
}
