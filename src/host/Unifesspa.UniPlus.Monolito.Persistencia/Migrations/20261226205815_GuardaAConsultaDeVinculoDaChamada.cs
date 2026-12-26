using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class GuardaAConsultaDeVinculoDaChamada : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A tabela dos comprovantes está em uso: passado o prazo de espera, a migration falha sem mudar nada.
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");

            migrationBuilder.AddColumn<bool>(
                name: "possui_vinculo",
                schema: "selecao",
                table: "comprovantes_inscricao",
                type: "boolean",
                nullable: true,
                comment: "Se a pessoa tinha vínculo ativo de graduação, na resposta que este envio usou; vazio quando não havia resposta.");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "vinculo_consultado_em",
                schema: "selecao",
                table: "comprovantes_inscricao",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Quando o sistema acadêmico deu a resposta que este envio usou; vazio quando não havia resposta.");

            migrationBuilder.CreateTable(
                name: "consultas_de_vinculo",
                schema: "selecao",
                columns: table => new
                {
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição da pessoa a quem a resposta se refere."),
                    fase_chave = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "Nome-chave da fase da chamada no documento de configuração."),
                    numero_da_chamada = table.Column<int>(type: "integer", nullable: false, comment: "Número da chamada dentro da fase."),
                    possui_vinculo = table.Column<bool>(type: "boolean", nullable: false, comment: "Se a pessoa tem vínculo ativo de graduação, conforme a resposta do sistema acadêmico."),
                    consultada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora em que o sistema acadêmico respondeu. A resposta vale para a chamada inteira e não muda.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_consultas_de_vinculo", x => new { x.inscricao_id, x.fase_chave, x.numero_da_chamada });
                    table.CheckConstraint("ck_consultas_de_vinculo_numero_da_chamada", "numero_da_chamada > 0");
                    table.ForeignKey(
                        name: "fk_consultas_de_vinculo_inscricoes",
                        column: x => x.inscricao_id,
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Guarda, por inscrição e chamada, se a pessoa tem vínculo ativo de graduação na universidade. Só existe registro quando o sistema acadêmico respondeu.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_comprovantes_inscricao_vinculo",
                schema: "selecao",
                table: "comprovantes_inscricao",
                sql: "num_nulls(possui_vinculo, vinculo_consultado_em) IN (0, 2) AND (possui_vinculo IS NULL OR convocacao_id IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "consultas_de_vinculo",
                schema: "selecao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_comprovantes_inscricao_vinculo",
                schema: "selecao",
                table: "comprovantes_inscricao");

            migrationBuilder.DropColumn(
                name: "possui_vinculo",
                schema: "selecao",
                table: "comprovantes_inscricao");

            migrationBuilder.DropColumn(
                name: "vinculo_consultado_em",
                schema: "selecao",
                table: "comprovantes_inscricao");
        }
    }
}
