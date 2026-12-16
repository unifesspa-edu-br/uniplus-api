using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaARetiradaDeBancaNaVersao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "retirada_na_versao",
                schema: "selecao",
                table: "bancas",
                type: "integer",
                nullable: true,
                comment: "Número da versão em que a banca foi retirada da configuração.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_retirada_na_versao",
                schema: "selecao",
                table: "bancas",
                sql: "retirada_na_versao IS NULL OR retirada_na_versao > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // ADR-0054: a reversão é feita por nova migration; remover a coluna deixaria o gatilho das identidades das bancas, que a lê, falhando na próxima gravação.
        }
    }
}
