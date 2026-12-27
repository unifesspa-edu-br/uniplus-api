using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaJulgamentoDeRecurso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");

            migrationBuilder.CreateTable(
                name: "documentos_reenviados_recurso",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do documento reenviado."),
                    versao_do_recurso_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão do recurso que traz o arquivo."),
                    arquivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Arquivo reenviado."),
                    item_do_parecer_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Item do parecer publicado que não aceitou o documento."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca que reexamina o documento."),
                    exigencia_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Exigência de documento reenviada."),
                    ocorrencia_id = table.Column<string>(type: "text", nullable: true, comment: "Pessoa da família de quem é o documento; vazia quando é da própria pessoa.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_documentos_reenviados_recurso", x => x.id);
                    table.ForeignKey(
                        name: "fk_documentos_reenviados_recurso_arquivo",
                        column: x => x.arquivo_id,
                        principalSchema: "selecao",
                        principalTable: "arquivos_da_apresentacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_documentos_reenviados_recurso_banca",
                        column: x => x.banca_id,
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_documentos_reenviados_recurso_item",
                        column: x => x.item_do_parecer_id,
                        principalSchema: "selecao",
                        principalTable: "itens_do_parecer",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_documentos_reenviados_recurso_versao",
                        column: x => x.versao_do_recurso_id,
                        principalSchema: "selecao",
                        principalTable: "versoes_do_recurso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Os arquivos de cada versão do recurso que reenviam documento não aceito, com a banca que os reexamina. Só recebe inclusão.");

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
                name: "reexames_de_documento",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da conclusão, repetido dentro do conteúdo cifrado."),
                    versao_do_recurso_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão do recurso que trouxe o documento."),
                    exigencia_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Exigência de documento reexaminada."),
                    ocorrencia_id = table.Column<string>(type: "text", nullable: true, comment: "Pessoa da família de quem é o documento; vazia quando é da própria pessoa."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca que reexaminou."),
                    designacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação de quem concluiu."),
                    concluido_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem concluiu."),
                    concluido_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem concluiu."),
                    concluido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante da conclusão."),
                    conteudo_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "A conclusão do reexame, cifrada.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reexames_de_documento", x => x.id);
                    table.CheckConstraint("ck_reexames_de_documento_cifra", "octet_length(conteudo_cifrado) > 0");
                    table.ForeignKey(
                        name: "fk_reexames_de_documento_designacao",
                        columns: x => new { x.designacao_id, x.banca_id },
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumns: new[] { "id", "banca_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reexames_de_documento_versao",
                        column: x => x.versao_do_recurso_id,
                        principalSchema: "selecao",
                        principalTable: "versoes_do_recurso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "A conclusão da análise documental sobre cada documento reenviado no recurso. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "atribuicoes_do_julgamento",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da atribuição."),
                    julgamento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Julgamento atribuído."),
                    designacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação de quem recebeu o recurso."),
                    atribuicao_anterior_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Atribuição do mesmo julgamento que esta sucede, vazia na primeira."),
                    atribuida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem atribuiu ou assumiu."),
                    atribuida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem atribuiu ou assumiu."),
                    atribuida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que o recurso foi atribuído ou assumido."),
                    justificativa_cifrada = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Justificativa de quem atribuiu, guardada cifrada, vazia quando a própria pessoa assumiu o recurso."),
                    assumida_por_substituicao = table.Column<bool>(type: "boolean", nullable: false, comment: "Indica que o recurso foi assumido em substituição a quem estava com ele.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_atribuicoes_do_julgamento", x => x.id);
                    table.UniqueConstraint("uq_atribuicoes_do_julgamento_julgamento", x => new { x.id, x.julgamento_id });
                    table.CheckConstraint("ck_atribuicoes_do_julgamento_anterior", "atribuicao_anterior_id <> id");
                    table.CheckConstraint("ck_atribuicoes_do_julgamento_cifra", "octet_length(justificativa_cifrada) > 0 AND octet_length(justificativa_cifrada) <= 2800");
                    table.CheckConstraint("ck_atribuicoes_do_julgamento_justificativa", "atribuicao_anterior_id IS NULL OR justificativa_cifrada IS NOT NULL OR assumida_por_substituicao");
                    table.ForeignKey(
                        name: "fk_atribuicoes_do_julgamento_anterior",
                        columns: x => new { x.atribuicao_anterior_id, x.julgamento_id },
                        principalSchema: "selecao",
                        principalTable: "atribuicoes_do_julgamento",
                        principalColumns: new[] { "id", "julgamento_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_atribuicoes_do_julgamento_designacao",
                        column: x => x.designacao_id,
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_atribuicoes_do_julgamento_julgamento",
                        column: x => x.julgamento_id,
                        principalSchema: "selecao",
                        principalTable: "julgamentos_de_recurso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Pessoas designadas que receberam cada julgamento de recurso, na ordem em que o receberam. Só recebe inclusão.");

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
                    resultado_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Se a proposta melhora o que a pessoa contestou, guardado cifrado."),
                    resultado_hmac = table.Column<byte[]>(type: "bytea", nullable: false, comment: "HMAC que prende o conteúdo cifrado a este registro."),
                    registrada_por_conta = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem registrou a proposta."),
                    registrada_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem registrou a proposta no momento do registro."),
                    registrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do registro da proposta.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_propostas_do_julgamento", x => x.id);
                    table.UniqueConstraint("uq_propostas_do_julgamento_id_julgamento", x => new { x.id, x.julgamento_id });
                    table.CheckConstraint("ck_propostas_do_julgamento_numero", "numero >= 1");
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
                    resultado_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Sentido apurado e quantidade de votos em cada sentido, guardados cifrados."),
                    resultado_hmac = table.Column<byte[]>(type: "bytea", nullable: false, comment: "HMAC que prende o conteúdo cifrado a este registro."),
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
                    resultado_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Sentido do voto, guardado cifrado; nulo quando a pessoa deixou o lugar."),
                    resultado_hmac = table.Column<byte[]>(type: "bytea", nullable: true, comment: "HMAC que prende o conteúdo cifrado a este registro."),
                    registrado_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem votou."),
                    registrado_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem votou."),
                    registrado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do registro."),
                    ordem_de_registro = table.Column<long>(type: "bigint", nullable: false, comment: "Ordem atribuída pelo banco ao registro do voto.")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_votos_do_julgamento", x => x.id);
                    table.CheckConstraint("ck_votos_do_julgamento_funcao", "funcao_do_voto IN ('PRESIDENCIA', 'VICE_PRESIDENCIA', 'INTEGRANTE')");
                    table.CheckConstraint("ck_votos_do_julgamento_numero", "numero_no_lugar >= 1");
                    table.CheckConstraint("ck_votos_do_julgamento_resultado", "num_nonnulls(resultado_cifrado, resultado_hmac) = CASE WHEN deixou_o_lugar THEN 0 ELSE 2 END");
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
                    votacao_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Votação que apurou o sentido; nula quando uma só pessoa decide."),
                    resultado_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Sentido e motivo da decisão, os itens do edital e, se houver, o ato que já atendeu o pedido, guardados cifrados."),
                    resultado_hmac = table.Column<byte[]>(type: "bytea", nullable: false, comment: "HMAC que prende o conteúdo cifrado a este registro."),
                    justificativa_cifrada = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Justificativa da decisão, guardada cifrada."),
                    decidida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem decidiu."),
                    decidida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem decidiu."),
                    decidida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante da decisão."),
                    ordem_de_registro = table.Column<long>(type: "bigint", nullable: false, comment: "Ordem atribuída pelo banco ao registro da decisão.")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_decisoes_de_recurso", x => x.id);
                    table.CheckConstraint("ck_decisoes_de_recurso_justificativa", "octet_length(justificativa_cifrada) > 0 AND octet_length(justificativa_cifrada) <= 10800");
                    table.ForeignKey(
                        name: "fk_decisoes_de_recurso_julgamento",
                        column: x => x.julgamento_id,
                        principalSchema: "selecao",
                        principalTable: "julgamentos_de_recurso",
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
                name: "ix_atribuicoes_do_julgamento_designacao",
                schema: "selecao",
                table: "atribuicoes_do_julgamento",
                column: "designacao_id");

            migrationBuilder.CreateIndex(
                name: "ix_atribuicoes_do_julgamento_julgamento",
                schema: "selecao",
                table: "atribuicoes_do_julgamento",
                column: "julgamento_id");

            migrationBuilder.CreateIndex(
                name: "ux_atribuicoes_do_julgamento_anterior",
                schema: "selecao",
                table: "atribuicoes_do_julgamento",
                columns: new[] { "atribuicao_anterior_id", "julgamento_id" },
                unique: true,
                filter: "atribuicao_anterior_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_atribuicoes_do_julgamento_primeira",
                schema: "selecao",
                table: "atribuicoes_do_julgamento",
                column: "julgamento_id",
                unique: true,
                filter: "atribuicao_anterior_id IS NULL");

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
                name: "ux_decisoes_de_recurso_ordem_de_registro",
                schema: "selecao",
                table: "decisoes_de_recurso",
                column: "ordem_de_registro",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_devolucoes_da_proposta_proposta",
                schema: "selecao",
                table: "devolucoes_da_proposta",
                column: "proposta_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_documentos_reenviados_recurso_arquivo",
                schema: "selecao",
                table: "documentos_reenviados_recurso",
                column: "arquivo_id");

            migrationBuilder.CreateIndex(
                name: "ix_documentos_reenviados_recurso_banca",
                schema: "selecao",
                table: "documentos_reenviados_recurso",
                columns: new[] { "banca_id", "versao_do_recurso_id" });

            migrationBuilder.CreateIndex(
                name: "ix_documentos_reenviados_recurso_item",
                schema: "selecao",
                table: "documentos_reenviados_recurso",
                column: "item_do_parecer_id");

            migrationBuilder.CreateIndex(
                name: "ux_documentos_reenviados_recurso_versao_arquivo",
                schema: "selecao",
                table: "documentos_reenviados_recurso",
                columns: new[] { "versao_do_recurso_id", "arquivo_id", "banca_id" },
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
                name: "ix_reexames_de_documento_designacao",
                schema: "selecao",
                table: "reexames_de_documento",
                columns: new[] { "designacao_id", "banca_id" });

            migrationBuilder.CreateIndex(
                name: "ux_reexames_de_documento_versao_documento",
                schema: "selecao",
                table: "reexames_de_documento",
                columns: new[] { "versao_do_recurso_id", "exigencia_id", "ocorrencia_id", "banca_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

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

            migrationBuilder.CreateIndex(
                name: "ux_votos_do_julgamento_ordem_de_registro",
                schema: "selecao",
                table: "votos_do_julgamento",
                column: "ordem_de_registro",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");

            migrationBuilder.DropTable(
                name: "atribuicoes_do_julgamento",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "decisoes_de_recurso",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "devolucoes_da_proposta",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "documentos_reenviados_recurso",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "recursos_do_julgamento",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "reexames_de_documento",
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
