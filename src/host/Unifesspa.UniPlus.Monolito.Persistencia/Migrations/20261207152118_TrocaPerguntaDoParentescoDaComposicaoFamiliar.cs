using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public partial class TrocaPerguntaDoParentescoDaComposicaoFamiliar : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        TrocarRotulo(migrationBuilder, "Parentesco com você", "Vínculo com você");

    // O Down também reverte rótulos novos que já existiam antes do Up.
    protected override void Down(MigrationBuilder migrationBuilder) =>
        TrocarRotulo(migrationBuilder, "Vínculo com você", "Parentesco com você");

    private static void TrocarRotulo(MigrationBuilder migrationBuilder, string anterior, string novo)
    {
        migrationBuilder.Sql(SqlDaTroca("configuracao.modelos_formulario", "conteudo", "", "", anterior, novo, incrementarRevisao: false));
        migrationBuilder.Sql(SqlDaTroca("selecao.rascunhos_processos_seletivos", "documento",
            "CROSS JOIN LATERAL jsonb_array_elements(CASE WHEN jsonb_typeof(m.documento -> 'formularios') = 'array' THEN m.documento -> 'formularios' ELSE '[]'::jsonb END) WITH ORDINALITY f(formulario, ordem)",
            "'formularios', (f.ordem - 1)::text, ", anterior, novo, incrementarRevisao: true));
    }

    private static string SqlDaTroca(string tabela, string coluna, string formularios, string caminhoFormulario, string anterior, string novo, bool incrementarRevisao)
    {
        string origemGrupos = caminhoFormulario.Length == 0 ? $"m.{coluna}" : "f.formulario";
        string revisao = incrementarRevisao ? ", revisao = m.revisao + 1" : "";
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, ModeloSqlDaTroca,
            caminhoFormulario, tabela, formularios, origemGrupos, anterior, coluna, novo, revisao);
    }

    private const string ModeloSqlDaTroca = """
            WITH RECURSIVE caminhos AS (
                SELECT m.id, ARRAY[{0}'grupos', (g.ordem - 1)::text, 'subitens', (i.ordem - 1)::text, 'rotulo'] AS caminho
                FROM {1} m
                {2}
                CROSS JOIN LATERAL jsonb_array_elements(CASE WHEN jsonb_typeof({3} -> 'grupos') = 'array' THEN {3} -> 'grupos' ELSE '[]'::jsonb END) WITH ORDINALITY g(grupo, ordem)
                CROSS JOIN LATERAL jsonb_array_elements(CASE WHEN jsonb_typeof(g.grupo -> 'subitens') = 'array' THEN g.grupo -> 'subitens' ELSE '[]'::jsonb END) WITH ORDINALITY i(item, ordem)
                WHERE i.item ->> 'codigoDoDado' = 'PARENTESCO_MEMBRO_FAMILIA' AND i.item ->> 'rotulo' = '{4}'
            ), numerados AS (
                SELECT id, caminho, row_number() OVER (PARTITION BY id ORDER BY caminho) AS numero FROM caminhos
            ), alterados AS (
                SELECT m.id, m.{5} AS original, m.{5} AS conteudo, 0::bigint AS numero FROM {1} m
                WHERE EXISTS (SELECT 1 FROM caminhos c WHERE c.id = m.id)
                UNION ALL
                SELECT a.id, a.original, jsonb_set(a.conteudo, n.caminho, to_jsonb('{6}'::text)), n.numero
                FROM alterados a JOIN numerados n ON n.id = a.id AND n.numero = a.numero + 1
            ), finais AS (
                SELECT DISTINCT ON (id) id, original, conteudo FROM alterados ORDER BY id, numero DESC
            )
            UPDATE {1} m SET {5} = f.conteudo{7}
            FROM finais f WHERE m.id = f.id AND m.{5} = f.original AND m.{5} IS DISTINCT FROM f.conteudo;
            """;
}
