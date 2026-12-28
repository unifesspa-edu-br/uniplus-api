using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaReenviosDaDecisaoSobreNota : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reenvios_da_decisao_sobre_nota",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do reenvio."),
                    decisao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Decisão reenviada."),
                    reenviada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem reenviou."),
                    reenviada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem reenviou."),
                    reenviada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do reenvio."),
                    resultado = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, comment: "Resultado do reenvio. Códigos: APLICADA, JA_APLICADA, IMPEDIDA, FALHOU."),
                    causa = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true, comment: "Causa de não aplicar a decisão. Códigos: CONFLITO_DO_INEP, APLICACAO_NAO_CONFIRMADA, CONFIGURACAO_INDISPONIVEL, FALHA_TECNICA.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reenvios_da_decisao_sobre_nota", x => x.id);
                    table.CheckConstraint("ck_reenvios_da_decisao_sobre_nota_causa", "causa IS NULL OR causa IN ('CONFLITO_DO_INEP', 'APLICACAO_NAO_CONFIRMADA', 'CONFIGURACAO_INDISPONIVEL', 'FALHA_TECNICA')");
                    table.CheckConstraint("ck_reenvios_da_decisao_sobre_nota_causa_resultado", "(resultado IN ('IMPEDIDA', 'FALHOU')) = (causa IS NOT NULL)");
                    table.CheckConstraint("ck_reenvios_da_decisao_sobre_nota_resultado", "resultado IN ('APLICADA', 'JA_APLICADA', 'IMPEDIDA', 'FALHOU')");
                    table.ForeignKey(
                        name: "fk_reenvios_da_decisao_sobre_nota_decisao",
                        column: x => x.decisao_id,
                        principalSchema: "selecao",
                        principalTable: "decisoes_de_recurso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Reenvios de decisões de recurso e seus resultados. Só recebe inclusão.");

            migrationBuilder.CreateIndex(
                name: "ix_reenvios_da_decisao_sobre_nota_decisao",
                schema: "selecao",
                table: "reenvios_da_decisao_sobre_nota",
                columns: new[] { "decisao_id", "reenviada_em" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reenvios_da_decisao_sobre_nota",
                schema: "selecao");
        }
    }
}
