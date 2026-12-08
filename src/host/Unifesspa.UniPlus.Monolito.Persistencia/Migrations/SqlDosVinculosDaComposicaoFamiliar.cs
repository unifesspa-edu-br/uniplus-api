namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

internal static class SqlDosVinculosDaComposicaoFamiliar
{
    internal const string Up = """
        DO $migration$
        DECLARE
            problemas text[] := '{}';
            modelo record; indice integer; grupo jsonb; vinculo jsonb; novos jsonb;
            regra constant jsonb := '{"tipo":"OPCOES_PERMITIDAS","entradas":[{"quando":null,"valores":["AVO","BISNETO","CONJUGE_OU_COMPANHEIRO","CUNHADO","ENTEADO","FILHO","GENRO_OU_NORA","IRMAO","NAO_PARENTE","NETO","OUTRO_PARENTE","PADRASTO_OU_MADRASTA","PAI_OU_MAE","PRIMO","PROPRIO_CANDIDATO","RESPONSAVEL_LEGAL","SOBRINHO","SOGRO","TIO"]},{"quando":[[{"codigoDoDado":"MAIOR_IDADE_MEMBRO_FAMILIA","operador":"IGUAL","valor":false}]],"valores":["MENOR_SOB_GUARDA","MENOR_SOB_TUTELA"]},{"quando":[[{"codigoDoDado":"MAIOR_IDADE_MEMBRO_FAMILIA","operador":"IGUAL","valor":true}]],"valores":["PESSOA_SOB_CURATELA"]}]}';
            nascimento constant jsonb := '{"codigoDoDado":"DATA_NASCIMENTO_MEMBRO_FAMILIA","ordem":1,"paginaCodigo":null,"rotulo":"Data de nascimento","tipoDeCampo":"DATA","formato":null,"ajuda":null,"obrigatoriedade":{"tipo":"SEMPRE","predicado":null},"exibicao":null,"restricoes":[],"pedirConfirmacao":false,"impedimento":null}';
        BEGIN
            problemas := problemas || ARRAY(
                SELECT format('o rascunho "%s" (%s) cita um vínculo antigo, a guarda ou um dado derivado dela', r.nome, r.id)
                FROM selecao.rascunhos_processos_seletivos r
                WHERE r.documento::text ~ '"(FILHO_OU_ENTEADO|SOB_GUARDA_MEMBRO_FAMILIA)"'
                   OR EXISTS (SELECT 1 FROM configuracao.dados_do_candidato d
                              WHERE d.fonte_do_valor = 'RESUMO_DE_GRUPO:SOB_GUARDA_MEMBRO_FAMILIA'
                                AND r.documento::text ~ ('"' || d.codigo || '"'))
                ORDER BY r.nome, r.id);
            SELECT id, conteudo INTO modelo FROM configuracao.modelos_formulario
                WHERE codigo = 'PSR_MEDICINA_2027_HABILITACAO' FOR UPDATE;
            IF FOUND THEN
                SELECT g.ordem - 1, g.grupo INTO indice, grupo
                FROM jsonb_array_elements(CASE WHEN jsonb_typeof(modelo.conteudo->'grupos') = 'array'
                    THEN modelo.conteudo->'grupos' ELSE '[]'::jsonb END) WITH ORDINALITY g(grupo, ordem)
                WHERE g.grupo->'subitens' @> '[{"codigoDoDado":"PARENTESCO_MEMBRO_FAMILIA"}]';
                SELECT s INTO vinculo FROM jsonb_array_elements(grupo->'subitens') s
                    WHERE s->>'codigoDoDado' = 'PARENTESCO_MEMBRO_FAMILIA';
                IF grupo IS NULL THEN
                    problemas := problemas || 'o modelo de habilitação não tem a pergunta do vínculo na composição familiar'::text;
                ELSIF grupo->'subitens' @> '[{"codigoDoDado":"DATA_NASCIMENTO_MEMBRO_FAMILIA"}]' THEN
                    IF NOT (vinculo->'restricoes' = jsonb_build_array(regra)
                        AND NOT grupo->'subitens' @> '[{"codigoDoDado":"SOB_GUARDA_MEMBRO_FAMILIA"}]') THEN
                        problemas := problemas || 'o modelo de habilitação foi editado: a composição familiar já pergunta a data de nascimento'::text;
                    END IF;
                ELSIF vinculo->'restricoes' IS DISTINCT FROM '[]'::jsonb THEN
                    problemas := problemas || 'o modelo de habilitação foi editado: a pergunta do vínculo já tem regra de opções'::text;
                ELSE
                    novos := jsonb_build_array(nascimento, vinculo || jsonb_build_object('ordem', 2, 'restricoes', jsonb_build_array(regra)))
                        || (SELECT COALESCE(jsonb_agg(o.item || jsonb_build_object('ordem', 2 + o.posicao) ORDER BY o.posicao), '[]'::jsonb)
                            FROM (SELECT item, row_number() OVER (ORDER BY (item->>'ordem')::int) AS posicao
                                FROM jsonb_array_elements(grupo->'subitens') item
                                WHERE item->>'codigoDoDado' NOT IN ('PARENTESCO_MEMBRO_FAMILIA', 'SOB_GUARDA_MEMBRO_FAMILIA')) o);
                END IF;
                IF grupo IS NOT NULL AND jsonb_set(modelo.conteudo, ARRAY['grupos', indice::text, 'subitens'],
                    COALESCE(novos, (SELECT COALESCE(jsonb_agg(item ORDER BY ordem), '[]'::jsonb)
                        FROM jsonb_array_elements(grupo->'subitens') WITH ORDINALITY s(item, ordem)
                        WHERE item->>'codigoDoDado' <> 'SOB_GUARDA_MEMBRO_FAMILIA')))::text
                    ~ '"(SOB_GUARDA_MEMBRO_FAMILIA|FILHO_OU_ENTEADO)"' THEN
                    problemas := problemas || 'o modelo de habilitação ainda depende da pergunta de guarda ou do vínculo antigo'::text;
                END IF;
            END IF;
            IF cardinality(problemas) > 0 THEN
                RAISE EXCEPTION 'Os vínculos da composição familiar não foram atualizados: %', array_to_string(problemas, '; ');
            END IF;
            INSERT INTO configuracao.opcoes_dos_dados (id, dado_do_candidato_id, codigo, descricao, orientacao, ordem, ativo, created_at)
            SELECT v.id, d.id, v.codigo, v.descricao, v.orientacao, v.ordem, true, '2026-01-01 00:00:00+00'::timestamptz
            FROM configuracao.dados_do_candidato d CROSS JOIN (VALUES
                ('fa70d000-0000-7000-8000-000000000147'::uuid, 'FILHO', 'Filho(a)', NULL, 3),
                ('fa70d000-0000-7000-8000-000000000148'::uuid, 'ENTEADO', 'Enteado(a)', 'Filho ou filha do cônjuge ou companheiro(a) da pessoa candidata.', 5),
                ('fa70d000-0000-7000-8000-000000000157'::uuid, 'CUNHADO', 'Cunhado(a)', NULL, 11),
                ('fa70d000-0000-7000-8000-000000000152'::uuid, 'BISNETO', 'Bisneto(a)', NULL, 12),
                ('fa70d000-0000-7000-8000-000000000154'::uuid, 'TIO', 'Tio(a)', NULL, 13),
                ('fa70d000-0000-7000-8000-000000000155'::uuid, 'SOBRINHO', 'Sobrinho(a)', NULL, 14),
                ('fa70d000-0000-7000-8000-000000000156'::uuid, 'PRIMO', 'Primo(a)', NULL, 15),
                ('fa70d000-0000-7000-8000-000000000149'::uuid, 'MENOR_SOB_GUARDA', 'Menor sob guarda', 'Pessoa com menos de 18 anos que está sob a sua guarda ou a de alguém da família, por decisão judicial.', 17),
                ('fa70d000-0000-7000-8000-000000000150'::uuid, 'MENOR_SOB_TUTELA', 'Menor sob tutela', 'Pessoa com menos de 18 anos sob a tutela da pessoa candidata ou de alguém da família, por decisão judicial.', 18),
                ('fa70d000-0000-7000-8000-000000000153'::uuid, 'PESSOA_SOB_CURATELA', 'Pessoa sob curatela', 'Pessoa maior de idade sob a curatela da pessoa candidata ou de alguém da família, por decisão judicial.', 19),
                ('fa70d000-0000-7000-8000-000000000151'::uuid, 'RESPONSAVEL_LEGAL', 'Responsável legal (guardião(ã), tutor(a) ou curador(a))', 'Pessoa que tem a guarda, a tutela ou a curatela da pessoa candidata, por decisão judicial.', 20)
            ) AS v(id, codigo, descricao, orientacao, ordem) WHERE d.codigo = 'PARENTESCO_MEMBRO_FAMILIA'
            ON CONFLICT (dado_do_candidato_id, codigo) DO NOTHING;
            UPDATE configuracao.opcoes_dos_dados o SET ordem = v.ordem, ativo = v.ativo
            FROM configuracao.dados_do_candidato d, (VALUES
                ('PROPRIO_CANDIDATO', 0, true),
                ('CONJUGE_OU_COMPANHEIRO', 1, true),
                ('PAI_OU_MAE', 2, true),
                ('FILHO', 3, true),
                ('PADRASTO_OU_MADRASTA', 4, true),
                ('ENTEADO', 5, true),
                ('SOGRO', 6, true),
                ('GENRO_OU_NORA', 7, true),
                ('IRMAO', 8, true),
                ('AVO', 9, true),
                ('NETO', 10, true),
                ('CUNHADO', 11, true),
                ('BISNETO', 12, true),
                ('TIO', 13, true),
                ('SOBRINHO', 14, true),
                ('PRIMO', 15, true),
                ('OUTRO_PARENTE', 16, true),
                ('MENOR_SOB_GUARDA', 17, true),
                ('MENOR_SOB_TUTELA', 18, true),
                ('PESSOA_SOB_CURATELA', 19, true),
                ('RESPONSAVEL_LEGAL', 20, true),
                ('NAO_PARENTE', 21, true),
                ('FILHO_OU_ENTEADO', 22, false)
            ) AS v(codigo, ordem, ativo)
            WHERE o.dado_do_candidato_id = d.id AND d.codigo = 'PARENTESCO_MEMBRO_FAMILIA' AND o.codigo = v.codigo;
            UPDATE configuracao.opcoes_dos_dados o SET descricao = 'Sem parentesco (agregado ou convivente)',
                orientacao = 'Pessoa sem parentesco com a pessoa candidata que integra o grupo familiar, como agregado ou convivente.'
            FROM configuracao.dados_do_candidato d WHERE o.dado_do_candidato_id = d.id
                AND d.codigo = 'PARENTESCO_MEMBRO_FAMILIA' AND o.codigo = 'NAO_PARENTE';
            UPDATE configuracao.dados_do_candidato SET ativo = false WHERE codigo = 'SOB_GUARDA_MEMBRO_FAMILIA';
            IF novos IS NOT NULL THEN
                UPDATE configuracao.modelos_formulario SET conteudo = jsonb_set(conteudo, ARRAY['grupos', indice::text, 'subitens'], novos)
                WHERE id = modelo.id;
            END IF;
        END $migration$;
        """;

