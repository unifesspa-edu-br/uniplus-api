using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AcrescentaAFaltaAoResultadoDaAvaliacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_resultados_das_avaliacoes_origem",
                schema: "selecao",
                table: "resultados_das_avaliacoes");

            migrationBuilder.AlterColumn<string>(
                name: "origem",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                comment: "Se o resultado vem do parecer da banca ou da falta de envio no prazo. Códigos: PARECER, SEM_ENVIO, FALTA.",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldComment: "Se o resultado vem do parecer da banca ou da falta de envio no prazo. Códigos: PARECER, SEM_ENVIO.");

            migrationBuilder.AddColumn<Guid>(
                name: "presenca_id",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                type: "uuid",
                nullable: true,
                comment: "Registro de falta à sessão que valia na publicação.");

            migrationBuilder.CreateIndex(
                name: "ix_resultados_das_avaliacoes_presenca",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                column: "presenca_id",
                filter: "presenca_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_resultados_das_avaliacoes_origem",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                sql: "origem IN ('PARECER', 'SEM_ENVIO', 'FALTA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_resultados_das_avaliacoes_presenca",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                sql: "(origem = 'FALTA') = (presenca_id IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "fk_resultados_das_avaliacoes_presenca",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                column: "presenca_id",
                principalSchema: "selecao",
                principalTable: "presencas_na_sessao",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_resultados_das_avaliacoes_presenca",
                schema: "selecao",
                table: "resultados_das_avaliacoes");

            migrationBuilder.DropIndex(
                name: "ix_resultados_das_avaliacoes_presenca",
                schema: "selecao",
                table: "resultados_das_avaliacoes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_resultados_das_avaliacoes_origem",
                schema: "selecao",
                table: "resultados_das_avaliacoes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_resultados_das_avaliacoes_presenca",
                schema: "selecao",
                table: "resultados_das_avaliacoes");

            migrationBuilder.DropColumn(
                name: "presenca_id",
                schema: "selecao",
                table: "resultados_das_avaliacoes");

            migrationBuilder.AlterColumn<string>(
                name: "origem",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                comment: "Se o resultado vem do parecer da banca ou da falta de envio no prazo. Códigos: PARECER, SEM_ENVIO.",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldComment: "Se o resultado vem do parecer da banca ou da falta de envio no prazo. Códigos: PARECER, SEM_ENVIO, FALTA.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_resultados_das_avaliacoes_origem",
                schema: "selecao",
                table: "resultados_das_avaliacoes",
                sql: "origem IN ('PARECER', 'SEM_ENVIO')");
        }
    }
}
