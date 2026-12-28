using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ConfirmacaoDoEmailDaBanca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");
            migrationBuilder.Sql("""
                DO $$
                DECLARE campos text;
                BEGIN
                    SELECT concat_ws(', ',
                        CASE WHEN tipo IS DISTINCT FROM 'TEXTO' THEN 'tipo' END,
                        CASE WHEN formato IS DISTINCT FROM 'EMAIL' THEN 'formato' END,
                        CASE WHEN quantidade_de_valores IS DISTINCT FROM 'VALOR_UNICO' THEN 'quantidade_de_valores' END,
                        CASE WHEN escopo IS DISTINCT FROM 'CANDIDATO' THEN 'escopo' END,
                        CASE WHEN origem IS DISTINCT FROM 'DECLARADO' THEN 'origem' END,
                        CASE WHEN fonte_das_opcoes IS NOT NULL THEN 'fonte_das_opcoes' END,
                        CASE WHEN fonte_do_valor IS DISTINCT FROM 'CAMPO_FORMULARIO:EMAIL_GOOGLE_BANCA' THEN 'fonte_do_valor' END,
                        CASE WHEN fase_de_disponibilidade IS DISTINCT FROM 'HABILITACAO' THEN 'fase_de_disponibilidade' END,
                        CASE WHEN classificacao_protecao IS DISTINCT FROM 'PESSOAL' THEN 'classificacao_protecao' END,
                        CASE WHEN finalidade_tratamento IS DISTINCT FROM 'Enviar o convite da sala restrita da banca por videoconferência.' THEN 'finalidade_tratamento' END,
                        CASE WHEN hipotese_legal IS DISTINCT FROM 'CUMPRIMENTO_OBRIGACAO_LEGAL' THEN 'hipotese_legal' END
                    ) INTO campos
                    FROM configuracao.dados_do_candidato WHERE codigo = 'EMAIL_GOOGLE_BANCA';
                    IF campos <> '' THEN
                        RAISE EXCEPTION 'O dado EMAIL_GOOGLE_BANCA difere nos campos: %', campos;
                    END IF;
                END $$;
                """);
            migrationBuilder.Sql("""
                INSERT INTO configuracao.dados_do_candidato
                    (id, ativo, fonte_do_valor, quantidade_de_valores, classificacao_protecao, codigo, componente_exibicao,
                     created_at, created_by, descricao, tipo, escopo, finalidade_tratamento, fonte_das_opcoes,
                     formato, hipotese_legal, nome, origem, fase_de_disponibilidade, regras_padrao, semeado_pelo_sistema,
                     updated_at, updated_by, protecao_aceita_em, protecao_aceita_por, protecao_ciclo, protecao_recomendada,
                     protecao_decidida_em, protecao_decidida_por, protecao_justificativa, protecao_manifestacao_desfavoravel,
                     protecao_manifestacoes_no_ciclo, protecao_manifestada_em, protecao_situacao, protecao_solicitada_em, protecao_solicitada_por)
                SELECT 'fa700000-0000-7000-8000-000000000097'::uuid, true, 'CAMPO_FORMULARIO:EMAIL_GOOGLE_BANCA',
                       'VALOR_UNICO', 'PESSOAL', 'EMAIL_GOOGLE_BANCA', NULL, '2026-01-01 00:00:00+00'::timestamptz,
                       NULL, 'Endereço do Gmail, terminado em @gmail.com, usado para enviar o convite da sala da banca por videoconferência.',
                       'TEXTO', 'CANDIDATO', 'Enviar o convite da sala restrita da banca por videoconferência.', NULL, 'EMAIL',
                       'CUMPRIMENTO_OBRIGACAO_LEGAL', 'E-mail Google para a banca por videoconferência', 'DECLARADO', 'HABILITACAO',
                       '[]'::jsonb, true, NULL, NULL, NULL, NULL, 1, NULL, NULL, NULL, NULL, false, 0, NULL, 'PENDENTE', NULL, NULL
                WHERE NOT EXISTS (SELECT 1 FROM configuracao.dados_do_candidato WHERE codigo = 'EMAIL_GOOGLE_BANCA');
                """);
            migrationBuilder.Sql("UPDATE configuracao.dados_do_candidato SET semeado_pelo_sistema = true WHERE codigo = 'EMAIL_GOOGLE_BANCA';");

            migrationBuilder.CreateTable(
                name: "confirmacoes_do_email_da_banca",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Distingue este pedido de código dos demais."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "A inscrição de quem pediu o código."),
                    convocacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "A convocação, do módulo Ingresso; sem chave estrangeira."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "A ordem do pedido na convocação."),
                    endereco = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false, comment: "O endereço que recebeu o código."),
                    codigo_resumo = table.Column<byte[]>(type: "bytea", nullable: true, comment: "O resumo com chave do código; apagado no acerto, no fim das tentativas, no pedido seguinte ou depois do vencimento."),
                    pedido_de_email_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "O pedido de e-mail que leva o código."),
                    enviado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Quando o código foi pedido."),
                    vence_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Até quando o código pode ser digitado."),
                    tentativas_restantes = table.Column<int>(type: "integer", nullable: false, comment: "Quantas vezes o código ainda pode ser digitado errado."),
                    confirmado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Quando o endereço foi confirmado com este código."),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora de criação do registro."),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, comment: "Data e hora da última alteração, quando houver.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_confirmacoes_do_email_da_banca", x => x.id);
                    table.CheckConstraint("ck_confirmacoes_do_email_da_banca_numero", "numero >= 1");
                    table.CheckConstraint("ck_confirmacoes_do_email_da_banca_resumo_apagado", "confirmado_em IS NULL OR codigo_resumo IS NULL");
                    table.CheckConstraint("ck_confirmacoes_do_email_da_banca_tentativas", "tentativas_restantes >= 0");
                    table.CheckConstraint("ck_confirmacoes_do_email_da_banca_vencimento", "vence_em > enviado_em");
                    table.ForeignKey(
                        name: "fk_confirmacoes_do_email_da_banca_inscricoes",
                        column: x => x.inscricao_id,
                        principalSchema: "selecao",
                        principalTable: "inscricoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Os códigos enviados para confirmar o endereço da entrevista por videoconferência. Só o último de cada convocação pode ser digitado.");


            migrationBuilder.CreateIndex(
                name: "ix_confirmacoes_do_email_da_banca_inscricao_id",
                schema: "selecao",
                table: "confirmacoes_do_email_da_banca",
                column: "inscricao_id");

            migrationBuilder.CreateIndex(
                name: "ux_confirmacoes_do_email_da_banca_convocacao_numero",
                schema: "selecao",
                table: "confirmacoes_do_email_da_banca",
                columns: new[] { "convocacao_id", "numero" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "confirmacoes_do_email_da_banca",
                schema: "selecao");

        }
    }
}
