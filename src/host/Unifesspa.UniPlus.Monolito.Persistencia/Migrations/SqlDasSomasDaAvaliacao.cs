namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

internal static class SqlDasSomasDaAvaliacao
{
    internal const string Preencher = """
        UPDATE selecao.avaliacoes_da_etapa AS avaliacao
        SET soma_ponderada = somas.ponderada, soma_dos_pesos = somas.pesos
        FROM (
            SELECT a.id, sum(l.nota * (area.valor->>'peso')::numeric) AS ponderada,
                   sum((area.valor->>'peso')::numeric) AS pesos
            FROM selecao.avaliacoes_da_etapa AS a
            JOIN selecao.importacoes_de_notas_do_enem AS importacao ON importacao.id = a.importacao_id
            JOIN selecao.versoes_configuracao AS versao ON versao.id = importacao.versao_configuracao_id
            CROSS JOIN LATERAL jsonb_path_query(
                versao.conteudo_da_configuracao,
                '$.classificacao.quadroPesoAreaEnem[*] ? (@.grupoAreaEnem.codigo == $g).areas[*]',
                jsonb_build_object('g', a.grupo_area_enem_codigo)) AS area(valor)
            JOIN selecao.lancamentos_de_nota AS l ON l.importacao_id = a.importacao_id
                AND l.inscricao_id = a.inscricao_id AND l.item_codigo = area.valor->>'codigo'
            WHERE a.nota IS NOT NULL AND a.soma_ponderada IS NULL
                AND area.valor->>'codigo' IN ('CIENCIAS_DA_NATUREZA', 'MATEMATICA',
                    'CIENCIAS_HUMANAS', 'LINGUAGENS', 'REDACAO')
            GROUP BY a.id
            HAVING count(*) = 5 AND count(DISTINCT l.item_codigo) = 5
                AND count(area.valor->>'peso') = 5 AND sum((area.valor->>'peso')::numeric) > 0
        ) AS somas
        WHERE avaliacao.id = somas.id AND avaliacao.nota IS NOT NULL AND avaliacao.soma_ponderada IS NULL;
        """;

    internal const string Conferir = """
        DO $$
        DECLARE quantidade bigint;
        BEGIN
            SELECT count(*) INTO quantidade FROM selecao.avaliacoes_da_etapa
            WHERE nota IS NOT NULL AND (soma_ponderada IS NULL OR soma_dos_pesos IS NULL);
            IF quantidade > 0 THEN
                RAISE EXCEPTION 'Não foi possível preencher as somas de % avaliações.', quantidade;
            END IF;
            SELECT count(*) INTO quantidade FROM selecao.avaliacoes_da_etapa
            WHERE soma_ponderada IS NOT NULL AND soma_dos_pesos IS NOT NULL
                AND abs(nota - soma_ponderada / NULLIF(soma_dos_pesos, 0)) > 1e-12;
            IF quantidade > 0 THEN
                RAISE EXCEPTION 'A nota diverge das somas em % avaliações.', quantidade;
            END IF;
        END $$;
        """;
}
