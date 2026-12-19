namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

internal static class CenarioDasSomasDaAvaliacao
{
    internal const string Inserir = """
        INSERT INTO selecao.processos_seletivos
            (id, nome, origem_candidatos, identificador_legivel, tipo_processo_origem_id, tipo_processo_codigo,
             tipo_processo_nome, unidade_administradora_sigla, unidade_administradora_codigo,
             unidade_administradora_identificador_no_endereco_web, unidade_administradora_nome,
             unidade_administradora_tipo, situacao, unidade_administradora_origem_id, localidade_codigo_ibge,
             localidade_nome, localidade_uf, created_at, is_deleted)
        VALUES ('10000000-0000-0000-0000-000000000001', 'Processo', 'INSCRICAO_PROPRIA', 'processo',
                gen_random_uuid(), 'PROCESSO', 'Processo', 'UN', 'UN', 'un', 'Unidade', 'OUTRO', 'RASCUNHO',
                gen_random_uuid(), '1504208', 'Marabá', 'PA', now(), false);
        INSERT INTO selecao.etapas_processo
            (id, chave_local, processo_seletivo_id, nome, carater, tipo_etapa_origem_id,
             tipo_etapa_codigo, tipo_etapa_nome, tipo_etapa_admite_pontuacao, tipo_etapa_admite_eliminacao,
             tipo_etapa_nota_de_origem_no_enem, tipo_etapa_exige_correcao_independente, ordem, created_at)
        VALUES ('40000000-0000-0000-0000-000000000001', 'nota-enem',
                '10000000-0000-0000-0000-000000000001', 'Nota do ENEM', 'CLASSIFICATORIA',
                gen_random_uuid(), 'NOTA_ENEM', 'Nota do ENEM', true, false, true, false, 1, now());
        INSERT INTO selecao.versoes_configuracao
            (id, processo_seletivo_id, numero_versao, vigente_a_partir_de, versao_do_formato, algoritmo_hash,
             bytes_da_configuracao, conteudo_da_configuracao, hash_configuracao, ato_criador_id,
             ato_criador_hash, ator_usuario_conta_id)
        VALUES ('20000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001',
                1, now(), '1', 'sha256', decode('00','hex'), '{"classificacao":{"quadroPesoAreaEnem":[{"areas":[{"peso":"2.0000","corte":null,"codigo":"CIENCIAS_DA_NATUREZA","rotulo":"Ciências da Natureza e suas Tecnologias"},{"peso":"2.0000","corte":null,"codigo":"CIENCIAS_HUMANAS","rotulo":"Ciências Humanas e suas Tecnologias"},{"peso":"2.0000","corte":null,"codigo":"LINGUAGENS","rotulo":"Linguagens e suas Tecnologias"},{"peso":"2.0000","corte":null,"codigo":"MATEMATICA","rotulo":"Matemática e suas Tecnologias"},{"peso":"2.0000","corte":"400.0000","codigo":"REDACAO","rotulo":"Redação"}],"baseLegal":"Resolução nº 966/2026 - Anexo I","grupoAreaEnem":{"codigo":"HUMANISTICA_I","rotulo":"Humanística I"}},{"areas":[{"peso":"1.5000","corte":null,"codigo":"CIENCIAS_DA_NATUREZA","rotulo":"Ciências da Natureza e suas Tecnologias"},{"peso":"2.5000","corte":null,"codigo":"CIENCIAS_HUMANAS","rotulo":"Ciências Humanas e suas Tecnologias"},{"peso":"2.5000","corte":null,"codigo":"LINGUAGENS","rotulo":"Linguagens e suas Tecnologias"},{"peso":"1.5000","corte":null,"codigo":"MATEMATICA","rotulo":"Matemática e suas Tecnologias"},{"peso":"2.0000","corte":"400.0000","codigo":"REDACAO","rotulo":"Redação"}],"baseLegal":"Resolução nº 966/2026 - Anexo I","grupoAreaEnem":{"codigo":"HUMANISTICA_II","rotulo":"Humanística II"}},{"areas":[{"peso":"2.0000","corte":null,"codigo":"CIENCIAS_DA_NATUREZA","rotulo":"Ciências da Natureza e suas Tecnologias"},{"peso":"2.0000","corte":null,"codigo":"CIENCIAS_HUMANAS","rotulo":"Ciências Humanas e suas Tecnologias"},{"peso":"2.0000","corte":null,"codigo":"LINGUAGENS","rotulo":"Linguagens e suas Tecnologias"},{"peso":"2.0000","corte":null,"codigo":"MATEMATICA","rotulo":"Matemática e suas Tecnologias"},{"peso":"2.0000","corte":"400.0000","codigo":"REDACAO","rotulo":"Redação"}],"baseLegal":"Resolução nº 966/2026 - Anexo I","grupoAreaEnem":{"codigo":"SAUDE_E_BIOLOGICAS","rotulo":"Saúde e Biológicas"}},{"areas":[{"peso":"2.5000","corte":null,"codigo":"CIENCIAS_DA_NATUREZA","rotulo":"Ciências da Natureza e suas Tecnologias"},{"peso":"1.5000","corte":null,"codigo":"CIENCIAS_HUMANAS","rotulo":"Ciências Humanas e suas Tecnologias"},{"peso":"1.5000","corte":null,"codigo":"LINGUAGENS","rotulo":"Linguagens e suas Tecnologias"},{"peso":"2.5000","corte":null,"codigo":"MATEMATICA","rotulo":"Matemática e suas Tecnologias"},{"peso":"2.0000","corte":"400.0000","codigo":"REDACAO","rotulo":"Redação"}],"baseLegal":"Resolução nº 966/2026 - Anexo I","grupoAreaEnem":{"codigo":"TECNOLOGICA","rotulo":"Tecnológica"}}]}}'::jsonb,
                repeat('a',64), gen_random_uuid(), repeat('b',64), 'conta');
        INSERT INTO selecao.importacoes_de_notas_do_enem
            (id, processo_seletivo_id, etapa_processo_id, edicao_codigo, leiaute_codigo, leiaute_versao,
             leiaute_hash, arquivo_hash, importado_por, importado_em, versao_configuracao_id, total_de_linhas,
             total_de_inscritos_com_nota, total_de_lancamentos, total_de_inscritos_sem_linha,
             total_de_linhas_sem_inscrito, total_de_inscritos_em_conflito)
        VALUES ('30000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001',
                '40000000-0000-0000-0000-000000000001', '2025', 'ENEM', '1', repeat('a',64),
                repeat('b',64), 'conta', now(), '20000000-0000-0000-0000-000000000001', 2, 2, 10, 1, 0, 1);
        INSERT INTO selecao.inscricoes
            (id, processo_seletivo_id, cpf_indice, conta_id, emissor_token, situacao, versao_formulario_id, revisao, created_at)
        SELECT ('50000000-0000-0000-0000-00000000000' || n)::uuid,
               '10000000-0000-0000-0000-000000000001', decode(repeat(n::text,64),'hex'),
               'conta' || n, 'emissor', 'RASCUNHO', gen_random_uuid(), 0, now()
        FROM generate_series(1,4) n;
        INSERT INTO selecao.inscritos_da_importacao (id, importacao_id, inscricao_id, numero_de_inscricao_no_enem)
        SELECT gen_random_uuid(), '30000000-0000-0000-0000-000000000001',
               ('50000000-0000-0000-0000-00000000000' || n)::uuid, lpad(n::text,12,'0')
        FROM generate_series(1,2) n;
        INSERT INTO selecao.lancamentos_de_nota (id, importacao_id, inscricao_id, etapa_processo_id, item_codigo, nota, situacao)
        SELECT gen_random_uuid(), '30000000-0000-0000-0000-000000000001',
               ('50000000-0000-0000-0000-00000000000' || n)::uuid,
               '40000000-0000-0000-0000-000000000001', area.codigo,
               CASE WHEN n = 1 THEN area.nota ELSE 0 END, CASE WHEN n = 1 THEN 'PRESENTE' ELSE 'AUSENTE' END
        FROM generate_series(1,2) n CROSS JOIN (VALUES
            ('CIENCIAS_DA_NATUREZA',611.1), ('CIENCIAS_HUMANAS',722.2), ('LINGUAGENS',833.3),
            ('MATEMATICA',544.4), ('REDACAO',960)) AS area(codigo,nota);
        INSERT INTO selecao.avaliacoes_da_etapa
            (id, importacao_id, etapa_processo_id, inscricao_id, oferta_curso_id, grupo_area_enem_codigo, situacao, nota)
        SELECT ('60000000-0000-0000-0000-00000000000' || n)::uuid,
               '30000000-0000-0000-0000-000000000001', '40000000-0000-0000-0000-000000000001',
               ('50000000-0000-0000-0000-00000000000' || n)::uuid, gen_random_uuid(), 'TECNOLOGICA',
               CASE n WHEN 3 THEN 'INSCRITO_SEM_LINHA' WHEN 4 THEN 'EM_CONFLITO' ELSE 'APURADA' END,
               CASE n WHEN 1 THEN 714.2 WHEN 2 THEN 0 ELSE NULL END
        FROM generate_series(1,4) n;
        """;
}
