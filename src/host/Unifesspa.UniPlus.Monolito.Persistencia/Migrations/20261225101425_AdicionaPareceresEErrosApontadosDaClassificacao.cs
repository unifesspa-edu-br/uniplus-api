using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaPareceresEErrosApontadosDaClassificacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "uq_calculos_da_classificacao_id_processo_item_ciclo",
                schema: "selecao",
                table: "calculos_da_classificacao",
                columns: new[] { "id", "processo_seletivo_id", "item_do_edital", "ciclo_do_item" });

            migrationBuilder.CreateTable(
                name: "erros_apontados_no_calculo",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do apontamento."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo do apontamento."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca que apontou o erro."),
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Cálculo da classificação em que o erro foi apontado."),
                    item_do_edital = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false, comment: "Chave do item do edital que publicará o resultado, a mesma do cálculo."),
                    ciclo_do_item = table.Column<int>(type: "integer", nullable: false, comment: "Ciclo de divulgação do item do edital, a partir de 1."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Inscrição apontada; vazia, como o curso, quando o erro é do cálculo inteiro."),
                    oferta_curso_origem_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Oferta de curso da inscrição apontada; vazia quando o erro é do cálculo inteiro."),
                    texto_do_erro_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Texto do erro apontado, guardado cifrado."),
                    apontado_por_conta = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta do integrante da banca que apontou o erro."),
                    apontado_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem apontou, no momento do apontamento."),
                    apontado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do apontamento.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_erros_apontados_no_calculo", x => x.id);
                    table.CheckConstraint("ck_erros_apontados_no_calculo_alvo", "num_nulls(inscricao_id, oferta_curso_origem_id) IN (0, 2)");
                    table.CheckConstraint("ck_erros_apontados_no_calculo_ciclo", "ciclo_do_item >= 1");
                    table.CheckConstraint("ck_erros_apontados_no_calculo_cifra", "octet_length(texto_do_erro_cifrado) > 0 AND octet_length(texto_do_erro_cifrado) <= 2800");
                    table.ForeignKey(
                        name: "fk_erros_apontados_no_calculo_banca",
                        columns: x => new { x.banca_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_erros_apontados_no_calculo_calculo",
                        columns: x => new { x.calculo_id, x.processo_seletivo_id, x.item_do_edital, x.ciclo_do_item },
                        principalSchema: "selecao",
                        principalTable: "calculos_da_classificacao",
                        principalColumns: new[] { "id", "processo_seletivo_id", "item_do_edital", "ciclo_do_item" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_erros_apontados_no_calculo_participacao",
                        columns: x => new { x.calculo_id, x.inscricao_id, x.oferta_curso_origem_id },
                        principalSchema: "selecao",
                        principalTable: "participacoes_na_classificacao",
                        principalColumns: new[] { "calculo_id", "inscricao_id", "oferta_curso_origem_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_erros_apontados_no_calculo_processo",
                        column: x => x.processo_seletivo_id,
                        principalSchema: "selecao",
                        principalTable: "processos_seletivos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Erros que a banca aponta por escrito nos cálculos da classificação. Só recebe linhas.");

            migrationBuilder.CreateTable(
                name: "pareceres_da_classificacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do parecer."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo do parecer."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão publicada da configuração que o cálculo leu, a que os itens do edital se referem."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca que deu o parecer."),
                    calculo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Cálculo da classificação sobre o qual o parecer foi dado."),
                    item_do_edital = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false, comment: "Chave do item do edital que publicará o resultado, a mesma do cálculo."),
                    ciclo_do_item = table.Column<int>(type: "integer", nullable: false, comment: "Ciclo de divulgação do item do edital, a partir de 1."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição avaliada."),
                    sentido = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, comment: "Sentido do parecer, que vem do cálculo: desfavorável só para quem foi eliminado em todas as ofertas de curso em que participa. Códigos: FAVORAVEL, DESFAVORAVEL."),
                    motivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Motivo do cadastro escolhido no parecer."),
                    texto_complementar_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Texto complementar do parecer desfavorável, guardado cifrado."),
                    decidido_por_conta = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta do integrante da banca que assinou o parecer."),
                    decidido_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem assinou, no momento do parecer."),
                    decidido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do parecer."),
                    substitui_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Parecer anterior da mesma inscrição, no mesmo item e ciclo; nulo no primeiro.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pareceres_da_classificacao", x => x.id);
                    table.UniqueConstraint("uq_pareceres_da_classificacao_ocorrencia", x => new { x.id, x.inscricao_id, x.item_do_edital, x.ciclo_do_item });
                    table.CheckConstraint("ck_pareceres_da_classificacao_ciclo", "ciclo_do_item >= 1");
                    table.CheckConstraint("ck_pareceres_da_classificacao_cifra", "octet_length(texto_complementar_cifrado) > 0 AND octet_length(texto_complementar_cifrado) <= 2800");
                    table.CheckConstraint("ck_pareceres_da_classificacao_sentido", "sentido IN ('FAVORAVEL', 'DESFAVORAVEL')");
                    table.CheckConstraint("ck_pareceres_da_classificacao_substitui", "substitui_id <> id");
                    table.CheckConstraint("ck_pareceres_da_classificacao_texto", "sentido = 'DESFAVORAVEL' OR texto_complementar_cifrado IS NULL");
                    table.ForeignKey(
                        name: "fk_pareceres_da_classificacao_anterior",
                        columns: x => new { x.substitui_id, x.inscricao_id, x.item_do_edital, x.ciclo_do_item },
                        principalSchema: "selecao",
                        principalTable: "pareceres_da_classificacao",
                        principalColumns: new[] { "id", "inscricao_id", "item_do_edital", "ciclo_do_item" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pareceres_da_classificacao_banca",
                        columns: x => new { x.banca_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pareceres_da_classificacao_calculo",
                        columns: x => new { x.calculo_id, x.processo_seletivo_id, x.item_do_edital, x.ciclo_do_item },
                        principalSchema: "selecao",
                        principalTable: "calculos_da_classificacao",
                        principalColumns: new[] { "id", "processo_seletivo_id", "item_do_edital", "ciclo_do_item" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pareceres_da_classificacao_inscricao",
                        columns: x => new { x.calculo_id, x.inscricao_id },
                        principalSchema: "selecao",
                        principalTable: "inscricoes_no_calculo",
                        principalColumns: new[] { "calculo_id", "inscricao_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pareceres_da_classificacao_motivo",
                        column: x => x.motivo_id,
                        principalSchema: "selecao",
                        principalTable: "motivos_de_decisao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pareceres_da_classificacao_processo",
                        column: x => x.processo_seletivo_id,
                        principalSchema: "selecao",
                        principalTable: "processos_seletivos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pareceres_da_classificacao_versao",
                        columns: x => new { x.versao_configuracao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Pareceres da banca sobre o resultado de cada inscrição num cálculo da classificação. Só recebe linhas: um parecer novo substitui o anterior.");

            migrationBuilder.CreateTable(
                name: "itens_descumpridos_do_parecer",
                schema: "selecao",
                columns: table => new
                {
                    parecer_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Parecer que aponta o item."),
                    ordem = table.Column<int>(type: "integer", nullable: false, comment: "Posição do item no parecer, a partir de 1."),
                    item = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, comment: "Item do edital como a banca o informou, sem espaços nas pontas.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_itens_descumpridos_do_parecer", x => new { x.parecer_id, x.ordem });
                    table.CheckConstraint("ck_itens_descumpridos_do_parecer_item", "item <> '' AND item = btrim(item)");
                    table.CheckConstraint("ck_itens_descumpridos_do_parecer_ordem", "ordem >= 1");
                    table.ForeignKey(
                        name: "fk_itens_descumpridos_do_parecer_parecer",
                        column: x => x.parecer_id,
                        principalSchema: "selecao",
                        principalTable: "pareceres_da_classificacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Itens do edital que um parecer desfavorável sobre a classificação aponta como descumpridos. Só recebe linhas.");

            migrationBuilder.CreateIndex(
                name: "ix_erros_apontados_no_calculo_banca",
                schema: "selecao",
                table: "erros_apontados_no_calculo",
                columns: new[] { "banca_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_erros_apontados_no_calculo_calculo",
                schema: "selecao",
                table: "erros_apontados_no_calculo",
                columns: new[] { "calculo_id", "processo_seletivo_id", "item_do_edital", "ciclo_do_item" });

            migrationBuilder.CreateIndex(
                name: "ix_erros_apontados_no_calculo_participacao",
                schema: "selecao",
                table: "erros_apontados_no_calculo",
                columns: new[] { "calculo_id", "inscricao_id", "oferta_curso_origem_id" });

            migrationBuilder.CreateIndex(
                name: "ix_erros_apontados_no_calculo_processo",
                schema: "selecao",
                table: "erros_apontados_no_calculo",
                column: "processo_seletivo_id");

            migrationBuilder.CreateIndex(
                name: "ux_itens_descumpridos_do_parecer_item",
                schema: "selecao",
                table: "itens_descumpridos_do_parecer",
                columns: new[] { "parecer_id", "item" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_pareceres_da_classificacao_anterior",
                schema: "selecao",
                table: "pareceres_da_classificacao",
                columns: new[] { "substitui_id", "inscricao_id", "item_do_edital", "ciclo_do_item" });

            migrationBuilder.CreateIndex(
                name: "ix_pareceres_da_classificacao_banca",
                schema: "selecao",
                table: "pareceres_da_classificacao",
                columns: new[] { "banca_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_pareceres_da_classificacao_calculo_inscricao",
                schema: "selecao",
                table: "pareceres_da_classificacao",
                columns: new[] { "calculo_id", "inscricao_id" });

            migrationBuilder.CreateIndex(
                name: "ix_pareceres_da_classificacao_calculo_item",
                schema: "selecao",
                table: "pareceres_da_classificacao",
                columns: new[] { "calculo_id", "processo_seletivo_id", "item_do_edital", "ciclo_do_item" });

            migrationBuilder.CreateIndex(
                name: "ix_pareceres_da_classificacao_motivo",
                schema: "selecao",
                table: "pareceres_da_classificacao",
                column: "motivo_id");

            migrationBuilder.CreateIndex(
                name: "ix_pareceres_da_classificacao_processo_item_ciclo",
                schema: "selecao",
                table: "pareceres_da_classificacao",
                columns: new[] { "processo_seletivo_id", "item_do_edital", "ciclo_do_item" });

            migrationBuilder.CreateIndex(
                name: "ix_pareceres_da_classificacao_versao",
                schema: "selecao",
                table: "pareceres_da_classificacao",
                columns: new[] { "versao_configuracao_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_pareceres_da_classificacao_primeiro",
                schema: "selecao",
                table: "pareceres_da_classificacao",
                columns: new[] { "inscricao_id", "item_do_edital", "ciclo_do_item" },
                unique: true,
                filter: "substitui_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_pareceres_da_classificacao_substitui",
                schema: "selecao",
                table: "pareceres_da_classificacao",
                column: "substitui_id",
                unique: true,
                filter: "substitui_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erros_apontados_no_calculo",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "itens_descumpridos_do_parecer",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "pareceres_da_classificacao",
                schema: "selecao");

            migrationBuilder.DropUniqueConstraint(
                name: "uq_calculos_da_classificacao_id_processo_item_ciclo",
                schema: "selecao",
                table: "calculos_da_classificacao");
        }
    }
}
