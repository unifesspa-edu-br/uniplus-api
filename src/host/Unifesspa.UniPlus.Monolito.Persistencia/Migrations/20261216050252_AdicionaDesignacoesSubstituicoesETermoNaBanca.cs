using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaDesignacoesSubstituicoesETermoNaBanca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "portarias_de_designacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identifica o registro da portaria que fundamenta designações para bancas."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da portaria."),
                    numero = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Identificador oficial completo da portaria."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_portarias_de_designacao", x => x.id);
                    table.ForeignKey(
                        name: "fk_portarias_de_designacao_processo",
                        column: x => x.processo_seletivo_id,
                        principalSchema: "selecao",
                        principalTable: "processos_seletivos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Portarias que fundamentam designações em bancas do processo seletivo.");

            migrationBuilder.CreateTable(
                name: "designacoes_na_banca",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identifica o registro de uma pessoa na composição da banca."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca para a qual a pessoa foi designada."),
                    portaria_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Portaria que fundamenta a designação."),
                    pessoa_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta da pessoa designada."),
                    pessoa_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta da pessoa designada."),
                    pessoa_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome da pessoa designada no momento do registro."),
                    titularidade = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, comment: "Indica se a pessoa participa como titular ou suplente. Códigos: TITULAR, SUPLENTE."),
                    funcao_na_banca = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, comment: "Indica a atribuição da pessoa na composição da banca. Códigos: PRESIDENCIA, VICE_PRESIDENCIA, INTEGRANTE."),
                    vigente_de = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Início do período de atuação da pessoa na banca; vale só depois do registro da designação."),
                    vigente_ate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Fim da vigência da designação, quando definido."),
                    designada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora do ato de designação."),
                    designada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Emissor da conta de quem designou."),
                    designada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Conta de quem designou."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Versão da configuração que governou o ato."),
                    revogada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Momento em que a designação foi revogada, quando houver."),
                    revogada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Emissor da conta de quem revogou."),
                    revogada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Conta de quem revogou."),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false, comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_designacoes_na_banca", x => x.id);
                    table.UniqueConstraint("ux_designacoes_na_banca_id_banca", x => new { x.id, x.banca_id });
                    table.CheckConstraint("ck_designacoes_na_banca_ato", "num_nonnulls(designada_em, designada_por_emissor, designada_por_conta_id, versao_configuracao_id) IN (0, 4)");
                    table.CheckConstraint("ck_designacoes_na_banca_funcao", "funcao_na_banca IN ('PRESIDENCIA', 'VICE_PRESIDENCIA', 'INTEGRANTE')");
                    table.CheckConstraint("ck_designacoes_na_banca_funcao_titular", "funcao_na_banca = 'INTEGRANTE' OR titularidade = 'TITULAR'");
                    table.CheckConstraint("ck_designacoes_na_banca_portaria", "designada_em IS NULL OR portaria_id IS NOT NULL");
                    table.CheckConstraint("ck_designacoes_na_banca_revogacao", "num_nonnulls(revogada_em, revogada_por_emissor, revogada_por_conta_id) IN (0, 3) AND (revogada_em IS NULL OR (designada_em IS NOT NULL AND revogada_em >= designada_em))");
                    table.CheckConstraint("ck_designacoes_na_banca_titularidade", "titularidade IN ('TITULAR', 'SUPLENTE')");
                    table.CheckConstraint("ck_designacoes_na_banca_vigencia", "vigente_ate IS NULL OR vigente_ate > vigente_de");
                    table.ForeignKey(
                        name: "fk_designacoes_na_banca_banca",
                        column: x => x.banca_id,
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_designacoes_na_banca_portaria",
                        column: x => x.portaria_id,
                        principalSchema: "selecao",
                        principalTable: "portarias_de_designacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_designacoes_na_banca_versao_configuracao",
                        column: x => x.versao_configuracao_id,
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Pessoas designadas a uma banca, incluindo a composição em montagem e as revogações.");

            migrationBuilder.CreateTable(
                name: "substituicoes_na_banca",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da substituição."),
                    motivo_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Motivo da substituição, guardado com proteção criptográfica; só o sistema o lê."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da banca."),
                    designacao_substituida_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação substituída."),
                    designacao_substituta_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação substituta."),
                    iniciada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Início da substituição."),
                    encerrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Fim da substituição."),
                    registrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do registro da substituição, informado pelo sistema no momento do ato. O vice só exerce a presidência a partir do maior entre este instante e o início da substituição."),
                    registrada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem registrou."),
                    registrada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem registrou."),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false, comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_substituicoes_na_banca", x => x.id);
                    table.CheckConstraint("ck_substituicoes_na_banca_designacoes", "designacao_substituida_id <> designacao_substituta_id");
                    table.CheckConstraint("ck_substituicoes_na_banca_motivo_cifra", "octet_length(motivo_cifrado) > 0 AND octet_length(motivo_cifrado) <= 2800");
                    table.CheckConstraint("ck_substituicoes_na_banca_periodo", "encerrada_em >= iniciada_em");
                    table.ForeignKey(
                        name: "fk_substituicoes_na_banca_banca",
                        column: x => x.banca_id,
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_substituicoes_na_banca_designacao_substituida",
                        columns: x => new { x.designacao_substituida_id, x.banca_id },
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumns: new[] { "id", "banca_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_substituicoes_na_banca_designacao_substituta",
                        columns: x => new { x.designacao_substituta_id, x.banca_id },
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumns: new[] { "id", "banca_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Períodos de substituição de integrantes da banca.");

            migrationBuilder.CreateTable(
                name: "termos_assinados_da_banca",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identifica o registro do termo de confidencialidade de uma pessoa designada."),
                    designacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação à qual pertence o termo."),
                    situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, comment: "Situação da verificação do termo. Códigos: PENDENTE, EM_VERIFICACAO, VERIFICADO, RECUSADO, REENVIO_NECESSARIO, SUBSTITUIDO, RETIRADO."),
                    tamanho_declarado_bytes = table.Column<long>(type: "bigint", nullable: false, comment: "Tamanho declarado no pedido de envio."),
                    tamanho_bytes = table.Column<long>(type: "bigint", nullable: true, comment: "Tamanho informado pela verificação."),
                    etag = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true, comment: "Identificador da versão do objeto enviado."),
                    hash_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true, comment: "Resumo de integridade do conteúdo."),
                    enviado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da confirmação do envio."),
                    verificado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da verificação."),
                    recusado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Momento em que o arquivo enviado foi recusado, quando houver."),
                    motivo_da_recusa = table.Column<string>(type: "character varying(38)", maxLength: 38, nullable: true, comment: "Razão informada ao recusar o termo enviado. Códigos: TAMANHO_EXCEDIDO, FORMATO_NAO_CORRESPONDE, PDF_COM_SENHA, NAO_PASSOU_NA_VERIFICACAO_DE_SEGURANCA."),
                    expira_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora de expiração do envio pendente."),
                    publicacoes = table.Column<int>(type: "integer", nullable: false, comment: "Número de publicações do pedido de verificação."),
                    proxima_publicacao_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da próxima publicação do pedido."),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false, comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_termos_assinados_da_banca", x => x.id);
                    table.CheckConstraint("ck_termos_assinados_da_banca_motivo", "motivo_da_recusa IN ('TAMANHO_EXCEDIDO', 'FORMATO_NAO_CORRESPONDE', 'PDF_COM_SENHA', 'NAO_PASSOU_NA_VERIFICACAO_DE_SEGURANCA')");
                    table.CheckConstraint("ck_termos_assinados_da_banca_recusado", "situacao <> 'RECUSADO' OR (motivo_da_recusa IS NOT NULL AND recusado_em IS NOT NULL)");
                    table.CheckConstraint("ck_termos_assinados_da_banca_situacao", "situacao IN ('PENDENTE', 'EM_VERIFICACAO', 'VERIFICADO', 'RECUSADO')");
                    table.CheckConstraint("ck_termos_assinados_da_banca_tamanho", "tamanho_declarado_bytes > 0 AND (tamanho_bytes IS NULL OR tamanho_bytes > 0)");
                    table.CheckConstraint("ck_termos_assinados_da_banca_verificado", "situacao <> 'VERIFICADO' OR (hash_sha256 IS NOT NULL AND tamanho_bytes IS NOT NULL AND verificado_em IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_termos_assinados_da_banca_designacao",
                        column: x => x.designacao_id,
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Termo de confidencialidade assinado do integrante.");

            migrationBuilder.CreateIndex(
                name: "ix_designacoes_na_banca_banca",
                schema: "selecao",
                table: "designacoes_na_banca",
                column: "banca_id");

            migrationBuilder.CreateIndex(
                name: "ix_designacoes_na_banca_portaria",
                schema: "selecao",
                table: "designacoes_na_banca",
                column: "portaria_id");

            migrationBuilder.CreateIndex(
                name: "ix_designacoes_na_banca_versao_configuracao_id",
                schema: "selecao",
                table: "designacoes_na_banca",
                column: "versao_configuracao_id");

            migrationBuilder.CreateIndex(
                name: "ux_portarias_de_designacao_processo_numero",
                schema: "selecao",
                table: "portarias_de_designacao",
                columns: new[] { "processo_seletivo_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_substituicoes_na_banca_banca",
                schema: "selecao",
                table: "substituicoes_na_banca",
                column: "banca_id");

            migrationBuilder.CreateIndex(
                name: "ix_substituicoes_na_banca_designacao_substituida_id_banca_id",
                schema: "selecao",
                table: "substituicoes_na_banca",
                columns: new[] { "designacao_substituida_id", "banca_id" });

            migrationBuilder.CreateIndex(
                name: "ix_substituicoes_na_banca_designacao_substituta_id_banca_id",
                schema: "selecao",
                table: "substituicoes_na_banca",
                columns: new[] { "designacao_substituta_id", "banca_id" });

            migrationBuilder.CreateIndex(
                name: "ix_substituicoes_na_banca_substituta",
                schema: "selecao",
                table: "substituicoes_na_banca",
                columns: new[] { "designacao_substituta_id", "iniciada_em", "encerrada_em" });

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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "substituicoes_na_banca",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "termos_assinados_da_banca",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "designacoes_na_banca",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "portarias_de_designacao",
                schema: "selecao");
        }
    }
}
