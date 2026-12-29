using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaPresencaNaSessao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "versao_da_sessao",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "integer",
                nullable: false,
                comment: "Cresce a cada alteração, entrada ou saída de participante e registro de presença.",
                oldClrType: typeof(int),
                oldType: "integer",
                oldComment: "Cresce a cada alteração, entrada ou saída de participante.");

            migrationBuilder.AddColumn<int>(
                name: "numero_da_remarcacao",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                comment: "Número da remarcação da sessão, zero enquanto não há nenhuma.");

            migrationBuilder.AddColumn<byte[]>(
                name: "motivo_da_remarcacao_cifrado",
                schema: "selecao",
                table: "participantes_da_sessao",
                type: "bytea",
                nullable: true,
                comment: "Motivo de a pessoa com presença registrada sair da sessão anterior, guardado cifrado, vazio nas demais.");

            migrationBuilder.AddColumn<byte[]>(
                name: "motivo_da_remarcacao_cifrado",
                schema: "selecao",
                table: "alteracoes_da_sessao",
                type: "bytea",
                nullable: true,
                comment: "Motivo da remarcação com presença já registrada, guardado cifrado, vazio quando ninguém a tinha.");

            migrationBuilder.CreateTable(
                name: "presencas_na_sessao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do registro."),
                    participacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Participação da pessoa que compareceu ou faltou."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Ordem do registro entre os da mesma participação, a partir de 1."),
                    numero_da_remarcacao = table.Column<int>(type: "integer", nullable: false, comment: "Remarcação da sessão quando o registro foi feito, zero sem nenhuma. O registro vale enquanto ela for a última."),
                    situacao_cifrada = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Situação e motivo cifrados."),
                    situacao_hmac = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Integridade da situação cifrada."),
                    justificativa_cifrada = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Justificativa da correção, guardada cifrada, vazia quando o registro não corrige outro."),
                    registrada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem registrou."),
                    registrada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem registrou."),
                    registrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do registro.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_presencas_na_sessao", x => x.id);
                    table.CheckConstraint("ck_presencas_na_sessao_cifra", "octet_length(justificativa_cifrada) > 0 AND octet_length(justificativa_cifrada) <= 2800");
                    table.CheckConstraint("ck_presencas_na_sessao_justificativa", "justificativa_cifrada IS NULL OR numero > 1");
                    table.CheckConstraint("ck_presencas_na_sessao_numeros", "numero >= 1 AND numero_da_remarcacao >= 0");
                    table.ForeignKey(
                        name: "fk_presencas_na_sessao_participacao",
                        column: x => x.participacao_id,
                        principalSchema: "selecao",
                        principalTable: "participantes_da_sessao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Registros de presença e de falta das pessoas nas sessões das bancas. A correção é outro registro. Só recebe inclusão.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_participantes_da_sessao_motivo",
                schema: "selecao",
                table: "participantes_da_sessao",
                sql: "motivo_da_remarcacao_cifrado IS NULL OR participacao_anterior_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_participantes_da_sessao_motivo_cifra",
                schema: "selecao",
                table: "participantes_da_sessao",
                sql: "octet_length(motivo_da_remarcacao_cifrado) > 0 AND octet_length(motivo_da_remarcacao_cifrado) <= 2800");

            migrationBuilder.AddCheckConstraint(
                name: "ck_alteracoes_da_sessao_motivo_cifra",
                schema: "selecao",
                table: "alteracoes_da_sessao",
                sql: "octet_length(motivo_da_remarcacao_cifrado) > 0 AND octet_length(motivo_da_remarcacao_cifrado) <= 2800");

            migrationBuilder.CreateIndex(
                name: "ux_presencas_na_sessao_numero",
                schema: "selecao",
                table: "presencas_na_sessao",
                columns: new[] { "participacao_id", "numero" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "presencas_na_sessao",
                schema: "selecao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_participantes_da_sessao_motivo",
                schema: "selecao",
                table: "participantes_da_sessao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_participantes_da_sessao_motivo_cifra",
                schema: "selecao",
                table: "participantes_da_sessao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_alteracoes_da_sessao_motivo_cifra",
                schema: "selecao",
                table: "alteracoes_da_sessao");

            migrationBuilder.DropColumn(
                name: "numero_da_remarcacao",
                schema: "selecao",
                table: "sessoes_da_banca");

            migrationBuilder.DropColumn(
                name: "motivo_da_remarcacao_cifrado",
                schema: "selecao",
                table: "participantes_da_sessao");

            migrationBuilder.DropColumn(
                name: "motivo_da_remarcacao_cifrado",
                schema: "selecao",
                table: "alteracoes_da_sessao");

            migrationBuilder.AlterColumn<int>(
                name: "versao_da_sessao",
                schema: "selecao",
                table: "sessoes_da_banca",
                type: "integer",
                nullable: false,
                comment: "Cresce a cada alteração, entrada ou saída de participante.",
                oldClrType: typeof(int),
                oldType: "integer",
                oldComment: "Cresce a cada alteração, entrada ou saída de participante e registro de presença.");
        }
    }
}
