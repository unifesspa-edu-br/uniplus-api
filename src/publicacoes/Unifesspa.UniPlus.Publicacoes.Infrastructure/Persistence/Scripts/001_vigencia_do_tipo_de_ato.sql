-- Duas versões vivas do mesmo código não podem valer no mesmo dia: a pergunta "o que este código significava nesta
-- data" tem de ter uma resposta. Um guard no handler não sustenta a invariante, porque entre a consulta e o SaveChanges
-- cabe uma transação concorrente. A janela é semiaberta `[inicio, fim)`, então encerrar uma versão no dia em que a
-- sucessora começa é aceito; `vigencia_fim` nula produz `[inicio,)`. O EXCLUDE não é expressável pelo modelo do EF.
SELECT plataforma.garantir_restricao('publicacoes.tipos_de_ato_publicado', 'ex_tipos_de_ato_publicado_codigo_vigencia',
    $definicao$EXCLUDE USING gist (codigo WITH =, daterange(vigencia_inicio, vigencia_fim, '[)'::text) WITH &&) WHERE ((is_deleted = false)) DEFERRABLE$definicao$);
