using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class GuardaTipoDaConvocacaoEAtoDaChamada : Migration
    {
        // O valor padrão existe só para preencher as convocações já gravadas, todas para vaga: o modelo não o tem.
        private const string RetirarOValorPadraoDoTipo = "ALTER TABLE ingresso.convocacoes ALTER COLUMN tipo DROP DEFAULT;";

        // O ato fica vazio nas chamadas já gravadas: a lista delas foi informada, e não saiu de ato algum.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "tipo",
                schema: "ingresso",
                table: "convocacoes",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "VAGA",
                comment: "Para que a pessoa foi convocada: vaga ou cadastro de reserva. Códigos: VAGA, CADASTRO_DE_RESERVA.");

            migrationBuilder.Sql(RetirarOValorPadraoDoTipo);

            migrationBuilder.AddColumn<Guid>(
                name: "ato_da_classificacao_id",
                schema: "ingresso",
                table: "chamadas",
                type: "uuid",
                nullable: true,
                comment: "Identificador do ato do resultado de onde a lista de convocados saiu.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_convocacoes_tipo",
                schema: "ingresso",
                table: "convocacoes",
                sql: "tipo IN ('VAGA', 'CADASTRO_DE_RESERVA')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_convocacoes_tipo",
                schema: "ingresso",
                table: "convocacoes");

            migrationBuilder.DropColumn(
                name: "tipo",
                schema: "ingresso",
                table: "convocacoes");

            migrationBuilder.DropColumn(
                name: "ato_da_classificacao_id",
                schema: "ingresso",
                table: "chamadas");
        }
    }
}
