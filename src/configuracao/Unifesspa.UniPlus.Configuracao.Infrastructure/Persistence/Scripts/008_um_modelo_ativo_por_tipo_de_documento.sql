SELECT plataforma.garantir_restricao('configuracao.modelos_documento', 'ex_modelos_documento_ativo_por_tipo',
    $definicao$EXCLUDE USING btree (tipo_documento_id WITH =) WHERE (((situacao)::text = 'ATIVO'::text)) DEFERRABLE INITIALLY DEFERRED$definicao$);
