SELECT COALESCE((
    SELECT CASE WHEN campos = '' THEN 'igual' ELSE 'difere no campo: ' || campos END
    FROM (
        SELECT concat_ws(', ',
            CASE WHEN tipo IS DISTINCT FROM 'TEXTO' THEN 'tipo' END,
            CASE WHEN formato IS DISTINCT FROM 'EMAIL' THEN 'formato' END,
            CASE WHEN quantidade_de_valores IS DISTINCT FROM 'VALOR_UNICO' THEN 'quantidade_de_valores' END,
            CASE WHEN escopo IS DISTINCT FROM 'CANDIDATO' THEN 'escopo' END,
            CASE WHEN origem IS DISTINCT FROM 'DECLARADO' THEN 'origem' END,
            CASE WHEN fonte_das_opcoes IS NOT NULL THEN 'fonte_das_opcoes' END,
            CASE WHEN fonte_do_valor IS DISTINCT FROM 'CAMPO_FORMULARIO:EMAIL_GOOGLE_BANCA' THEN 'fonte_do_valor' END,
            CASE WHEN fase_de_disponibilidade IS DISTINCT FROM 'HABILITACAO' THEN 'fase_de_disponibilidade' END,
            CASE WHEN classificacao_protecao IS DISTINCT FROM 'PESSOAL' THEN 'classificacao_protecao' END,
            CASE WHEN finalidade_tratamento IS DISTINCT FROM 'Enviar o convite da sala restrita da banca por videoconferência.' THEN 'finalidade_tratamento' END,
            CASE WHEN hipotese_legal IS DISTINCT FROM 'CUMPRIMENTO_OBRIGACAO_LEGAL' THEN 'hipotese_legal' END
        ) AS campos
        FROM configuracao.dados_do_candidato
        WHERE codigo = 'EMAIL_GOOGLE_BANCA'
    ) diferencas
), 'falta') AS resultado;
