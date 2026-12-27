using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class SeparaAOrigemDeImportacaoDaNota : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("LOCK TABLE selecao.lancamentos_de_nota IN ACCESS EXCLUSIVE MODE");

            migrationBuilder.AlterColumn<Guid>(
                name: "etapa_processo_id",
                schema: "selecao",
                table: "lancamentos_de_nota",
                type: "uuid",
                nullable: false,
                comment: "Identificador da etapa à qual pertence a nota.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldComment: "A etapa do lote, repetida para ler o lançamento sem o lote; a chave estrangeira composta com o lote impede que divirja.");

            migrationBuilder.AddColumn<string>(
                name: "tipo_de_origem",
                schema: "selecao",
                table: "lancamentos_de_nota",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "IMPORTACAO",
                comment: "Tipo de origem do lançamento. Código: IMPORTACAO.");

            migrationBuilder.AddUniqueConstraint(
                name: "ak_lancamentos_de_nota_origem",
                schema: "selecao",
                table: "lancamentos_de_nota",
                columns: new[] { "id", "tipo_de_origem", "inscricao_id", "etapa_processo_id", "item_codigo" });

            migrationBuilder.CreateTable(
                name: "origens_importacao_nota",
                schema: "selecao",
                columns: table => new
                {
                    lancamento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do lançamento da nota."),
                    tipo_de_origem = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, comment: "Tipo de origem do lançamento. Código: IMPORTACAO."),
                    importacao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da importação."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da inscrição."),
                    etapa_processo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da etapa."),
                    item_codigo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, comment: "Área do ENEM.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_origens_importacao_nota", x => x.lancamento_id);
                    table.CheckConstraint("ck_origens_importacao_nota_tipo", "tipo_de_origem = 'IMPORTACAO'");
                    table.ForeignKey(
                        name: "fk_origens_importacao_nota_importacao",
                        columns: x => new { x.importacao_id, x.etapa_processo_id },
                        principalSchema: "selecao",
                        principalTable: "importacoes_de_notas_do_enem",
                        principalColumns: new[] { "id", "etapa_processo_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_origens_importacao_nota_inscrito",
                        columns: x => new { x.importacao_id, x.inscricao_id },
                        principalSchema: "selecao",
                        principalTable: "inscritos_da_importacao",
                        principalColumns: new[] { "importacao_id", "inscricao_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_origens_importacao_nota_lancamento",
                        columns: x => new { x.lancamento_id, x.tipo_de_origem, x.inscricao_id, x.etapa_processo_id, x.item_codigo },
                        principalSchema: "selecao",
                        principalTable: "lancamentos_de_nota",
                        principalColumns: new[] { "id", "tipo_de_origem", "inscricao_id", "etapa_processo_id", "item_codigo" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Origem dos lançamentos de nota feitos por importação.");

            migrationBuilder.CreateIndex(
                name: "ix_origens_importacao_nota_importacao_etapa",
                schema: "selecao",
                table: "origens_importacao_nota",
                columns: new[] { "importacao_id", "etapa_processo_id" });

            migrationBuilder.CreateIndex(
                name: "ux_origens_importacao_nota_importacao_inscricao_item",
                schema: "selecao",
                table: "origens_importacao_nota",
                columns: new[] { "importacao_id", "inscricao_id", "item_codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_origens_importacao_nota_lancamento",
                schema: "selecao",
                table: "origens_importacao_nota",
                columns: new[] { "lancamento_id", "tipo_de_origem", "inscricao_id", "etapa_processo_id", "item_codigo" },
                unique: true);

            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'selecao'
                               AND table_name = 'lancamentos_de_nota' AND column_name = 'importacao_id') THEN
                        INSERT INTO selecao.origens_importacao_nota
                            (lancamento_id, tipo_de_origem, importacao_id, inscricao_id, etapa_processo_id, item_codigo)
                        SELECT id, tipo_de_origem, importacao_id, inscricao_id, etapa_processo_id, item_codigo
                        FROM selecao.lancamentos_de_nota
                        ON CONFLICT (lancamento_id) DO NOTHING;
                        IF (SELECT count(*) FROM selecao.lancamentos_de_nota) <>
                           (SELECT count(*) FROM selecao.origens_importacao_nota)
                           OR EXISTS (
                               SELECT 1 FROM selecao.lancamentos_de_nota l
                               FULL JOIN selecao.origens_importacao_nota o ON o.lancamento_id = l.id
                               WHERE l.id IS NULL OR o.lancamento_id IS NULL OR
                                   (l.tipo_de_origem, l.importacao_id, l.inscricao_id, l.etapa_processo_id, l.item_codigo)
                                   IS DISTINCT FROM
                                   (o.tipo_de_origem, o.importacao_id, o.inscricao_id, o.etapa_processo_id, o.item_codigo)
                           ) THEN
                            RAISE EXCEPTION 'A origem das notas diverge dos lançamentos.';
                        END IF;
                    END IF;
                END $$;
                """);
            migrationBuilder.Sql("ALTER TABLE selecao.lancamentos_de_nota ALTER COLUMN tipo_de_origem DROP DEFAULT");
            migrationBuilder.AddCheckConstraint(
                name: "ck_lancamentos_de_nota_tipo_de_origem", schema: "selecao",
                table: "lancamentos_de_nota", sql: "tipo_de_origem IN ('IMPORTACAO')");
            migrationBuilder.DropForeignKey(name: "fk_lancamentos_de_nota_importacao_de_notas_do_enem", schema: "selecao", table: "lancamentos_de_nota");
            migrationBuilder.DropForeignKey(name: "fk_lancamentos_de_nota_inscrito_da_importacao", schema: "selecao", table: "lancamentos_de_nota");
            migrationBuilder.DropIndex(name: "ix_lancamentos_de_nota_importacao_id_etapa_processo_id", schema: "selecao", table: "lancamentos_de_nota");
            migrationBuilder.DropIndex(name: "ux_lancamentos_de_nota_importacao_inscricao_item", schema: "selecao", table: "lancamentos_de_nota");
            migrationBuilder.DropColumn(name: "importacao_id", schema: "selecao", table: "lancamentos_de_nota");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // A origem separada deve ser preservada.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    RAISE EXCEPTION 'A volta não é feita porque os lançamentos já estão com a origem separada; corrija com uma migration nova.';
                END $$;
                """);
        }
    }
}
