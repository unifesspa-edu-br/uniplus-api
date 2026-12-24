using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaFormasDeEncaminhamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "formas_de_encaminhamento",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da definição."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo a que a análise pertence."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Primeira banca que o edital declara para a análise, que a identifica."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Ordem da definição entre as da mesma análise, a partir de 1."),
                    forma_anterior = table.Column<string>(type: "text", nullable: true, comment: "Forma fixada pela definição anterior, vazia na primeira, quando valia a manual por falta de definição. Códigos: AUTOMATICA, MANUAL."),
                    forma = table.Column<string>(type: "text", nullable: false, comment: "Forma definida para distribuir as pessoas entre as bancas. Códigos: AUTOMATICA, MANUAL."),
                    definida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem definiu."),
                    definida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem definiu."),
                    definida_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem definiu, no momento da definição, quando informado."),
                    definida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora da definição.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_formas_de_encaminhamento", x => x.id);
                    table.CheckConstraint("ck_formas_de_encaminhamento_forma", "forma IN ('AUTOMATICA', 'MANUAL')");
                    table.CheckConstraint("ck_formas_de_encaminhamento_forma_anterior", "forma_anterior IN ('AUTOMATICA', 'MANUAL')");
                    table.CheckConstraint("ck_formas_de_encaminhamento_mudanca", "forma_anterior <> forma");
                    table.CheckConstraint("ck_formas_de_encaminhamento_numero", "numero >= 1");
                    table.CheckConstraint("ck_formas_de_encaminhamento_primeira", "(numero = 1) = (forma_anterior IS NULL)");
                    table.ForeignKey(
                        name: "fk_formas_de_encaminhamento_banca",
                        columns: x => new { x.banca_id, x.processo_seletivo_id },
                        principalSchema: "selecao",
                        principalTable: "bancas",
                        principalColumns: new[] { "id", "processo_seletivo_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Definições, pela unidade, de como as pessoas de uma análise são distribuídas entre as bancas; vale a de maior número, e nenhuma é alterada nem apagada.");

            migrationBuilder.CreateIndex(
                name: "ix_formas_de_encaminhamento_banca_processo",
                schema: "selecao",
                table: "formas_de_encaminhamento",
                columns: new[] { "banca_id", "processo_seletivo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_formas_de_encaminhamento_banca_numero",
                schema: "selecao",
                table: "formas_de_encaminhamento",
                columns: new[] { "banca_id", "numero" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "formas_de_encaminhamento",
                schema: "selecao");
        }
    }
}
