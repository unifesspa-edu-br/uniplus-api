using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ConfereAceiteDoTermoNoUso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_aceites_do_termo_versao_do_termo_id",
                schema: "autorizacao",
                table: "aceites_do_termo");

            migrationBuilder.DropIndex(
                name: "ux_aceites_do_termo_pedido",
                schema: "autorizacao",
                table: "aceites_do_termo");

            migrationBuilder.AlterColumn<Guid>(
                name: "pedido_id",
                schema: "autorizacao",
                table: "aceites_do_termo",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid[]>(
                name: "concessoes_cobertas",
                schema: "autorizacao",
                table: "aceites_do_termo",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'::uuid[]");

            migrationBuilder.CreateIndex(
                name: "ix_aceites_do_termo_pessoa_numero",
                schema: "autorizacao",
                table: "aceites_do_termo",
                columns: new[] { "pessoa_emissor", "pessoa_conta_id", "numero" });

            migrationBuilder.CreateIndex(
                name: "ux_aceites_do_termo_pedido",
                schema: "autorizacao",
                table: "aceites_do_termo",
                column: "pedido_id",
                unique: true,
                filter: "pedido_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_aceites_do_termo_uso",
                schema: "autorizacao",
                table: "aceites_do_termo",
                columns: new[] { "versao_do_termo_id", "pessoa_emissor", "pessoa_conta_id" },
                unique: true,
                filter: "pedido_id IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_aceites_do_termo_origem",
                schema: "autorizacao",
                table: "aceites_do_termo",
                sql: "(pedido_id IS NULL) = (cardinality(concessoes_cobertas) > 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // O esquema anterior só conhece aceite dado em pedido; o aceite no uso não tem pedido a que se ligar.
            migrationBuilder.Sql("DELETE FROM autorizacao.aceites_do_termo WHERE pedido_id IS NULL;");

            migrationBuilder.DropIndex(
                name: "ix_aceites_do_termo_pessoa_numero",
                schema: "autorizacao",
                table: "aceites_do_termo");

            migrationBuilder.DropIndex(
                name: "ux_aceites_do_termo_pedido",
                schema: "autorizacao",
                table: "aceites_do_termo");

            migrationBuilder.DropIndex(
                name: "ux_aceites_do_termo_uso",
                schema: "autorizacao",
                table: "aceites_do_termo");

            migrationBuilder.DropCheckConstraint(
                name: "ck_aceites_do_termo_origem",
                schema: "autorizacao",
                table: "aceites_do_termo");

            migrationBuilder.DropColumn(
                name: "concessoes_cobertas",
                schema: "autorizacao",
                table: "aceites_do_termo");

            migrationBuilder.AlterColumn<Guid>(
                name: "pedido_id",
                schema: "autorizacao",
                table: "aceites_do_termo",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_aceites_do_termo_versao_do_termo_id",
                schema: "autorizacao",
                table: "aceites_do_termo",
                column: "versao_do_termo_id");

            migrationBuilder.CreateIndex(
                name: "ux_aceites_do_termo_pedido",
                schema: "autorizacao",
                table: "aceites_do_termo",
                column: "pedido_id",
                unique: true);

        }
    }
}
