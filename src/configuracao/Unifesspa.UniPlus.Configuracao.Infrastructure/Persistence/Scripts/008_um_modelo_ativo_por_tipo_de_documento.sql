ALTER TABLE configuracao.modelos_documento
    DROP CONSTRAINT IF EXISTS ex_modelos_documento_ativo_por_tipo;

ALTER TABLE configuracao.modelos_documento
    ADD CONSTRAINT ex_modelos_documento_ativo_por_tipo
    EXCLUDE USING btree (tipo_documento_id WITH =) WHERE (situacao = 'ATIVO')
    DEFERRABLE INITIALLY DEFERRED;
