using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaExigenciaDeEnvio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "exigencia_de_envio_chave",
                schema: "selecao",
                table: "documentos_exigidos",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                comment: "Chave da exigência em que a pessoa envia o arquivo que esta usa; vazio quando esta recebe o próprio envio.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "exigencia_de_envio_chave",
                schema: "selecao",
                table: "documentos_exigidos");
        }
    }
}
