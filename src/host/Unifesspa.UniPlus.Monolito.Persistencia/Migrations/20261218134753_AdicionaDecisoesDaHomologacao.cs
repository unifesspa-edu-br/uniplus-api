using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaDecisoesDaHomologacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "decisoes_da_homologacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da decisão."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da decisão."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão da configuração em que a decisão foi tomada."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca que tomou a decisão."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição avaliada."),
                    item_do_edital = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false, comment: "Chave do item do edital."),
                    ciclo_do_item = table.Column<int>(type: "integer", nullable: false, comment: "Ciclo do item do edital."),
                    resultado = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, comment: "Resultado da decisão. Códigos: DEFERIDA, INDEFERIDA."),
                    motivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Motivo do cadastro escolhido na decisão."),
                    texto_complementar_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Texto complementar guardado de forma protegida."),
                    decidido_por_conta = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem decidiu."),
                    decidido_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem decidiu no momento da decisão."),
                    decidido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante da decisão."),
                    substitui_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Decisão anterior substituída.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_decisoes_da_homologacao", x => x.id);
                    table.UniqueConstraint("uq_decisoes_da_homologacao_ocorrencia", x => new { x.id, x.inscricao_id, x.item_do_edital, x.ciclo_do_item });
                    table.CheckConstraint("ck_decisoes_da_homologacao_ciclo", "ciclo_do_item >= 1");
                    table.CheckConstraint("ck_decisoes_da_homologacao_cifra", "octet_length(texto_complementar_cifrado) > 0 AND octet_length(texto_complementar_cifrado) <= 2800");
                    table.CheckConstraint("ck_decisoes_da_homologacao_resultado", "resultado IN ('DEFERIDA', 'INDEFERIDA')");
                    table.CheckConstraint("ck_decisoes_da_homologacao_substitui", "substitui_id <> id");
                    table.CheckConstraint("ck_decisoes_da_homologacao_texto", "resultado <> 'DEFERIDA' OR texto_complementar_cifrado IS NULL");
                    table.ForeignKey(
                        name: "fk_decisoes_da_homologacao_anterior",
                        columns: x => new { x.substitui_id, x.inscricao_id, x.item_do_edital, x.ciclo_do_item },
                        principalSchema: "selecao",
                        principalTable: "decisoes_da_homologacao",
                        principalColumns: new[] { "id", "inscricao_id", "item_do_edital", "ciclo_do_item" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_decisoes_da_homologacao_banca",
                        columns: x => new { x.banca_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_decisoes_da_homologacao_inscricao",
                        column: x => x.inscricao_id,
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_decisoes_da_homologacao_motivo",
                        column: x => x.motivo_id,
                        principalSchema: "selecao",
                        principalTable: "motivos_de_decisao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_decisoes_da_homologacao_processo",
                        column: x => x.processo_seletivo_id,
                        principalSchema: "selecao",
                        principalTable: "processos_seletivos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_decisoes_da_homologacao_versao",
                        columns: x => new { x.versao_configuracao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Decisões da banca sobre a homologação das inscrições.");

            migrationBuilder.CreateIndex(
                name: "ix_decisoes_da_homologacao_banca_id_processo_seletivo_id",
                schema: "selecao",
                table: "decisoes_da_homologacao",
                columns: new[] { "banca_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_decisoes_da_homologacao_motivo_id",
                schema: "selecao",
                table: "decisoes_da_homologacao",
                column: "motivo_id");

            migrationBuilder.CreateIndex(
                name: "ix_decisoes_da_homologacao_processo_item_ciclo",
                schema: "selecao",
                table: "decisoes_da_homologacao",
                columns: new[] { "processo_seletivo_id", "item_do_edital", "ciclo_do_item" });

            migrationBuilder.CreateIndex(
                name: "ix_decisoes_da_homologacao_substitui_id_inscricao_id_item_do_e",
                schema: "selecao",
                table: "decisoes_da_homologacao",
                columns: new[] { "substitui_id", "inscricao_id", "item_do_edital", "ciclo_do_item" });

            migrationBuilder.CreateIndex(
                name: "ix_decisoes_da_homologacao_versao_configuracao_id_processo_sel",
                schema: "selecao",
                table: "decisoes_da_homologacao",
                columns: new[] { "versao_configuracao_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_decisoes_da_homologacao_primeira",
                schema: "selecao",
                table: "decisoes_da_homologacao",
                columns: new[] { "inscricao_id", "item_do_edital", "ciclo_do_item" },
                unique: true,
                filter: "substitui_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_decisoes_da_homologacao_substitui",
                schema: "selecao",
                table: "decisoes_da_homologacao",
                column: "substitui_id",
                unique: true,
                filter: "substitui_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "decisoes_da_homologacao",
                schema: "selecao");
        }
    }
}
