DO $$
BEGIN
    IF to_regclass('configuracao.itens_da_lista_de_conferencia') IS NOT NULL THEN
        ALTER TABLE configuracao.itens_da_lista_de_conferencia
            DROP CONSTRAINT IF EXISTS uq_itens_da_lista_posicao;
        ALTER TABLE configuracao.itens_da_lista_de_conferencia
            DROP CONSTRAINT IF EXISTS uq_itens_da_lista_de_conferencia_posicao;
        ALTER TABLE configuracao.itens_da_lista_de_conferencia
            ADD CONSTRAINT uq_itens_da_lista_de_conferencia_posicao UNIQUE (lista_id, posicao) DEFERRABLE INITIALLY DEFERRED;
    END IF;
END $$;
