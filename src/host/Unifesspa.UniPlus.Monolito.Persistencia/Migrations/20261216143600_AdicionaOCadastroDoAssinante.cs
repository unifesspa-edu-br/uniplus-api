using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaOCadastroDoAssinante : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cadastros_de_assinantes",
                schema: "configuracao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    cpf_cifrado = table.Column<byte[]>(type: "bytea", nullable: false),
                    cpf_indice_cego = table.Column<byte[]>(type: "bytea", nullable: false),
                    email_cifrado = table.Column<byte[]>(type: "bytea", nullable: false),
                    telefone_cifrado = table.Column<byte[]>(type: "bytea", nullable: false),
                    unidade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    situacao = table.Column<short>(type: "smallint", nullable: false),
                    referencia_do_convite = table.Column<Guid>(type: "uuid", nullable: false),
                    revisao_do_aceite = table.Column<int>(type: "integer", nullable: false),
                    revisao_confirmada = table.Column<int>(type: "integer", nullable: false),
                    primeiro_aceite_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ultimo_aceite_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    conta_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    conta_codigo = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    aviso_de_aceite_id = table.Column<Guid>(type: "uuid", nullable: true),
                    versao_do_cadastro = table.Column<int>(type: "integer", nullable: false),
                    created_by = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Identificador do responsável pela criação, quando disponível."),
                    updated_by = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Identificador do responsável pela última alteração, quando disponível."),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false, comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver."),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false, comment: "Indica se o registro foi excluído logicamente."),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da exclusão lógica, quando houver."),
                    deleted_by = table.Column<string>(type: "text", nullable: true, comment: "Identificador do responsável pela exclusão lógica, quando disponível.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cadastros_de_assinantes", x => x.id);
                    table.CheckConstraint("ck_cadastros_de_assinantes_conta_completa", "(conta_emissor IS NULL) = (conta_codigo IS NULL)");
                    table.CheckConstraint("ck_cadastros_de_assinantes_primeiro_aceite_com_conta", "primeiro_aceite_em IS NULL OR conta_codigo IS NOT NULL");
                    table.CheckConstraint("ck_cadastros_de_assinantes_remocao_sem_aceite", "is_deleted = false OR primeiro_aceite_em IS NULL");
                    table.CheckConstraint("ck_cadastros_de_assinantes_revisao_confirmada", "revisao_confirmada >= 0 AND revisao_confirmada <= revisao_do_aceite AND (revisao_confirmada = 0 OR primeiro_aceite_em IS NOT NULL)");
                    table.CheckConstraint("ck_cadastros_de_assinantes_situacao", "situacao IN (1, 2)");
                    table.CheckConstraint("ck_cadastros_de_assinantes_ultimo_aceite_com_primeiro", "ultimo_aceite_em IS NULL OR primeiro_aceite_em IS NOT NULL");
                },
                comment: "Pessoas cadastradas pela gestão de uma unidade para assinar documentos, com aceite do papel.");

            migrationBuilder.CreateIndex(
                name: "ix_cadastros_de_assinantes_unidade_id",
                schema: "configuracao",
                table: "cadastros_de_assinantes",
                column: "unidade_id");

            migrationBuilder.CreateIndex(
                name: "ux_cadastros_de_assinantes_conta",
                schema: "configuracao",
                table: "cadastros_de_assinantes",
                columns: new[] { "conta_emissor", "conta_codigo" },
                unique: true,
                filter: "conta_codigo IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_cadastros_de_assinantes_cpf_ativos",
                schema: "configuracao",
                table: "cadastros_de_assinantes",
                column: "cpf_indice_cego",
                unique: true,
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ux_cadastros_de_assinantes_referencia",
                schema: "configuracao",
                table: "cadastros_de_assinantes",
                column: "referencia_do_convite",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cadastros_de_assinantes",
                schema: "configuracao");
        }
    }
}
