using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class CriaLimitesDeConsultaDeConta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "limites_de_consulta_de_conta",
                schema: "selecao",
                columns: table => new
                {
                    resumo_da_conta = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false, comment: "Resumo SHA-256, em hexadecimal, do emissor e do identificador da conta de quem consulta. Não leva o CPF nem a conta procurada."),
                    quantidade = table.Column<int>(type: "integer", nullable: false, comment: "Quantas consultas foram reservadas no período em curso; passa do limite em um quando há excesso."),
                    quantidade_permitida = table.Column<int>(type: "integer", nullable: false, comment: "Quantas consultas o período em curso permite: a quantidade configurada no instante em que ele começou. Mudança da configuração vale só no período seguinte."),
                    inicio_do_periodo = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante, do banco de dados, da primeira reserva do período em curso."),
                    vence_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que o período termina e a contagem recomeça do zero.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_limites_de_consulta_de_conta", x => x.resumo_da_conta);
                    table.CheckConstraint("ck_limites_de_consulta_de_conta_periodo", "vence_em > inicio_do_periodo");
                    table.CheckConstraint("ck_limites_de_consulta_de_conta_permitida", "quantidade_permitida > 0");
                    table.CheckConstraint("ck_limites_de_consulta_de_conta_quantidade", "quantidade > 0");
                },
                comment: "Conta as consultas de conta pelo CPF de cada pessoa que consulta, no período em curso. Guarda só o resumo da conta de quem consulta.");

            migrationBuilder.CreateIndex(
                name: "ix_limites_de_consulta_de_conta_vence_em",
                schema: "selecao",
                table: "limites_de_consulta_de_conta",
                column: "vence_em");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "limites_de_consulta_de_conta",
                schema: "selecao");
        }
    }
}
