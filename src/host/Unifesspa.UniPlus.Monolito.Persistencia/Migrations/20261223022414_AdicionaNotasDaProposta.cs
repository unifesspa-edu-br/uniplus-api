using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaNotasDaProposta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "notas_da_proposta",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da nota."),
                    proposta_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Proposta que corrige a nota."),
                    edicao_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Edição do ENEM da nota."),
                    area_codigo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, comment: "Área de avaliação do ENEM."),
                    nota = table.Column<decimal>(type: "numeric(7,3)", precision: 7, scale: 3, nullable: false, comment: "Nota corrigida da área, de 0 a 1000."),
                    situacao = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false, comment: "Se a pessoa fez a prova da área ou faltou. Códigos: PRESENTE, AUSENTE.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notas_da_proposta", x => x.id);
                    table.CheckConstraint("ck_notas_da_proposta_area", "area_codigo IN ('REDACAO', 'CIENCIAS_DA_NATUREZA', 'CIENCIAS_HUMANAS', 'LINGUAGENS', 'MATEMATICA')");
                    table.CheckConstraint("ck_notas_da_proposta_ausente", "situacao <> 'AUSENTE' OR nota = 0");
                    table.CheckConstraint("ck_notas_da_proposta_edicao", "edicao_codigo <> ''");
                    table.CheckConstraint("ck_notas_da_proposta_nota", "nota BETWEEN 0 AND 1000");
                    table.CheckConstraint("ck_notas_da_proposta_situacao", "situacao IN ('PRESENTE', 'AUSENTE')");
                    table.ForeignKey(
                        name: "fk_notas_da_proposta_proposta",
                        column: x => x.proposta_id,
                        principalSchema: "selecao",
                        principalTable: "propostas_do_julgamento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Nota do ENEM que a proposta corrige, por edição e área. A linha nunca é alterada nem apagada.");

            migrationBuilder.CreateIndex(
                name: "ux_notas_da_proposta_edicao_area",
                schema: "selecao",
                table: "notas_da_proposta",
                columns: new[] { "proposta_id", "edicao_codigo", "area_codigo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notas_da_proposta",
                schema: "selecao");
        }
    }
}
