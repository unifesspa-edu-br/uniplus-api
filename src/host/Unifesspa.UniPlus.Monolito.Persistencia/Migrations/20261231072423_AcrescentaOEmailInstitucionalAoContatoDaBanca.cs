using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AcrescentaOEmailInstitucionalAoContatoDaBanca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "email_institucional_cifrado",
                schema: "selecao",
                table: "contatos_para_portarias",
                type: "bytea",
                nullable: true,
                comment: "E-mail institucional para convites, cifrado.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_contatos_para_portarias_email_institucional",
                schema: "selecao",
                table: "contatos_para_portarias",
                sql: "octet_length(email_institucional_cifrado) > 0 AND octet_length(email_institucional_cifrado) <= 2800");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_contatos_para_portarias_email_institucional",
                schema: "selecao",
                table: "contatos_para_portarias");

            migrationBuilder.DropColumn(
                name: "email_institucional_cifrado",
                schema: "selecao",
                table: "contatos_para_portarias");
        }
    }
}
