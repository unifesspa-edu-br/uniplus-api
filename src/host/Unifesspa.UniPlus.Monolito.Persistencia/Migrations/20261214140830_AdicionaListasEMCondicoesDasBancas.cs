using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaListasEMCondicoesDasBancas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "etapa_de_pre_analise_chave",
                schema: "selecao",
                table: "fases_cronograma",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                comment: "Chave da etapa de conferência que antecede a fase.");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tipos_etapa_carater_admitido",
                schema: "configuracao",
                table: "tipos_etapa");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tipos_de_banca_codigo_canonico",
                schema: "configuracao",
                table: "tipos_de_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tipos_de_banca_papel",
                schema: "configuracao",
                table: "tipos_de_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_etapas_processo_carater_valido",
                schema: "selecao",
                table: "etapas_processo");

            migrationBuilder.AlterTable(
                name: "tipos_etapa",
                schema: "configuracao",
                comment: "Tipos de etapa disponíveis e as atividades que cada tipo permite.");

            migrationBuilder.AlterTable(
                name: "tipos_de_banca",
                schema: "configuracao",
                comment: "Tipos de banca disponíveis e suas atribuições no processo seletivo.");

            migrationBuilder.AlterTable(
                name: "bancas_requeridas",
                schema: "selecao",
                comment: "Bancas responsáveis por atividades de uma fase do processo seletivo.");

            migrationBuilder.AlterTable(
                name: "bancas_da_etapa",
                schema: "selecao",
                comment: "Bancas responsáveis por atividades de uma etapa do processo seletivo.");

            migrationBuilder.AddColumn<bool>(
                name: "admite_conferencia",
                schema: "configuracao",
                table: "tipos_etapa",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "Indica se o tipo admite etapas de conferência.");

            migrationBuilder.AlterColumn<string>(
                name: "papel",
                schema: "configuracao",
                table: "tipos_de_banca",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Códigos: AVALIA_O_MERITO, JULGA_A_PRIMEIRA_INSTANCIA, IMPORTA_AS_NOTAS_DO_INEP, IMPORTA_CANDIDATOS, JULGA_A_SEGUNDA_INSTANCIA, CONFERE_E_PEDE_REENVIO.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Códigos: AVALIA_O_MERITO, JULGA_A_PRIMEIRA_INSTANCIA, IMPORTA_AS_NOTAS_DO_INEP, IMPORTA_CANDIDATOS, JULGA_A_SEGUNDA_INSTANCIA.");

            migrationBuilder.AlterColumn<string>(
                name: "codigo",
                schema: "configuracao",
                table: "tipos_de_banca",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA.");

            migrationBuilder.AddColumn<string>(
                name: "forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_fase",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                comment: "Como o recurso é aberto em relação aos resultados preliminares; ausente conserva a forma anterior. Código: RESULTADO_PRELIMINAR_CONSOLIDADO.");

            migrationBuilder.AddColumn<string>(
                name: "forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_etapa",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                comment: "Como o recurso é aberto em relação aos resultados preliminares; ausente conserva a forma anterior. Código: RESULTADO_PRELIMINAR_CONSOLIDADO.");

            migrationBuilder.AddColumn<string>(
                name: "banca_responsavel_chave",
                schema: "selecao",
                table: "publicacoes_previstas_da_fase",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                comment: "Nome-chave da banca responsável, escrito no documento de configuração.");

            migrationBuilder.AddColumn<Guid>(
                name: "banca_responsavel_id",
                schema: "selecao",
                table: "publicacoes_previstas_da_fase",
                type: "uuid",
                nullable: true,
                comment: "Banca responsável pela publicação, quando cadastrada no processo.");

            migrationBuilder.AddColumn<string>(
                name: "banca_responsavel_chave",
                schema: "selecao",
                table: "publicacoes_previstas_da_etapa",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                comment: "Nome-chave da banca responsável, escrito no documento de configuração.");

            migrationBuilder.AddColumn<Guid>(
                name: "banca_responsavel_id",
                schema: "selecao",
                table: "publicacoes_previstas_da_etapa",
                type: "uuid",
                nullable: true,
                comment: "Banca responsável pela publicação, quando cadastrada no processo.");

            migrationBuilder.AddColumn<string>(
                name: "etapa_produtora_chave",
                schema: "selecao",
                table: "formularios_processo",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                comment: "Nome-chave da etapa em que são produzidos os dados do formulário.");

            migrationBuilder.AlterColumn<string>(
                name: "carater",
                schema: "selecao",
                table: "etapas_processo",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                comment: "Finalidade da etapa: classificatória, eliminatória, ambas ou conferência. Códigos: CLASSIFICATORIA, ELIMINATORIA, AMBAS, CONFERENCIA.",
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40,
                oldComment: "Finalidade da etapa na avaliação: classificatoria, eliminatoria ou ambas. Códigos: CLASSIFICATORIA, ELIMINATORIA, AMBAS.");

            migrationBuilder.AddColumn<string>(
                name: "etapa_de_pre_analise_chave",
                schema: "selecao",
                table: "etapas_processo",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                comment: "Nome-chave da etapa de conferência anterior a esta análise documental.");

            migrationBuilder.AddColumn<string>(
                name: "etapa_produtora_chave",
                schema: "selecao",
                table: "etapas_processo",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                comment: "Nome-chave da etapa de onde vêm os dados conferidos pela etapa; não é usado junto com uma fase de origem.");

            migrationBuilder.AddColumn<string>(
                name: "fase_produtora_chave",
                schema: "selecao",
                table: "etapas_processo",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                comment: "Nome-chave da fase de onde vêm os dados conferidos pela etapa; não é usado junto com uma etapa de origem.");

            migrationBuilder.AddColumn<string>(
                name: "regra_de_divisao_de_votos",
                schema: "selecao",
                table: "etapas_processo",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                comment: "Como a etapa resolve a divisão de votos; ausente conserva o comportamento anterior. Código: RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA.");

            migrationBuilder.AddColumn<bool>(
                name: "tipo_etapa_admite_conferencia",
                schema: "selecao",
                table: "etapas_processo",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "Indica se o tipo copiado admite conferência.");

            migrationBuilder.AlterColumn<string>(
                name: "papel",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Papel do tipo de banca copiado do cadastro. Códigos: AVALIA_O_MERITO, JULGA_A_PRIMEIRA_INSTANCIA, IMPORTA_AS_NOTAS_DO_INEP, IMPORTA_CANDIDATOS, JULGA_A_SEGUNDA_INSTANCIA, CONFERE_E_PEDE_REENVIO.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Papel do tipo de banca copiado do cadastro. Códigos: AVALIA_O_MERITO, JULGA_A_PRIMEIRA_INSTANCIA, IMPORTA_AS_NOTAS_DO_INEP, IMPORTA_CANDIDATOS, JULGA_A_SEGUNDA_INSTANCIA.");

            migrationBuilder.AlterColumn<string>(
                name: "codigo",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Código do tipo de banca copiado do cadastro. Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Código do tipo de banca copiado do cadastro. Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA.");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "data_de_liberacao_da_declaracao",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Data e hora em que a declaração de participação fica disponível.");

            migrationBuilder.AddColumn<string>(
                name: "endereco_institucional_da_sessao",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true,
                comment: "Endereço institucional da videoconferência da banca.");

            migrationBuilder.AddColumn<string>(
                name: "forma_da_sessao",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true,
                comment: "Forma declarada para a sessão da banca.");

            migrationBuilder.AddColumn<string>(
                name: "forma_de_atribuicao",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "text",
                nullable: true,
                comment: "Forma de atribuição dos cadastros aos avaliadores da banca. Códigos: AUTOMATICA, MANUAL, ESCOLHA_DO_AVALIADOR.");

            migrationBuilder.AddColumn<int>(
                name: "limite_de_cadastros_por_avaliador",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "integer",
                nullable: true,
                comment: "Limite de cadastros por avaliador da banca.");

            migrationBuilder.AddColumn<string>(
                name: "local_da_sessao",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true,
                comment: "Local da sessão presencial da banca.");

            migrationBuilder.AddColumn<int>(
                name: "maximo_de_integrantes",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "integer",
                nullable: true,
                comment: "Quantidade máxima de integrantes da banca.");

            migrationBuilder.AddColumn<int>(
                name: "minimo_de_integrantes",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "integer",
                nullable: true,
                comment: "Quantidade mínima de integrantes da banca.");

            migrationBuilder.AddColumn<bool>(
                name: "tem_vice_presidente",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "boolean",
                nullable: true,
                comment: "Indica se a banca tem vice-presidente.");

            migrationBuilder.AddColumn<string>(
                name: "tipo_documento_do_termo_codigo",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                comment: "Código do tipo de documento do termo da banca.");

            migrationBuilder.AddColumn<Guid>(
                name: "tipo_documento_do_termo_origem_id",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "uuid",
                nullable: true,
                comment: "Identificador de origem do tipo de documento do termo da banca.");

            migrationBuilder.AlterColumn<string>(
                name: "papel",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Papel do tipo de banca copiado do cadastro. Códigos: AVALIA_O_MERITO, JULGA_A_PRIMEIRA_INSTANCIA, IMPORTA_AS_NOTAS_DO_INEP, IMPORTA_CANDIDATOS, JULGA_A_SEGUNDA_INSTANCIA, CONFERE_E_PEDE_REENVIO.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Papel do tipo de banca copiado do cadastro. Códigos: AVALIA_O_MERITO, JULGA_A_PRIMEIRA_INSTANCIA, IMPORTA_AS_NOTAS_DO_INEP, IMPORTA_CANDIDATOS, JULGA_A_SEGUNDA_INSTANCIA.");

            migrationBuilder.AlterColumn<string>(
                name: "codigo",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Código do tipo de banca copiado do cadastro. Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Código do tipo de banca copiado do cadastro. Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA.");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "data_de_liberacao_da_declaracao",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Data e hora em que a declaração de participação fica disponível.");

            migrationBuilder.AddColumn<string>(
                name: "endereco_institucional_da_sessao",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true,
                comment: "Endereço institucional da videoconferência da banca.");

            migrationBuilder.AddColumn<string>(
                name: "forma_da_sessao",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true,
                comment: "Forma declarada para a sessão da banca.");

            migrationBuilder.AddColumn<string>(
                name: "forma_de_atribuicao",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "text",
                nullable: true,
                comment: "Forma de atribuição dos cadastros aos avaliadores da banca. Códigos: AUTOMATICA, MANUAL, ESCOLHA_DO_AVALIADOR.");

            migrationBuilder.AddColumn<int>(
                name: "limite_de_cadastros_por_avaliador",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "integer",
                nullable: true,
                comment: "Limite de cadastros por avaliador da banca.");

            migrationBuilder.AddColumn<string>(
                name: "local_da_sessao",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true,
                comment: "Local da sessão presencial da banca.");

            migrationBuilder.AddColumn<int>(
                name: "maximo_de_integrantes",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "integer",
                nullable: true,
                comment: "Quantidade máxima de integrantes da banca.");

            migrationBuilder.AddColumn<int>(
                name: "minimo_de_integrantes",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "integer",
                nullable: true,
                comment: "Quantidade mínima de integrantes da banca.");

            migrationBuilder.AddColumn<bool>(
                name: "tem_vice_presidente",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "boolean",
                nullable: true,
                comment: "Indica se a banca tem vice-presidente.");

            migrationBuilder.AddColumn<string>(
                name: "tipo_documento_do_termo_codigo",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                comment: "Código do tipo de documento do termo da banca.");

            migrationBuilder.AddColumn<Guid>(
                name: "tipo_documento_do_termo_origem_id",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "uuid",
                nullable: true,
                comment: "Identificador de origem do tipo de documento do termo da banca.");

            migrationBuilder.AddColumn<bool>(
                name: "filtro_de_modalidades_declarado",
                schema: "selecao",
                table: "bancas",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "Indica se a banca declarou as modalidades da convocação que atende; sem declaração, atende todas, e declarada sem modalidades não atende nenhuma.");

            migrationBuilder.CreateTable(
                name: "bancas_da_publicacao_da_etapa",
                schema: "selecao",
                columns: table => new
                {
                    publicacao_prevista_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da publicação prevista."),
                    banca_chave = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "Nome-chave da banca que publica, escrito no documento de configuração; identifica a linha na lista."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Banca que publica, quando cadastrada no processo; vazio quando a banca foi retirada."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Posição da banca na lista das que publicam, começando em 1.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bancas_da_publicacao_da_etapa", x => new { x.publicacao_prevista_id, x.banca_chave });
                    table.CheckConstraint("ck_bancas_da_publicacao_da_etapa_posicao", "posicao >= 1");
                    table.ForeignKey(
                        name: "fk_bancas_da_publicacao_da_etapa_banca",
                        column: x => x.banca_id,
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_bancas_da_publicacao_da_etapa_publicacao",
                        column: x => x.publicacao_prevista_id,
                        principalSchema: "selecao",
                        principalTable: "publicacoes_previstas_da_etapa",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Bancas que publicam um item previsto da etapa, na ordem da lista.");

            migrationBuilder.CreateTable(
                name: "bancas_da_publicacao_da_fase",
                schema: "selecao",
                columns: table => new
                {
                    publicacao_prevista_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da publicação prevista."),
                    banca_chave = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "Nome-chave da banca que publica, escrito no documento de configuração; identifica a linha na lista."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Banca que publica, quando cadastrada no processo; vazio quando a banca foi retirada."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Posição da banca na lista das que publicam, começando em 1.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bancas_da_publicacao_da_fase", x => new { x.publicacao_prevista_id, x.banca_chave });
                    table.CheckConstraint("ck_bancas_da_publicacao_da_fase_posicao", "posicao >= 1");
                    table.ForeignKey(
                        name: "fk_bancas_da_publicacao_da_fase_banca",
                        column: x => x.banca_id,
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_bancas_da_publicacao_da_fase_publicacao",
                        column: x => x.publicacao_prevista_id,
                        principalSchema: "selecao",
                        principalTable: "publicacoes_previstas_da_fase",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Bancas que publicam um item previsto da fase, na ordem da lista.");

            migrationBuilder.CreateTable(
                name: "itens_de_conferencia_da_banca",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do item de conferência."),
                    condicoes_declaradas = table.Column<bool>(type: "boolean", nullable: false, comment: "Indica se o item declara condições de aplicação."),
                    chave_local = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "Referência do item dentro da banca, preservada ao editar ou mudar sua ordem."),
                    texto = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, comment: "Descrição do que a banca deve conferir."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Ordem do item na lista da banca, começando em 1; não pode se repetir na mesma banca."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da banca que declara o item.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_itens_de_conferencia_da_banca", x => x.id);
                    table.CheckConstraint("ck_itens_de_conferencia_da_banca_posicao", "posicao >= 1");
                    table.ForeignKey(
                        name: "fk_itens_de_conferencia_da_banca_banca",
                        column: x => x.banca_id,
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Itens que a banca de conferência verifica, na ordem declarada.");

            migrationBuilder.CreateTable(
                name: "modalidades_da_banca",
                schema: "selecao",
                columns: table => new
                {
                    modalidade_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Código da modalidade da convocação copiado do cadastro."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da banca que atende a modalidade."),
                    modalidade_origem_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Modalidade da convocação, no cadastro de onde ela vem; não se repete na mesma banca."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Ordem da modalidade na lista da banca, começando em 1.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_modalidades_da_banca", x => new { x.banca_id, x.modalidade_codigo });
                    table.CheckConstraint("ck_modalidades_da_banca_origem_id", "modalidade_origem_id <> '00000000-0000-0000-0000-000000000000'");
                    table.CheckConstraint("ck_modalidades_da_banca_posicao", "posicao >= 1");
                    table.ForeignKey(
                        name: "fk_modalidades_da_banca_banca",
                        column: x => x.banca_id,
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Modalidades da convocação que a banca atende, copiadas do cadastro com o identificador de origem.");

            migrationBuilder.CreateTable(
                name: "condicoes_do_item_da_banca",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da comparação."),
                    alternativa = table.Column<int>(type: "integer", nullable: false, comment: "Ordem da alternativa, começando em 1."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Ordem da comparação na alternativa, começando em 1."),
                    codigo_do_dado = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, comment: "Código do dado usado na comparação."),
                    operador = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, comment: "Operador da comparação. Códigos: IGUAL, ALGUM_DE, MAIOR_IGUAL, MENOR_IGUAL, DIFERENTE, NENHUM_DE."),
                    valor_texto = table.Column<string>(type: "text", nullable: true, comment: "Valor escalar de texto da comparação."),
                    valor_inteiro = table.Column<long>(type: "bigint", nullable: true, comment: "Valor escalar inteiro da comparação."),
                    valor_booleano = table.Column<bool>(type: "boolean", nullable: true, comment: "Valor escalar booleano da comparação."),
                    item_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do item de conferência.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_condicoes_do_item_da_banca", x => x.id);
                    table.CheckConstraint("ck_condicoes_do_item_da_banca_alternativa", "alternativa >= 1");
                    table.CheckConstraint("ck_condicoes_do_item_da_banca_posicao", "posicao >= 1");
                    table.CheckConstraint("ck_condicoes_do_item_da_banca_valor", "(operador IN ('ALGUM_DE', 'NENHUM_DE') AND num_nonnulls(valor_texto, valor_inteiro, valor_booleano) = 0) OR (operador IN ('IGUAL', 'DIFERENTE', 'MAIOR_IGUAL', 'MENOR_IGUAL') AND num_nonnulls(valor_texto, valor_inteiro, valor_booleano) = 1)");
                    table.ForeignKey(
                        name: "fk_condicoes_do_item_da_banca_item",
                        column: x => x.item_id,
                        principalSchema: "selecao",
                        principalTable: "itens_de_conferencia_da_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Comparações que determinam a aplicação do item de conferência.");

            migrationBuilder.CreateTable(
                name: "valores_da_condicao_do_item",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do valor da lista."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Ordem do valor na lista, começando em 1."),
                    texto = table.Column<string>(type: "text", nullable: false, comment: "Texto do valor da lista."),
                    condicao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da comparação.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_valores_da_condicao_do_item", x => x.id);
                    table.CheckConstraint("ck_valores_da_condicao_do_item_posicao", "posicao >= 1");
                    table.ForeignKey(
                        name: "fk_valores_da_condicao_do_item_condicao",
                        column: x => x.condicao_id,
                        principalSchema: "selecao",
                        principalTable: "condicoes_do_item_da_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Valores de uma comparação com operando de lista.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tipos_etapa_carater_admitido",
                schema: "configuracao",
                table: "tipos_etapa",
                sql: "admite_pontuacao OR admite_eliminacao OR admite_conferencia");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tipos_de_banca_codigo_canonico",
                schema: "configuracao",
                table: "tipos_de_banca",
                sql: "codigo IN ('BANCA_ANALISE_DOCUMENTAL', 'BANCA_ENTREVISTA', 'BANCA_CORRECAO_REDACOES', 'BANCA_ANALISE_RECURSOS', 'BANCA_HETEROIDENTIFICACAO', 'BANCA_BIOPSICOSSOCIAL', 'BANCA_HOMOLOGACAO_INSCRICOES', 'BANCA_IMPORTACAO_NOTAS_INEP', 'BANCA_IMPORTACAO_CANDIDATOS', 'BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA', 'BANCA_PRE_ANALISE_DOCUMENTAL')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tipos_de_banca_conferencia_sem_decisoes_e_marcas",
                schema: "configuracao",
                table: "tipos_de_banca",
                sql: "papel <> 'CONFERE_E_PEDE_REENVIO' OR (cardinality(tipos_de_decisao_julgados) = 0 AND NOT exige_duas_ou_mais_bancas AND NOT encerra_recurso_na_primeira_instancia)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tipos_de_banca_papel",
                schema: "configuracao",
                table: "tipos_de_banca",
                sql: "papel IN ('AVALIA_O_MERITO', 'JULGA_A_PRIMEIRA_INSTANCIA', 'IMPORTA_AS_NOTAS_DO_INEP', 'IMPORTA_CANDIDATOS', 'JULGA_A_SEGUNDA_INSTANCIA', 'CONFERE_E_PEDE_REENVIO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recursos_configurados_da_fase_forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_fase",
                sql: "forma_de_abertura_do_recurso IS NULL OR forma_de_abertura_do_recurso IN ('RESULTADO_PRELIMINAR_CONSOLIDADO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_recursos_configurados_da_etapa_forma_de_abertura_do_recurso",
                schema: "selecao",
                table: "recursos_configurados_da_etapa",
                sql: "forma_de_abertura_do_recurso IS NULL OR forma_de_abertura_do_recurso IN ('RESULTADO_PRELIMINAR_CONSOLIDADO')");

            migrationBuilder.CreateIndex(
                name: "ix_publicacoes_previstas_da_fase_banca_responsavel",
                schema: "selecao",
                table: "publicacoes_previstas_da_fase",
                column: "banca_responsavel_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_publicacoes_previstas_da_fase_banca_resolvida",
                schema: "selecao",
                table: "publicacoes_previstas_da_fase",
                sql: "banca_responsavel_id IS NULL OR banca_responsavel_chave IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_publicacoes_previstas_da_etapa_banca_responsavel",
                schema: "selecao",
                table: "publicacoes_previstas_da_etapa",
                column: "banca_responsavel_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_publicacoes_previstas_da_etapa_banca_resolvida",
                schema: "selecao",
                table: "publicacoes_previstas_da_etapa",
                sql: "banca_responsavel_id IS NULL OR banca_responsavel_chave IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_etapas_processo_carater_valido",
                schema: "selecao",
                table: "etapas_processo",
                sql: "carater IN ('CLASSIFICATORIA', 'ELIMINATORIA', 'AMBAS', 'CONFERENCIA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_etapas_processo_conferencia_admitida_pelo_tipo",
                schema: "selecao",
                table: "etapas_processo",
                sql: "carater <> 'CONFERENCIA' OR tipo_etapa_admite_conferencia = true");

            migrationBuilder.AddCheckConstraint(
                name: "ck_etapas_processo_conferencia_sem_peso_nota_e_periodo",
                schema: "selecao",
                table: "etapas_processo",
                sql: "carater <> 'CONFERENCIA' OR (peso IS NULL AND nota_minima IS NULL AND inicio IS NULL AND fim IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_etapas_processo_regra_de_divisao_de_votos_valida",
                schema: "selecao",
                table: "etapas_processo",
                sql: "regra_de_divisao_de_votos IS NULL OR regra_de_divisao_de_votos IN ('RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_etapas_processo_uma_so_produtora_de_dados",
                schema: "selecao",
                table: "etapas_processo",
                sql: "fase_produtora_chave IS NULL OR etapa_produtora_chave IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_bancas_requeridas_tipo_documento_do_termo_origem_id",
                schema: "selecao",
                table: "bancas_requeridas",
                column: "tipo_documento_do_termo_origem_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_requeridas_composicao_de_integrantes",
                schema: "selecao",
                table: "bancas_requeridas",
                sql: "regra_deliberacao_modo IS NULL OR ((regra_deliberacao_integrantes IS NOT NULL AND minimo_de_integrantes IS NULL AND maximo_de_integrantes IS NULL) OR (regra_deliberacao_integrantes IS NULL AND minimo_de_integrantes IS NOT NULL AND maximo_de_integrantes IS NOT NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_requeridas_faixa_sem_votacao",
                schema: "selecao",
                table: "bancas_requeridas",
                sql: "regra_deliberacao_modo IS NULL OR minimo_de_integrantes IS NULL OR (regra_deliberacao_modo = 'ATO_INDIVIDUAL' AND regra_deliberacao_quorum IS NULL AND regra_deliberacao_criterio IS NULL AND regra_deliberacao_desempate IS NULL AND regra_deliberacao_encerramento IS NULL AND regra_deliberacao_sem_unanimidade IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_requeridas_forma_da_sessao",
                schema: "selecao",
                table: "bancas_requeridas",
                sql: "((forma_da_sessao IS NULL AND local_da_sessao IS NULL AND endereco_institucional_da_sessao IS NULL) OR (forma_da_sessao = 'PRESENCIAL' AND local_da_sessao IS NOT NULL AND length(btrim(local_da_sessao)) > 0 AND endereco_institucional_da_sessao IS NULL) OR (forma_da_sessao = 'VIDEOCONFERENCIA' AND local_da_sessao IS NULL AND lower(btrim(endereco_institucional_da_sessao)) LIKE 'https://_%')) IS TRUE");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_requeridas_forma_de_atribuicao",
                schema: "selecao",
                table: "bancas_requeridas",
                sql: "forma_de_atribuicao IS NULL OR forma_de_atribuicao IN ('AUTOMATICA', 'MANUAL', 'ESCOLHA_DO_AVALIADOR')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_requeridas_limite_de_cadastros_por_avaliador",
                schema: "selecao",
                table: "bancas_requeridas",
                sql: "limite_de_cadastros_por_avaliador IS NULL OR limite_de_cadastros_por_avaliador > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_requeridas_limites_de_integrantes",
                schema: "selecao",
                table: "bancas_requeridas",
                sql: "regra_deliberacao_modo IS NULL OR minimo_de_integrantes IS NULL OR (minimo_de_integrantes >= 1 AND maximo_de_integrantes >= minimo_de_integrantes)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_requeridas_tipo_documento_do_termo",
                schema: "selecao",
                table: "bancas_requeridas",
                sql: "(tipo_documento_do_termo_codigo IS NULL AND tipo_documento_do_termo_origem_id IS NULL) OR (tipo_documento_do_termo_codigo IS NOT NULL AND tipo_documento_do_termo_origem_id IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_bancas_da_etapa_tipo_documento_do_termo_origem_id",
                schema: "selecao",
                table: "bancas_da_etapa",
                column: "tipo_documento_do_termo_origem_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_da_etapa_composicao_de_integrantes",
                schema: "selecao",
                table: "bancas_da_etapa",
                sql: "regra_deliberacao_modo IS NULL OR ((regra_deliberacao_integrantes IS NOT NULL AND minimo_de_integrantes IS NULL AND maximo_de_integrantes IS NULL) OR (regra_deliberacao_integrantes IS NULL AND minimo_de_integrantes IS NOT NULL AND maximo_de_integrantes IS NOT NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_da_etapa_faixa_sem_votacao",
                schema: "selecao",
                table: "bancas_da_etapa",
                sql: "regra_deliberacao_modo IS NULL OR minimo_de_integrantes IS NULL OR (regra_deliberacao_modo = 'ATO_INDIVIDUAL' AND regra_deliberacao_quorum IS NULL AND regra_deliberacao_criterio IS NULL AND regra_deliberacao_desempate IS NULL AND regra_deliberacao_encerramento IS NULL AND regra_deliberacao_sem_unanimidade IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_da_etapa_forma_da_sessao",
                schema: "selecao",
                table: "bancas_da_etapa",
                sql: "((forma_da_sessao IS NULL AND local_da_sessao IS NULL AND endereco_institucional_da_sessao IS NULL) OR (forma_da_sessao = 'PRESENCIAL' AND local_da_sessao IS NOT NULL AND length(btrim(local_da_sessao)) > 0 AND endereco_institucional_da_sessao IS NULL) OR (forma_da_sessao = 'VIDEOCONFERENCIA' AND local_da_sessao IS NULL AND lower(btrim(endereco_institucional_da_sessao)) LIKE 'https://_%')) IS TRUE");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_da_etapa_forma_de_atribuicao",
                schema: "selecao",
                table: "bancas_da_etapa",
                sql: "forma_de_atribuicao IS NULL OR forma_de_atribuicao IN ('AUTOMATICA', 'MANUAL', 'ESCOLHA_DO_AVALIADOR')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_da_etapa_limite_de_cadastros_por_avaliador",
                schema: "selecao",
                table: "bancas_da_etapa",
                sql: "limite_de_cadastros_por_avaliador IS NULL OR limite_de_cadastros_por_avaliador > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_da_etapa_limites_de_integrantes",
                schema: "selecao",
                table: "bancas_da_etapa",
                sql: "regra_deliberacao_modo IS NULL OR minimo_de_integrantes IS NULL OR (minimo_de_integrantes >= 1 AND maximo_de_integrantes >= minimo_de_integrantes)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_da_etapa_tipo_documento_do_termo",
                schema: "selecao",
                table: "bancas_da_etapa",
                sql: "(tipo_documento_do_termo_codigo IS NULL AND tipo_documento_do_termo_origem_id IS NULL) OR (tipo_documento_do_termo_codigo IS NOT NULL AND tipo_documento_do_termo_origem_id IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_bancas_da_publicacao_da_etapa_banca",
                schema: "selecao",
                table: "bancas_da_publicacao_da_etapa",
                column: "banca_id");

            migrationBuilder.CreateIndex(
                name: "ix_bancas_da_publicacao_da_fase_banca",
                schema: "selecao",
                table: "bancas_da_publicacao_da_fase",
                column: "banca_id");

            migrationBuilder.CreateIndex(
                name: "ix_condicoes_do_item_da_banca_item_id",
                schema: "selecao",
                table: "condicoes_do_item_da_banca",
                column: "item_id");

            migrationBuilder.CreateIndex(
                name: "ix_itens_de_conferencia_da_banca_banca_id",
                schema: "selecao",
                table: "itens_de_conferencia_da_banca",
                column: "banca_id");

            migrationBuilder.CreateIndex(
                name: "ix_modalidades_da_banca_origem",
                schema: "selecao",
                table: "modalidades_da_banca",
                column: "modalidade_origem_id");

            migrationBuilder.CreateIndex(
                name: "ix_valores_da_condicao_do_item_condicao_id",
                schema: "selecao",
                table: "valores_da_condicao_do_item",
                column: "condicao_id");

            migrationBuilder.AddForeignKey(
                name: "fk_publicacoes_previstas_da_etapa_banca",
                schema: "selecao",
                table: "publicacoes_previstas_da_etapa",
                column: "banca_responsavel_id",
                principalSchema: "selecao",
                principalTable: "bancas",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_publicacoes_previstas_da_fase_banca",
                schema: "selecao",
                table: "publicacoes_previstas_da_fase",
                column: "banca_responsavel_id",
                principalSchema: "selecao",
                principalTable: "bancas",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // ADR-0054: a reversão é feita por nova migration, preservando os dados das listas.
        }
    }
}
