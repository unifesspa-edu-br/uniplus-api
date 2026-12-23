using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaPareceresEDevolucoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "parecer_vigente_id",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                type: "uuid",
                nullable: true,
                comment: "Parecer que vale, assinado por quem avalia agora, vazio enquanto o cadastro está em análise ou depois de devolvido.");

            migrationBuilder.CreateTable(
                name: "pareceres_da_banca",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do parecer."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Avaliação a que o parecer pertence."),
                    atribuicao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Atribuição pela qual quem assina tinha o cadastro."),
                    designacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Designação de quem assina o parecer."),
                    numero = table.Column<int>(type: "integer", nullable: false, comment: "Ordem do parecer entre os da mesma avaliação, começando em 1."),
                    parecer_substituido_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Parecer da mesma avaliação que este substitui, vazio no primeiro."),
                    registrado_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem assina o parecer."),
                    registrado_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem assina o parecer."),
                    registrado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que o parecer foi registrado."),
                    conteudo_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Resultado, motivo favorável e texto do aceite, guardados cifrados."),
                    marcacoes_cifradas = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Chave e resposta de cada item da lista de conferência da banca, guardadas cifradas.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pareceres_da_banca", x => x.id);
                    table.UniqueConstraint("uq_pareceres_da_banca_avaliacao", x => new { x.id, x.avaliacao_id });
                    table.UniqueConstraint("uq_pareceres_da_banca_avaliacao_designacao", x => new { x.id, x.avaliacao_id, x.designacao_id });
                    table.CheckConstraint("ck_pareceres_da_banca_cifra", "octet_length(conteudo_cifrado) > 0 AND octet_length(conteudo_cifrado) <= 16384");
                    table.CheckConstraint("ck_pareceres_da_banca_marcacoes_cifra", "octet_length(marcacoes_cifradas) > 0 AND octet_length(marcacoes_cifradas) <= 65536");
                    table.CheckConstraint("ck_pareceres_da_banca_numero", "numero >= 1");
                    table.CheckConstraint("ck_pareceres_da_banca_primeiro", "(numero = 1) = (parecer_substituido_id IS NULL)");
                    table.CheckConstraint("ck_pareceres_da_banca_substituido", "parecer_substituido_id <> id");
                    table.ForeignKey(
                        name: "fk_pareceres_da_banca_atribuicao",
                        columns: x => new { x.atribuicao_id, x.avaliacao_id, x.designacao_id },
                        principalSchema: "selecao",
                        principalTable: "atribuicoes_da_avaliacao",
                        principalColumns: new[] { "id", "avaliacao_id", "designacao_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pareceres_da_banca_substituido",
                        columns: x => new { x.parecer_substituido_id, x.avaliacao_id },
                        principalSchema: "selecao",
                        principalTable: "pareceres_da_banca",
                        principalColumns: new[] { "id", "avaliacao_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Pareceres de quem avalia sobre os documentos de cada cadastro, inclusive os substituídos. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "devolucoes_da_avaliacao",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da devolução."),
                    avaliacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Avaliação devolvida."),
                    parecer_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Parecer da mesma avaliação que valia até a devolução."),
                    devolvida_por_emissor = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Emissor da conta de quem devolveu."),
                    devolvida_por_conta_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Conta de quem devolveu."),
                    devolvida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, comment: "Instante em que o cadastro foi devolvido."),
                    justificativa_cifrada = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Justificativa de quem devolveu, guardada cifrada.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_devolucoes_da_avaliacao", x => x.id);
                    table.CheckConstraint("ck_devolucoes_da_avaliacao_cifra", "octet_length(justificativa_cifrada) > 0 AND octet_length(justificativa_cifrada) <= 2800");
                    table.ForeignKey(
                        name: "fk_devolucoes_da_avaliacao_parecer",
                        columns: x => new { x.parecer_id, x.avaliacao_id },
                        principalSchema: "selecao",
                        principalTable: "pareceres_da_banca",
                        principalColumns: new[] { "id", "avaliacao_id" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Devoluções de cadastros concluídos para nova análise. Só recebe inclusão.");

            migrationBuilder.CreateTable(
                name: "itens_do_parecer",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da decisão sobre o documento."),
                    parecer_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Parecer a que a decisão pertence."),
                    comprovante_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Comprovante do envio que foi analisado."),
                    exigencia_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Exigência de documento decidida, da versão da configuração que o encaminhamento segue, sem chave estrangeira."),
                    ocorrencia_id = table.Column<string>(type: "text", nullable: true, comment: "Referência da pessoa da família no formulário, vazia quando a exigência é da própria pessoa candidata."),
                    conteudo_cifrado = table.Column<byte[]>(type: "bytea", nullable: false, comment: "Resultado, motivo, itens do edital, texto e quantidade e SHA-256 do conjunto de arquivos analisados, guardados cifrados.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_itens_do_parecer", x => x.id);
                    table.CheckConstraint("ck_itens_do_parecer_cifra", "octet_length(conteudo_cifrado) > 0 AND octet_length(conteudo_cifrado) <= 16384");
                    table.ForeignKey(
                        name: "fk_itens_do_parecer_comprovante",
                        column: x => x.comprovante_id,
                        principalSchema: "selecao",
                        principalTable: "comprovantes_inscricao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_itens_do_parecer_parecer",
                        column: x => x.parecer_id,
                        principalSchema: "selecao",
                        principalTable: "pareceres_da_banca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Decisão de cada parecer sobre cada documento do cadastro. Só recebe inclusão.");

            migrationBuilder.CreateIndex(
                name: "ix_avaliacoes_da_convocacao_parecer_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                columns: new[] { "parecer_vigente_id", "id", "designacao_id" },
                filter: "parecer_vigente_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_avaliacoes_da_convocacao_parecer_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                sql: "parecer_vigente_id IS NULL OR atribuicao_vigente_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_devolucoes_da_avaliacao_avaliacao",
                schema: "selecao",
                table: "devolucoes_da_avaliacao",
                column: "avaliacao_id");

            migrationBuilder.CreateIndex(
                name: "ux_devolucoes_da_avaliacao_parecer",
                schema: "selecao",
                table: "devolucoes_da_avaliacao",
                columns: new[] { "parecer_id", "avaliacao_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_itens_do_parecer_comprovante",
                schema: "selecao",
                table: "itens_do_parecer",
                column: "comprovante_id");

            migrationBuilder.CreateIndex(
                name: "ux_itens_do_parecer_exigencia_ocorrencia",
                schema: "selecao",
                table: "itens_do_parecer",
                columns: new[] { "parecer_id", "exigencia_id", "ocorrencia_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_pareceres_da_banca_atribuicao",
                schema: "selecao",
                table: "pareceres_da_banca",
                columns: new[] { "atribuicao_id", "avaliacao_id", "designacao_id" });

            migrationBuilder.CreateIndex(
                name: "ux_pareceres_da_banca_avaliacao_numero",
                schema: "selecao",
                table: "pareceres_da_banca",
                columns: new[] { "avaliacao_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_pareceres_da_banca_substituido",
                schema: "selecao",
                table: "pareceres_da_banca",
                columns: new[] { "parecer_substituido_id", "avaliacao_id" },
                unique: true,
                filter: "parecer_substituido_id IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_avaliacoes_da_convocacao_parecer_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao",
                columns: new[] { "parecer_vigente_id", "id", "designacao_id" },
                principalSchema: "selecao",
                principalTable: "pareceres_da_banca",
                principalColumns: new[] { "id", "avaliacao_id", "designacao_id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_avaliacoes_da_convocacao_parecer_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.DropTable(
                name: "devolucoes_da_avaliacao",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "itens_do_parecer",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "pareceres_da_banca",
                schema: "selecao");

            migrationBuilder.DropIndex(
                name: "ix_avaliacoes_da_convocacao_parecer_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_avaliacoes_da_convocacao_parecer_vigente",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");

            migrationBuilder.DropColumn(
                name: "parecer_vigente_id",
                schema: "selecao",
                table: "avaliacoes_da_convocacao");
        }
    }
}
