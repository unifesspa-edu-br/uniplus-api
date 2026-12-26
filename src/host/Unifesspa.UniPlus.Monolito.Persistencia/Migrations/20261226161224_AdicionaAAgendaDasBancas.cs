using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaAAgendaDasBancas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // As tabelas e o índice novos esperam as tabelas em uso: passado o prazo, a migration falha sem mudar nada.
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");

            migrationBuilder.CreateTable(
                name: "sessoes_da_banca",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da sessão."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da banca."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca que se reúne na sessão."),
                    chamada_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Chamada do Ingresso das pessoas da sessão, sem chave estrangeira."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão da configuração que rege a chamada e em que a banca declara a forma da sessão."),
                    forma = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, comment: "Forma da sessão, presencial ou por videoconferência, que não muda depois. Códigos: PRESENCIAL, VIDEOCONFERENCIA."),
                    inicia_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Início da sessão."),
                    termina_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Término da sessão."),
                    local = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, comment: "Local da sessão presencial, vazio na videoconferência."),
                    link_da_entrevista_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Link da sala em que a pessoa é ouvida, guardado cifrado, vazio enquanto não há link."),
                    link_da_discussao_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Link da sala em que só a banca se reúne, guardado cifrado, vazio enquanto não há link."),
                    versao_da_sessao = table.Column<int>(type: "integer", nullable: false, comment: "Cresce a cada alteração, entrada ou saída de participante."),
                    numero_do_aviso = table.Column<int>(type: "integer", nullable: false, comment: "Cresce só quando muda algo que a pessoa convocada precisa saber."),
                    numero_da_ultima_alteracao = table.Column<int>(type: "integer", nullable: false, comment: "Número da última alteração registrada, zero enquanto não há nenhuma."),
                    agendada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem agendou."),
                    agendada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem agendou."),
                    agendada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que a sessão foi agendada."),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false, comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sessoes_da_banca", x => x.id);
                    table.CheckConstraint("ck_sessoes_da_banca_acesso", "CASE forma WHEN 'PRESENCIAL' THEN num_nonnulls(link_da_entrevista_cifrado, link_da_discussao_cifrado) = 0 ELSE local IS NULL END");
                    table.CheckConstraint("ck_sessoes_da_banca_forma", "forma IN ('PRESENCIAL', 'VIDEOCONFERENCIA')");
                    table.CheckConstraint("ck_sessoes_da_banca_link_da_discussao", "octet_length(link_da_discussao_cifrado) > 0 AND octet_length(link_da_discussao_cifrado) <= 8300");
                    table.CheckConstraint("ck_sessoes_da_banca_link_da_entrevista", "octet_length(link_da_entrevista_cifrado) > 0 AND octet_length(link_da_entrevista_cifrado) <= 8300");
                    table.CheckConstraint("ck_sessoes_da_banca_numeros", "versao_da_sessao >= 1 AND numero_do_aviso >= 1 AND numero_da_ultima_alteracao >= 0");
                    table.CheckConstraint("ck_sessoes_da_banca_periodo", "termina_em > inicia_em");
                    table.ForeignKey(
                        name: "fk_sessoes_da_banca_banca",
                        columns: x => new { x.banca_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sessoes_da_banca_versao",
                        columns: x => new { x.versao_configuracao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Sessões que as bancas marcaram com as pessoas convocadas de uma chamada.");

            migrationBuilder.CreateTable(
                name: "alteracoes_da_sessao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da alteração."),
                    sessao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Sessão alterada."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Posição entre as alterações da sessão, a partir de 1."),
                    inicio_anterior = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Início da sessão antes da alteração."),
                    termino_anterior = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Término da sessão antes da alteração."),
                    local_anterior = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, comment: "Local da sessão presencial antes da alteração, vazio na videoconferência."),
                    link_da_entrevista_anterior_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Link da entrevista antes da alteração, guardado cifrado, vazio quando não havia."),
                    link_da_discussao_anterior_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Link da discussão antes da alteração, guardado cifrado, vazio quando não havia."),
                    alterada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Emissor da conta de quem alterou, vazio quando foi o sistema."),
                    alterada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Conta de quem alterou, vazia quando foi o sistema."),
                    alterada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante da alteração.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alteracoes_da_sessao", x => x.id);
                    table.CheckConstraint("ck_alteracoes_da_sessao_autoria", "num_nonnulls(alterada_por_emissor, alterada_por_conta_id) IN (0, 2)");
                    table.CheckConstraint("ck_alteracoes_da_sessao_link_da_discussao", "octet_length(link_da_discussao_anterior_cifrado) > 0 AND octet_length(link_da_discussao_anterior_cifrado) <= 8300");
                    table.CheckConstraint("ck_alteracoes_da_sessao_link_da_entrevista", "octet_length(link_da_entrevista_anterior_cifrado) > 0 AND octet_length(link_da_entrevista_anterior_cifrado) <= 8300");
                    table.CheckConstraint("ck_alteracoes_da_sessao_numero", "numero >= 1");
                    table.CheckConstraint("ck_alteracoes_da_sessao_periodo", "termino_anterior > inicio_anterior");
                    table.ForeignKey(
                        name: "fk_alteracoes_da_sessao_sessao",
                        column: x => x.sessao_id,
                        principalSchema: "selecao",
                        principalTable: "sessoes_da_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Como cada sessão da banca estava antes de cada alteração. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "participantes_da_sessao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da participação."),
                    sessao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Sessão de que a pessoa participa."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Avaliação que a banca faz da pessoa."),
                    participacao_anterior_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Participação da mesma avaliação que esta sucede, vazia na primeira."),
                    incluida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem incluiu a pessoa na sessão."),
                    incluida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem incluiu a pessoa na sessão."),
                    incluida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que a pessoa foi incluída na sessão.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_participantes_da_sessao", x => x.id);
                    table.UniqueConstraint("uq_participantes_da_sessao_avaliacao", x => new { x.id, x.avaliacao_id });
                    table.CheckConstraint("ck_participantes_da_sessao_anterior", "participacao_anterior_id <> id");
                    table.ForeignKey(
                        name: "fk_participantes_da_sessao_anterior",
                        columns: x => new { x.participacao_anterior_id, x.avaliacao_id },
                        principalSchema: "selecao",
                        principalTable: "participantes_da_sessao",
                        principalColumns: new[] { "id", "avaliacao_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_participantes_da_sessao_avaliacao",
                        column: x => x.avaliacao_id,
                        principalSchema: "selecao",
                        principalTable: "avaliacoes_da_convocacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_participantes_da_sessao_sessao",
                        column: x => x.sessao_id,
                        principalSchema: "selecao",
                        principalTable: "sessoes_da_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Participações das pessoas convocadas nas sessões das bancas, na ordem em que foram incluídas. Só recebe inclusão.");

            migrationBuilder.CreateIndex(
                name: "ix_convocacoes_inscricao",
                schema: "ingresso",
                table: "convocacoes",
                column: "inscricao_id");

            migrationBuilder.CreateIndex(
                name: "ux_alteracoes_da_sessao_sessao_numero",
                schema: "selecao",
                table: "alteracoes_da_sessao",
                columns: new[] { "sessao_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_participantes_da_sessao_avaliacao",
                schema: "selecao",
                table: "participantes_da_sessao",
                column: "avaliacao_id");

            migrationBuilder.CreateIndex(
                name: "ix_participantes_da_sessao_sessao",
                schema: "selecao",
                table: "participantes_da_sessao",
                column: "sessao_id");

            migrationBuilder.CreateIndex(
                name: "ux_participantes_da_sessao_anterior",
                schema: "selecao",
                table: "participantes_da_sessao",
                columns: new[] { "participacao_anterior_id", "avaliacao_id" },
                unique: true,
                filter: "participacao_anterior_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_participantes_da_sessao_primeira",
                schema: "selecao",
                table: "participantes_da_sessao",
                column: "avaliacao_id",
                unique: true,
                filter: "participacao_anterior_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_sessoes_da_banca_banca_inicio",
                schema: "selecao",
                table: "sessoes_da_banca",
                columns: new[] { "banca_id", "inicia_em", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_sessoes_da_banca_banca_processo",
                schema: "selecao",
                table: "sessoes_da_banca",
                columns: new[] { "banca_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_sessoes_da_banca_versao_processo",
                schema: "selecao",
                table: "sessoes_da_banca",
                columns: new[] { "versao_configuracao_id", "processo_seletivo_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "alteracoes_da_sessao",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "participantes_da_sessao",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "sessoes_da_banca",
                schema: "selecao");

            migrationBuilder.DropIndex(
                name: "ix_convocacoes_inscricao",
                schema: "ingresso",
                table: "convocacoes");
        }
    }
}
