using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class RegistraAConclusaoDaFaseDoEnvio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterTable(
                name: "preenchimentos_do_formulario",
                schema: "selecao",
                comment: "Reúne as informações de cada preenchimento ligado à inscrição, desde o rascunho até o envio.",
                oldComment: "Preenchimento de um formulário da inscrição.");

            migrationBuilder.AlterColumn<Guid>(
                name: "versao_configuracao_id",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "uuid",
                nullable: false,
                comment: "Versão da configuração do processo usada no preenchimento, mantida após o envio.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldComment: "Identificador da versão da configuração.");

            migrationBuilder.AlterColumn<string>(
                name: "situacao",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                comment: "Indica se o preenchimento ainda é um rascunho ou já foi enviado. Códigos: RASCUNHO, ENVIADO.",
                oldClrType: typeof(string),
                oldType: "character varying(8)",
                oldMaxLength: 8,
                oldComment: "Situação do preenchimento. Códigos: RASCUNHO, ENVIADO.");

            migrationBuilder.AlterColumn<Guid>(
                name: "recurso_id",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "uuid",
                nullable: true,
                comment: "Recurso ao qual o preenchimento está ligado, quando houver.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true,
                oldComment: "Identificador do recurso, quando houver.");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "prazo_encerrado_no_fim",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Fim do prazo já considerado no encerramento dos documentos deste preenchimento; vazio antes desse tratamento.",
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true,
                oldComment: "Data e hora do encerramento do prazo.");

            migrationBuilder.AlterColumn<Guid>(
                name: "pedido_id",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "uuid",
                nullable: true,
                comment: "Pedido ao qual o preenchimento está ligado, quando houver.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true,
                oldComment: "Identificador do pedido, quando houver.");

            migrationBuilder.AlterColumn<string>(
                name: "motivo",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "character varying(21)",
                maxLength: 21,
                nullable: false,
                comment: "Indica por que as informações foram preenchidas, como formulário, correção ou importação. Códigos: FORMULARIO, CORRECAO_PEDIDA, CORRECAO_PELO_RECURSO, REENVIO_PEDIDO, IMPORTACAO.",
                oldClrType: typeof(string),
                oldType: "character varying(21)",
                oldMaxLength: 21,
                oldComment: "Motivo do preenchimento. Códigos: FORMULARIO, CORRECAO_PEDIDA, CORRECAO_PELO_RECURSO, REENVIO_PEDIDO, IMPORTACAO.");

            migrationBuilder.AlterColumn<Guid>(
                name: "inscricao_id",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "uuid",
                nullable: false,
                comment: "Inscrição à qual pertencem as informações preenchidas.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldComment: "Identificador da inscrição.");

            migrationBuilder.AlterColumn<string>(
                name: "formulario_codigo",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true,
                comment: "Código que aponta qual formulário do processo foi preenchido, quando houver.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldNullable: true,
                oldComment: "Código do formulário, quando houver.");

            migrationBuilder.AlterColumn<string>(
                name: "fase_chave",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                comment: "Nome-chave da fase no documento de configuração.",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldComment: "Chave da fase do preenchimento.");

            migrationBuilder.AlterColumn<string>(
                name: "enviado_por",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                comment: "Conta da pessoa titular da inscrição registrada no envio, quando houver.",
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldNullable: true,
                oldComment: "Identificador da conta que enviou.");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "enviado_em",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Data e hora em que o preenchimento foi enviado; fica vazio enquanto é rascunho.",
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true,
                oldComment: "Data e hora do envio.");

            migrationBuilder.AlterColumn<Guid>(
                name: "id",
                schema: "selecao",
                table: "preenchimentos_do_formulario",
                type: "uuid",
                nullable: false,
                comment: "Permite distinguir este preenchimento dos demais e associar suas respostas e documentos a ele.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldComment: "Identificador do preenchimento.");

            migrationBuilder.CreateTable(
                name: "conclusoes_de_fase",
                schema: "selecao",
                columns: table => new
                {
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Inscrição que concluiu a fase."),
                    fase_chave = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "Nome-chave da fase no documento de configuração."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão da configuração do processo que valia quando a fase foi concluída."),
                    concluida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora em que a inscrição concluiu a fase pela primeira vez."),
                    origem = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false, comment: "Indica se a conclusão ocorreu no envio ou em uma retificação. Códigos: ENVIO, RETIFICACAO.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conclusoes_de_fase", x => new { x.inscricao_id, x.fase_chave });
                    table.CheckConstraint("ck_conclusoes_de_fase_origem", "origem IN ('ENVIO', 'RETIFICACAO')");
                    table.ForeignKey(
                        name: "fk_conclusoes_de_fase_inscricao",
                        column: x => x.inscricao_id,
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_conclusoes_de_fase_versao_configuracao",
                        column: x => x.versao_configuracao_id,
                        principalSchema: "selecao",
                        principalTable: "versoes_configuracao",
                        principalColumn: "id");
                },
                comment: "Registra a primeira conclusão de cada fase por inscrição, mantida nas retificações.");

            migrationBuilder.CreateIndex(
                name: "ix_conclusoes_de_fase_versao_configuracao_id",
                schema: "selecao",
                table: "conclusoes_de_fase",
                column: "versao_configuracao_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // ADR-0054: a reversão é feita por nova migration; apagar a tabela das conclusões de fase perderia o registro da primeira conclusão de cada inscrição.
        }
    }
}
