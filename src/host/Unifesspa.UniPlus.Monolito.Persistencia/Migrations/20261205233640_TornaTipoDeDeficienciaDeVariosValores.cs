using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public partial class TornaTipoDeDeficienciaDeVariosValores : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
            UPDATE configuracao.dados_do_candidato
            SET quantidade_de_valores = 'VARIOS_VALORES'
            WHERE codigo = 'TIPO_DEFICIENCIA' AND quantidade_de_valores = 'VALOR_UNICO';

            UPDATE configuracao.dados_do_candidato SET nome = 'Tipos de deficiência'
            WHERE codigo = 'TIPO_DEFICIENCIA' AND nome = 'Tipo de deficiência';

            UPDATE configuracao.dados_do_candidato SET descricao = 'Tipos de deficiência do candidato com deficiência, entre os do cadastro de tipos de deficiência.'
            WHERE codigo = 'TIPO_DEFICIENCIA' AND descricao = 'Tipo de deficiência do candidato com deficiência, entre os do cadastro de tipos de deficiência.';

            WITH RECURSIVE caminhos AS (
                SELECT m.id, ARRAY['itens', (i.ordem - 1)::text] AS caminho
                FROM configuracao.modelos_formulario m
                CROSS JOIN LATERAL jsonb_array_elements(m.conteudo -> 'itens') WITH ORDINALITY i(item, ordem)
                WHERE i.item ->> 'codigoDoDado' = 'TIPO_DEFICIENCIA'
                UNION ALL
                SELECT m.id, ARRAY['grupos', (g.ordem - 1)::text, 'subitens', (i.ordem - 1)::text]
                FROM configuracao.modelos_formulario m
                CROSS JOIN LATERAL jsonb_array_elements(m.conteudo -> 'grupos') WITH ORDINALITY g(grupo, ordem)
                CROSS JOIN LATERAL jsonb_array_elements(g.grupo -> 'subitens') WITH ORDINALITY i(item, ordem)
                WHERE i.item ->> 'codigoDoDado' = 'TIPO_DEFICIENCIA'
            ), numerados AS (
                SELECT id, caminho, row_number() OVER (PARTITION BY id ORDER BY caminho) AS numero FROM caminhos
            ), alterados AS (
                SELECT m.id, m.conteudo, 0::bigint AS numero FROM configuracao.modelos_formulario m
                WHERE EXISTS (SELECT 1 FROM caminhos c WHERE c.id = m.id)
                UNION ALL
                SELECT a.id, jsonb_set(a.conteudo, n.caminho,
                    item || jsonb_build_object('tipoDeCampo', 'ESCOLHA_MULTIPLA',
                        'rotulo', CASE WHEN item ->> 'rotulo' = 'Tipo de deficiência' THEN to_jsonb('Quais são os seus tipos de deficiência?'::text) ELSE item -> 'rotulo' END,
                        'ajuda', CASE WHEN item -> 'ajuda' = 'null'::jsonb THEN to_jsonb('Marque todos os que se aplicam a você. Quem tem deficiência múltipla marca cada uma delas.'::text) ELSE item -> 'ajuda' END)), n.numero
                FROM alterados a JOIN numerados n ON n.id = a.id AND n.numero = a.numero + 1
                CROSS JOIN LATERAL (SELECT a.conteudo #> n.caminho AS item) campo
            ), finais AS (
                SELECT DISTINCT ON (id) id, conteudo FROM alterados ORDER BY id, numero DESC
            )
            UPDATE configuracao.modelos_formulario m SET conteudo = f.conteudo
            FROM finais f WHERE m.id = f.id AND m.conteudo IS DISTINCT FROM f.conteudo;
            """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
            UPDATE configuracao.dados_do_candidato
            SET quantidade_de_valores = 'VALOR_UNICO'
            WHERE codigo = 'TIPO_DEFICIENCIA' AND quantidade_de_valores = 'VARIOS_VALORES';

            UPDATE configuracao.dados_do_candidato SET nome = 'Tipo de deficiência'
            WHERE codigo = 'TIPO_DEFICIENCIA' AND nome = 'Tipos de deficiência';

            UPDATE configuracao.dados_do_candidato SET descricao = 'Tipo de deficiência do candidato com deficiência, entre os do cadastro de tipos de deficiência.'
            WHERE codigo = 'TIPO_DEFICIENCIA' AND descricao = 'Tipos de deficiência do candidato com deficiência, entre os do cadastro de tipos de deficiência.';

            WITH RECURSIVE caminhos AS (
                SELECT m.id, ARRAY['itens', (i.ordem - 1)::text] AS caminho
                FROM configuracao.modelos_formulario m
                CROSS JOIN LATERAL jsonb_array_elements(m.conteudo -> 'itens') WITH ORDINALITY i(item, ordem)
                WHERE i.item ->> 'codigoDoDado' = 'TIPO_DEFICIENCIA' AND i.item ->> 'tipoDeCampo' = 'ESCOLHA_MULTIPLA'
                UNION ALL
                SELECT m.id, ARRAY['grupos', (g.ordem - 1)::text, 'subitens', (i.ordem - 1)::text]
                FROM configuracao.modelos_formulario m
                CROSS JOIN LATERAL jsonb_array_elements(m.conteudo -> 'grupos') WITH ORDINALITY g(grupo, ordem)
                CROSS JOIN LATERAL jsonb_array_elements(g.grupo -> 'subitens') WITH ORDINALITY i(item, ordem)
                WHERE i.item ->> 'codigoDoDado' = 'TIPO_DEFICIENCIA' AND i.item ->> 'tipoDeCampo' = 'ESCOLHA_MULTIPLA'
            ), numerados AS (
                SELECT id, caminho, row_number() OVER (PARTITION BY id ORDER BY caminho) AS numero FROM caminhos
            ), alterados AS (
                SELECT m.id, m.conteudo, 0::bigint AS numero FROM configuracao.modelos_formulario m
                WHERE EXISTS (SELECT 1 FROM caminhos c WHERE c.id = m.id)
                UNION ALL
                SELECT a.id, jsonb_set(a.conteudo, n.caminho,
                    item || jsonb_build_object('tipoDeCampo', 'ESCOLHA_UNICA',
                        'rotulo', CASE WHEN item ->> 'rotulo' = 'Quais são os seus tipos de deficiência?' THEN to_jsonb('Tipo de deficiência'::text) ELSE item -> 'rotulo' END,
                        'ajuda', CASE WHEN item ->> 'ajuda' = 'Marque todos os que se aplicam a você. Quem tem deficiência múltipla marca cada uma delas.' THEN 'null'::jsonb ELSE item -> 'ajuda' END)), n.numero
                FROM alterados a JOIN numerados n ON n.id = a.id AND n.numero = a.numero + 1
                CROSS JOIN LATERAL (SELECT a.conteudo #> n.caminho AS item) campo
            ), finais AS (
                SELECT DISTINCT ON (id) id, conteudo FROM alterados ORDER BY id, numero DESC
            )
            UPDATE configuracao.modelos_formulario m SET conteudo = f.conteudo
            FROM finais f WHERE m.id = f.id AND m.conteudo IS DISTINCT FROM f.conteudo;
            """);
}