    internal const string Down = """
        DO $migration$
        DECLARE
            modelo record; indice integer; grupo jsonb; vinculo jsonb; novos jsonb;
            quantidade integer; nascimentos integer; guardas integer; vinculos integer;
            regra constant jsonb := '{"tipo":"OPCOES_PERMITIDAS","entradas":[{"quando":null,"valores":["AVO","BISNETO","CONJUGE_OU_COMPANHEIRO","CUNHADO","ENTEADO","FILHO","GENRO_OU_NORA","IRMAO","NAO_PARENTE","NETO","OUTRO_PARENTE","PADRASTO_OU_MADRASTA","PAI_OU_MAE","PRIMO","PROPRIO_CANDIDATO","RESPONSAVEL_LEGAL","SOBRINHO","SOGRO","TIO"]},{"quando":[[{"codigoDoDado":"MAIOR_IDADE_MEMBRO_FAMILIA","operador":"IGUAL","valor":false}]],"valores":["MENOR_SOB_GUARDA","MENOR_SOB_TUTELA"]},{"quando":[[{"codigoDoDado":"MAIOR_IDADE_MEMBRO_FAMILIA","operador":"IGUAL","valor":true}]],"valores":["PESSOA_SOB_CURATELA"]}]}';
            guarda constant jsonb := '{"ajuda":"Sob a sua guarda ou a de alguém da família.","ordem":3,"rotulo":"É menor de idade sob guarda?","formato":null,"exibicao":null,"restricoes":[],"impedimento":null,"tipoDeCampo":"SIM_OU_NAO","codigoDoDado":"SOB_GUARDA_MEMBRO_FAMILIA","paginaCodigo":null,"obrigatoriedade":{"tipo":"SEMPRE","predicado":null},"pedirConfirmacao":false}';
        BEGIN
            SELECT id, conteudo INTO modelo FROM configuracao.modelos_formulario
                WHERE codigo = 'PSR_MEDICINA_2027_HABILITACAO' FOR UPDATE;
            IF FOUND THEN
                SELECT count(*) INTO quantidade FROM jsonb_array_elements(CASE WHEN jsonb_typeof(modelo.conteudo->'grupos') = 'array'
                    THEN modelo.conteudo->'grupos' ELSE '[]'::jsonb END) g
                WHERE g->'subitens' @> '[{"codigoDoDado":"PARENTESCO_MEMBRO_FAMILIA"}]';
                IF quantidade <> 1 THEN
                    RAISE EXCEPTION 'Não é possível reverter os vínculos: o modelo deve ter exatamente um grupo com a pergunta de vínculo.';
                END IF;
                SELECT g.ordem - 1, g.item INTO indice, grupo
                FROM jsonb_array_elements(modelo.conteudo->'grupos') WITH ORDINALITY g(item, ordem)
                WHERE g.item->'subitens' @> '[{"codigoDoDado":"PARENTESCO_MEMBRO_FAMILIA"}]';
                SELECT count(*) FILTER (WHERE item->>'codigoDoDado' = 'DATA_NASCIMENTO_MEMBRO_FAMILIA'),
                       count(*) FILTER (WHERE item->>'codigoDoDado' = 'SOB_GUARDA_MEMBRO_FAMILIA'),
                       count(*) FILTER (WHERE item->>'codigoDoDado' = 'PARENTESCO_MEMBRO_FAMILIA')
                INTO nascimentos, guardas, vinculos FROM jsonb_array_elements(grupo->'subitens') item;
                SELECT item INTO vinculo FROM jsonb_array_elements(grupo->'subitens') item
                    WHERE item->>'codigoDoDado' = 'PARENTESCO_MEMBRO_FAMILIA' LIMIT 1;
                IF vinculos = 1 AND nascimentos = 1 AND guardas = 0 AND vinculo->'restricoes' = jsonb_build_array(regra) THEN
                    SELECT COALESCE(jsonb_agg(
                        CASE WHEN item->>'codigoDoDado' = 'PARENTESCO_MEMBRO_FAMILIA'
                            THEN item || jsonb_build_object('ordem', posicao, 'restricoes', '[]'::jsonb)
                            ELSE item || jsonb_build_object('ordem', posicao) END ORDER BY posicao), '[]'::jsonb)
                    INTO novos FROM (SELECT item, row_number() OVER (ORDER BY (item->>'ordem')::int, ord) AS posicao
                        FROM jsonb_array_elements(grupo->'subitens') WITH ORDINALITY s(item, ord)
                        WHERE item->>'codigoDoDado' <> 'DATA_NASCIMENTO_MEMBRO_FAMILIA') restantes;
                    novos := novos || jsonb_build_array(guarda || jsonb_build_object('ordem', jsonb_array_length(novos) + 1));
                    IF jsonb_set(modelo.conteudo, ARRAY['grupos', indice::text, 'subitens'], novos)::text
                        ~ '"(DATA_NASCIMENTO_MEMBRO_FAMILIA|IDADE_MEMBRO_FAMILIA|MAIOR_IDADE_MEMBRO_FAMILIA)"' THEN
                        RAISE EXCEPTION 'Não é possível reverter os vínculos: a estrutura da composição familiar foi alterada.';
                    END IF;
                ELSIF (vinculos = 1 AND nascimentos = 0 AND guardas = 1 AND vinculo->'restricoes' = '[]'::jsonb) IS NOT TRUE THEN
                    RAISE EXCEPTION 'Não é possível reverter os vínculos: a estrutura da composição familiar foi alterada.';
                END IF;
            END IF;
            UPDATE configuracao.opcoes_dos_dados o SET ordem = v.ordem, ativo = true
            FROM configuracao.dados_do_candidato d, (VALUES
                ('PROPRIO_CANDIDATO', 0),
                ('CONJUGE_OU_COMPANHEIRO', 1),
                ('FILHO_OU_ENTEADO', 2),
                ('PAI_OU_MAE', 3),
                ('PADRASTO_OU_MADRASTA', 4),
                ('IRMAO', 5),
                ('AVO', 6),
                ('NETO', 7),
                ('SOGRO', 8),
                ('GENRO_OU_NORA', 9),
                ('OUTRO_PARENTE', 10),
                ('NAO_PARENTE', 11)
            ) AS v(codigo, ordem)
            WHERE o.dado_do_candidato_id = d.id AND d.codigo = 'PARENTESCO_MEMBRO_FAMILIA' AND o.codigo = v.codigo;
            UPDATE configuracao.opcoes_dos_dados o SET ativo = false
            FROM configuracao.dados_do_candidato d WHERE o.dado_do_candidato_id = d.id
                AND d.codigo = 'PARENTESCO_MEMBRO_FAMILIA' AND o.codigo IN ('FILHO', 'ENTEADO', 'CUNHADO', 'BISNETO', 'TIO', 'SOBRINHO', 'PRIMO', 'MENOR_SOB_GUARDA', 'MENOR_SOB_TUTELA', 'PESSOA_SOB_CURATELA', 'RESPONSAVEL_LEGAL');
            UPDATE configuracao.opcoes_dos_dados o SET descricao = 'Sem parentesco',
                orientacao = 'Pessoa sem parentesco com o candidato que integra o grupo familiar.'
            FROM configuracao.dados_do_candidato d WHERE o.dado_do_candidato_id = d.id
                AND d.codigo = 'PARENTESCO_MEMBRO_FAMILIA' AND o.codigo = 'NAO_PARENTE';
            UPDATE configuracao.dados_do_candidato SET ativo = true WHERE codigo = 'SOB_GUARDA_MEMBRO_FAMILIA';
            IF novos IS NOT NULL THEN
                UPDATE configuracao.modelos_formulario SET conteudo = jsonb_set(conteudo, ARRAY['grupos', indice::text, 'subitens'], novos)
                WHERE id = modelo.id;
            END IF;
        END $migration$;
        """;
}
