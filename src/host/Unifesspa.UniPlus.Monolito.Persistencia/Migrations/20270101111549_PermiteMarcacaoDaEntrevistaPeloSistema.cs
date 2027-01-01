using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class PermiteMarcacaoDaEntrevistaPeloSistema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "agendada_por_emissor",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                comment: "Emissor da conta de quem agendou, vazio quando foi o sistema.",
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldComment: "Emissor da conta de quem agendou.");

            migrationBuilder.AlterColumn<string>(
                name: "agendada_por_conta_id",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                comment: "Conta de quem agendou, vazia quando foi o sistema.",
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldComment: "Conta de quem agendou.");

            migrationBuilder.AlterColumn<string>(
                name: "incluida_por_emissor",
                schema: "selecao",
                table: "participantes_da_sessao",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                comment: "Emissor da conta de quem incluiu a pessoa na sessão, vazio quando foi o sistema.",
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldComment: "Emissor da conta de quem incluiu a pessoa na sessão.");

            migrationBuilder.AlterColumn<string>(
                name: "incluida_por_conta_id",
                schema: "selecao",
                table: "participantes_da_sessao",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                comment: "Conta de quem incluiu a pessoa na sessão, vazia quando foi o sistema.",
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldComment: "Conta de quem incluiu a pessoa na sessão.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sessoes_da_banca_autoria",
                schema: "selecao",
                table: "sessoes_da_banca",
                sql: "num_nonnulls(agendada_por_emissor, agendada_por_conta_id) IN (0, 2)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_participantes_da_sessao_autoria",
                schema: "selecao",
                table: "participantes_da_sessao",
                sql: "num_nonnulls(incluida_por_emissor, incluida_por_conta_id) IN (0, 2)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sessoes_da_banca_autoria",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_participantes_da_sessao_autoria",
                schema: "selecao",
                table: "participantes_da_sessao");

            migrationBuilder.AlterColumn<string>(
                name: "agendada_por_emissor",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "",
                comment: "Emissor da conta de quem agendou.",
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldNullable: true,
                oldComment: "Emissor da conta de quem agendou, vazio quando foi o sistema.");

            migrationBuilder.AlterColumn<string>(
                name: "agendada_por_conta_id",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "",
                comment: "Conta de quem agendou.",
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldNullable: true,
                oldComment: "Conta de quem agendou, vazia quando foi o sistema.");

            migrationBuilder.AlterColumn<string>(
                name: "incluida_por_emissor",
                schema: "selecao",
                table: "participantes_da_sessao",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "",
                comment: "Emissor da conta de quem incluiu a pessoa na sessão.",
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldNullable: true,
                oldComment: "Emissor da conta de quem incluiu a pessoa na sessão, vazio quando foi o sistema.");

            migrationBuilder.AlterColumn<string>(
                name: "incluida_por_conta_id",
                schema: "selecao",
                table: "participantes_da_sessao",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "",
                comment: "Conta de quem incluiu a pessoa na sessão.",
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldNullable: true,
                oldComment: "Conta de quem incluiu a pessoa na sessão, vazia quando foi o sistema.");
        }
    }
}
