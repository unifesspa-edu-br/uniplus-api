using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaAVotacaoNasBancas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_avaliacoes_da_convocacao_parecer_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.AlterTable(
                name: "pareceres_da_banca",
                schema: "selecao",
                comment: "Pareceres sobre os documentos de cada cadastro, inclusive os substituídos. Só recebe inclusão.",
                oldComment: "Pareceres de quem avalia sobre os documentos de cada cadastro, inclusive os substituídos. Só recebe inclusão.");

            migrationBuilder.AlterTable(
                name: "devolucoes_da_avaliacao",
                schema: "selecao",
                comment: "Devoluções de cadastros decididos para nova análise. Só recebe inclusão.",
                oldComment: "Devoluções de cadastros concluídos para nova análise. Só recebe inclusão.");

            migrationBuilder.AlterColumn<byte[]>(
                name: "conteudo_cifrado",
                schema: "selecao",
                table: "pareceres_da_banca",
                type: "bytea",
                nullable: false,
                comment: "Resultado, motivo, texto e itens do edital do cadastro inteiro, guardados cifrados.",
                oldClrType: typeof(byte[]),
                oldType: "bytea",
                oldComment: "Resultado, motivo favorável e texto do aceite, guardados cifrados.");

            migrationBuilder.AlterColumn<Guid>(
                name: "atribuicao_id",
                schema: "selecao",
                table: "pareceres_da_banca",
                type: "uuid",
                nullable: true,
                comment: "Atribuição pela qual quem assina tinha o cadastro, vazia no parecer final de votação.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldComment: "Atribuição pela qual quem assina tinha o cadastro.");

            migrationBuilder.AddColumn<Guid>(
                name: "votacao_id",
                schema: "selecao",
                table: "pareceres_da_banca",
                type: "uuid",
                nullable: true,
                comment: "Votação encerrada que decidiu o cadastro, vazia no parecer do ato individual.");

            migrationBuilder.AlterColumn<Guid>(
                name: "parecer_id",
                schema: "selecao",
                table: "devolucoes_da_avaliacao",
                type: "uuid",
                nullable: true,
                comment: "Parecer da mesma avaliação que valia até a devolução; vazio quando se devolve uma votação sem parecer.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldComment: "Parecer da mesma avaliação que valia até a devolução.");

            migrationBuilder.AddColumn<Guid>(
                name: "votacao_id",
                schema: "selecao",
                table: "devolucoes_da_avaliacao",
                type: "uuid",
                nullable: true,
                comment: "Votação da mesma avaliação devolvida sem parecer; vazia quando a devolução é de um parecer.");

            migrationBuilder.CreateTable(
                name: "votacoes_da_avaliacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da votação encerrada."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Avaliação votada."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Ordem da votação entre as da avaliação, começando em 1."),
                    resultado_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Sentido, forma e contagem dos votos, ou a falta de maioria, guardados cifrados."),
                    encerrada_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Emissor da conta de quem encerrou; vazio quando o último voto encerrou a votação."),
                    encerrada_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Conta de quem encerrou; vazia quando o último voto encerrou a votação."),
                    encerrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do encerramento.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_votacoes_da_avaliacao", x => x.id);
                    table.UniqueConstraint("uq_votacoes_da_avaliacao_avaliacao", x => new { x.id, x.avaliacao_id });
                    table.CheckConstraint("ck_votacoes_da_avaliacao_cifra", "octet_length(resultado_cifrado) > 0 AND octet_length(resultado_cifrado) <= 10800");
                    table.CheckConstraint("ck_votacoes_da_avaliacao_encerrada_por", "(encerrada_por_emissor IS NULL) = (encerrada_por_conta_id IS NULL)");
                    table.CheckConstraint("ck_votacoes_da_avaliacao_numero", "numero >= 1");
                    table.ForeignKey(
                        name: "fk_votacoes_da_avaliacao_avaliacao",
                        column: x => x.avaliacao_id,
                        principalSchema: "selecao",
                        principalTable: "avaliacoes_da_convocacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Votações encerradas das bancas em cada avaliação, com o resultado. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "votos_da_avaliacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do registro de voto."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Avaliação votada."),
                    numero_da_votacao = table.Column<int>(type: "integer", nullable: false, comment: "Votação da avaliação em que o voto foi dado, começando em 1."),
                    numero_na_votacao = table.Column<int>(type: "integer", nullable: false, comment: "Ordem do registro entre os da mesma votação, começando em 1."),
                    lugar_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Primeira designação do lugar da banca, que o identifica."),
                    numero_no_lugar = table.Column<int>(type: "integer", nullable: false, comment: "Ordem do registro entre os do mesmo lugar na votação, começando em 1."),
                    designacao_de_quem_votou_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação de quem votou: a do titular ou a do suplente."),
                    funcao_do_voto = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, comment: "Função do lugar na banca. Códigos: PRESIDENCIA, VICE_PRESIDENCIA, INTEGRANTE."),
                    conteudo_cifrado = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Sentido e observação do voto, guardados cifrados; vazio no registro de quem deixou o lugar."),
                    marcacoes_cifradas = table.Column<byte[]>(type: "bytea", nullable: true, comment: "Respostas de quem votou à lista de conferência, guardadas cifradas; vazio no registro de quem deixou o lugar."),
                    registrado_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem votou."),
                    registrado_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem votou."),
                    registrado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante do registro."),
                    comprovantes_lidos = table.Column<List<Guid>>(type: "uuid[]", nullable: false, comment: "Comprovantes dos envios que quem votou leu; vazio no registro de quem deixou o lugar.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_votos_da_avaliacao", x => x.id);
                    table.CheckConstraint("ck_votos_da_avaliacao_cifra", "octet_length(conteudo_cifrado) > 0 AND octet_length(conteudo_cifrado) <= 10800");
                    table.CheckConstraint("ck_votos_da_avaliacao_conteudo", "num_nonnulls(conteudo_cifrado, marcacoes_cifradas) = CASE WHEN cardinality(comprovantes_lidos) = 0 THEN 0 ELSE 2 END AND array_position(comprovantes_lidos, NULL) IS NULL");
                    table.CheckConstraint("ck_votos_da_avaliacao_funcao", "funcao_do_voto IN ('PRESIDENCIA', 'VICE_PRESIDENCIA', 'INTEGRANTE')");
                    table.CheckConstraint("ck_votos_da_avaliacao_marcacoes_cifra", "octet_length(marcacoes_cifradas) > 0 AND octet_length(marcacoes_cifradas) <= 65536");
                    table.CheckConstraint("ck_votos_da_avaliacao_numeros", "numero_da_votacao >= 1 AND numero_na_votacao >= 1 AND numero_no_lugar >= 1");
                    table.ForeignKey(
                        name: "fk_votos_da_avaliacao_avaliacao",
                        column: x => x.avaliacao_id,
                        principalSchema: "selecao",
                        principalTable: "avaliacoes_da_convocacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_votos_da_avaliacao_designacao",
                        column: x => x.designacao_de_quem_votou_id,
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_votos_da_avaliacao_lugar",
                        column: x => x.lugar_id,
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Registros de voto das bancas em cada avaliação. Só o último do lugar vale. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "integrantes_da_votacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do registro."),
                    votacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Votação encerrada."),
                    lugar_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Primeira designação do lugar da banca, que o identifica."),
                    designacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação de quem ocupou o lugar."),
                    votou = table.Column<bool>(type: "boolean", nullable: false, comment: "Se o voto que conta no lugar foi dado nesta ocupação."),
                    integrou_de = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Começo da ocupação dentro da votação."),
                    integrou_ate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Fim da ocupação dentro da votação.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_integrantes_da_votacao", x => x.id);
                    table.CheckConstraint("ck_integrantes_da_votacao_periodo", "integrou_de <= integrou_ate");
                    table.ForeignKey(
                        name: "fk_integrantes_da_votacao_designacao",
                        column: x => x.designacao_id,
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_integrantes_da_votacao_lugar",
                        column: x => x.lugar_id,
                        principalSchema: "selecao",
                        principalTable: "designacoes_na_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_integrantes_da_votacao_votacao",
                        column: x => x.votacao_id,
                        principalSchema: "selecao",
                        principalTable: "votacoes_da_avaliacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Quem ocupou lugar na banca em cada votação encerrada, do primeiro voto ao encerramento. Só recebe inclusão.");

            migrationBuilder.CreateIndex(
                name: "ix_pareceres_da_banca_designacao",
                schema: "selecao",
                table: "pareceres_da_banca",
                column: "designacao_id");

            migrationBuilder.CreateIndex(
                name: "ix_pareceres_da_banca_votacao",
                schema: "selecao",
                table: "pareceres_da_banca",
                columns: new[] { "votacao_id", "avaliacao_id" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_pareceres_da_banca_atribuicao_ou_votacao",
                schema: "selecao",
                table: "pareceres_da_banca",
                sql: "num_nonnulls(atribuicao_id, votacao_id) = 1");

            migrationBuilder.CreateIndex(
                name: "ux_devolucoes_da_avaliacao_votacao",
                schema: "selecao",
                table: "devolucoes_da_avaliacao",
                columns: new[] { "votacao_id", "avaliacao_id" },
                unique: true,
                filter: "votacao_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_devolucoes_da_avaliacao_parecer_ou_votacao",
                schema: "selecao",
                table: "devolucoes_da_avaliacao",
                sql: "num_nonnulls(parecer_id, votacao_id) = 1");

            migrationBuilder.CreateIndex(
                name: "ix_integrantes_da_votacao_designacao",
                schema: "selecao",
                table: "integrantes_da_votacao",
                column: "designacao_id");

            migrationBuilder.CreateIndex(
                name: "ix_integrantes_da_votacao_lugar",
                schema: "selecao",
                table: "integrantes_da_votacao",
                column: "lugar_id");

            migrationBuilder.CreateIndex(
                name: "ux_integrantes_da_votacao_ocupacao",
                schema: "selecao",
                table: "integrantes_da_votacao",
                columns: new[] { "votacao_id", "lugar_id", "designacao_id", "integrou_de" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_votacoes_da_avaliacao_numero",
                schema: "selecao",
                table: "votacoes_da_avaliacao",
                columns: new[] { "avaliacao_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_votos_da_avaliacao_designacao",
                schema: "selecao",
                table: "votos_da_avaliacao",
                column: "designacao_de_quem_votou_id");

            migrationBuilder.CreateIndex(
                name: "ix_votos_da_avaliacao_lugar",
                schema: "selecao",
                table: "votos_da_avaliacao",
                column: "lugar_id");

            migrationBuilder.CreateIndex(
                name: "ux_votos_da_avaliacao_lugar",
                schema: "selecao",
                table: "votos_da_avaliacao",
                columns: new[] { "avaliacao_id", "numero_da_votacao", "lugar_id", "numero_no_lugar" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_votos_da_avaliacao_numero",
                schema: "selecao",
                table: "votos_da_avaliacao",
                columns: new[] { "avaliacao_id", "numero_da_votacao", "numero_na_votacao" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_avaliacoes_da_convocacao_parecer_da_avaliacao",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                columns: new[] { "parecer_vigente_id", "id" },
                principalSchema: "selecao",
                principalTable: "pareceres_da_banca",
                principalColumns: new[] { "id", "avaliacao_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_devolucoes_da_avaliacao_votacao",
                schema: "selecao",
                table: "devolucoes_da_avaliacao",
                columns: new[] { "votacao_id", "avaliacao_id" },
                principalSchema: "selecao",
                principalTable: "votacoes_da_avaliacao",
                principalColumns: new[] { "id", "avaliacao_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_pareceres_da_banca_designacao",
                schema: "selecao",
                table: "pareceres_da_banca",
                column: "designacao_id",
                principalSchema: "selecao",
                principalTable: "designacoes_na_banca",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_pareceres_da_banca_votacao",
                schema: "selecao",
                table: "pareceres_da_banca",
                columns: new[] { "votacao_id", "avaliacao_id" },
                principalSchema: "selecao",
                principalTable: "votacoes_da_avaliacao",
                principalColumns: new[] { "id", "avaliacao_id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_avaliacoes_da_convocacao_parecer_da_avaliacao",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.DropForeignKey(
                name: "fk_devolucoes_da_avaliacao_votacao",
                schema: "selecao",
                table: "devolucoes_da_avaliacao");

            migrationBuilder.DropForeignKey(
                name: "fk_pareceres_da_banca_designacao",
                schema: "selecao",
                table: "pareceres_da_banca");

            migrationBuilder.DropForeignKey(
                name: "fk_pareceres_da_banca_votacao",
                schema: "selecao",
                table: "pareceres_da_banca");

            migrationBuilder.DropTable(
                name: "integrantes_da_votacao",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "votos_da_avaliacao",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "votacoes_da_avaliacao",
                schema: "selecao");

            migrationBuilder.DropIndex(
                name: "ix_pareceres_da_banca_designacao",
                schema: "selecao",
                table: "pareceres_da_banca");

            migrationBuilder.DropIndex(
                name: "ix_pareceres_da_banca_votacao",
                schema: "selecao",
                table: "pareceres_da_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pareceres_da_banca_atribuicao_ou_votacao",
                schema: "selecao",
                table: "pareceres_da_banca");

            migrationBuilder.DropIndex(
                name: "ux_devolucoes_da_avaliacao_votacao",
                schema: "selecao",
                table: "devolucoes_da_avaliacao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_devolucoes_da_avaliacao_parecer_ou_votacao",
                schema: "selecao",
                table: "devolucoes_da_avaliacao");

            migrationBuilder.DropColumn(
                name: "votacao_id",
                schema: "selecao",
                table: "pareceres_da_banca");

            migrationBuilder.DropColumn(
                name: "votacao_id",
                schema: "selecao",
                table: "devolucoes_da_avaliacao");

            migrationBuilder.AlterTable(
                name: "pareceres_da_banca",
                schema: "selecao",
                comment: "Pareceres de quem avalia sobre os documentos de cada cadastro, inclusive os substituídos. Só recebe inclusão.",
                oldComment: "Pareceres sobre os documentos de cada cadastro, inclusive os substituídos. Só recebe inclusão.");

            migrationBuilder.AlterTable(
                name: "devolucoes_da_avaliacao",
                schema: "selecao",
                comment: "Devoluções de cadastros concluídos para nova análise. Só recebe inclusão.",
                oldComment: "Devoluções de cadastros decididos para nova análise. Só recebe inclusão.");

            migrationBuilder.AlterColumn<byte[]>(
                name: "conteudo_cifrado",
                schema: "selecao",
                table: "pareceres_da_banca",
                type: "bytea",
                nullable: false,
                comment: "Resultado, motivo favorável e texto do aceite, guardados cifrados.",
                oldClrType: typeof(byte[]),
                oldType: "bytea",
                oldComment: "Resultado, motivo, texto e itens do edital do cadastro inteiro, guardados cifrados.");

            migrationBuilder.AlterColumn<Guid>(
                name: "atribuicao_id",
                schema: "selecao",
                table: "pareceres_da_banca",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                comment: "Atribuição pela qual quem assina tinha o cadastro.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true,
                oldComment: "Atribuição pela qual quem assina tinha o cadastro, vazia no parecer final de votação.");

            migrationBuilder.AlterColumn<Guid>(
                name: "parecer_id",
                schema: "selecao",
                table: "devolucoes_da_avaliacao",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                comment: "Parecer da mesma avaliação que valia até a devolução.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true,
                oldComment: "Parecer da mesma avaliação que valia até a devolução; vazio quando se devolve uma votação sem parecer.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_avaliacoes_da_convocacao_parecer_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                sql: "parecer_vigente_id IS NULL OR atribuicao_vigente_id IS NOT NULL");
        }
    }
}
