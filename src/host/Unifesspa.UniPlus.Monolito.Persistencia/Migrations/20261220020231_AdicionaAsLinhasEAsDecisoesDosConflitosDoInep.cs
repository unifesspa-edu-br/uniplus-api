using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaAsLinhasEAsDecisoesDosConflitosDoInep : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "linhas_do_conflito_do_retorno",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da linha em conflito."),
                    ocorrencia_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Ocorrência de conflito da importação das notas do INEP à qual a linha pertence."),
                    numero_da_linha = table.Column<int>(type: "integer", nullable: false, comment: "Número da linha no arquivo de retorno do INEP, a partir de 1."),
                    numero_de_inscricao_no_enem = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false, comment: "Número de inscrição no ENEM informado na linha.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_linhas_do_conflito_do_retorno", x => x.id);
                    table.UniqueConstraint("uq_linhas_do_conflito_do_retorno_id_ocorrencia", x => new { x.id, x.ocorrencia_id });
                    table.CheckConstraint("ck_linhas_do_conflito_do_retorno_numero", "numero_da_linha >= 1");
                    table.CheckConstraint("ck_linhas_do_conflito_do_retorno_numero_enem", "numero_de_inscricao_no_enem ~ '^[0-9]{12}$'");
                    table.ForeignKey(
                        name: "fk_linhas_do_conflito_do_retorno_ocorrencia",
                        column: x => x.ocorrencia_id,
                        principalSchema: "selecao",
                        principalTable: "ocorrencias_da_importacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Linhas do arquivo de retorno do INEP em conflito, isto é, mais de uma linha para a mesma inscrição.");

            migrationBuilder.CreateTable(
                name: "avaliacoes_do_conflito",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da avaliação."),
                    linha_do_conflito_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Linha em conflito avaliada."),
                    ocorrencia_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Ocorrência de conflito da importação das notas do INEP à qual a linha pertence."),
                    oferta_curso_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Oferta de curso para a qual a linha foi avaliada."),
                    grupo_area_enem_codigo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, comment: "Código do grupo de área do curso no edital divulgado, que define os pesos das áreas do ENEM na média."),
                    soma_ponderada = table.Column<decimal>(type: "numeric", nullable: false, comment: "Soma das notas das cinco áreas do ENEM, cada uma multiplicada pelo peso da área no grupo de área do curso."),
                    soma_dos_pesos = table.Column<decimal>(type: "numeric", nullable: false, comment: "Soma dos pesos das cinco áreas do ENEM no grupo de área do curso, usada para dividir a soma ponderada e obter a média.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_avaliacoes_do_conflito", x => x.id);
                    table.UniqueConstraint("uq_avaliacoes_do_conflito_linha_curso", x => new { x.linha_do_conflito_id, x.oferta_curso_id });
                    table.CheckConstraint("ck_avaliacoes_do_conflito_somas", "soma_dos_pesos > 0 AND soma_ponderada >= 0 AND soma_ponderada <= soma_dos_pesos * 1000");
                    table.ForeignKey(
                        name: "fk_avaliacoes_do_conflito_linha_ocorrencia",
                        columns: x => new { x.linha_do_conflito_id, x.ocorrencia_id },
                        principalSchema: "selecao",
                        principalTable: "linhas_do_conflito_do_retorno",
                        principalColumns: new[] { "id", "ocorrencia_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Média ponderada de cada linha em conflito, apurada para cada oferta de curso da inscrição.");

            migrationBuilder.CreateTable(
                name: "notas_da_linha_do_conflito",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da nota."),
                    linha_do_conflito_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Linha em conflito à qual a nota pertence."),
                    area_codigo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, comment: "Código da área do ENEM: REDACAO, CIENCIAS_DA_NATUREZA, CIENCIAS_HUMANAS, LINGUAGENS ou MATEMATICA."),
                    nota = table.Column<decimal>(type: "numeric(7,3)", precision: 7, scale: 3, nullable: false, comment: "Nota da área do ENEM, de 0 a 1000 pontos, que vem zerada quando o candidato faltou à prova."),
                    situacao = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false, comment: "Situação do candidato na prova da área: PRESENTE se fez a prova, AUSENTE se faltou. Códigos: PRESENTE, AUSENTE.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notas_da_linha_do_conflito", x => x.id);
                    table.CheckConstraint("ck_notas_da_linha_do_conflito_nota", "nota BETWEEN 0 AND 1000");
                    table.CheckConstraint("ck_notas_da_linha_do_conflito_situacao", "situacao IN ('PRESENTE', 'AUSENTE')");
                    table.ForeignKey(
                        name: "fk_notas_da_linha_do_conflito_linha",
                        column: x => x.linha_do_conflito_id,
                        principalSchema: "selecao",
                        principalTable: "linhas_do_conflito_do_retorno",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Nota e situação de cada uma das cinco áreas do ENEM em cada linha em conflito.");

            migrationBuilder.CreateTable(
                name: "decisoes_do_conflito_do_inep",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da decisão."),
                    ocorrencia_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Ocorrência de conflito à qual a escolha se refere."),
                    oferta_curso_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Oferta de curso para a qual foi feita a escolha."),
                    linha_do_conflito_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Linha escolhida, cujas notas valem para a oferta de curso."),
                    justificativa_cifrada = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Justificativa da escolha, guardada cifrada."),
                    decidido_por = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem tomou a decisão."),
                    decidido_por_nome = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true, comment: "Nome de quem tomou a decisão, quando informado."),
                    decidido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Data e hora da decisão."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Banca que tomou a decisão."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão da configuração do processo em que a decisão foi tomada."),
                    substitui_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Decisão vigente que esta substitui, para a mesma ocorrência e oferta de curso, vazia na primeira decisão.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_decisoes_do_conflito_do_inep", x => x.id);
                    table.UniqueConstraint("uq_decisoes_do_conflito_do_inep_ocorrencia_curso", x => new { x.id, x.ocorrencia_id, x.oferta_curso_id });
                    table.CheckConstraint("ck_decisoes_do_conflito_do_inep_cifra", "octet_length(justificativa_cifrada) > 0 AND octet_length(justificativa_cifrada) <= 2800");
                    table.CheckConstraint("ck_decisoes_do_conflito_do_inep_substitui", "substitui_id <> id");
                    table.ForeignKey(
                        name: "fk_decisoes_do_conflito_do_inep_anterior",
                        columns: x => new { x.substitui_id, x.ocorrencia_id, x.oferta_curso_id },
                        principalSchema: "selecao",
                        principalTable: "decisoes_do_conflito_do_inep",
                        principalColumns: new[] { "id", "ocorrencia_id", "oferta_curso_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_decisoes_do_conflito_do_inep_avaliacao",
                        columns: x => new { x.linha_do_conflito_id, x.oferta_curso_id },
                        principalSchema: "selecao",
                        principalTable: "avaliacoes_do_conflito",
                        principalColumns: new[] { "linha_do_conflito_id", "oferta_curso_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_decisoes_do_conflito_do_inep_linha_ocorrencia",
                        columns: x => new { x.linha_do_conflito_id, x.ocorrencia_id },
                        principalSchema: "selecao",
                        principalTable: "linhas_do_conflito_do_retorno",
                        principalColumns: new[] { "id", "ocorrencia_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Escolha da linha que vale para cada oferta de curso em um conflito do retorno do INEP, nunca alterada nem apagada, só substituída por uma escolha nova.");

            migrationBuilder.CreateIndex(
                name: "ix_ocorrencias_da_importacao_conflito",
                schema: "selecao",
                table: "ocorrencias_da_importacao",
                columns: new[] { "importacao_id", "inscricao_id" },
                filter: "tipo = 'CONFLITO'");

            migrationBuilder.CreateIndex(
                name: "ix_avaliacoes_do_conflito_linha_ocorrencia",
                schema: "selecao",
                table: "avaliacoes_do_conflito",
                columns: new[] { "linha_do_conflito_id", "ocorrencia_id" });

            migrationBuilder.CreateIndex(
                name: "ix_decisoes_do_conflito_do_inep_linha_curso",
                schema: "selecao",
                table: "decisoes_do_conflito_do_inep",
                columns: new[] { "linha_do_conflito_id", "oferta_curso_id" });

            migrationBuilder.CreateIndex(
                name: "ix_decisoes_do_conflito_do_inep_linha_ocorrencia",
                schema: "selecao",
                table: "decisoes_do_conflito_do_inep",
                columns: new[] { "linha_do_conflito_id", "ocorrencia_id" });

            migrationBuilder.CreateIndex(
                name: "ix_decisoes_do_conflito_do_inep_ocorrencia_curso",
                schema: "selecao",
                table: "decisoes_do_conflito_do_inep",
                columns: new[] { "ocorrencia_id", "oferta_curso_id" });

            migrationBuilder.CreateIndex(
                name: "ux_decisoes_do_conflito_do_inep_primeira",
                schema: "selecao",
                table: "decisoes_do_conflito_do_inep",
                columns: new[] { "ocorrencia_id", "oferta_curso_id" },
                unique: true,
                filter: "substitui_id IS NULL");

            migrationBuilder.CreateIndex(
                name: "ux_decisoes_do_conflito_do_inep_substitui",
                schema: "selecao",
                table: "decisoes_do_conflito_do_inep",
                columns: new[] { "substitui_id", "ocorrencia_id", "oferta_curso_id" },
                unique: true,
                filter: "substitui_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_linhas_do_conflito_do_retorno_ocorrencia_numero",
                schema: "selecao",
                table: "linhas_do_conflito_do_retorno",
                columns: new[] { "ocorrencia_id", "numero_da_linha" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_notas_da_linha_do_conflito_linha_area",
                schema: "selecao",
                table: "notas_da_linha_do_conflito",
                columns: new[] { "linha_do_conflito_id", "area_codigo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "decisoes_do_conflito_do_inep",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "notas_da_linha_do_conflito",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "avaliacoes_do_conflito",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "linhas_do_conflito_do_retorno",
                schema: "selecao");

            migrationBuilder.DropIndex(
                name: "ix_ocorrencias_da_importacao_conflito",
                schema: "selecao",
                table: "ocorrencias_da_importacao");
        }
    }
}
