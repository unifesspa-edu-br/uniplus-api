using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class GuardaAConvocacaoNoPreenchimentoENoComprovante : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_preenchimentos_do_formulario_formulario",
                schema: "selecao",
                table: "preenchimentos_do_formulario");

            migrationBuilder.AddColumn<Guid>(
                name: "convocacao_id",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "uuid",
                nullable: true,
                comment: "Convocação para a qual o formulário foi preenchido; vazio no preenchimento feito na inscrição.");

            migrationBuilder.AddColumn<string>(
                name: "modalidade_codigo",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true,
                comment: "Código da modalidade de vaga em que a pessoa foi convocada, copiado da convocação.");

            migrationBuilder.AddColumn<string>(
                name: "modalidade_nome",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                comment: "Nome da modalidade de vaga em que a pessoa foi convocada, copiado da convocação.");

            migrationBuilder.AddColumn<Guid>(
                name: "convocacao_id",
                schema: "selecao",
                table: "comprovantes_inscricao",
                type: "uuid",
                nullable: true,
                comment: "Convocação para a qual o formulário foi enviado; vazio no comprovante da inscrição.");

            migrationBuilder.AddColumn<string>(
                name: "formulario_codigo",
                schema: "selecao",
                table: "comprovantes_inscricao",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true,
                comment: "Formulário enviado para a convocação; vazio no comprovante da inscrição.");

            migrationBuilder.AddColumn<string>(
                name: "modalidade_codigo",
                schema: "selecao",
                table: "comprovantes_inscricao",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true,
                comment: "Código da modalidade de vaga em que a pessoa foi convocada, copiado da convocação.");

            migrationBuilder.AddColumn<string>(
                name: "modalidade_nome",
                schema: "selecao",
                table: "comprovantes_inscricao",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                comment: "Nome da modalidade de vaga em que a pessoa foi convocada, copiado da convocação.");

            migrationBuilder.AddColumn<Guid>(
                name: "versao_configuracao_id",
                schema: "selecao",
                table: "comprovantes_inscricao",
                type: "uuid",
                nullable: true,
                comment: "Versão da configuração do processo fixada pela chamada; vazio no comprovante da inscrição.");

            migrationBuilder.CreateIndex(
                name: "ux_preenchimentos_do_formulario_formulario",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                columns: new[] { "inscricao_id", "formulario_codigo", "recurso_id", "convocacao_id" },
                unique: true,
                filter: "motivo = 'FORMULARIO'")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_preenchimentos_do_formulario_convocacao",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                sql: "num_nulls(convocacao_id, modalidade_codigo, modalidade_nome) IN (0, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_comprovantes_inscricao_convocacao",
                schema: "selecao",
                table: "comprovantes_inscricao",
                sql: "num_nulls(convocacao_id, formulario_codigo, versao_configuracao_id, modalidade_codigo, modalidade_nome) IN (0, 5)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_preenchimentos_do_formulario_formulario",
                schema: "selecao",
                table: "preenchimentos_do_formulario");

            migrationBuilder.DropCheckConstraint(
                name: "ck_preenchimentos_do_formulario_convocacao",
                schema: "selecao",
                table: "preenchimentos_do_formulario");

            migrationBuilder.DropCheckConstraint(
                name: "ck_comprovantes_inscricao_convocacao",
                schema: "selecao",
                table: "comprovantes_inscricao");

            migrationBuilder.DropColumn(
                name: "convocacao_id",
                schema: "selecao",
                table: "preenchimentos_do_formulario");

            migrationBuilder.DropColumn(
                name: "modalidade_codigo",
                schema: "selecao",
                table: "preenchimentos_do_formulario");

            migrationBuilder.DropColumn(
                name: "modalidade_nome",
                schema: "selecao",
                table: "preenchimentos_do_formulario");

            migrationBuilder.DropColumn(
                name: "convocacao_id",
                schema: "selecao",
                table: "comprovantes_inscricao");

            migrationBuilder.DropColumn(
                name: "formulario_codigo",
                schema: "selecao",
                table: "comprovantes_inscricao");

            migrationBuilder.DropColumn(
                name: "modalidade_codigo",
                schema: "selecao",
                table: "comprovantes_inscricao");

            migrationBuilder.DropColumn(
                name: "modalidade_nome",
                schema: "selecao",
                table: "comprovantes_inscricao");

            migrationBuilder.DropColumn(
                name: "versao_configuracao_id",
                schema: "selecao",
                table: "comprovantes_inscricao");

            migrationBuilder.CreateIndex(
                name: "ux_preenchimentos_do_formulario_formulario",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                columns: new[] { "inscricao_id", "formulario_codigo", "recurso_id" },
                unique: true,
                filter: "motivo = 'FORMULARIO'")
                .Annotation("Npgsql:NullsDistinct", false);
        }
    }
}
