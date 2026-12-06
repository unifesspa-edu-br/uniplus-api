using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class CadastraModelosDeDocumento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "modelos_documento",
                schema: "configuracao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do modelo."),
                    nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, comment: "Nome do modelo."),
                    descricao = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, comment: "Descrição do modelo."),
                    tipo_documento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do tipo de documento."),
                    situacao = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, comment: "Situação do modelo. Códigos: ATIVO, INATIVO."),
                    created_by = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Identificador do responsável pela criação, quando disponível."),
                    updated_by = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Identificador do responsável pela última alteração, quando disponível."),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false, comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_modelos_documento", x => x.id);
                    table.CheckConstraint("ck_modelos_documento_situacao", "situacao IN ('ATIVO', 'INATIVO')");
                    table.ForeignKey(
                        name: "fk_modelos_documento_tipo_documento_tipo_documento_id",
                        column: x => x.tipo_documento_id,
                        principalSchema: "configuracao",
                        principalTable: "tipos_de_documento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Modelos de documento do cadastro institucional.");

            migrationBuilder.CreateTable(
                name: "arquivos_modelo_documento",
                schema: "configuracao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do arquivo."),
                    modelo_documento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do modelo."),
                    formato = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false, comment: "Formato do arquivo. Códigos: PDF, DOCX, XLSX, ODT, ODS."),
                    situacao = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, comment: "Situação do arquivo. Códigos: PENDENTE, CONFIRMADO, RETIRADO."),
                    nome_arquivo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false, comment: "Nome do arquivo enviado."),
                    object_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, comment: "Chave do arquivo enviado."),
                    object_key_confirmado = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, comment: "Chave da cópia confirmada."),
                    expira_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Fim do prazo de envio."),
                    tamanho_bytes = table.Column<long>(type: "bigint", nullable: true, comment: "Tamanho do arquivo em bytes."),
                    hash_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true, comment: "Hash SHA-256 do arquivo."),
                    confirmado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da confirmação."),
                    retirado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da retirada."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_arquivos_modelo_documento", x => x.id);
                    table.CheckConstraint("ck_arquivos_modelo_documento_formato", "formato IN ('PDF', 'DOCX', 'XLSX', 'ODT', 'ODS')");
                    table.CheckConstraint("ck_arquivos_modelo_documento_retirado_com_data", "situacao <> 'RETIRADO' OR retirado_em IS NOT NULL");
                    table.CheckConstraint("ck_arquivos_modelo_documento_situacao", "situacao IN ('PENDENTE', 'CONFIRMADO', 'RETIRADO')");
                    table.ForeignKey(
                        name: "fk_arquivos_modelo_documento_modelo_de_documento",
                        column: x => x.modelo_documento_id,
                        principalSchema: "configuracao",
                        principalTable: "modelos_documento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Arquivos dos modelos de documento.");

            migrationBuilder.CreateIndex(
                name: "ix_arquivos_modelo_documento_pendentes",
                schema: "configuracao",
                table: "arquivos_modelo_documento",
                column: "expira_em",
                filter: "situacao = 'PENDENTE'");

            migrationBuilder.CreateIndex(
                name: "ux_arquivos_modelo_documento_formato_confirmado",
                schema: "configuracao",
                table: "arquivos_modelo_documento",
                columns: new[] { "modelo_documento_id", "formato" },
                unique: true,
                filter: "situacao = 'CONFIRMADO'");

            migrationBuilder.CreateIndex(
                name: "ix_modelos_documento_tipo",
                schema: "configuracao",
                table: "modelos_documento",
                column: "tipo_documento_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "arquivos_modelo_documento",
                schema: "configuracao");

            migrationBuilder.DropTable(
                name: "modelos_documento",
                schema: "configuracao");
        }
    }
}
