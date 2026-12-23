-- Uma data não útil por calendário, abrangência e localidade. NULLS NOT DISTINCT faz duas datas nacionais na mesma data
-- (município e UF nulos) colidirem, como a igualdade estrutural de tupla do domínio; o índice do EF não expressa isso.

SELECT plataforma.garantir_indice('configuracao.dias_nao_uteis', 'ix_dias_nao_uteis_unicidade',
    $definicao$CREATE UNIQUE INDEX ix_dias_nao_uteis_unicidade ON configuracao.dias_nao_uteis USING btree (calendario_dias_uteis_id, data, abrangencia, municipio_ibge, uf) NULLS NOT DISTINCT$definicao$);
