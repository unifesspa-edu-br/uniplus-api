using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaEncaminhamentosDaConvocacao : Migration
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
                    chamada_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Chamada do Ingresso, sem chave estrangeira."),
                    convocacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Convocação do Ingresso, sem chave estrangeira."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição convocada."),
                    modalidade_de_origem_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Código da modalidade em que a pessoa foi convocada."),
                    posicao = table.Column<int>(type: "integer", nullable: false, comment: "Posição na lista da modalidade, que pode se repetir entre cursos."),
                    encaminhada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que a convocação foi à banca.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_encaminhamentos_da_convocacao", x => x.id);
                    table.CheckConstraint("ck_encaminhamentos_da_convocacao_modalidade", "modalidade_de_origem_codigo ~ '^[A-Z][A-Z0-9]*(_[A-Z0-9]+)*$'");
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
                        name: "fk_encaminhamentos_da_convocacao_versao",
                        columns: x => new { x.versao_configuracao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Bancas a que cada convocação foi, na publicação da chamada.");

            migrationBuilder.CreateTable(
                name: "avaliacoes_da_convocacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da avaliação."),
                    encaminhamento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Encaminhamento avaliado."),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false, comment: "Versão da linha mantida pelo PostgreSQL para controle de alterações concorrentes.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_avaliacoes_da_convocacao", x => x.id);
                    table.ForeignKey(
                        name: "fk_avaliacoes_da_convocacao_encaminhamento",
                        column: x => x.encaminhamento_id,
                        principalSchema: "selecao",
                        principalTable: "encaminhamentos_da_convocacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Avaliação de cada convocação pela banca que a recebeu.");

            migrationBuilder.CreateIndex(
                name: "ux_avaliacoes_da_convocacao_encaminhamento",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                column: "encaminhamento_id",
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
                name: "ix_encaminhamentos_da_convocacao_versao_processo",
                schema: "selecao",
                table: "encaminhamentos_da_convocacao",
                columns: new[] { "versao_configuracao_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_encaminhamentos_da_convocacao_convocacao_banca",
                schema: "selecao",
                table: "encaminhamentos_da_convocacao",
                columns: new[] { "convocacao_id", "banca_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "avaliacoes_da_convocacao",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "encaminhamentos_da_convocacao",
                schema: "selecao");
        }
    }
}
