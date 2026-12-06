using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaCopiaAoAcervoDoArquivoDoModelo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "copiado_ao_acervo_em",
                schema: "configuracao",
                table: "arquivos_modelo_documento",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Data e hora da cópia ao acervo público.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "copiado_ao_acervo_em",
                schema: "configuracao",
                table: "arquivos_modelo_documento");
        }
    }
}
