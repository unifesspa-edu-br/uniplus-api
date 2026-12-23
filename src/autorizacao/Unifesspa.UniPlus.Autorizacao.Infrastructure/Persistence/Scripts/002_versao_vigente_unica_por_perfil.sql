-- A troca de vigência grava o encerramento da anterior e a entrada da nova na mesma transação, em ordem de chave que o
-- EF não controla. A exclusão adiada confere uma só vigente por perfil no commit.
SELECT plataforma.garantir_restricao('autorizacao.versoes_do_perfil', 'ex_versoes_do_perfil_vigente_unica',
    $definicao$EXCLUDE USING btree (perfil_id WITH =) WHERE (((situacao)::text = 'VIGENTE'::text)) DEFERRABLE INITIALLY DEFERRED$definicao$);
