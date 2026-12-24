using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaAvaliacaoDasConvocacoesPelaBanca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "encaminhamentos_da_convocacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do encaminhamento."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da chamada."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão da configuração que a chamada segue e que definiu a banca."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca que recebeu a convocação."),
                    primeira_banca_da_analise_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Primeira banca declarada no edital para esta análise. Identifica a análise: cada convocação vai a uma só banca dela."),
                    encaminhada_por = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Conta de quem indicou a banca. Vazia quando o sistema a escolheu."),
                    chamada_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Chamada do Ingresso, sem chave estrangeira."),
                    numero_da_chamada = table.Column<int>(type: "integer", nullable: false, comment: "Número da chamada, copiado do Ingresso no encaminhamento."),
                    convocacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Convocação do Ingresso, sem chave estrangeira."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição convocada."),
                    modalidade_de_origem_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Código da modalidade em que a pessoa foi convocada."),
                    encaminhada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que a convocação foi à banca.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_encaminhamentos_da_convocacao", x => x.id);
                    table.CheckConstraint("ck_encaminhamentos_da_convocacao_modalidade", "modalidade_de_origem_codigo ~ '^[A-Z][A-Z0-9]*(_[A-Z0-9]+)*$'");
                    table.CheckConstraint("ck_encaminhamentos_da_convocacao_numero_da_chamada", "numero_da_chamada >= 1");
                    table.ForeignKey(
                        name: "fk_encaminhamentos_da_convocacao_banca",
                        columns: x => new { x.banca_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_encaminhamentos_da_convocacao_inscricao",
                        column: x => x.inscricao_id,
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_encaminhamentos_da_convocacao_primeira_banca",
                        columns: x => new { x.primeira_banca_da_analise_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_encaminhamentos_da_convocacao_versao",
                        columns: x => new { x.versao_configuracao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Banca a que cada convocação foi, e quando.");

            migrationBuilder.CreateTable(
                name: "atribuicoes_da_avaliacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da atribuição."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Avaliação atribuída."),
                    designacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação de quem recebeu o cadastro."),
                    atribuicao_anterior_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Atribuição da mesma avaliação que esta sucede, vazia na primeira."),
                    atribuida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem atribuiu ou assumiu."),
                    atribuida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem atribuiu ou assumiu."),
                    atribuida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que o cadastro foi atribuído ou assumido."),
                    justificativa_cifrada = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Justificativa de quem atribuiu, guardada cifrada, vazia quando a própria pessoa assumiu o cadastro.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_atribuicoes_da_avaliacao", x => x.id);
                    table.UniqueConstraint("uq_atribuicoes_da_avaliacao_avaliacao", x => new { x.id, x.avaliacao_id });
                    table.UniqueConstraint("uq_atribuicoes_da_avaliacao_avaliacao_designacao", x => new { x.id, x.avaliacao_id, x.designacao_id });
                    table.CheckConstraint("ck_atribuicoes_da_avaliacao_anterior", "atribuicao_anterior_id <> id");
                    table.CheckConstraint("ck_atribuicoes_da_avaliacao_cifra", "octet_length(justificativa_cifrada) > 0 AND octet_length(justificativa_cifrada) <= 2800");
                    table.CheckConstraint("ck_atribuicoes_da_avaliacao_justificativa", "atribuicao_anterior_id IS NULL OR justificativa_cifrada IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_atribuicoes_da_avaliacao_anterior",
                        columns: x => new { x.atribuicao_anterior_id, x.avaliacao_id },
                        principalSchema: "selecao",
                        principalTable: "atribuicoes_da_avaliacao",
                        principalColumns: new[] { "id", "avaliacao_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_atribuicoes_da_avaliacao_designacao",
                        column: x => x.designacao_id,
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Pessoas designadas que receberam cada avaliação, na ordem em que a receberam. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "pareceres_da_banca",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do parecer."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Avaliação a que o parecer pertence."),
                    atribuicao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Atribuição pela qual quem assina tinha o cadastro."),
                    designacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação de quem assina o parecer."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Ordem do parecer entre os da mesma avaliação, começando em 1."),
                    parecer_substituido_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Parecer da mesma avaliação que este substitui, vazio no primeiro."),
                    registrado_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem assina o parecer."),
                    registrado_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem assina o parecer."),
                    registrado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que o parecer foi registrado."),
                    conteudo_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Resultado, motivo favorável e texto do aceite, guardados cifrados."),
                    marcacoes_cifradas = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Chave e resposta de cada item da lista de conferência da banca, guardadas cifradas."),
                    comprovantes_conferidos = table.Column<List<Guid>>(type: "uuid[]", nullable: false, comment: "Comprovantes de todos os envios que quem assina leu, inclusive os que não têm documento a decidir.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pareceres_da_banca", x => x.id);
                    table.UniqueConstraint("uq_pareceres_da_banca_avaliacao", x => new { x.id, x.avaliacao_id });
                    table.UniqueConstraint("uq_pareceres_da_banca_avaliacao_designacao", x => new { x.id, x.avaliacao_id, x.designacao_id });
                    table.CheckConstraint("ck_pareceres_da_banca_cifra", "octet_length(conteudo_cifrado) > 0 AND octet_length(conteudo_cifrado) <= 16384");
                    table.CheckConstraint("ck_pareceres_da_banca_comprovantes", "cardinality(comprovantes_conferidos) >= 1 AND array_position(comprovantes_conferidos, NULL) IS NULL");
                    table.CheckConstraint("ck_pareceres_da_banca_marcacoes_cifra", "octet_length(marcacoes_cifradas) > 0 AND octet_length(marcacoes_cifradas) <= 65536");
                    table.CheckConstraint("ck_pareceres_da_banca_numero", "numero >= 1");
                    table.CheckConstraint("ck_pareceres_da_banca_primeiro", "(numero = 1) = (parecer_substituido_id IS NULL)");
                    table.CheckConstraint("ck_pareceres_da_banca_substituido", "parecer_substituido_id <> id");
                    table.ForeignKey(
                        name: "fk_pareceres_da_banca_atribuicao",
                        columns: x => new { x.atribuicao_id, x.avaliacao_id, x.designacao_id },
                        principalSchema: "selecao",
                        principalTable: "atribuicoes_da_avaliacao",
                        principalColumns: new[] { "id", "avaliacao_id", "designacao_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pareceres_da_banca_substituido",
                        columns: x => new { x.parecer_substituido_id, x.avaliacao_id },
                        principalSchema: "selecao",
                        principalTable: "pareceres_da_banca",
                        principalColumns: new[] { "id", "avaliacao_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Pareceres de quem avalia sobre os documentos de cada cadastro, inclusive os substituídos. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "avaliacoes_da_convocacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da avaliação."),
                    encaminhamento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Encaminhamento avaliado."),
                    designacao_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Designação de quem avalia agora, vazia enquanto ninguém recebeu o cadastro."),
                    atribuicao_vigente_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Atribuição que deu o cadastro a quem avalia agora, da mesma avaliação e da mesma designação."),
                    parecer_vigente_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Parecer que vale, assinado por quem avalia agora, vazio enquanto o cadastro está em análise ou depois de devolvido."),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false, comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_avaliacoes_da_convocacao", x => x.id);
                    table.CheckConstraint("ck_avaliacoes_da_convocacao_parecer_vigente", "parecer_vigente_id IS NULL OR atribuicao_vigente_id IS NOT NULL");
                    table.CheckConstraint("ck_avaliacoes_da_convocacao_quem_avalia", "num_nonnulls(designacao_id, atribuicao_vigente_id) IN (0, 2)");
                    table.ForeignKey(
                        name: "fk_avaliacoes_da_convocacao_atribuicao_vigente",
                        columns: x => new { x.atribuicao_vigente_id, x.id, x.designacao_id },
                        principalSchema: "selecao",
                        principalTable: "atribuicoes_da_avaliacao",
                        principalColumns: new[] { "id", "avaliacao_id", "designacao_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_avaliacoes_da_convocacao_designacao",
                        column: x => x.designacao_id,
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_avaliacoes_da_convocacao_encaminhamento",
                        column: x => x.encaminhamento_id,
                        principalSchema: "selecao",
                        principalTable: "encaminhamentos_da_convocacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_avaliacoes_da_convocacao_parecer_vigente",
                        columns: x => new { x.parecer_vigente_id, x.id, x.designacao_id },
                        principalSchema: "selecao",
                        principalTable: "pareceres_da_banca",
                        principalColumns: new[] { "id", "avaliacao_id", "designacao_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Avaliação de cada convocação pela banca que a recebeu.");

            migrationBuilder.CreateTable(
                name: "devolucoes_da_avaliacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da devolução."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Avaliação devolvida."),
                    parecer_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Parecer da mesma avaliação que valia até a devolução."),
                    devolvida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem devolveu."),
                    devolvida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem devolveu."),
                    devolvida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que o cadastro foi devolvido."),
                    justificativa_cifrada = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Justificativa de quem devolveu, guardada cifrada.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_devolucoes_da_avaliacao", x => x.id);
                    table.CheckConstraint("ck_devolucoes_da_avaliacao_cifra", "octet_length(justificativa_cifrada) > 0 AND octet_length(justificativa_cifrada) <= 2800");
                    table.ForeignKey(
                        name: "fk_devolucoes_da_avaliacao_parecer",
                        columns: x => new { x.parecer_id, x.avaliacao_id },
                        principalSchema: "selecao",
                        principalTable: "pareceres_da_banca",
                        principalColumns: new[] { "id", "avaliacao_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Devoluções de cadastros concluídos para nova análise. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "itens_do_parecer",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da decisão sobre o documento."),
                    parecer_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Parecer a que a decisão pertence."),
                    comprovante_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Comprovante do envio que foi analisado."),
                    exigencia_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Exigência de documento decidida, da versão da configuração que o encaminhamento segue, sem chave estrangeira."),
                    ocorrencia_id = table.Column<string>(type: "text", nullable: true, comment: "Referência da pessoa da família no formulário, vazia quando a exigência é da própria pessoa candidata."),
                    conteudo_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Resultado, motivo, itens do edital, texto, datas de emissão e de vencimento do documento e quantidade e SHA-256 do conjunto de arquivos analisados, guardados cifrados.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_itens_do_parecer", x => x.id);
                    table.CheckConstraint("ck_itens_do_parecer_cifra", "octet_length(conteudo_cifrado) > 0 AND octet_length(conteudo_cifrado) <= 16384");
                    table.ForeignKey(
                        name: "fk_itens_do_parecer_comprovante",
                        column: x => x.comprovante_id,
                        principalSchema: "selecao",
                        principalTable: "comprovantes_inscricao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_itens_do_parecer_parecer",
                        column: x => x.parecer_id,
                        principalSchema: "selecao",
                        principalTable: "pareceres_da_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Decisão de cada parecer sobre cada documento do cadastro. Só recebe inclusão.");

            migrationBuilder.CreateIndex(
                name: "ix_atribuicoes_da_avaliacao_avaliacao",
                schema: "selecao",
                table: "atribuicoes_da_avaliacao",
                column: "avaliacao_id");

            migrationBuilder.CreateIndex(
                name: "ix_atribuicoes_da_avaliacao_designacao",
                schema: "selecao",
                table: "atribuicoes_da_avaliacao",
                column: "designacao_id");

            migrationBuilder.CreateIndex(
                name: "ux_atribuicoes_da_avaliacao_anterior",
                schema: "selecao",
                table: "atribuicoes_da_avaliacao",
                columns: new[] { "atribuicao_anterior_id", "avaliacao_id" },
                unique: true,
                filter: "atribuicao_anterior_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_atribuicoes_da_avaliacao_primeira",
                schema: "selecao",
                table: "atribuicoes_da_avaliacao",
                column: "avaliacao_id",
                unique: true,
                filter: "atribuicao_anterior_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_avaliacoes_da_convocacao_atribuicao_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                columns: new[] { "atribuicao_vigente_id", "id", "designacao_id" });

            migrationBuilder.CreateIndex(
                name: "ix_avaliacoes_da_convocacao_designacao",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                column: "designacao_id",
                filter: "designacao_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_avaliacoes_da_convocacao_parecer_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                columns: new[] { "parecer_vigente_id", "id", "designacao_id" },
                filter: "parecer_vigente_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_avaliacoes_da_convocacao_encaminhamento",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                column: "encaminhamento_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_devolucoes_da_avaliacao_avaliacao",
                schema: "selecao",
                table: "devolucoes_da_avaliacao",
                column: "avaliacao_id");

            migrationBuilder.CreateIndex(
                name: "ux_devolucoes_da_avaliacao_parecer",
                schema: "selecao",
                table: "devolucoes_da_avaliacao",
                columns: new[] { "parecer_id", "avaliacao_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_encaminhamentos_da_convocacao_banca_processo",
                schema: "selecao",
                table: "encaminhamentos_da_convocacao",
                columns: new[] { "banca_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_encaminhamentos_da_convocacao_inscricao",
                schema: "selecao",
                table: "encaminhamentos_da_convocacao",
                column: "inscricao_id");

            migrationBuilder.CreateIndex(
                name: "ix_encaminhamentos_da_convocacao_primeira_banca_processo",
                schema: "selecao",
                table: "encaminhamentos_da_convocacao",
                columns: new[] { "primeira_banca_da_analise_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_encaminhamentos_da_convocacao_versao_processo",
                schema: "selecao",
                table: "encaminhamentos_da_convocacao",
                columns: new[] { "versao_configuracao_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_encaminhamentos_da_convocacao_convocacao_analise",
                schema: "selecao",
                table: "encaminhamentos_da_convocacao",
                columns: new[] { "convocacao_id", "primeira_banca_da_analise_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_itens_do_parecer_comprovante",
                schema: "selecao",
                table: "itens_do_parecer",
                column: "comprovante_id");

            migrationBuilder.CreateIndex(
                name: "ux_itens_do_parecer_exigencia_ocorrencia",
                schema: "selecao",
                table: "itens_do_parecer",
                columns: new[] { "parecer_id", "exigencia_id", "ocorrencia_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_pareceres_da_banca_atribuicao",
                schema: "selecao",
                table: "pareceres_da_banca",
                columns: new[] { "atribuicao_id", "avaliacao_id", "designacao_id" });

            migrationBuilder.CreateIndex(
                name: "ux_pareceres_da_banca_avaliacao_numero",
                schema: "selecao",
                table: "pareceres_da_banca",
                columns: new[] { "avaliacao_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_pareceres_da_banca_substituido",
                schema: "selecao",
                table: "pareceres_da_banca",
                columns: new[] { "parecer_substituido_id", "avaliacao_id" },
                unique: true,
                filter: "parecer_substituido_id IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_atribuicoes_da_avaliacao_avaliacao",
                schema: "selecao",
                table: "atribuicoes_da_avaliacao",
                column: "avaliacao_id",
                principalSchema: "selecao",
                principalTable: "avaliacoes_da_convocacao",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_atribuicoes_da_avaliacao_avaliacao",
                schema: "selecao",
                table: "atribuicoes_da_avaliacao");

            migrationBuilder.DropTable(
                name: "devolucoes_da_avaliacao",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "itens_do_parecer",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "avaliacoes_da_convocacao",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "encaminhamentos_da_convocacao",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "pareceres_da_banca",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "atribuicoes_da_avaliacao",
                schema: "selecao");
        }
    }
}
