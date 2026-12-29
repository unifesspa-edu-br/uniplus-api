using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class RegistraRevisoesDosConvitesDaSessao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "revisoes_de_convites_da_sessao",
                schema: "selecao",
                columns: table => new
                {
                    sessao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Sessão da sala."),
                    finalidade = table.Column<int>(type: "integer", nullable: false, comment: "Finalidade da sala: entrevista ou discussão."),
                    numero = table.Column<long>(type: "bigint", nullable: false, comment: "Geração desejada, crescente na finalidade."),
                    revisao_dos_convidados = table.Column<long>(type: "bigint", nullable: false, comment: "Revisão da origem dos convidados da finalidade."),
                    numero_da_remarcacao = table.Column<int>(type: "integer", nullable: false, comment: "Número da remarcação considerada para os convites."),
                    situacao = table.Column<int>(type: "integer", nullable: false, comment: "Situação da sessão considerada para os convites."),
                    participacao_da_entrevista_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Identificador da participação considerada na sala de entrevista ativa.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_revisoes_de_convites_da_sessao", x => new { x.sessao_id, x.finalidade });
                    table.CheckConstraint("ck_revisoes_de_convites_da_sessao_finalidade", "finalidade IN (1, 2)");
                    table.CheckConstraint("ck_revisoes_de_convites_da_sessao_numeros", "numero > 0 AND revisao_dos_convidados >= 0 AND numero_da_remarcacao >= 0");
                    table.CheckConstraint("ck_revisoes_de_convites_da_sessao_participacao", "participacao_da_entrevista_id IS NULL OR (finalidade = 1 AND situacao = 1)");
                    table.CheckConstraint("ck_revisoes_de_convites_da_sessao_situacao", "situacao IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "fk_revisoes_de_convites_da_sessao_sessao",
                        column: x => x.sessao_id,
                        principalSchema: "selecao",
                        principalTable: "sessoes_da_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Estado desejado dos convites de cada sala da sessão.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "revisoes_de_convites_da_sessao",
                schema: "selecao");
        }
    }
}
