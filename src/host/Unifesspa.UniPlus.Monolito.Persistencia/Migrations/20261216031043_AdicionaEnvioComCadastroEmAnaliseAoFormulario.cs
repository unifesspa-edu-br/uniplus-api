using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaEnvioComCadastroEmAnaliseAoFormulario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "permite_enviar_com_o_cadastro_em_analise",
                schema: "selecao",
                table: "formularios_processo",
                type: "boolean",
                nullable: true,
                comment: "Indica se o envio é permitido com o cadastro em análise; ausente, o envio é permitido.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "permite_enviar_com_o_cadastro_em_analise",
                schema: "selecao",
                table: "formularios_processo");
        }
    }
}
