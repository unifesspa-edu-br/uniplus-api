using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class GuardaOsAssinantesDaFase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<string>>(
                name: "assinantes",
                schema: "selecao",
                table: "fases_cronograma",
                type: "text[]",
                nullable: true,
                comment: "Códigos das pessoas que assinam, na ordem declarada.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "assinantes",
                schema: "selecao",
                table: "fases_cronograma");
        }
    }
}
