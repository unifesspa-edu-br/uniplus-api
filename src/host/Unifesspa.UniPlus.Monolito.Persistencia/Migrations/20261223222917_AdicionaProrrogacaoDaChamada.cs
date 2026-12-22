using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaProrrogacaoDaChamada : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "prorrogacoes_da_chamada",
                schema: "ingresso",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    chamada_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Chamada que teve o envio adiado."),
                    fim_anterior = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Fim do envio que valia antes."),
                    fim_novo = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Fim do envio que passou a valer."),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, comment: "Por que o envio foi adiado."),
                    prorrogado_por = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "A conta do token de quem adiou."),
                    prorrogado_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "O nome de quem adiou, gravado no momento da ação."),
                    prorrogado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do adiamento.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prorrogacoes_da_chamada", x => x.id);
                    table.CheckConstraint("ck_prorrogacoes_da_chamada_fim_novo_posterior", "fim_novo > fim_anterior");
                    table.ForeignKey(
                        name: "fk_prorrogacoes_da_chamada_chamadas_chamada_id",
                        column: x => x.chamada_id,
                        principalSchema: "ingresso",
                        principalTable: "chamadas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Adiamentos do fim do envio de uma chamada. Só recebe inclusões.");

            migrationBuilder.CreateIndex(
                name: "ix_prorrogacoes_da_chamada_chamada_id",
                schema: "ingresso",
                table: "prorrogacoes_da_chamada",
                column: "chamada_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "prorrogacoes_da_chamada",
                schema: "ingresso");
        }
    }
}
