using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaFaseAoDocumentoAPublicar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "fase_id",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "uuid",
                nullable: true,
                comment: "Identificador da fase para cujos atos o arquivo foi enviado. Nulo quando quem o enviou foi a unidade dona do processo. A coluna não tem chave estrangeira porque a retificação do edital pode retirar a fase que ainda não começou, e o documento continua gravado.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_fase",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "fase_id IS NULL OR finalidade = 'DOCUMENTO_DE_ATO'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_fase",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropColumn(
                name: "fase_id",
                schema: "selecao",
                table: "documentos_a_publicar");
        }
    }
}
