using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class GuardaQuemIndicouABancaDoRecurso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "indicado_por_conta_id",
                schema: "selecao",
                table: "encaminhamentos_do_recurso",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                comment: "Conta de quem indicou a banca; nula quando o sistema a escolheu.");

            migrationBuilder.AddColumn<string>(
                name: "indicado_por_emissor",
                schema: "selecao",
                table: "encaminhamentos_do_recurso",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                comment: "Emissor da conta de quem indicou a banca; nulo quando o sistema a escolheu.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_encaminhamentos_do_recurso_autoria",
                schema: "selecao",
                table: "encaminhamentos_do_recurso",
                sql: "num_nonnulls(indicado_por_emissor, indicado_por_conta_id) IN (0, 2)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_encaminhamentos_do_recurso_autoria",
                schema: "selecao",
                table: "encaminhamentos_do_recurso");

            migrationBuilder.DropColumn(
                name: "indicado_por_conta_id",
                schema: "selecao",
                table: "encaminhamentos_do_recurso");

            migrationBuilder.DropColumn(
                name: "indicado_por_emissor",
                schema: "selecao",
                table: "encaminhamentos_do_recurso");
        }
    }
}
