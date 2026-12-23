using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaAConfirmacaoDaImportacaoDasNotas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "confirmacoes_das_notas_do_enem",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da confirmação."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da importação confirmada."),
                    etapa_processo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "A etapa de nota do ENEM, guardada por valor e sem chave estrangeira: pertence à configuração do processo, que a retificação recria."),
                    tipo_fase_origem_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Tipo da fase do cronograma em que a banca atuou."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão da configuração em que o acesso à confirmação foi decidido."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identidade permanente da banca cuja presidência confirmou."),
                    confirmada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante da confirmação."),
                    confirmada_por_conta = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem confirmou."),
                    confirmada_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem confirmou, no momento da confirmação."),
                    resumo_das_entradas = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true, comment: "SHA-256, em hexadecimal, dos dados que o cálculo leria na confirmação; vazio quando algo impedia o cálculo.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_confirmacoes_das_notas_do_enem", x => x.id);
                    table.CheckConstraint("ck_confirmacoes_das_notas_do_enem_resumo", "resumo_das_entradas ~ '^[0-9a-f]{64}$'");
                    table.ForeignKey(
                        name: "fk_confirmacoes_das_notas_do_enem_banca",
                        columns: x => new { x.banca_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_confirmacoes_das_notas_do_enem_processo",
                        column: x => x.processo_seletivo_id,
                        principalSchema: "selecao",
                        principalTable: "processos_seletivos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_confirmacoes_das_notas_do_enem_versao",
                        columns: x => new { x.versao_configuracao_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Confirmações de que a importação das notas do ENEM de uma etapa terminou. Só recebe linhas: confirmar de novo cria outra.");

            migrationBuilder.CreateIndex(
                name: "ix_confirmacoes_das_notas_do_enem_banca",
                schema: "selecao",
                table: "confirmacoes_das_notas_do_enem",
                columns: new[] { "banca_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_confirmacoes_das_notas_do_enem_versao",
                schema: "selecao",
                table: "confirmacoes_das_notas_do_enem",
                columns: new[] { "versao_configuracao_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_confirmacoes_das_notas_do_enem_etapa",
                schema: "selecao",
                table: "confirmacoes_das_notas_do_enem",
                columns: new[] { "processo_seletivo_id", "etapa_processo_id", "confirmada_em" },
                unique: true,
                descending: new[] { false, false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "confirmacoes_das_notas_do_enem",
                schema: "selecao");
        }
    }
}
