using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class GuardaAOrigemDoEnvioAoInep : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "banca_id",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep",
                type: "uuid",
                nullable: true,
                comment: "Identidade permanente da banca que gerou o envio; vazia nos envios gerados antes de a origem ser guardada.");

            migrationBuilder.AddColumn<Guid>(
                name: "tipo_fase_origem_id",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep",
                type: "uuid",
                nullable: true,
                comment: "Tipo da fase do cronograma em que a banca atuou; vazio nos envios gerados antes de a origem ser guardada.");

            migrationBuilder.AddColumn<Guid>(
                name: "versao_configuracao_id",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep",
                type: "uuid",
                nullable: true,
                comment: "Versão da configuração em que o acesso ao envio foi decidido; vazia nos envios gerados antes de a origem ser guardada.");

            migrationBuilder.CreateIndex(
                name: "ix_geracoes_de_envio_ao_inep_banca_id",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep",
                column: "banca_id");

            migrationBuilder.CreateIndex(
                name: "ix_geracoes_de_envio_ao_inep_versao_configuracao_id",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep",
                column: "versao_configuracao_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_geracoes_de_envio_ao_inep_origem",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep",
                sql: "num_nonnulls(tipo_fase_origem_id, versao_configuracao_id, banca_id) IN (0, 3)");

            migrationBuilder.AddForeignKey(
                name: "fk_geracoes_de_envio_ao_inep_banca",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep",
                column: "banca_id",
                principalSchema: "selecao",
                principalTable: "bancas",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_geracoes_de_envio_ao_inep_versao_configuracao",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep",
                column: "versao_configuracao_id",
                principalSchema: "selecao",
                principalTable: "versoes_configuracao",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_geracoes_de_envio_ao_inep_banca",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep");

            migrationBuilder.DropForeignKey(
                name: "fk_geracoes_de_envio_ao_inep_versao_configuracao",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep");

            migrationBuilder.DropIndex(
                name: "ix_geracoes_de_envio_ao_inep_banca_id",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep");

            migrationBuilder.DropIndex(
                name: "ix_geracoes_de_envio_ao_inep_versao_configuracao_id",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep");

            migrationBuilder.DropCheckConstraint(
                name: "ck_geracoes_de_envio_ao_inep_origem",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep");

            migrationBuilder.DropColumn(
                name: "banca_id",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep");

            migrationBuilder.DropColumn(
                name: "tipo_fase_origem_id",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep");

            migrationBuilder.DropColumn(
                name: "versao_configuracao_id",
                schema: "selecao",
                table: "geracoes_de_envio_ao_inep");
        }
    }
}
