using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class VerificaOsArquivosDaAdministracao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_situacao",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropIndex(
                name: "ux_arquivos_modelo_documento_formato_confirmado",
                schema: "configuracao",
                table: "arquivos_modelo_documento");

            migrationBuilder.DropCheckConstraint(
                name: "ck_arquivos_modelo_documento_situacao",
                schema: "configuracao",
                table: "arquivos_modelo_documento");

            migrationBuilder.AlterColumn<string>(
                name: "situacao",
                schema: "selecao",
                table: "modelos_de_documento",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                comment: "Situação do envio. Códigos: PENDENTE, CONFIRMADO, EM_VERIFICACAO, RECUSADO, REENVIO_NECESSARIO.",
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10,
                oldComment: "Situação do envio. Códigos: PENDENTE, CONFIRMADO.");

            GuardarERemoverGatilhos(migrationBuilder);

            migrationBuilder.AlterColumn<string>(
                name: "situacao",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                comment: "Situação do envio. Códigos: PENDENTE, CONFIRMADO, EM_VERIFICACAO, RECUSADO, REENVIO_NECESSARIO.",
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10,
                oldComment: "Situação do envio. Códigos: PENDENTE, CONFIRMADO.");

            RecriarGatilhos(migrationBuilder);

            migrationBuilder.AddColumn<string>(
                name: "etag",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                comment: "ETag do arquivo enviado.");

            migrationBuilder.AddColumn<string>(
                name: "motivo_da_recusa",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                comment: "Motivo da recusa na verificação. Códigos: TAMANHO_EXCEDIDO, FORMATO_NAO_CORRESPONDE, PDF_COM_SENHA, NAO_PASSOU_NA_VERIFICACAO_DE_SEGURANCA.");

            migrationBuilder.AlterColumn<string>(
                name: "situacao",
                schema: "configuracao",
                table: "arquivos_modelo_documento",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                comment: "Situação do arquivo. Códigos: PENDENTE, CONFIRMADO, RETIRADO, EM_VERIFICACAO, RECUSADO, REENVIO_NECESSARIO.",
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10,
                oldComment: "Situação do arquivo. Códigos: PENDENTE, CONFIRMADO, RETIRADO.");

            migrationBuilder.AddColumn<string>(
                name: "etag",
                schema: "configuracao",
                table: "arquivos_modelo_documento",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                comment: "ETag do arquivo enviado.");

            migrationBuilder.AddColumn<string>(
                name: "motivo_da_recusa",
                schema: "configuracao",
                table: "arquivos_modelo_documento",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                comment: "Motivo da recusa do arquivo. Códigos: TAMANHO_EXCEDIDO, FORMATO_NAO_CORRESPONDE, PDF_COM_SENHA, NAO_PASSOU_NA_VERIFICACAO_DE_SEGURANCA.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_situacao",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "situacao IN ('PENDENTE', 'CONFIRMADO', 'EM_VERIFICACAO', 'RECUSADO', 'REENVIO_NECESSARIO')");

            migrationBuilder.CreateIndex(
                name: "ux_arquivos_modelo_documento_formato_ocupado",
                schema: "configuracao",
                table: "arquivos_modelo_documento",
                columns: new[] { "modelo_documento_id", "formato" },
                unique: true,
                filter: "situacao IN ('EM_VERIFICACAO','CONFIRMADO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_arquivos_modelo_documento_situacao",
                schema: "configuracao",
                table: "arquivos_modelo_documento",
                sql: "situacao IN ('PENDENTE', 'CONFIRMADO', 'RETIRADO', 'EM_VERIFICACAO', 'RECUSADO', 'REENVIO_NECESSARIO')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_situacao",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropIndex(
                name: "ux_arquivos_modelo_documento_formato_ocupado",
                schema: "configuracao",
                table: "arquivos_modelo_documento");

            migrationBuilder.DropCheckConstraint(
                name: "ck_arquivos_modelo_documento_situacao",
                schema: "configuracao",
                table: "arquivos_modelo_documento");

            // Os estados de verificação não existem na versão anterior.
            migrationBuilder.Sql("UPDATE selecao.documentos_a_publicar SET situacao = 'PENDENTE' WHERE situacao IN ('EM_VERIFICACAO', 'RECUSADO', 'REENVIO_NECESSARIO')");
            migrationBuilder.Sql("UPDATE configuracao.arquivos_modelo_documento SET situacao = 'PENDENTE' WHERE situacao IN ('EM_VERIFICACAO', 'RECUSADO', 'REENVIO_NECESSARIO')");

            migrationBuilder.DropColumn(
                name: "etag",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropColumn(
                name: "motivo_da_recusa",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropColumn(
                name: "etag",
                schema: "configuracao",
                table: "arquivos_modelo_documento");

            migrationBuilder.DropColumn(
                name: "motivo_da_recusa",
                schema: "configuracao",
                table: "arquivos_modelo_documento");

            migrationBuilder.AlterColumn<string>(
                name: "situacao",
                schema: "selecao",
                table: "modelos_de_documento",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                comment: "Situação do envio. Códigos: PENDENTE, CONFIRMADO.",
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10,
                oldComment: "Situação do envio. Códigos: PENDENTE, CONFIRMADO, EM_VERIFICACAO, RECUSADO, REENVIO_NECESSARIO.");

            GuardarERemoverGatilhos(migrationBuilder);

            migrationBuilder.AlterColumn<string>(
                name: "situacao",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                comment: "Situação do envio. Códigos: PENDENTE, CONFIRMADO.",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldComment: "Situação do envio. Códigos: PENDENTE, CONFIRMADO, EM_VERIFICACAO, RECUSADO, REENVIO_NECESSARIO.");

            RecriarGatilhos(migrationBuilder);

            migrationBuilder.AlterColumn<string>(
                name: "situacao",
                schema: "configuracao",
                table: "arquivos_modelo_documento",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                comment: "Situação do arquivo. Códigos: PENDENTE, CONFIRMADO, RETIRADO.",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldComment: "Situação do arquivo. Códigos: PENDENTE, CONFIRMADO, RETIRADO, EM_VERIFICACAO, RECUSADO, REENVIO_NECESSARIO.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_situacao",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "situacao IN ('PENDENTE', 'CONFIRMADO')");

            migrationBuilder.CreateIndex(
                name: "ux_arquivos_modelo_documento_formato_confirmado",
                schema: "configuracao",
                table: "arquivos_modelo_documento",
                columns: new[] { "modelo_documento_id", "formato" },
                unique: true,
                filter: "situacao = 'CONFIRMADO'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_arquivos_modelo_documento_situacao",
                schema: "configuracao",
                table: "arquivos_modelo_documento",
                sql: "situacao IN ('PENDENTE', 'CONFIRMADO', 'RETIRADO')");
        }

        // O PostgreSQL não altera o tipo de coluna citada na condição de um gatilho;
        // guardar a definição do banco mantém a proteção sem repetir o script.
        private static void GuardarERemoverGatilhos(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMPORARY TABLE gatilhos_guardados ON COMMIT DROP AS
                SELECT tgname, pg_get_triggerdef(oid) AS definicao FROM pg_trigger
                WHERE tgrelid = 'selecao.documentos_a_publicar'::regclass
                  AND tgname IN ('trg_documentos_a_publicar_retencao_delete', 'trg_documentos_a_publicar_retencao_update');
                DO $$ DECLARE gatilho record; BEGIN
                    FOR gatilho IN SELECT tgname FROM gatilhos_guardados LOOP
                        EXECUTE format('DROP TRIGGER %I ON selecao.documentos_a_publicar', gatilho.tgname);
                    END LOOP;
                END $$;
                """);
        }

        private static void RecriarGatilhos(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ DECLARE gatilho record; BEGIN
                    FOR gatilho IN SELECT definicao FROM gatilhos_guardados LOOP
                        EXECUTE gatilho.definicao;
                    END LOOP;
                END $$;
                DROP TABLE gatilhos_guardados;
                """);
        }
    }
}
