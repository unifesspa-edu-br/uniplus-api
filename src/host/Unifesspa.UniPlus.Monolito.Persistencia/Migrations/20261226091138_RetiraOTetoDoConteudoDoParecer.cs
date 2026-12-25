using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class RetiraOTetoDoConteudoDoParecer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_pareceres_da_banca_cifra",
                schema: "selecao",
                table: "pareceres_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_itens_do_parecer_cifra",
                schema: "selecao",
                table: "itens_do_parecer");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pareceres_da_banca_cifra",
                schema: "selecao",
                table: "pareceres_da_banca",
                sql: "octet_length(conteudo_cifrado) > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_itens_do_parecer_cifra",
                schema: "selecao",
                table: "itens_do_parecer",
                sql: "octet_length(conteudo_cifrado) > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_pareceres_da_banca_cifra",
                schema: "selecao",
                table: "pareceres_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_itens_do_parecer_cifra",
                schema: "selecao",
                table: "itens_do_parecer");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pareceres_da_banca_cifra",
                schema: "selecao",
                table: "pareceres_da_banca",
                sql: "octet_length(conteudo_cifrado) > 0 AND octet_length(conteudo_cifrado) <= 16384");

            migrationBuilder.AddCheckConstraint(
                name: "ck_itens_do_parecer_cifra",
                schema: "selecao",
                table: "itens_do_parecer",
                sql: "octet_length(conteudo_cifrado) > 0 AND octet_length(conteudo_cifrado) <= 16384");
        }
    }
}
