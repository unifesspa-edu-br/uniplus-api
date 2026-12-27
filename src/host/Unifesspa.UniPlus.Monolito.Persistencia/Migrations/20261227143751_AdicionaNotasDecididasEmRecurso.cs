using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaNotasDecididasEmRecurso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_lancamentos_de_nota_tipo_de_origem",
                schema: "selecao",
                table: "lancamentos_de_nota");

            migrationBuilder.AlterTable(
                name: "lancamentos_de_nota",
                schema: "selecao",
                comment: "Uma nota de uma inscrição em uma área do ENEM, com sua situação. Os registros não são alterados ou excluídos.",
                oldComment: "Uma nota de uma inscrição em uma área do ENEM, com sua situação. Os registros não são alterados ou excluídos; a correção exige importar outro lote.");

            migrationBuilder.AlterTable(
                name: "avaliacoes_da_etapa",
                schema: "selecao",
                comment: "A nota da etapa de uma inscrição numa oferta de curso, apurada pelos pesos do grupo de área. A origem é a importação ou uma decisão de recurso. Os registros não são alterados ou excluídos. As áreas da importação ficam nos lançamentos; as reapuradas ficam na avaliação. A nota é a soma ponderada dividida pela soma dos pesos, sem arredondar.",
                oldComment: "A nota da etapa de uma inscrição numa oferta de curso concorrida (1ª ou 2ª opção), apurada pelos pesos do grupo de área do curso quando o lote foi importado. Os registros não são alterados ou excluídos; a avaliação vale com o lote. A nota por área está nos lançamentos do mesmo lote. Guarda também a soma ponderada e a soma dos pesos das cinco áreas, com as quais a nota foi calculada; a nota é a divisão das duas, sem arredondar.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_de_origem",
                schema: "selecao",
                table: "origens_importacao_nota",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                comment: "Tipo de origem do lançamento. Códigos: IMPORTACAO, DECISAO_DE_RECURSO.",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldComment: "Tipo de origem do lançamento. Código: IMPORTACAO.");

            migrationBuilder.AlterColumn<decimal>(
                name: "nota",
                schema: "selecao",
                table: "notas_da_linha_do_conflito",
                type: "numeric(8,4)",
                precision: 8,
                scale: 4,
                nullable: false,
                comment: "Nota da área do ENEM, de 0 a 1000 pontos, que vem zerada quando o candidato faltou à prova.",
                oldClrType: typeof(decimal),
                oldType: "numeric(7,3)",
                oldPrecision: 7,
                oldScale: 3,
                oldComment: "Nota da área do ENEM, de 0 a 1000 pontos, que vem zerada quando o candidato faltou à prova.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_de_origem",
                schema: "selecao",
                table: "lancamentos_de_nota",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                comment: "Tipo de origem do lançamento. Códigos: IMPORTACAO, DECISAO_DE_RECURSO.",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldComment: "Tipo de origem do lançamento. Código: IMPORTACAO.");

            migrationBuilder.AlterColumn<decimal>(
                name: "nota",
                schema: "selecao",
                table: "lancamentos_de_nota",
                type: "numeric(8,4)",
                precision: 8,
                scale: 4,
                nullable: false,
                comment: "Nota da área do ENEM, de zero a mil, com até quatro casas decimais.",
                oldClrType: typeof(decimal),
                oldType: "numeric(7,3)",
                oldPrecision: 7,
                oldScale: 3,
                oldComment: "Nota da área do ENEM, de zero a mil, com até três casas decimais.");

            migrationBuilder.AlterColumn<Guid>(
                name: "importacao_id",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                type: "uuid",
                nullable: true,
                comment: "Identificador da importação que originou a avaliação.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldComment: "Identificador da importação que originou a avaliação.");

            migrationBuilder.AlterColumn<Guid>(
                name: "etapa_processo_id",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                type: "uuid",
                nullable: false,
                comment: "A etapa avaliada; a chave estrangeira composta garante que seja a mesma da importação, quando houver.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldComment: "A etapa do lote, repetida para ler a avaliação sem o lote; a chave estrangeira composta com o lote impede que divirja.");

            migrationBuilder.AddColumn<string>(
                name: "areas_da_reapuracao",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                type: "jsonb",
                nullable: true,
                comment: "Notas e situações das cinco áreas apuradas por recurso. Não vão para log.");

            migrationBuilder.AddColumn<Guid>(
                name: "decisao_id",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                type: "uuid",
                nullable: true,
                comment: "Identificador da decisão de recurso que originou a avaliação.");

            migrationBuilder.AddColumn<string>(
                name: "edicao_codigo",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true,
                comment: "Código da edição do ENEM reapurada por recurso.");

            migrationBuilder.AddColumn<long>(
                name: "ordem_de_registro",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                comment: "Ordem atribuída pelo banco ao registro da avaliação.")
                .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn);

            migrationBuilder.CreateTable(
                name: "decisoes_com_nota_processadas",
                schema: "selecao",
                columns: table => new
                {
                    decisao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da decisão de recurso processada.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_decisoes_com_nota_processadas", x => x.decisao_id);
                    table.ForeignKey(
                        name: "fk_decisoes_com_nota_processadas_decisao",
                        column: x => x.decisao_id,
                        principalSchema: "selecao",
                        principalTable: "decisoes_de_recurso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Decisões de recurso com nota já processadas, favoráveis ou desfavoráveis.");

            migrationBuilder.CreateTable(
                name: "notas_da_proposta",
                schema: "selecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da nota."),
                    proposta_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Proposta que informa a nota."),
                    edicao_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Edição do ENEM."),
                    area_codigo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, comment: "Área de avaliação do ENEM."),
                    nota = table.Column<decimal>(type: "numeric(8,4)", precision: 8, scale: 4, nullable: false, comment: "Nota da área."),
                    situacao = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false, comment: "Situação da prova. Códigos: PRESENTE, AUSENTE.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notas_da_proposta", x => x.id);
                    table.CheckConstraint("ck_notas_da_proposta_area", "area_codigo IN ('REDACAO', 'CIENCIAS_DA_NATUREZA', 'CIENCIAS_HUMANAS', 'LINGUAGENS', 'MATEMATICA')");
                    table.CheckConstraint("ck_notas_da_proposta_ausente", "situacao <> 'AUSENTE' OR nota = 0");
                    table.CheckConstraint("ck_notas_da_proposta_edicao", "edicao_codigo <> ''");
                    table.CheckConstraint("ck_notas_da_proposta_nota", "nota BETWEEN 0 AND 1000");
                    table.CheckConstraint("ck_notas_da_proposta_situacao", "situacao IN ('PRESENTE', 'AUSENTE')");
                    table.ForeignKey(
                        name: "fk_notas_da_proposta_proposta",
                        column: x => x.proposta_id,
                        principalSchema: "selecao",
                        principalTable: "propostas_do_julgamento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Nota do ENEM informada na proposta, por edição e área.");

            migrationBuilder.CreateTable(
                name: "origens_decisao_nota",
                schema: "selecao",
                columns: table => new
                {
                    lancamento_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador do lançamento da nota."),
                    tipo_de_origem = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, comment: "Tipo de origem do lançamento. Códigos: IMPORTACAO, DECISAO_DE_RECURSO."),
                    decisao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da decisão de recurso."),
                    edicao_codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, comment: "Edição do ENEM."),
                    inscricao_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da inscrição."),
                    etapa_processo_id = table.Column<Guid>(type: "uuid", nullable: false, comment: "Identificador da etapa."),
                    item_codigo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, comment: "Área do ENEM.")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_origens_decisao_nota", x => x.lancamento_id);
                    table.CheckConstraint("ck_origens_decisao_nota_edicao", "edicao_codigo <> ''");
                    table.CheckConstraint("ck_origens_decisao_nota_tipo", "tipo_de_origem = 'DECISAO_DE_RECURSO'");
                    table.ForeignKey(
                        name: "fk_origens_decisao_nota_decisao",
                        column: x => x.decisao_id,
                        principalSchema: "selecao",
                        principalTable: "decisoes_de_recurso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_origens_decisao_nota_lancamento",
                        columns: x => new { x.lancamento_id, x.tipo_de_origem, x.inscricao_id, x.etapa_processo_id, x.item_codigo },
                        principalSchema: "selecao",
                        principalTable: "lancamentos_de_nota",
                        principalColumns: new[] { "id", "tipo_de_origem", "inscricao_id", "etapa_processo_id", "item_codigo" },
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "Origem dos lançamentos de nota feitos por decisão de recurso.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_lancamentos_de_nota_tipo_de_origem",
                schema: "selecao",
                table: "lancamentos_de_nota",
                sql: "tipo_de_origem IN ('IMPORTACAO', 'DECISAO_DE_RECURSO')");

            migrationBuilder.CreateIndex(
                name: "ux_avaliacoes_da_etapa_decisao_inscricao_oferta_edicao",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                columns: new[] { "decisao_id", "inscricao_id", "oferta_curso_id", "edicao_codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_avaliacoes_da_etapa_ordem_de_registro",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                column: "ordem_de_registro",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_avaliacoes_da_etapa_origem",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                sql: "(importacao_id IS NOT NULL AND decisao_id IS NULL AND edicao_codigo IS NULL AND areas_da_reapuracao IS NULL) OR (importacao_id IS NULL AND decisao_id IS NOT NULL AND edicao_codigo IS NOT NULL AND edicao_codigo <> '' AND areas_da_reapuracao IS NOT NULL AND situacao = 'APURADA')");

            migrationBuilder.CreateIndex(
                name: "ux_notas_da_proposta_edicao_area",
                schema: "selecao",
                table: "notas_da_proposta",
                columns: new[] { "proposta_id", "edicao_codigo", "area_codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_origens_decisao_nota_decisao_edicao_item",
                schema: "selecao",
                table: "origens_decisao_nota",
                columns: new[] { "decisao_id", "edicao_codigo", "item_codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_origens_decisao_nota_lancamento",
                schema: "selecao",
                table: "origens_decisao_nota",
                columns: new[] { "lancamento_id", "tipo_de_origem", "inscricao_id", "etapa_processo_id", "item_codigo" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_avaliacoes_da_etapa_decisao",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                column: "decisao_id",
                principalSchema: "selecao",
                principalTable: "decisoes_de_recurso",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_avaliacoes_da_etapa_decisao",
                schema: "selecao",
                table: "avaliacoes_da_etapa");

            migrationBuilder.DropTable(
                name: "decisoes_com_nota_processadas",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "notas_da_proposta",
                schema: "selecao");

            migrationBuilder.DropTable(
                name: "origens_decisao_nota",
                schema: "selecao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_lancamentos_de_nota_tipo_de_origem",
                schema: "selecao",
                table: "lancamentos_de_nota");

            migrationBuilder.DropIndex(
                name: "ux_avaliacoes_da_etapa_decisao_inscricao_oferta_edicao",
                schema: "selecao",
                table: "avaliacoes_da_etapa");

            migrationBuilder.DropIndex(
                name: "ux_avaliacoes_da_etapa_ordem_de_registro",
                schema: "selecao",
                table: "avaliacoes_da_etapa");

            migrationBuilder.DropCheckConstraint(
                name: "ck_avaliacoes_da_etapa_origem",
                schema: "selecao",
                table: "avaliacoes_da_etapa");

            migrationBuilder.DropColumn(
                name: "areas_da_reapuracao",
                schema: "selecao",
                table: "avaliacoes_da_etapa");

            migrationBuilder.DropColumn(
                name: "decisao_id",
                schema: "selecao",
                table: "avaliacoes_da_etapa");

            migrationBuilder.DropColumn(
                name: "edicao_codigo",
                schema: "selecao",
                table: "avaliacoes_da_etapa");

            migrationBuilder.DropColumn(
                name: "ordem_de_registro",
                schema: "selecao",
                table: "avaliacoes_da_etapa");

            migrationBuilder.AlterTable(
                name: "lancamentos_de_nota",
                schema: "selecao",
                comment: "Uma nota de uma inscrição em uma área do ENEM, com sua situação. Os registros não são alterados ou excluídos; a correção exige importar outro lote.",
                oldComment: "Uma nota de uma inscrição em uma área do ENEM, com sua situação. Os registros não são alterados ou excluídos.");

            migrationBuilder.AlterTable(
                name: "avaliacoes_da_etapa",
                schema: "selecao",
                comment: "A nota da etapa de uma inscrição numa oferta de curso concorrida (1ª ou 2ª opção), apurada pelos pesos do grupo de área do curso quando o lote foi importado. Os registros não são alterados ou excluídos; a avaliação vale com o lote. A nota por área está nos lançamentos do mesmo lote. Guarda também a soma ponderada e a soma dos pesos das cinco áreas, com as quais a nota foi calculada; a nota é a divisão das duas, sem arredondar.",
                oldComment: "A nota da etapa de uma inscrição numa oferta de curso, apurada pelos pesos do grupo de área. A origem é a importação ou uma decisão de recurso. Os registros não são alterados ou excluídos. As áreas da importação ficam nos lançamentos; as reapuradas ficam na avaliação. A nota é a soma ponderada dividida pela soma dos pesos, sem arredondar.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_de_origem",
                schema: "selecao",
                table: "origens_importacao_nota",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                comment: "Tipo de origem do lançamento. Código: IMPORTACAO.",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldComment: "Tipo de origem do lançamento. Códigos: IMPORTACAO, DECISAO_DE_RECURSO.");

            migrationBuilder.AlterColumn<decimal>(
                name: "nota",
                schema: "selecao",
                table: "notas_da_linha_do_conflito",
                type: "numeric(7,3)",
                precision: 7,
                scale: 3,
                nullable: false,
                comment: "Nota da área do ENEM, de 0 a 1000 pontos, que vem zerada quando o candidato faltou à prova.",
                oldClrType: typeof(decimal),
                oldType: "numeric(8,4)",
                oldPrecision: 8,
                oldScale: 4,
                oldComment: "Nota da área do ENEM, de 0 a 1000 pontos, que vem zerada quando o candidato faltou à prova.");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_de_origem",
                schema: "selecao",
                table: "lancamentos_de_nota",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                comment: "Tipo de origem do lançamento. Código: IMPORTACAO.",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldComment: "Tipo de origem do lançamento. Códigos: IMPORTACAO, DECISAO_DE_RECURSO.");

            migrationBuilder.AlterColumn<decimal>(
                name: "nota",
                schema: "selecao",
                table: "lancamentos_de_nota",
                type: "numeric(7,3)",
                precision: 7,
                scale: 3,
                nullable: false,
                comment: "Nota da área do ENEM, de zero a mil, com até três casas decimais.",
                oldClrType: typeof(decimal),
                oldType: "numeric(8,4)",
                oldPrecision: 8,
                oldScale: 4,
                oldComment: "Nota da área do ENEM, de zero a mil, com até quatro casas decimais.");

            migrationBuilder.AlterColumn<Guid>(
                name: "importacao_id",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                comment: "Identificador da importação que originou a avaliação.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true,
                oldComment: "Identificador da importação que originou a avaliação.");

            migrationBuilder.AlterColumn<Guid>(
                name: "etapa_processo_id",
                schema: "selecao",
                table: "avaliacoes_da_etapa",
                type: "uuid",
                nullable: false,
                comment: "A etapa do lote, repetida para ler a avaliação sem o lote; a chave estrangeira composta com o lote impede que divirja.",
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldComment: "A etapa avaliada; a chave estrangeira composta garante que seja a mesma da importação, quando houver.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_lancamentos_de_nota_tipo_de_origem",
                schema: "selecao",
                table: "lancamentos_de_nota",
                sql: "tipo_de_origem IN ('IMPORTACAO')");
        }
    }
}
