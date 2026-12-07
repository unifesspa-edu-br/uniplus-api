using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ApagaEnvioDeModeloPorProcesso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_exigidos_modelo_formato",
                schema: "selecao",
                table: "documentos_exigidos");

            migrationBuilder.DropColumn(
                name: "modelo_id",
                schema: "selecao",
                table: "documentos_exigidos");

            migrationBuilder.DropColumn(
                name: "modelo_nome_arquivo",
                schema: "selecao",
                table: "documentos_exigidos");

            migrationBuilder.DropColumn(
                name: "modelo_formato",
                schema: "selecao",
                table: "documentos_exigidos");

            migrationBuilder.DropColumn(
                name: "modelo_hash_sha256",
                schema: "selecao",
                table: "documentos_exigidos");

            migrationBuilder.DropTable(
                name: "modelos_de_documento",
                schema: "selecao");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "modelo_id",
                schema: "selecao",
                table: "documentos_exigidos",
                type: "uuid",
                nullable: true,
                comment: "Modelo de documento que a exigência oferece ao candidato; vazio quando não há modelo.");

            migrationBuilder.AddColumn<string>(
                name: "modelo_nome_arquivo",
                schema: "selecao",
                table: "documentos_exigidos",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true,
                comment: "Nome do arquivo do modelo de documento, copiado ao gravar a exigência.");

            migrationBuilder.AddColumn<string>(
                name: "modelo_formato",
                schema: "selecao",
                table: "documentos_exigidos",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true,
                comment: "Formato do arquivo do modelo, copiado ao gravar a exigência. Códigos: DOCX, ODT, PDF.");

            migrationBuilder.AddColumn<string>(
                name: "modelo_hash_sha256",
                schema: "selecao",
                table: "documentos_exigidos",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                comment: "Resumo SHA-256 do arquivo do modelo, copiado ao gravar a exigência.");

            migrationBuilder.CreateTable(
                name: "modelos_de_documento",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do modelo."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do processo seletivo que oferece o modelo nas exigências. Antes da primeira publicação é o identificador do rascunho do processo, que a publicação mantém como identificador do processo; por isso a coluna não tem chave estrangeira, e a aplicação confere que o rascunho ou o processo existe."),
                    nome_arquivo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false, comment: "Nome do arquivo recebido no download."),
                    formato = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false, comment: "Formato do documento. Códigos: DOCX, ODT, PDF."),
                    object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, comment: "Chave do arquivo enviado no armazenamento privado."),
                    situacao = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, comment: "Situação do envio. Códigos: PENDENTE, CONFIRMADO, EM_VERIFICACAO, RECUSADO, REENVIO_NECESSARIO."),
                    expira_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora em que o prazo de envio termina."),
                    tamanho_bytes = table.Column<long>(type: "bigint", nullable: true, comment: "Tamanho do arquivo confirmado em bytes, quando houver."),
                    hash_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true, comment: "Hash SHA-256 do arquivo confirmado, quando houver."),
                    confirmado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da confirmação do envio, quando houver."),
                    object_key_confirmado = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, comment: "Chave da cópia gravada na confirmação, quando houver."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_modelos_de_documento", x => x.id);
                    table.CheckConstraint("ck_modelos_de_documento_formato", "formato IN ('DOCX', 'ODT', 'PDF')");
                    table.CheckConstraint("ck_modelos_de_documento_situacao", "situacao IN ('PENDENTE', 'CONFIRMADO')");
                },
                comment: "Modelos editáveis oferecidos nas exigências de um processo seletivo.");

            migrationBuilder.CreateIndex(
                name: "ix_modelos_de_documento_processo",
                schema: "selecao",
                table: "modelos_de_documento",
                column: "processo_seletivo_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_exigidos_modelo_formato",
                schema: "selecao",
                table: "documentos_exigidos",
                sql: "modelo_formato IS NULL OR modelo_formato IN ('DOCX', 'ODT', 'PDF')");
        }
    }
}
