using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ExcluiDependenciasGravadasDoDadoDoCandidato : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "dependencias",
                schema: "configuracao",
                table: "dados_do_candidato");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string[]>(
                name: "dependencias",
                schema: "configuracao",
                table: "dados_do_candidato",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]",
                comment: "Códigos dos dados necessários ao cálculo pelo sistema.");
        }
    }
}
