using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ExcluiFormaDeAceiteDosTermos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_versoes_do_termo_consentimento_forma_aceite",
                schema: "configuracao",
                table: "versoes_do_termo_consentimento");

            migrationBuilder.DropCheckConstraint(
                name: "ck_termos_de_consentimento_forma_aceite_rascunho",
                schema: "configuracao",
                table: "termos_de_consentimento");

            migrationBuilder.DropColumn(
                name: "forma_aceite",
                schema: "configuracao",
                table: "versoes_do_termo_consentimento");

            migrationBuilder.DropColumn(
                name: "forma_aceite",
                schema: "selecao",
                table: "termos_exigidos_formulario");

            migrationBuilder.DropColumn(
                name: "forma_aceite_rascunho",
                schema: "configuracao",
                table: "termos_de_consentimento");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "forma_aceite",
                schema: "configuracao",
                table: "versoes_do_termo_consentimento",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "",
                comment: "Códigos: A_DEFINIR, REGISTRO_SEM_ENDERECO_IP, REGISTRO_COM_ENDERECO_IP.");

            migrationBuilder.AddColumn<string>(
                name: "forma_aceite",
                schema: "selecao",
                table: "termos_exigidos_formulario",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "",
                comment: "Códigos: A_DEFINIR, REGISTRO_SEM_ENDERECO_IP, REGISTRO_COM_ENDERECO_IP.");

            migrationBuilder.AddColumn<string>(
                name: "forma_aceite_rascunho",
                schema: "configuracao",
                table: "termos_de_consentimento",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "",
                comment: "Códigos: A_DEFINIR, REGISTRO_SEM_ENDERECO_IP, REGISTRO_COM_ENDERECO_IP.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_versoes_do_termo_consentimento_forma_aceite",
                schema: "configuracao",
                table: "versoes_do_termo_consentimento",
                sql: "forma_aceite IN ('A_DEFINIR', 'REGISTRO_SEM_ENDERECO_IP', 'REGISTRO_COM_ENDERECO_IP')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_termos_de_consentimento_forma_aceite_rascunho",
                schema: "configuracao",
                table: "termos_de_consentimento",
                sql: "forma_aceite_rascunho IN ('A_DEFINIR', 'REGISTRO_SEM_ENDERECO_IP', 'REGISTRO_COM_ENDERECO_IP')");
        }
    }
}
