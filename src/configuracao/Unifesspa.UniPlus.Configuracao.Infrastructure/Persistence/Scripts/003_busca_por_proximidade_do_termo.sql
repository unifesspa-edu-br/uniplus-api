-- Busca por proximidade do catálogo de termos de consentimento por nome, sem varredura completa. O ILIKE da busca já
-- ignora a caixa, então o índice é sobre a própria coluna; ele é parcial por is_deleted, como ix_termos_de_consentimento_nome.
-- O índice parcial não é expressável pelo HasIndex do EF; gin_trgm_ops vem da extensão pg_trgm, que o modelo declara e que
-- pode estar em qualquer esquema.
SELECT plataforma.garantir_indice('configuracao.termos_de_consentimento', 'ix_termos_de_consentimento_nome_trgm',
    format($definicao$CREATE INDEX ix_termos_de_consentimento_nome_trgm ON configuracao.termos_de_consentimento USING gin (nome %s.gin_trgm_ops) WHERE (is_deleted = false)$definicao$, extnamespace::regnamespace))
FROM pg_extension WHERE extname = 'pg_trgm';
