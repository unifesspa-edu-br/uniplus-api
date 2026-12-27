using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaOAssinadoDoResultado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");

            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_finalidade",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.AlterColumn<string>(
                name: "object_key_confirmado",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                comment: "Chave da cópia gravada na confirmação; vazia antes dela e depois que o arquivo é apagado.",
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true,
                oldComment: "Chave da cópia gravada na confirmação, quando houver.");

            migrationBuilder.AlterColumn<string>(
                name: "motivo_da_recusa",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                comment: "Motivo da recusa na verificação. Códigos: TAMANHO_EXCEDIDO, FORMATO_NAO_CORRESPONDE, PDF_COM_SENHA, NAO_PASSOU_NA_VERIFICACAO_DE_SEGURANCA, NAO_E_O_ARQUIVO_GERADO, SEM_ASSINATURA.",
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40,
                oldNullable: true,
                oldComment: "Motivo da recusa na verificação. Códigos: TAMANHO_EXCEDIDO, FORMATO_NAO_CORRESPONDE, PDF_COM_SENHA, NAO_PASSOU_NA_VERIFICACAO_DE_SEGURANCA.");

            migrationBuilder.AlterColumn<string>(
                name: "finalidade",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(19)",
                maxLength: 19,
                nullable: false,
                comment: "Finalidade do documento. Códigos: DOCUMENTO_DO_EDITAL, ANEXO_DO_EDITAL, DOCUMENTO_DE_ATO, ANEXO_DO_RESULTADO, LISTA_ASSINADA.",
                oldClrType: typeof(string),
                oldType: "character varying(19)",
                oldMaxLength: 19,
                oldComment: "Finalidade do documento. Códigos: DOCUMENTO_DO_EDITAL, ANEXO_DO_EDITAL, DOCUMENTO_DE_ATO, ANEXO_DO_RESULTADO.");

            migrationBuilder.AddColumn<Guid>(
                name: "arquivo_gerado_id",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "uuid",
                nullable: true,
                comment: "Registro desta mesma tabela com o PDF gerado pelo sistema que este arquivo devolve assinado; vazio nas outras finalidades.");

            migrationBuilder.CreateIndex(
                name: "ix_documentos_a_publicar_arquivo_gerado",
                schema: "selecao",
                table: "documentos_a_publicar",
                column: "arquivo_gerado_id",
                filter: "arquivo_gerado_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_arquivo_gerado",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "(arquivo_gerado_id IS NOT NULL) = (finalidade = 'LISTA_ASSINADA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_finalidade",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "finalidade IN ('DOCUMENTO_DO_EDITAL', 'ANEXO_DO_EDITAL', 'DOCUMENTO_DE_ATO', 'ANEXO_DO_RESULTADO', 'LISTA_ASSINADA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_lista_assinada_pdf",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "finalidade <> 'LISTA_ASSINADA' OR formato = 'PDF'");

            migrationBuilder.AddForeignKey(
                name: "fk_documentos_a_publicar_arquivo_gerado",
                schema: "selecao",
                table: "documentos_a_publicar",
                column: "arquivo_gerado_id",
                principalSchema: "selecao",
                principalTable: "documentos_a_publicar",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");

            migrationBuilder.DropForeignKey(
                name: "fk_documentos_a_publicar_arquivo_gerado",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropIndex(
                name: "ix_documentos_a_publicar_arquivo_gerado",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_arquivo_gerado",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_finalidade",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_lista_assinada_pdf",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropColumn(
                name: "arquivo_gerado_id",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.AlterColumn<string>(
                name: "object_key_confirmado",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                comment: "Chave da cópia gravada na confirmação, quando houver.",
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true,
                oldComment: "Chave da cópia gravada na confirmação; vazia antes dela e depois que o arquivo é apagado.");

            migrationBuilder.AlterColumn<string>(
                name: "motivo_da_recusa",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                comment: "Motivo da recusa na verificação. Códigos: TAMANHO_EXCEDIDO, FORMATO_NAO_CORRESPONDE, PDF_COM_SENHA, NAO_PASSOU_NA_VERIFICACAO_DE_SEGURANCA.",
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40,
                oldNullable: true,
                oldComment: "Motivo da recusa na verificação. Códigos: TAMANHO_EXCEDIDO, FORMATO_NAO_CORRESPONDE, PDF_COM_SENHA, NAO_PASSOU_NA_VERIFICACAO_DE_SEGURANCA, NAO_E_O_ARQUIVO_GERADO, SEM_ASSINATURA.");

            migrationBuilder.AlterColumn<string>(
                name: "finalidade",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(19)",
                maxLength: 19,
                nullable: false,
                comment: "Finalidade do documento. Códigos: DOCUMENTO_DO_EDITAL, ANEXO_DO_EDITAL, DOCUMENTO_DE_ATO, ANEXO_DO_RESULTADO.",
                oldClrType: typeof(string),
                oldType: "character varying(19)",
                oldMaxLength: 19,
                oldComment: "Finalidade do documento. Códigos: DOCUMENTO_DO_EDITAL, ANEXO_DO_EDITAL, DOCUMENTO_DE_ATO, ANEXO_DO_RESULTADO, LISTA_ASSINADA.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_finalidade",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "finalidade IN ('DOCUMENTO_DO_EDITAL', 'ANEXO_DO_EDITAL', 'DOCUMENTO_DE_ATO', 'ANEXO_DO_RESULTADO')");
        }
    }
}
