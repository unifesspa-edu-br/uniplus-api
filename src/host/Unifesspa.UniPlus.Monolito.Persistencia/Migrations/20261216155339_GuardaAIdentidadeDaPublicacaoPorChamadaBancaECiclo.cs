using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class GuardaAIdentidadeDaPublicacaoPorChamadaBancaECiclo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "aceita_identidade_com_contexto",
                schema: "selecao",
                table: "atos_do_processo",
                type: "boolean",
                nullable: false,
                computedColumnSql: "ato_corrigido_id IS NULL AND item_do_edital IS NULL AND ciclo_do_item IS NULL AND publicacao_substituida_id IS NULL",
                stored: true,
                comment: "Indica se o ato original aceita uma publicação com contexto.");

            migrationBuilder.AddUniqueConstraint(
                name: "uq_versoes_configuracao_id_processo",
                schema: "selecao",
                table: "versoes_configuracao",
                columns: new[] { "id", "processo_seletivo_id" });

            migrationBuilder.AddUniqueConstraint(
                name: "uq_bancas_id_processo",
                schema: "selecao",
                table: "bancas",
                columns: new[] { "id", "processo_seletivo_id" });

            migrationBuilder.CreateTable(
                name: "preliminares_do_definitivo",
                schema: "selecao",
                columns: table => new
                {
                    ato_preliminar_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Ato da publicação preliminar que compõe o definitivo."),
                    ato_definitivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Ato da publicação definitiva."),
                    chamada_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Chamada das publicações."),
                    papel_do_definitivo = table.Column<string>(type: "text", nullable: true, computedColumnSql: "'DEFINITIVO'::text", stored: true, comment: "Papel exigido da publicação definitiva."),
                    papel_do_preliminar = table.Column<string>(type: "text", nullable: true, computedColumnSql: "'PRELIMINAR'::text", stored: true, comment: "Papel exigido da publicação preliminar."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo das publicações.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_preliminares_do_definitivo", x => new { x.ato_definitivo_id, x.ato_preliminar_id });
                    table.ForeignKey(
                        name: "fk_preliminares_do_definitivo_ato_do_processo",
                        column: x => x.ato_definitivo_id,
                        principalSchema: "selecao",
                        principalTable: "atos_do_processo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Preliminares que compõem a publicação definitiva.");

            migrationBuilder.CreateTable(
                name: "publicacoes_com_contexto",
                schema: "selecao",
                columns: table => new
                {
                    ato_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Ato que publicou o item."),
                    item_do_edital = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false, comment: "Identidade do item na versão do edital."),
                    chamada_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Chamada da publicação, identificada por valor."),
                    versao_configuracao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Versão da configuração que rege a chamada."),
                    banca_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Banca que publica o item; nula na publicação consolidada."),
                    ciclo = table.Column<int>(type: "integer", nullable: false, comment: "Número do ciclo da publicação, a partir de um."),
                    antecessora_ato_id = table.Column<Guid>(type: "uuid", nullable: true, comment: "Ato da publicação original do ciclo anterior."),
                    ato_original_com_contexto = table.Column<bool>(type: "boolean", nullable: false, computedColumnSql: "true", stored: true, comment: "Exige que o ato seja original e aceite contexto."),
                    ciclo_da_antecessora = table.Column<int>(type: "integer", nullable: false, computedColumnSql: "ciclo - 1", stored: true, comment: "Ciclo da publicação anterior."),
                    papel_do_item = table.Column<string>(type: "text", nullable: true, computedColumnSql: "split_part(item_do_edital, '|', 3)", stored: true, comment: "Papel declarado na identidade do item."),
                    processo_seletivo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Processo seletivo da publicação."),
                    publicada_por_banca = table.Column<bool>(type: "boolean", nullable: false, computedColumnSql: "banca_id IS NOT NULL", stored: true, comment: "Indica se a publicação é por banca."),
                    tipo_de_ato_do_item = table.Column<string>(type: "text", nullable: true, computedColumnSql: "split_part(item_do_edital, '|', 2)", stored: true, comment: "Tipo de ato declarado na identidade do item.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_publicacoes_com_contexto", x => x.ato_id);
                    table.CheckConstraint("ck_publicacoes_com_contexto_antecessora", "(antecessora_ato_id IS NOT NULL) = (ciclo > 1)");
                    table.CheckConstraint("ck_publicacoes_com_contexto_chave_do_item", "item_do_edital ~ '^(fase:|etapa:)[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\\|[^|[:space:]]+\\|(PRELIMINAR|DEFINITIVO)$'");
                    table.CheckConstraint("ck_publicacoes_com_contexto_ciclo_minimo", "ciclo >= 1");
                    table.CheckConstraint("ck_publicacoes_com_contexto_sem_autorreferencia", "antecessora_ato_id IS NULL OR antecessora_ato_id <> ato_id");
                    table.ForeignKey(
                        name: "fk_publicacoes_com_contexto_ato_do_processo",
                        column: x => x.ato_id,
                        principalSchema: "selecao",
                        principalTable: "atos_do_processo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "Publicações de itens do edital identificadas por chamada, ciclo e banca.");

            migrationBuilder.CreateIndex(
                name: "ux_atos_do_processo_alvo_do_contexto",
                schema: "selecao",
                table: "atos_do_processo",
                columns: new[] { "id", "processo_seletivo_id", "tipo_codigo", "aceita_identidade_com_contexto" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_preliminares_do_definitivo_ato_preliminar_id",
                schema: "selecao",
                table: "preliminares_do_definitivo",
                column: "ato_preliminar_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "preliminares_do_definitivo",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "publicacoes_com_contexto",
                schema: "selecao");

            migrationBuilder.DropUniqueConstraint(
                name: "uq_versoes_configuracao_id_processo",
                schema: "selecao",
                table: "versoes_configuracao");

            migrationBuilder.DropUniqueConstraint(
                name: "uq_bancas_id_processo",
                schema: "selecao",
                table: "bancas");

            migrationBuilder.DropIndex(
                name: "ux_atos_do_processo_alvo_do_contexto",
                schema: "selecao",
                table: "atos_do_processo");

            migrationBuilder.DropColumn(
                name: "aceita_identidade_com_contexto",
                schema: "selecao",
                table: "atos_do_processo");
        }
    }
}
