using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AceitaOResultadoPorBancaNaFormaDeAberturaDoRecurso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_recursos_configurados_da_fase_forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_fase");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recursos_configurados_da_etapa_forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_etapa");

            migrationBuilder.AlterColumn<string>(
                name: "forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_fase",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                comment: "Como o recurso é aberto em relação aos resultados preliminares; ausente conserva a forma anterior. Códigos: RESULTADO_PRELIMINAR_CONSOLIDADO, RESULTADO_POR_BANCA.",
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40,
                oldNullable: true,
                oldComment: "Como o recurso é aberto em relação aos resultados preliminares; ausente conserva a forma anterior. Código: RESULTADO_PRELIMINAR_CONSOLIDADO.");

            migrationBuilder.AlterColumn<string>(
                name: "forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_etapa",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                comment: "Como o recurso é aberto em relação aos resultados preliminares; ausente conserva a forma anterior. Códigos: RESULTADO_PRELIMINAR_CONSOLIDADO, RESULTADO_POR_BANCA.",
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40,
                oldNullable: true,
                oldComment: "Como o recurso é aberto em relação aos resultados preliminares; ausente conserva a forma anterior. Código: RESULTADO_PRELIMINAR_CONSOLIDADO.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recursos_configurados_da_fase_forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_fase",
                sql: "forma_de_abertura_do_recurso IS NULL OR forma_de_abertura_do_recurso IN ('RESULTADO_PRELIMINAR_CONSOLIDADO', 'RESULTADO_POR_BANCA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recursos_configurados_da_etapa_forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_etapa",
                sql: "forma_de_abertura_do_recurso IS NULL OR forma_de_abertura_do_recurso IN ('RESULTADO_PRELIMINAR_CONSOLIDADO', 'RESULTADO_POR_BANCA')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_recursos_configurados_da_fase_forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_fase");

            migrationBuilder.DropCheckConstraint(
                name: "ck_recursos_configurados_da_etapa_forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_etapa");

            migrationBuilder.AlterColumn<string>(
                name: "forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_fase",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                comment: "Como o recurso é aberto em relação aos resultados preliminares; ausente conserva a forma anterior. Código: RESULTADO_PRELIMINAR_CONSOLIDADO.",
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40,
                oldNullable: true,
                oldComment: "Como o recurso é aberto em relação aos resultados preliminares; ausente conserva a forma anterior. Códigos: RESULTADO_PRELIMINAR_CONSOLIDADO, RESULTADO_POR_BANCA.");

            migrationBuilder.AlterColumn<string>(
                name: "forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_etapa",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                comment: "Como o recurso é aberto em relação aos resultados preliminares; ausente conserva a forma anterior. Código: RESULTADO_PRELIMINAR_CONSOLIDADO.",
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40,
                oldNullable: true,
                oldComment: "Como o recurso é aberto em relação aos resultados preliminares; ausente conserva a forma anterior. Códigos: RESULTADO_PRELIMINAR_CONSOLIDADO, RESULTADO_POR_BANCA.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recursos_configurados_da_fase_forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_fase",
                sql: "forma_de_abertura_do_recurso IS NULL OR forma_de_abertura_do_recurso IN ('RESULTADO_PRELIMINAR_CONSOLIDADO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recursos_configurados_da_etapa_forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_etapa",
                sql: "forma_de_abertura_do_recurso IS NULL OR forma_de_abertura_do_recurso IN ('RESULTADO_PRELIMINAR_CONSOLIDADO')");
        }
    }
}
