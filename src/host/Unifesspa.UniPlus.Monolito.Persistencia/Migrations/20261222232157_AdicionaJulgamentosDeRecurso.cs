using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaJulgamentosDeRecurso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "julgamentos_de_recurso",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do julgamento."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da inscrição."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição de quem recorre."),
                    tipo_fase_origem_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Fase que tomou a decisão contestada; nulo quando foi uma etapa."),
                    etapa_processo_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Etapa que tomou a decisão contestada; nulo quando foi a fase."),
                    tipo_de_decisao = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, comment: "Tipo da decisão contestada. Códigos: ISENCAO_DA_TAXA, HOMOLOGACAO_DAS_INSCRICOES, ANALISE_DOCUMENTAL, HETEROIDENTIFICACAO, AVALIACAO_BIOPSICOSSOCIAL, CLASSIFICACAO, GABARITO_DA_PROVA, NOTA_DA_ETAPA."),
                    tipo_do_alvo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, comment: "O que se contesta dentro da decisão; nulo quando se contesta a decisão inteira. Códigos: ITEM_AVALIACAO, AREA_ENEM."),
                    alvo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, comment: "Item de avaliação ou área do ENEM contestada."),
                    chamada_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Chamada em que a decisão foi tomada; nulo quando a decisão não é de uma chamada."),
                    aberto_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que o julgamento foi aberto."),
                    anterior_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Julgamento já decidido da mesma decisão contestada, ao qual este se segue; nulo no primeiro.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_julgamentos_de_recurso", x => x.id);
                    table.UniqueConstraint("uq_julgamentos_de_recurso_id_processo", x => new { x.id, x.processo_seletivo_id });
                    table.UniqueConstraint("uq_julgamentos_de_recurso_id_processo_inscricao", x => new { x.id, x.processo_seletivo_id, x.inscricao_id });
                    table.CheckConstraint("ck_julgamentos_de_recurso_alvo", "(tipo_do_alvo IS NULL) = (alvo IS NULL)");
                    table.CheckConstraint("ck_julgamentos_de_recurso_anterior", "anterior_id <> id");
                    table.CheckConstraint("ck_julgamentos_de_recurso_lugar", "num_nonnulls(tipo_fase_origem_id, etapa_processo_id) = 1");
                    table.ForeignKey(
                        name: "fk_julgamentos_de_recurso_anterior",
                        columns: x => new { x.anterior_id, x.processo_seletivo_id, x.inscricao_id },
                        principalSchema: "selecao",
                        principalTable: "julgamentos_de_recurso",
                        principalColumns: new[] { "id", "processo_seletivo_id", "inscricao_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_julgamentos_de_recurso_inscricao",
                        columns: x => new { x.inscricao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Julgamento, por uma banca, dos recursos de uma inscrição contra a mesma decisão. A linha nunca é alterada nem apagada.");

            migrationBuilder.CreateTable(
                name: "encaminhamentos_do_recurso",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do encaminhamento."),
                    julgamento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Julgamento encaminhado."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo do julgamento, da banca e da versão."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca que julga o recurso."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão da configuração do processo que rege o julgamento."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Posição entre os encaminhamentos do julgamento, a partir de 1."),
                    encaminhado_por_conta = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Conta de quem encaminhou; nulo quando o encaminhamento é automático."),
                    encaminhado_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem encaminhou no momento do encaminhamento."),
                    encaminhado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do encaminhamento.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_encaminhamentos_do_recurso", x => x.id);
                    table.UniqueConstraint("uq_encaminhamentos_do_recurso_id_julgamento", x => new { x.id, x.julgamento_id });
                    table.CheckConstraint("ck_encaminhamentos_do_recurso_numero", "numero >= 1");
                    table.ForeignKey(
                        name: "fk_encaminhamentos_do_recurso_banca",
                        columns: x => new { x.banca_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_encaminhamentos_do_recurso_julgamento",
                        columns: x => new { x.julgamento_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "julgamentos_de_recurso",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_encaminhamentos_do_recurso_versao",
                        columns: x => new { x.versao_configuracao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Banca que julga o recurso e versão que rege o julgamento. Vale o de maior número; a linha nunca é alterada nem apagada.");

            migrationBuilder.CreateTable(
                name: "recursos_do_julgamento",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do registro."),
                    julgamento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Julgamento que reúne a decisão recorrida."),
                    decisao_recorrida_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Decisão contestada em um recurso apresentado."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo do julgamento e do recurso."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição do julgamento e do recurso.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recursos_do_julgamento", x => x.id);
                    table.ForeignKey(
                        name: "fk_recursos_do_julgamento_decisao_recorrida",
                        columns: x => new { x.decisao_recorrida_id, x.processo_seletivo_id, x.inscricao_id },
                        principalSchema: "selecao",
                        principalTable: "decisoes_recorridas",
                        principalColumns: new[] { "id", "processo_seletivo_id", "inscricao_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_recursos_do_julgamento_julgamento",
                        columns: x => new { x.julgamento_id, x.processo_seletivo_id, x.inscricao_id },
                        principalSchema: "selecao",
                        principalTable: "julgamentos_de_recurso",
                        principalColumns: new[] { "id", "processo_seletivo_id", "inscricao_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Decisão recorrida que um julgamento reúne. Cada uma entra em um só julgamento, e a linha nunca é alterada nem apagada.");

            migrationBuilder.CreateTable(
                name: "propostas_do_julgamento",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da proposta."),
                    julgamento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Julgamento a que a proposta pertence."),
                    encaminhamento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Encaminhamento que valia quando a proposta foi registrada."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Posição entre as propostas do julgamento, a partir de 1."),
                    item_melhora = table.Column<bool>(type: "boolean", nullable: true, comment: "Se a proposta melhora o que a pessoa contestou; nulo quando o resultado está cifrado."),
                    resultado_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Se a proposta melhora o que a pessoa contestou, guardado cifrado; nulo quando está em claro."),
                    resultado_hmac = table.Column<byte[]>(type: "bytea", nullable: true, comment: "HMAC que prende o conteúdo cifrado a este registro."),
                    registrada_por_conta = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem registrou a proposta."),
                    registrada_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem registrou a proposta no momento do registro."),
                    registrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do registro da proposta.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_propostas_do_julgamento", x => x.id);
                    table.UniqueConstraint("uq_propostas_do_julgamento_id_julgamento", x => new { x.id, x.julgamento_id });
                    table.CheckConstraint("ck_propostas_do_julgamento_numero", "numero >= 1");
                    table.CheckConstraint("ck_propostas_do_julgamento_resultado", "num_nonnulls(resultado_cifrado, resultado_hmac) IN (0, 2) AND num_nonnulls(item_melhora, resultado_cifrado) = 1");
                    table.ForeignKey(
                        name: "fk_propostas_do_julgamento_encaminhamento",
                        columns: x => new { x.encaminhamento_id, x.julgamento_id },
                        principalSchema: "selecao",
                        principalTable: "encaminhamentos_do_recurso",
                        principalColumns: new[] { "id", "julgamento_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_propostas_do_julgamento_julgamento",
                        column: x => x.julgamento_id,
                        principalSchema: "selecao",
                        principalTable: "julgamentos_de_recurso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Resultado que se propõe para o recurso e que a banca vota. A linha nunca é alterada nem apagada.");

            migrationBuilder.CreateTable(
                name: "devolucoes_da_proposta",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da devolução."),
                    proposta_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Proposta devolvida."),
                    justificativa_cifrada = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Justificativa da devolução, guardada cifrada."),
                    devolvida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem devolveu."),
                    devolvida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem devolveu."),
                    devolvida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante da devolução.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_devolucoes_da_proposta", x => x.id);
                    table.CheckConstraint("ck_devolucoes_da_proposta_justificativa", "octet_length(justificativa_cifrada) > 0 AND octet_length(justificativa_cifrada) <= 10800");
                    table.ForeignKey(
                        name: "fk_devolucoes_da_proposta_proposta",
                        column: x => x.proposta_id,
                        principalSchema: "selecao",
                        principalTable: "propostas_do_julgamento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Devolução de uma proposta para que se faça outra. A linha nunca é alterada nem apagada.");

            migrationBuilder.CreateTable(
                name: "votacoes_do_julgamento",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da votação encerrada."),
                    proposta_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Proposta votada."),
                    sentido_apurado = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true, comment: "Sentido apurado; nulo quando o resultado está cifrado. Códigos: FAVORAVEL, DESFAVORAVEL."),
                    favoraveis = table.Column<int>(type: "integer", nullable: true, comment: "Quantidade de votos favoráveis; nulo quando o resultado está cifrado."),
                    desfavoraveis = table.Column<int>(type: "integer", nullable: true, comment: "Quantidade de votos desfavoráveis; nulo quando o resultado está cifrado."),
                    resultado_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Sentido apurado e quantidade de votos em cada sentido, guardados cifrados; nulo quando estão em claro."),
                    resultado_hmac = table.Column<byte[]>(type: "bytea", nullable: true, comment: "HMAC que prende o conteúdo cifrado a este registro."),
                    ausentes = table.Column<int>(type: "integer", nullable: false, comment: "Quantidade de integrantes da banca que não votaram."),
                    encerrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do encerramento."),
                    encerrada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Emissor da conta de quem encerrou; nulo quando a votação se encerrou com o último voto."),
                    encerrada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Conta de quem encerrou; nulo quando a votação se encerrou com o último voto.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_votacoes_do_julgamento", x => x.id);
                    table.UniqueConstraint("uq_votacoes_do_julgamento_id_proposta", x => new { x.id, x.proposta_id });
                    table.CheckConstraint("ck_votacoes_do_julgamento_ausentes", "ausentes >= 0");
                    table.CheckConstraint("ck_votacoes_do_julgamento_autoria", "num_nonnulls(encerrada_por_emissor, encerrada_por_conta_id) IN (0, 2)");
                    table.CheckConstraint("ck_votacoes_do_julgamento_contagem", "favoraveis >= 0 AND desfavoraveis >= 0");
                    table.CheckConstraint("ck_votacoes_do_julgamento_resultado", "num_nonnulls(resultado_cifrado, resultado_hmac) IN (0, 2) AND num_nonnulls(sentido_apurado, favoraveis, desfavoraveis) = CASE WHEN resultado_cifrado IS NULL THEN 3 ELSE 0 END");
                    table.CheckConstraint("ck_votacoes_do_julgamento_sentido", "sentido_apurado IN ('FAVORAVEL', 'DESFAVORAVEL')");
                    table.ForeignKey(
                        name: "fk_votacoes_do_julgamento_proposta",
                        column: x => x.proposta_id,
                        principalSchema: "selecao",
                        principalTable: "propostas_do_julgamento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Encerramento da votação de uma proposta, com o resultado apurado. A linha nunca é alterada nem apagada.");

            migrationBuilder.CreateTable(
                name: "votos_do_julgamento",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do registro de voto."),
                    proposta_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Proposta votada."),
                    lugar_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Primeira designação do lugar da banca, que o identifica."),
                    numero_no_lugar = table.Column<int>(type: "integer", nullable: false, comment: "Posição deste registro entre os do mesmo lugar, a partir de 1."),
                    designacao_de_quem_votou_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação de quem votou: a do titular ou a do suplente que o substitui."),
                    funcao_do_voto = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, comment: "Função do lugar na banca. Códigos: PRESIDENCIA, VICE_PRESIDENCIA, INTEGRANTE."),
                    deixou_o_lugar = table.Column<bool>(type: "boolean", nullable: false, comment: "Se a pessoa passou a votar por outro lugar e deixou este livre; o registro então não tem sentido."),
                    sentido = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true, comment: "Sentido do voto; nulo quando está cifrado ou quando a pessoa deixou o lugar. Códigos: FAVORAVEL, DESFAVORAVEL."),
                    resultado_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Sentido do voto, guardado cifrado; nulo quando está em claro ou quando a pessoa deixou o lugar."),
                    resultado_hmac = table.Column<byte[]>(type: "bytea", nullable: true, comment: "HMAC que prende o conteúdo cifrado a este registro."),
                    registrado_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem votou."),
                    registrado_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem votou."),
                    registrado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do registro.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_votos_do_julgamento", x => x.id);
                    table.CheckConstraint("ck_votos_do_julgamento_funcao", "funcao_do_voto IN ('PRESIDENCIA', 'VICE_PRESIDENCIA', 'INTEGRANTE')");
                    table.CheckConstraint("ck_votos_do_julgamento_numero", "numero_no_lugar >= 1");
                    table.CheckConstraint("ck_votos_do_julgamento_resultado", "num_nonnulls(resultado_cifrado, resultado_hmac) IN (0, 2) AND num_nonnulls(sentido, resultado_cifrado) = CASE WHEN deixou_o_lugar THEN 0 ELSE 1 END");
                    table.CheckConstraint("ck_votos_do_julgamento_sentido", "sentido IN ('FAVORAVEL', 'DESFAVORAVEL')");
                    table.ForeignKey(
                        name: "fk_votos_do_julgamento_designacao",
                        column: x => x.designacao_de_quem_votou_id,
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_votos_do_julgamento_lugar",
                        column: x => x.lugar_id,
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_votos_do_julgamento_proposta",
                        column: x => x.proposta_id,
                        principalSchema: "selecao",
                        principalTable: "propostas_do_julgamento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Registro de voto em um lugar da banca. Só o de maior número do lugar vale, e a linha nunca é alterada nem apagada.");

            migrationBuilder.CreateTable(
                name: "decisoes_de_recurso",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da decisão."),
                    julgamento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Julgamento que a decisão conclui."),
                    proposta_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Proposta decidida."),
                    votacao_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Votação que apurou o sentido; nulo quando uma só pessoa decide, sem votação."),
                    sentido = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true, comment: "Sentido da decisão; nulo quando o resultado está cifrado. Códigos: FAVORAVEL, DESFAVORAVEL."),
                    motivo_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Motivo do cadastro escolhido na decisão; nulo quando o resultado está cifrado."),
                    resultado_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Sentido e motivo da decisão, guardados cifrados; nulo quando estão em claro."),
                    resultado_hmac = table.Column<byte[]>(type: "bytea", nullable: true, comment: "HMAC que prende o conteúdo cifrado a este registro."),
                    justificativa_cifrada = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Justificativa da decisão, guardada cifrada."),
                    decidida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem decidiu."),
                    decidida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem decidiu."),
                    decidida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante da decisão.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_decisoes_de_recurso", x => x.id);
                    table.CheckConstraint("ck_decisoes_de_recurso_justificativa", "octet_length(justificativa_cifrada) > 0 AND octet_length(justificativa_cifrada) <= 10800");
                    table.CheckConstraint("ck_decisoes_de_recurso_resultado", "num_nonnulls(resultado_cifrado, resultado_hmac) IN (0, 2) AND num_nonnulls(sentido, motivo_id) = CASE WHEN resultado_cifrado IS NULL THEN 2 ELSE 0 END");
                    table.CheckConstraint("ck_decisoes_de_recurso_sentido", "sentido IN ('FAVORAVEL', 'DESFAVORAVEL')");
                    table.ForeignKey(
                        name: "fk_decisoes_de_recurso_julgamento",
                        column: x => x.julgamento_id,
                        principalSchema: "selecao",
                        principalTable: "julgamentos_de_recurso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_decisoes_de_recurso_motivo",
                        column: x => x.motivo_id,
                        principalSchema: "selecao",
                        principalTable: "motivos_de_decisao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_decisoes_de_recurso_proposta",
                        columns: x => new { x.proposta_id, x.julgamento_id },
                        principalSchema: "selecao",
                        principalTable: "propostas_do_julgamento",
                        principalColumns: new[] { "id", "julgamento_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_decisoes_de_recurso_votacao",
                        columns: x => new { x.votacao_id, x.proposta_id },
                        principalSchema: "selecao",
                        principalTable: "votacoes_do_julgamento",
                        principalColumns: new[] { "id", "proposta_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Decisão que conclui o julgamento de um recurso. A linha nunca é alterada nem apagada.");

            migrationBuilder.CreateIndex(
                name: "ix_decisoes_de_recurso_motivo",
                schema: "selecao",
                table: "decisoes_de_recurso",
                column: "motivo_id");

            migrationBuilder.CreateIndex(
                name: "ix_decisoes_de_recurso_proposta_julgamento",
                schema: "selecao",
                table: "decisoes_de_recurso",
                columns: new[] { "proposta_id", "julgamento_id" });

            migrationBuilder.CreateIndex(
                name: "ix_decisoes_de_recurso_votacao_proposta",
                schema: "selecao",
                table: "decisoes_de_recurso",
                columns: new[] { "votacao_id", "proposta_id" });

            migrationBuilder.CreateIndex(
                name: "ux_decisoes_de_recurso_julgamento",
                schema: "selecao",
                table: "decisoes_de_recurso",
                column: "julgamento_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_devolucoes_da_proposta_proposta",
                schema: "selecao",
                table: "devolucoes_da_proposta",
                column: "proposta_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_encaminhamentos_do_recurso_banca_processo",
                schema: "selecao",
                table: "encaminhamentos_do_recurso",
                columns: new[] { "banca_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_encaminhamentos_do_recurso_versao_processo",
                schema: "selecao",
                table: "encaminhamentos_do_recurso",
                columns: new[] { "versao_configuracao_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_encaminhamentos_do_recurso_numero",
                schema: "selecao",
                table: "encaminhamentos_do_recurso",
                columns: new[] { "julgamento_id", "processo_seletivo_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_julgamentos_de_recurso_inscricao_processo",
                schema: "selecao",
                table: "julgamentos_de_recurso",
                columns: new[] { "inscricao_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_julgamentos_de_recurso_anterior",
                schema: "selecao",
                table: "julgamentos_de_recurso",
                columns: new[] { "anterior_id", "processo_seletivo_id", "inscricao_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_julgamentos_de_recurso_decisao",
                schema: "selecao",
                table: "julgamentos_de_recurso",
                columns: new[] { "inscricao_id", "tipo_fase_origem_id", "etapa_processo_id", "tipo_de_decisao", "tipo_do_alvo", "alvo", "chamada_id" },
                unique: true,
                filter: "anterior_id IS NULL")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_propostas_do_julgamento_encaminhamento",
                schema: "selecao",
                table: "propostas_do_julgamento",
                columns: new[] { "encaminhamento_id", "julgamento_id" });

            migrationBuilder.CreateIndex(
                name: "ux_propostas_do_julgamento_numero",
                schema: "selecao",
                table: "propostas_do_julgamento",
                columns: new[] { "julgamento_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_recursos_do_julgamento_julgamento",
                schema: "selecao",
                table: "recursos_do_julgamento",
                columns: new[] { "julgamento_id", "processo_seletivo_id", "inscricao_id" });

            migrationBuilder.CreateIndex(
                name: "ux_recursos_do_julgamento_decisao",
                schema: "selecao",
                table: "recursos_do_julgamento",
                columns: new[] { "decisao_recorrida_id", "processo_seletivo_id", "inscricao_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_votacoes_do_julgamento_proposta",
                schema: "selecao",
                table: "votacoes_do_julgamento",
                column: "proposta_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_votos_do_julgamento_designacao",
                schema: "selecao",
                table: "votos_do_julgamento",
                column: "designacao_de_quem_votou_id");

            migrationBuilder.CreateIndex(
                name: "ix_votos_do_julgamento_lugar",
                schema: "selecao",
                table: "votos_do_julgamento",
                column: "lugar_id");

            migrationBuilder.CreateIndex(
                name: "ux_votos_do_julgamento_lugar",
                schema: "selecao",
                table: "votos_do_julgamento",
                columns: new[] { "proposta_id", "lugar_id", "numero_no_lugar" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "decisoes_de_recurso",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "devolucoes_da_proposta",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "recursos_do_julgamento",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "votos_do_julgamento",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "votacoes_do_julgamento",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "propostas_do_julgamento",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "encaminhamentos_do_recurso",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "julgamentos_de_recurso",
                schema: "selecao");
        }
    }
}
