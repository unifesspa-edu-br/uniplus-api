-- A lista de conferência escolhida pela unidade e os itens copiados só crescem: cada troca é um registro novo, e o que a banca leu não
-- se altera.
SELECT plataforma.garantir_gatilho('selecao.escolhas_de_lista_conferencia', 'trg_escolhas_de_lista_conferencia_somente_insercao',
    $definicao$CREATE TRIGGER trg_escolhas_de_lista_conferencia_somente_insercao BEFORE DELETE OR UPDATE ON selecao.escolhas_de_lista_conferencia FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.escolhas_de_lista_conferencia', 'trg_escolhas_de_lista_conferencia_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_escolhas_de_lista_conferencia_bloqueia_truncate BEFORE TRUNCATE ON selecao.escolhas_de_lista_conferencia FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.itens_da_escolha_de_lista', 'trg_itens_da_escolha_de_lista_somente_insercao',
    $definicao$CREATE TRIGGER trg_itens_da_escolha_de_lista_somente_insercao BEFORE DELETE OR UPDATE ON selecao.itens_da_escolha_de_lista FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.itens_da_escolha_de_lista', 'trg_itens_da_escolha_de_lista_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_itens_da_escolha_de_lista_bloqueia_truncate BEFORE TRUNCATE ON selecao.itens_da_escolha_de_lista FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
