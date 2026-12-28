using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AcrescentaAsPessoasDaPortariaDasBancas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM selecao.termos_assinados_da_banca) THEN
                        RAISE EXCEPTION 'Há termos gravados no formato anterior; a conversão não os cobre.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_termos_assinados_da_banca_designacao",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropIndex(
                name: "ix_termos_assinados_da_banca_designacao_id",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropIndex(
                name: "ix_termos_assinados_da_banca_verificacao",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropIndex(
                name: "ux_termos_assinados_da_banca_vigente",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_termos_assinados_da_banca_situacao",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_termos_assinados_da_banca_verificado",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropColumn(
                name: "designacao_id",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropColumn(
                name: "proxima_publicacao_em",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropColumn(
                name: "publicacoes",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.AlterTable(
                name: "termos_assinados_da_banca",
                schema: "selecao",
                comment: "Termos de confidencialidade assinados das pessoas que integram as bancas.",
                oldComment: "Termo de confidencialidade assinado do integrante.");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "expira_em",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                comment: "Data e hora de expiração do envio pendente.",
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true,
                oldComment: "Data e hora de expiração do envio pendente.");

            migrationBuilder.AlterColumn<Guid>(
                name: "id",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "uuid",
                nullable: false,
                comment: "Identifica o registro do termo de confidencialidade enviado.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldComment: "Identifica o registro do termo de confidencialidade de uma pessoa designada.");

            migrationBuilder.AddColumn<string>(
                name: "enviado_por_conta_id",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "",
                comment: "Conta de quem pediu o envio.");

            migrationBuilder.AddColumn<string>(
                name: "enviado_por_emissor",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "",
                comment: "Emissor da conta de quem pediu o envio.");

            migrationBuilder.AddColumn<string>(
                name: "object_key",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "",
                comment: "Chave do arquivo enviado no armazenamento.");

            migrationBuilder.AddColumn<string>(
                name: "object_key_confirmado",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                comment: "Chave da cópia verificada no armazenamento.");

            migrationBuilder.AddColumn<string>(
                name: "pessoa_conta_id",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                comment: "Conta da pessoa que assina o termo.");

            migrationBuilder.AddColumn<string>(
                name: "pessoa_emissor",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                comment: "Emissor da conta da pessoa que assina o termo.");

            migrationBuilder.AddColumn<Guid>(
                name: "portaria_id",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                comment: "Portaria pela qual o arquivo foi enviado.");

            migrationBuilder.AddColumn<Guid>(
                name: "processo_seletivo_id",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                comment: "Processo seletivo do termo.");

            migrationBuilder.AddColumn<DateOnly>(
                name: "data_da_portaria",
                schema: "selecao",
                table: "portarias_de_designacao",
                type: "date",
                nullable: true,
                comment: "Data da portaria; vazia somente nas gravadas apenas com o número.");

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                schema: "selecao",
                table: "portarias_de_designacao",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u,
                comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes.");

            migrationBuilder.AddUniqueConstraint(
                name: "uq_portarias_processo",
                schema: "selecao",
                table: "portarias_de_designacao",
                columns: new[] { "id", "processo_seletivo_id" });

            migrationBuilder.CreateTable(
                name: "analises_da_portaria",
                schema: "selecao",
                columns: table => new
                {
                    portaria_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Portaria que se aplica à análise."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca do edital que representa a análise."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da portaria.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_analises_da_portaria", x => new { x.portaria_id, x.banca_id });
                    table.ForeignKey(
                        name: "fk_analises_da_portaria_banca",
                        columns: x => new { x.banca_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_analises_da_portaria_portaria",
                        columns: x => new { x.portaria_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "portarias_de_designacao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Análises a que cada portaria se aplica.");

            migrationBuilder.CreateTable(
                name: "contatos_para_portarias",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identifica o contato."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo do contato."),
                    pessoa_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta da pessoa."),
                    pessoa_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta da pessoa."),
                    telefone_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Telefone de contato, cifrado."),
                    email_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "E-mail de contato, cifrado."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última atualização."),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false, comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contatos_para_portarias", x => x.id);
                    table.CheckConstraint("ck_contatos_para_portarias_email", "octet_length(email_cifrado) > 0 AND octet_length(email_cifrado) <= 2800");
                    table.CheckConstraint("ck_contatos_para_portarias_telefone", "octet_length(telefone_cifrado) > 0 AND octet_length(telefone_cifrado) <= 2800");
                    table.ForeignKey(
                        name: "fk_contatos_para_portarias_processo",
                        column: x => x.processo_seletivo_id,
                        principalSchema: "selecao",
                        principalTable: "processos_seletivos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Telefone e e-mail para falar com cada pessoa das portarias de um processo.");

            migrationBuilder.CreateTable(
                name: "pessoas_da_portaria",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identifica a pessoa na portaria."),
                    portaria_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Portaria em que a pessoa consta."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da portaria."),
                    pessoa_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta da pessoa."),
                    pessoa_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta da pessoa."),
                    pessoa_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome da pessoa no momento da inclusão."),
                    termo_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Termo de confidencialidade da pessoa."),
                    banca_de_inclusao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Análise pela qual a unidade incluiu a pessoa."),
                    incluida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Emissor da conta de quem incluiu."),
                    incluida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Conta de quem incluiu."),
                    incluida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora da inclusão."),
                    retirada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Emissor da conta de quem retirou."),
                    retirada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Conta de quem retirou."),
                    retirada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da retirada, quando houver."),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false, comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pessoas_da_portaria", x => x.id);
                    table.CheckConstraint("ck_pessoas_da_portaria_retirada", "(retirada_em IS NULL) = (retirada_por_emissor IS NULL) AND (retirada_em IS NULL) = (retirada_por_conta_id IS NULL)");
                    table.ForeignKey(
                        name: "fk_pessoas_da_portaria_portaria",
                        columns: x => new { x.portaria_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "portarias_de_designacao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Pessoas que constam em cada portaria de designação.");

            migrationBuilder.CreateIndex(
                name: "ix_termos_assinados_da_banca_pendentes",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                column: "expira_em",
                filter: "situacao = 'PENDENTE'");

            migrationBuilder.CreateIndex(
                name: "ix_termos_assinados_da_banca_portaria_id_processo_seletivo_id",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                columns: new[] { "portaria_id", "processo_seletivo_id" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_termos_assinados_da_banca_conta",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                sql: "situacao = 'PENDENTE' OR (pessoa_emissor IS NOT NULL AND pessoa_conta_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_termos_assinados_da_banca_situacao",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                sql: "situacao IN ('PENDENTE', 'EM_VERIFICACAO', 'VERIFICADO', 'RECUSADO', 'REENVIO_NECESSARIO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_termos_assinados_da_banca_verificado",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                sql: "situacao <> 'VERIFICADO' OR (hash_sha256 IS NOT NULL AND tamanho_bytes IS NOT NULL AND verificado_em IS NOT NULL AND object_key_confirmado IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_analises_da_portaria_banca",
                schema: "selecao",
                table: "analises_da_portaria",
                columns: new[] { "banca_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_analises_da_portaria_portaria_id_processo_seletivo_id",
                schema: "selecao",
                table: "analises_da_portaria",
                columns: new[] { "portaria_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_contatos_para_portarias_pessoa",
                schema: "selecao",
                table: "contatos_para_portarias",
                columns: new[] { "processo_seletivo_id", "pessoa_emissor", "pessoa_conta_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_pessoas_da_portaria_portaria_id_processo_seletivo_id",
                schema: "selecao",
                table: "pessoas_da_portaria",
                columns: new[] { "portaria_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_pessoas_da_portaria_termo",
                schema: "selecao",
                table: "pessoas_da_portaria",
                column: "termo_id");

            migrationBuilder.AddForeignKey(
                name: "fk_termos_assinados_da_banca_portaria",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                columns: new[] { "portaria_id", "processo_seletivo_id" },
                principalSchema: "selecao",
                principalTable: "portarias_de_designacao",
                principalColumns: new[] { "id", "processo_seletivo_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                INSERT INTO selecao.pessoas_da_portaria
                    (id, portaria_id, processo_seletivo_id, pessoa_emissor, pessoa_conta_id, pessoa_nome, banca_de_inclusao_id,
                     incluida_por_emissor, incluida_por_conta_id, incluida_em, created_at)
                SELECT uuidv7(), d.portaria_id, p.processo_seletivo_id, d.pessoa_emissor, d.pessoa_conta_id,
                       (array_agg(d.pessoa_nome ORDER BY d.created_at DESC) FILTER (WHERE d.pessoa_nome IS NOT NULL))[1],
                       (array_agg(coalesce(b.banca_de_origem_id, b.id) ORDER BY d.created_at, d.id))[1],
                       (array_agg(d.designada_por_emissor ORDER BY d.created_at, d.id))[1],
                       (array_agg(d.designada_por_conta_id ORDER BY d.created_at, d.id))[1],
                       min(coalesce(d.designada_em, d.created_at)), now()
                FROM selecao.designacoes_na_banca d
                JOIN selecao.portarias_de_designacao p ON p.id = d.portaria_id
                JOIN selecao.bancas b ON b.id = d.banca_id
                GROUP BY d.portaria_id, p.processo_seletivo_id, d.pessoa_emissor, d.pessoa_conta_id
                ON CONFLICT DO NOTHING;
                """);
            migrationBuilder.Sql("""
                INSERT INTO selecao.analises_da_portaria (portaria_id, processo_seletivo_id, banca_id)
                SELECT DISTINCT d.portaria_id, p.processo_seletivo_id, coalesce(b.banca_de_origem_id, b.id)
                FROM selecao.designacoes_na_banca d
                JOIN selecao.portarias_de_designacao p ON p.id = d.portaria_id
                JOIN selecao.bancas b ON b.id = d.banca_id
                ON CONFLICT DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_termos_assinados_da_banca_portaria",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropTable(
                name: "analises_da_portaria",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "contatos_para_portarias",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "pessoas_da_portaria",
                schema: "selecao");

            migrationBuilder.DropIndex(
                name: "ix_termos_assinados_da_banca_pendentes",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropIndex(
                name: "ix_termos_assinados_da_banca_portaria_id_processo_seletivo_id",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_termos_assinados_da_banca_conta",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_termos_assinados_da_banca_situacao",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_termos_assinados_da_banca_verificado",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropUniqueConstraint(
                name: "uq_portarias_processo",
                schema: "selecao",
                table: "portarias_de_designacao");

            migrationBuilder.DropColumn(
                name: "enviado_por_conta_id",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropColumn(
                name: "enviado_por_emissor",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropColumn(
                name: "object_key",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropColumn(
                name: "object_key_confirmado",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropColumn(
                name: "pessoa_conta_id",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropColumn(
                name: "pessoa_emissor",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropColumn(
                name: "portaria_id",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropColumn(
                name: "processo_seletivo_id",
                schema: "selecao",
                table: "termos_assinados_da_banca");

            migrationBuilder.DropColumn(
                name: "data_da_portaria",
                schema: "selecao",
                table: "portarias_de_designacao");

            migrationBuilder.DropColumn(
                name: "xmin",
                schema: "selecao",
                table: "portarias_de_designacao");

            migrationBuilder.AlterTable(
                name: "termos_assinados_da_banca",
                schema: "selecao",
                comment: "Termo de confidencialidade assinado do integrante.",
                oldComment: "Termos de confidencialidade assinados das pessoas que integram as bancas.");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "expira_em",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Data e hora de expiração do envio pendente.",
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldComment: "Data e hora de expiração do envio pendente.");

            migrationBuilder.AlterColumn<Guid>(
                name: "id",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "uuid",
                nullable: false,
                comment: "Identifica o registro do termo de confidencialidade de uma pessoa designada.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldComment: "Identifica o registro do termo de confidencialidade enviado.");

            migrationBuilder.AddColumn<Guid>(
                name: "designacao_id",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                comment: "Designação à qual pertence o termo.");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "proxima_publicacao_em",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Data e hora da próxima publicação do pedido.");

            migrationBuilder.AddColumn<int>(
                name: "publicacoes",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                comment: "Número de publicações do pedido de verificação.");

            migrationBuilder.CreateIndex(
                name: "ix_termos_assinados_da_banca_designacao_id",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                column: "designacao_id");

            migrationBuilder.CreateIndex(
                name: "ix_termos_assinados_da_banca_verificacao",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                column: "proxima_publicacao_em",
                filter: "situacao = 'EM_VERIFICACAO'");

            migrationBuilder.CreateIndex(
                name: "ux_termos_assinados_da_banca_vigente",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                column: "designacao_id",
                unique: true,
                filter: "situacao IN ('PENDENTE', 'EM_VERIFICACAO', 'VERIFICADO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_termos_assinados_da_banca_situacao",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                sql: "situacao IN ('PENDENTE', 'EM_VERIFICACAO', 'VERIFICADO', 'RECUSADO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_termos_assinados_da_banca_verificado",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                sql: "situacao <> 'VERIFICADO' OR (hash_sha256 IS NOT NULL AND tamanho_bytes IS NOT NULL AND verificado_em IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "fk_termos_assinados_da_banca_designacao",
                schema: "selecao",
                table: "termos_assinados_da_banca",
                column: "designacao_id",
                principalSchema: "selecao",
                principalTable: "designacoes_na_banca",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
