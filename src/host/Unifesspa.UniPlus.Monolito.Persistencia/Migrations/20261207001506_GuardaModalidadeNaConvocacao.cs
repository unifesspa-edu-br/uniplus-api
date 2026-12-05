using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class GuardaModalidadeNaConvocacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_convocacoes_chamada_id",
                schema: "ingresso",
                table: "convocacoes");

            migrationBuilder.AddColumn<string>(
                name: "modalidade_codigo",
                schema: "ingresso",
                table: "convocacoes",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Código da modalidade do grupo de origem.");

            migrationBuilder.AddColumn<string>(
                name: "modalidade_nome",
                schema: "ingresso",
                table: "convocacoes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                comment: "Nome da modalidade do grupo de origem.");

            migrationBuilder.CreateIndex(
                name: "ux_convocacoes_chamada_inscricao",
                schema: "ingresso",
                table: "convocacoes",
                columns: new[] { "chamada_id", "inscricao_id" },
                unique: true,
                filter: "is_deleted = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_convocacoes_chamada_inscricao",
                schema: "ingresso",
                table: "convocacoes");

            migrationBuilder.DropColumn(
                name: "modalidade_codigo",
                schema: "ingresso",
                table: "convocacoes");

            migrationBuilder.DropColumn(
                name: "modalidade_nome",
                schema: "ingresso",
                table: "convocacoes");

            migrationBuilder.CreateIndex(
                name: "ix_convocacoes_chamada_id",
                schema: "ingresso",
                table: "convocacoes",
                column: "chamada_id");
        }
    }
}
