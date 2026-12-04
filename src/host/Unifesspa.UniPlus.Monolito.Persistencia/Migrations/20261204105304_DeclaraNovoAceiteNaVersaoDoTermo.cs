using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class DeclaraNovoAceiteNaVersaoDoTermo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "exige_novo_aceite",
                schema: "autorizacao",
                table: "versoes_do_termo",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "numero_da_versao_exigida",
                schema: "autorizacao",
                table: "termos_de_responsabilidade",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.UpdateData(
                schema: "autorizacao",
                table: "termos_de_responsabilidade",
                keyColumn: "id",
                keyValue: new Guid("019a0000-0000-7000-8000-0000000000a1"),
                column: "numero_da_versao_exigida",
                value: 0);

            migrationBuilder.Sql("""
                UPDATE autorizacao.versoes_do_termo SET exige_novo_aceite = true WHERE numero = 1;
                UPDATE autorizacao.termos_de_responsabilidade SET numero_da_versao_exigida = 1 WHERE ultimo_numero > 0;
                ALTER TABLE autorizacao.versoes_do_termo ALTER COLUMN exige_novo_aceite DROP DEFAULT;
                ALTER TABLE autorizacao.termos_de_responsabilidade ALTER COLUMN numero_da_versao_exigida DROP DEFAULT;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_versoes_do_termo_primeira_exigida",
                schema: "autorizacao",
                table: "versoes_do_termo",
                sql: "numero > 1 OR exige_novo_aceite");

            migrationBuilder.AddCheckConstraint(
                name: "ck_termos_de_responsabilidade_numero_da_versao_exigida",
                schema: "autorizacao",
                table: "termos_de_responsabilidade",
                sql: "numero_da_versao_exigida BETWEEN 0 AND ultimo_numero AND (numero_da_versao_exigida = 0) = (ultimo_numero = 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_versoes_do_termo_primeira_exigida",
                schema: "autorizacao",
                table: "versoes_do_termo");

            migrationBuilder.DropCheckConstraint(
                name: "ck_termos_de_responsabilidade_numero_da_versao_exigida",
                schema: "autorizacao",
                table: "termos_de_responsabilidade");

            migrationBuilder.DropColumn(
                name: "exige_novo_aceite",
                schema: "autorizacao",
                table: "versoes_do_termo");

            migrationBuilder.DropColumn(
                name: "numero_da_versao_exigida",
                schema: "autorizacao",
                table: "termos_de_responsabilidade");
        }
    }
}
