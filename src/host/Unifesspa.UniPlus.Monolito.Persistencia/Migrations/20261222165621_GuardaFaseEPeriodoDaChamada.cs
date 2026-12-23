using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class GuardaFaseEPeriodoDaChamada : Migration
    {
        // Nem as colunas novas nem, na volta, as antigas têm valor que se possa deduzir de um registro gravado.
        private const string RecusarRegistroExistente = """
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM ingresso.chamadas) OR EXISTS (SELECT 1 FROM ingresso.convocacoes) THEN
                    RAISE EXCEPTION 'Há chamada ou convocação gravada: a mudança não tem de onde deduzir os valores das colunas.';
                END IF;
            END $$;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RecusarRegistroExistente);

            migrationBuilder.DropIndex(
                name: "ux_chamadas_edital_id_numero",
                schema: "ingresso",
                table: "chamadas");

            migrationBuilder.DropColumn(
                name: "candidato_id",
                schema: "ingresso",
                table: "convocacoes");

            migrationBuilder.DropColumn(
                name: "edital_id",
                schema: "ingresso",
                table: "chamadas");

            migrationBuilder.DropColumn(
                name: "prazo_manifestacao",
                schema: "ingresso",
                table: "chamadas");

            migrationBuilder.AlterTable(
                name: "chamadas",
                schema: "ingresso",
                comment: "Chamadas de uma fase do processo seletivo.");

            migrationBuilder.AddColumn<Guid>(
                name: "oferta_curso_origem_id",
                schema: "ingresso",
                table: "convocacoes",
                type: "uuid",
                nullable: false,
                comment: "Identificador da oferta de curso em que a pessoa foi convocada.");

            migrationBuilder.AddColumn<string>(
                name: "created_by",
                schema: "ingresso",
                table: "chamadas",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                comment: "Identificador do responsável pela criação, quando disponível.");

            migrationBuilder.AddColumn<string>(
                name: "fase_chave",
                schema: "ingresso",
                table: "chamadas",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                comment: "Nome-chave da fase do processo que se organiza em chamadas.");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "fim_do_envio",
                schema: "ingresso",
                table: "chamadas",
                type: "timestamp with time zone",
                nullable: false,
                comment: "Instante em que o envio da chamada termina.");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "inicio_do_envio",
                schema: "ingresso",
                table: "chamadas",
                type: "timestamp with time zone",
                nullable: false,
                comment: "Instante em que o envio da chamada começa.");

            migrationBuilder.AddColumn<Guid>(
                name: "processo_seletivo_id",
                schema: "ingresso",
                table: "chamadas",
                type: "uuid",
                nullable: false,
                comment: "Identificador do processo seletivo.");

            migrationBuilder.AddColumn<string>(
                name: "updated_by",
                schema: "ingresso",
                table: "chamadas",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                comment: "Identificador do responsável pela última alteração, quando disponível.");

            migrationBuilder.AddColumn<Guid>(
                name: "versao_configuracao_id",
                schema: "ingresso",
                table: "chamadas",
                type: "uuid",
                nullable: false,
                comment: "Identificador da versão do edital que a chamada segue.");

            migrationBuilder.CreateIndex(
                name: "ux_chamadas_processo_fase_numero",
                schema: "ingresso",
                table: "chamadas",
                columns: new[] { "processo_seletivo_id", "fase_chave", "numero" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_chamadas_periodo_de_envio",
                schema: "ingresso",
                table: "chamadas",
                sql: "fim_do_envio > inicio_do_envio");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RecusarRegistroExistente);

            migrationBuilder.DropIndex(
                name: "ux_chamadas_processo_fase_numero",
                schema: "ingresso",
                table: "chamadas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_chamadas_periodo_de_envio",
                schema: "ingresso",
                table: "chamadas");

            migrationBuilder.DropColumn(
                name: "oferta_curso_origem_id",
                schema: "ingresso",
                table: "convocacoes");

            migrationBuilder.DropColumn(
                name: "created_by",
                schema: "ingresso",
                table: "chamadas");

            migrationBuilder.DropColumn(
                name: "fase_chave",
                schema: "ingresso",
                table: "chamadas");

            migrationBuilder.DropColumn(
                name: "fim_do_envio",
                schema: "ingresso",
                table: "chamadas");

            migrationBuilder.DropColumn(
                name: "inicio_do_envio",
                schema: "ingresso",
                table: "chamadas");

            migrationBuilder.DropColumn(
                name: "processo_seletivo_id",
                schema: "ingresso",
                table: "chamadas");

            migrationBuilder.DropColumn(
                name: "updated_by",
                schema: "ingresso",
                table: "chamadas");

            migrationBuilder.DropColumn(
                name: "versao_configuracao_id",
                schema: "ingresso",
                table: "chamadas");

            migrationBuilder.AlterTable(
                name: "chamadas",
                schema: "ingresso",
                oldComment: "Chamadas de uma fase do processo seletivo.");

            migrationBuilder.AddColumn<Guid>(
                name: "candidato_id",
                schema: "ingresso",
                table: "convocacoes",
                type: "uuid",
                nullable: false,
                comment: "Identificador do candidato.");

            migrationBuilder.AddColumn<Guid>(
                name: "edital_id",
                schema: "ingresso",
                table: "chamadas",
                type: "uuid",
                nullable: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "prazo_manifestacao",
                schema: "ingresso",
                table: "chamadas",
                type: "timestamp with time zone",
                nullable: false);

            migrationBuilder.CreateIndex(
                name: "ux_chamadas_edital_id_numero",
                schema: "ingresso",
                table: "chamadas",
                columns: new[] { "edital_id", "numero" },
                unique: true);
        }
    }
}
