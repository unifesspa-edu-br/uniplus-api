DO $$
BEGIN
    IF to_regclass('configuracao.itens_da_lista_de_conferencia') IS NOT NULL THEN
        PERFORM plataforma.retirar_restricao('configuracao.itens_da_lista_de_conferencia', 'uq_itens_da_lista_posicao');
        PERFORM plataforma.garantir_restricao('configuracao.itens_da_lista_de_conferencia', 'uq_itens_da_lista_de_conferencia_posicao',
            $definicao$UNIQUE (lista_id, posicao) DEFERRABLE INITIALLY DEFERRED$definicao$);
    END IF;
END $$;
