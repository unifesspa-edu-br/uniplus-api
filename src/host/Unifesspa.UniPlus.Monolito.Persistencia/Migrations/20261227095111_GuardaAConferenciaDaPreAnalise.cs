using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class GuardaAConferenciaDaPreAnalise : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");

            migrationBuilder.AddColumn<string>(
                name: "situacao_da_pre_analise",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                type: "character varying(9)",
                maxLength: 9,
                nullable: true,
                comment: "Situação da pré-análise, vazia sem conclusão de quem está com o cadastro, depois da devolução e nas bancas que não a fazem. Códigos: CONCLUIDA, REABERTA.");

            migrationBuilder.CreateTable(
                name: "conclusoes_da_pre_analise",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da conclusão."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Avaliação concluída."),
                    atribuicao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Atribuição pela qual quem concluiu tinha o cadastro."),
                    designacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação de quem concluiu."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Ordem da conclusão entre as da mesma avaliação, começando em 1."),
                    registrada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem concluiu."),
                    registrada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem concluiu."),
                    concluida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante da conclusão, em que os pedidos chegaram à pessoa."),
                    marcacoes_cifradas = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Chave e resposta de cada item da lista de conferência da banca, guardadas cifradas."),
                    parecer_preliminar_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Motivo e texto do parecer preliminar, que não decide, guardados cifrados; vazio quando não houve."),
                    comprovantes_conferidos = table.Column<List<Guid>>(type: "uuid[]", nullable: false, comment: "Comprovantes dos envios que estavam à vista de quem concluiu.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conclusoes_da_pre_analise", x => x.id);
                    table.UniqueConstraint("ak_conclusoes_da_pre_analise_id_avaliacao_id", x => new { x.id, x.avaliacao_id });
                    table.CheckConstraint("ck_conclusoes_da_pre_analise_comprovantes", "cardinality(comprovantes_conferidos) >= 1 AND array_position(comprovantes_conferidos, NULL) IS NULL");
                    table.CheckConstraint("ck_conclusoes_da_pre_analise_marcacoes_cifra", "octet_length(marcacoes_cifradas) > 0 AND octet_length(marcacoes_cifradas) <= 65536");
                    table.CheckConstraint("ck_conclusoes_da_pre_analise_numero", "numero >= 1");
                    table.CheckConstraint("ck_conclusoes_da_pre_analise_parecer_cifra", "octet_length(parecer_preliminar_cifrado) > 0");
                    table.ForeignKey(
                        name: "fk_conclusoes_da_pre_analise_atribuicao",
                        columns: x => new { x.atribuicao_id, x.avaliacao_id, x.designacao_id },
                        principalSchema: "selecao",
                        principalTable: "atribuicoes_da_avaliacao",
                        principalColumns: new[] { "id", "avaliacao_id", "designacao_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Conclusões da pré-análise de cada cadastro. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "rascunhos_da_conferencia",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do rascunho."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Avaliação a que o rascunho pertence."),
                    atribuicao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Atribuição pela qual quem marcou tinha o cadastro."),
                    conteudo_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Chave, resposta, instante e envio de cada item marcado, guardados cifrados."),
                    gravado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante da última gravação."),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false, comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rascunhos_da_conferencia", x => x.id);
                    table.CheckConstraint("ck_rascunhos_da_conferencia_cifra", "octet_length(conteudo_cifrado) > 0 AND octet_length(conteudo_cifrado) <= 655360");
                    table.ForeignKey(
                        name: "fk_rascunhos_da_conferencia_atribuicao",
                        columns: x => new { x.atribuicao_id, x.avaliacao_id },
                        principalSchema: "selecao",
                        principalTable: "atribuicoes_da_avaliacao",
                        principalColumns: new[] { "id", "avaliacao_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Marcações salvas por quem está com um cadastro antes do registro final, que as apaga.");

            migrationBuilder.CreateTable(
                name: "documentos_da_pre_analise",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do registro."),
                    conclusao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Conclusão a que o registro pertence."),
                    exigencia_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Exigência do documento, da versão da configuração que o encaminhamento segue, sem chave estrangeira."),
                    ocorrencia_id = table.Column<string>(type: "text", nullable: true, comment: "Referência da pessoa da família no formulário, vazia quando a exigência é da própria pessoa candidata."),
                    comprovante_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Comprovante do envio de onde o documento veio."),
                    conteudo_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Quantidade e SHA-256 do conjunto de arquivos lidos, guardados cifrados.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_documentos_da_pre_analise", x => x.id);
                    table.CheckConstraint("ck_documentos_da_pre_analise_cifra", "octet_length(conteudo_cifrado) > 0");
                    table.ForeignKey(
                        name: "fk_documentos_da_pre_analise_comprovante",
                        column: x => x.comprovante_id,
                        principalSchema: "selecao",
                        principalTable: "comprovantes_inscricao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_documentos_da_pre_analise_conclusao",
                        column: x => x.conclusao_id,
                        principalSchema: "selecao",
                        principalTable: "conclusoes_da_pre_analise",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Documentos que quem concluiu cada pré-análise podia abrir. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "pedidos_de_reenvio",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do pedido."),
                    conclusao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Conclusão que entregou o pedido."),
                    formulario_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Formulário a reenviar."),
                    comprovante_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Último envio do formulário conferido, vazio se a pessoa nunca o enviou.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pedidos_de_reenvio", x => x.id);
                    table.ForeignKey(
                        name: "fk_pedidos_de_reenvio_comprovante",
                        column: x => x.comprovante_id,
                        principalSchema: "selecao",
                        principalTable: "comprovantes_inscricao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pedidos_de_reenvio_conclusao",
                        column: x => x.conclusao_id,
                        principalSchema: "selecao",
                        principalTable: "conclusoes_da_pre_analise",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Pedidos de reenvio entregues à pessoa na conclusão, um por formulário. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "reaberturas_da_pre_analise",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da reabertura."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Avaliação reaberta."),
                    conclusao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Conclusão da mesma avaliação que se reabriu."),
                    registrada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem reabriu."),
                    registrada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem reabriu."),
                    reaberta_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que a pré-análise foi reaberta."),
                    justificativa_cifrada = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Justificativa de quem devolveu, guardada cifrada, vazia quando quem concluiu reabriu.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reaberturas_da_pre_analise", x => x.id);
                    table.CheckConstraint("ck_reaberturas_da_pre_analise_cifra", "octet_length(justificativa_cifrada) > 0 AND octet_length(justificativa_cifrada) <= 2800");
                    table.ForeignKey(
                        name: "fk_reaberturas_da_pre_analise_conclusao",
                        columns: x => new { x.conclusao_id, x.avaliacao_id },
                        principalSchema: "selecao",
                        principalTable: "conclusoes_da_pre_analise",
                        principalColumns: new[] { "id", "avaliacao_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Pré-análises concluídas que voltaram a ser conferidas, por quem concluiu ou por devolução. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "itens_do_pedido_de_reenvio",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do item pedido."),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Pedido a que o item pertence."),
                    exigencia_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Exigência do documento pedido, da versão que o encaminhamento segue; vazio quando o item é um dado."),
                    dado_codigo = table.Column<string>(type: "text", nullable: true, comment: "Código do dado declarado pedido; vazio quando o item é um documento."),
                    ocorrencia_id = table.Column<string>(type: "text", nullable: true, comment: "Referência da pessoa da família no formulário, vazia quando o item é da própria pessoa candidata."),
                    conteudo_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Motivo e explicação do pedido, guardados cifrados."),
                    resumo_do_conferido = table.Column<byte[]>(type: "bytea", nullable: false, comment: "HMAC do id do item e do que a banca conferiu nele (arquivos ou resposta), para comparar com o reenvio.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_itens_do_pedido_de_reenvio", x => x.id);
                    table.CheckConstraint("ck_itens_do_pedido_de_reenvio_cifra", "octet_length(conteudo_cifrado) > 0");
                    table.CheckConstraint("ck_itens_do_pedido_de_reenvio_item", "num_nonnulls(exigencia_id, dado_codigo) = 1");
                    table.ForeignKey(
                        name: "fk_itens_do_pedido_de_reenvio_pedido",
                        column: x => x.pedido_id,
                        principalSchema: "selecao",
                        principalTable: "pedidos_de_reenvio",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Documentos e dados que cada pedido manda reenviar. Só recebe inclusão.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_avaliacoes_da_convocacao_pre_analise",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                sql: "situacao_da_pre_analise IN ('CONCLUIDA', 'REABERTA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_avaliacoes_da_convocacao_pre_analise_quem_avalia",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                sql: "situacao_da_pre_analise IS NULL OR (parecer_vigente_id IS NULL AND atribuicao_vigente_id IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_conclusoes_da_pre_analise_atribuicao",
                schema: "selecao",
                table: "conclusoes_da_pre_analise",
                columns: new[] { "atribuicao_id", "avaliacao_id", "designacao_id" });

            migrationBuilder.CreateIndex(
                name: "ux_conclusoes_da_pre_analise_numero",
                schema: "selecao",
                table: "conclusoes_da_pre_analise",
                columns: new[] { "avaliacao_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_documentos_da_pre_analise_comprovante",
                schema: "selecao",
                table: "documentos_da_pre_analise",
                column: "comprovante_id");

            migrationBuilder.CreateIndex(
                name: "ux_documentos_da_pre_analise_exigencia_ocorrencia",
                schema: "selecao",
                table: "documentos_da_pre_analise",
                columns: new[] { "conclusao_id", "exigencia_id", "ocorrencia_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ux_itens_do_pedido_de_reenvio_item",
                schema: "selecao",
                table: "itens_do_pedido_de_reenvio",
                columns: new[] { "pedido_id", "exigencia_id", "dado_codigo", "ocorrencia_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_pedidos_de_reenvio_comprovante",
                schema: "selecao",
                table: "pedidos_de_reenvio",
                column: "comprovante_id");

            migrationBuilder.CreateIndex(
                name: "ux_pedidos_de_reenvio_conclusao_formulario",
                schema: "selecao",
                table: "pedidos_de_reenvio",
                columns: new[] { "conclusao_id", "formulario_codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_rascunhos_da_conferencia_avaliacao",
                schema: "selecao",
                table: "rascunhos_da_conferencia",
                column: "avaliacao_id");

            migrationBuilder.CreateIndex(
                name: "ux_rascunhos_da_conferencia_atribuicao",
                schema: "selecao",
                table: "rascunhos_da_conferencia",
                columns: new[] { "atribuicao_id", "avaliacao_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_reaberturas_da_pre_analise_conclusao",
                schema: "selecao",
                table: "reaberturas_da_pre_analise",
                columns: new[] { "conclusao_id", "avaliacao_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "documentos_da_pre_analise",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "itens_do_pedido_de_reenvio",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "rascunhos_da_conferencia",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "reaberturas_da_pre_analise",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "pedidos_de_reenvio",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "conclusoes_da_pre_analise",
                schema: "selecao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_avaliacoes_da_convocacao_pre_analise",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_avaliacoes_da_convocacao_pre_analise_quem_avalia",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.DropColumn(
                name: "situacao_da_pre_analise",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");
        }
    }
}
