using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaODocumentoDoResultado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A migration restringe uma tabela em uso: passado o prazo do bloqueio, ela falha sem mudar nada.
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");

            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_finalidade",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_formato",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.AlterColumn<string>(
                name: "formato",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(4)",
                maxLength: 4,
                nullable: false,
                comment: "Formato do documento. Códigos: DOCX, ODT, PDF, ODS.",
                oldClrType: typeof(string),
                oldType: "character varying(4)",
                oldMaxLength: 4,
                oldComment: "Formato do documento. Códigos: DOCX, ODT, PDF.");

            migrationBuilder.AlterColumn<string>(
                name: "finalidade",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(19)",
                maxLength: 19,
                nullable: false,
                comment: "Finalidade do documento. Códigos: DOCUMENTO_DO_EDITAL, ANEXO_DO_EDITAL, DOCUMENTO_DE_ATO, ANEXO_DO_RESULTADO.",
                oldClrType: typeof(string),
                oldType: "character varying(19)",
                oldMaxLength: 19,
                oldComment: "Finalidade do documento. Códigos: DOCUMENTO_DO_EDITAL, ANEXO_DO_EDITAL, DOCUMENTO_DE_ATO.");

            migrationBuilder.CreateTable(
                name: "documentos_do_resultado",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do documento do resultado."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo do resultado."),
                    item_do_edital = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false, comment: "Chave do item do edital que publicará o resultado, a mesma da origem."),
                    ciclo_do_item = table.Column<int>(type: "integer", nullable: false, comment: "Ciclo de divulgação do item do edital, a partir de 1."),
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Cálculo da classificação que o documento mostra; vazio no documento que sai de uma chamada."),
                    chamada_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Chamada cujo resultado o documento mostra, por valor; vazia no documento que sai de um cálculo."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão publicada da configuração de onde saiu a lista de assinantes."),
                    versao_do_modelo = table.Column<int>(type: "integer", nullable: false, comment: "Versão do que o documento mostra, a da origem no momento do pedido."),
                    resumo_dos_dados = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "SHA-256, em hexadecimal, dos dados de que o documento depende; quando eles mudam, é preciso gerar outro."),
                    situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, comment: "Em que pé está a geração, sem considerar o prazo. Códigos: EM_GERACAO, PRONTO, FALHOU, DESCARTADO, SUBSTITUIDO."),
                    falha = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, comment: "Por que a geração falhou; vazia nas outras situações. Códigos: SERVICO_INDISPONIVEL, TEMPO_ESGOTADO, ARQUIVO_NAO_GERADO."),
                    pedido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do pedido."),
                    prazo_ate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante a partir do qual a geração que não terminou é considerada falha."),
                    gerado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Instante em que o documento ficou pronto; vazio nas outras situações."),
                    pedido_por_conta = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem pediu o documento."),
                    pedido_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem pediu o documento, no momento do pedido."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_documentos_do_resultado", x => x.id);
                    table.CheckConstraint("ck_documentos_do_resultado_ciclo", "ciclo_do_item >= 1");
                    table.CheckConstraint("ck_documentos_do_resultado_falha", "falha IN ('SERVICO_INDISPONIVEL', 'TEMPO_ESGOTADO', 'ARQUIVO_NAO_GERADO')");
                    table.CheckConstraint("ck_documentos_do_resultado_falha_da_situacao", "(falha IS NOT NULL) = (situacao = 'FALHOU')");
                    table.CheckConstraint("ck_documentos_do_resultado_gerado_em", "(gerado_em IS NOT NULL) = (situacao IN ('PRONTO', 'SUBSTITUIDO'))");
                    table.CheckConstraint("ck_documentos_do_resultado_origem", "num_nonnulls(calculo_id, chamada_id) = 1");
                    table.CheckConstraint("ck_documentos_do_resultado_prazo", "prazo_ate > pedido_em");
                    table.CheckConstraint("ck_documentos_do_resultado_resumo", "resumo_dos_dados ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_documentos_do_resultado_situacao", "situacao IN ('EM_GERACAO', 'PRONTO', 'FALHOU', 'DESCARTADO', 'SUBSTITUIDO')");
                    table.CheckConstraint("ck_documentos_do_resultado_versao_do_modelo", "versao_do_modelo >= 1");
                    table.ForeignKey(
                        name: "fk_documentos_do_resultado_calculo",
                        columns: x => new { x.calculo_id, x.processo_seletivo_id, x.item_do_edital, x.ciclo_do_item },
                        principalSchema: "selecao",
                        principalTable: "calculos_da_classificacao",
                        principalColumns: new[] { "id", "processo_seletivo_id", "item_do_edital", "ciclo_do_item" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_documentos_do_resultado_processo",
                        column: x => x.processo_seletivo_id,
                        principalSchema: "selecao",
                        principalTable: "processos_seletivos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_documentos_do_resultado_versao",
                        columns: x => new { x.versao_configuracao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Documentos do resultado de um item do edital, pedidos por uma pessoa e gerados pelo sistema. A situação muda ao terminar a geração e, no documento pronto, quando é substituído por outra emissão.");

            migrationBuilder.CreateTable(
                name: "arquivos_do_resultado",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do arquivo do resultado."),
                    documento_do_resultado_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Documento do resultado a que o arquivo pertence."),
                    anexo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, comment: "Anexo do resultado a que o arquivo pertence. Códigos: CLASSIFICACAO, LISTA_DE_ESPERA, RESULTADO_DA_HABILITACAO."),
                    formato = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false, comment: "Formato do arquivo. Códigos: DOCX, ODT, PDF, ODS."),
                    parte = table.Column<int>(type: "integer", nullable: false, comment: "Posição do arquivo entre os do mesmo anexo e formato, a partir de 1."),
                    total_de_partes = table.Column<int>(type: "integer", nullable: false, comment: "Quantidade de arquivos do anexo nesse formato."),
                    documento_a_publicar_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Registro do arquivo no armazenamento."),
                    inscricao_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false, comment: "Inscrições que aparecem no arquivo; lista vazia quando nenhuma aparece.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_arquivos_do_resultado", x => x.id);
                    table.CheckConstraint("ck_arquivos_do_resultado_anexo", "anexo IN ('CLASSIFICACAO', 'LISTA_DE_ESPERA', 'RESULTADO_DA_HABILITACAO')");
                    table.CheckConstraint("ck_arquivos_do_resultado_formato", "formato IN ('ODS', 'PDF')");
                    table.CheckConstraint("ck_arquivos_do_resultado_parte", "parte BETWEEN 1 AND total_de_partes");
                    table.ForeignKey(
                        name: "fk_arquivos_do_resultado_documento",
                        column: x => x.documento_do_resultado_id,
                        principalSchema: "selecao",
                        principalTable: "documentos_do_resultado",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_arquivos_do_resultado_documento_a_publicar",
                        column: x => x.documento_a_publicar_id,
                        principalSchema: "selecao",
                        principalTable: "documentos_a_publicar",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Arquivos de cada documento do resultado. Só recebe linhas.");

            migrationBuilder.CreateTable(
                name: "assinantes_do_resultado",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do registro."),
                    documento_do_resultado_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Documento do resultado a que a lista pertence."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Posição na lista de assinantes da fase, a partir de 1."),
                    codigo_da_conta = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Conta de quem assina; vazia quando a pessoa ficou de fora."),
                    nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, comment: "Nome de quem assina, no momento do pedido; vazio quando a pessoa ficou de fora."),
                    causa = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, comment: "Por que a pessoa ficou de fora do documento; vazia quando ela assina. Códigos: REPETIDO, NAO_CADASTRADO, INATIVO, SEM_ACEITE_VIGENTE, SEM_AUTORIDADE.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_assinantes_do_resultado", x => x.id);
                    table.CheckConstraint("ck_assinantes_do_resultado_causa", "causa IN ('REPETIDO', 'NAO_CADASTRADO', 'INATIVO', 'SEM_ACEITE_VIGENTE', 'SEM_AUTORIDADE')");
                    table.CheckConstraint("ck_assinantes_do_resultado_pessoa_ou_causa", "(codigo_da_conta IS NOT NULL) = (causa IS NULL) AND (nome IS NOT NULL) = (causa IS NULL)");
                    table.CheckConstraint("ck_assinantes_do_resultado_posicao", "posicao >= 1");
                    table.ForeignKey(
                        name: "fk_assinantes_do_resultado_documento",
                        column: x => x.documento_do_resultado_id,
                        principalSchema: "selecao",
                        principalTable: "documentos_do_resultado",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Lista de assinantes da fase como valeu no pedido de cada documento do resultado: quem assina ou por que ficou de fora. Só recebe linhas.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_finalidade",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "finalidade IN ('DOCUMENTO_DO_EDITAL', 'ANEXO_DO_EDITAL', 'DOCUMENTO_DE_ATO', 'ANEXO_DO_RESULTADO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_formato",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "formato IN ('DOCX', 'ODT', 'PDF', 'ODS')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_planilha_gerada",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "formato <> 'ODS' OR finalidade = 'ANEXO_DO_RESULTADO'");

            migrationBuilder.CreateIndex(
                name: "ux_arquivos_do_resultado_documento_a_publicar",
                schema: "selecao",
                table: "arquivos_do_resultado",
                column: "documento_a_publicar_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_arquivos_do_resultado_documento_anexo_formato_parte",
                schema: "selecao",
                table: "arquivos_do_resultado",
                columns: new[] { "documento_do_resultado_id", "anexo", "formato", "parte" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_assinantes_do_resultado_documento_posicao",
                schema: "selecao",
                table: "assinantes_do_resultado",
                columns: new[] { "documento_do_resultado_id", "posicao" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_documentos_do_resultado_calculo",
                schema: "selecao",
                table: "documentos_do_resultado",
                columns: new[] { "calculo_id", "processo_seletivo_id", "item_do_edital", "ciclo_do_item" });

            migrationBuilder.CreateIndex(
                name: "ix_documentos_do_resultado_item",
                schema: "selecao",
                table: "documentos_do_resultado",
                columns: new[] { "processo_seletivo_id", "item_do_edital", "ciclo_do_item" });

            migrationBuilder.CreateIndex(
                name: "ix_documentos_do_resultado_versao",
                schema: "selecao",
                table: "documentos_do_resultado",
                columns: new[] { "versao_configuracao_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_documentos_do_resultado_calculo_vigente",
                schema: "selecao",
                table: "documentos_do_resultado",
                columns: new[] { "processo_seletivo_id", "item_do_edital", "ciclo_do_item" },
                unique: true,
                filter: "calculo_id IS NOT NULL AND situacao IN ('EM_GERACAO', 'PRONTO')");

            migrationBuilder.CreateIndex(
                name: "ux_documentos_do_resultado_chamada_vigente",
                schema: "selecao",
                table: "documentos_do_resultado",
                columns: new[] { "chamada_id", "item_do_edital", "ciclo_do_item" },
                unique: true,
                filter: "chamada_id IS NOT NULL AND situacao IN ('EM_GERACAO', 'PRONTO')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "arquivos_do_resultado",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "assinantes_do_resultado",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "documentos_do_resultado",
                schema: "selecao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_finalidade",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_formato",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_planilha_gerada",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.AlterColumn<string>(
                name: "formato",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(4)",
                maxLength: 4,
                nullable: false,
                comment: "Formato do documento. Códigos: DOCX, ODT, PDF.",
                oldClrType: typeof(string),
                oldType: "character varying(4)",
                oldMaxLength: 4,
                oldComment: "Formato do documento. Códigos: DOCX, ODT, PDF, ODS.");

            migrationBuilder.AlterColumn<string>(
                name: "finalidade",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(19)",
                maxLength: 19,
                nullable: false,
                comment: "Finalidade do documento. Códigos: DOCUMENTO_DO_EDITAL, ANEXO_DO_EDITAL, DOCUMENTO_DE_ATO.",
                oldClrType: typeof(string),
                oldType: "character varying(19)",
                oldMaxLength: 19,
                oldComment: "Finalidade do documento. Códigos: DOCUMENTO_DO_EDITAL, ANEXO_DO_EDITAL, DOCUMENTO_DE_ATO, ANEXO_DO_RESULTADO.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_finalidade",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "finalidade IN ('DOCUMENTO_DO_EDITAL', 'ANEXO_DO_EDITAL', 'DOCUMENTO_DE_ATO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_formato",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "formato IN ('DOCX', 'ODT', 'PDF')");
        }
    }
}
