using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaOsApontamentosDeErroNoCalculo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erros_apontados_no_calculo",
                schema: "selecao");
        }
    }
}
