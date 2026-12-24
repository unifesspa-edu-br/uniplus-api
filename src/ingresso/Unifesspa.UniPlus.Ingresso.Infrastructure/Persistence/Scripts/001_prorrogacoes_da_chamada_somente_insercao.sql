-- Registro somente de inclusão imposto pelo banco (ADR-0063): cada linha prova qual prazo de envio passou a valer.
CREATE OR REPLACE FUNCTION ingresso.fn_prorrogacoes_da_chamada_somente_insercao()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    RAISE EXCEPTION
        'prorrogacoes_da_chamada só recebe inclusões (ADR-0063): operação % é bloqueada.', TG_OP
        USING ERRCODE = 'restrict_violation';
END;
$$;

SELECT plataforma.garantir_gatilho('ingresso.prorrogacoes_da_chamada', 'trg_prorrogacoes_da_chamada_somente_insercao',
    $definicao$CREATE TRIGGER trg_prorrogacoes_da_chamada_somente_insercao BEFORE DELETE OR UPDATE ON ingresso.prorrogacoes_da_chamada FOR EACH ROW EXECUTE FUNCTION ingresso.fn_prorrogacoes_da_chamada_somente_insercao()$definicao$);

-- TRUNCATE não é DELETE: não dispara o gatilho de linha.
SELECT plataforma.garantir_gatilho('ingresso.prorrogacoes_da_chamada', 'trg_prorrogacoes_da_chamada_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_prorrogacoes_da_chamada_bloqueia_truncate BEFORE TRUNCATE ON ingresso.prorrogacoes_da_chamada FOR EACH STATEMENT EXECUTE FUNCTION ingresso.fn_prorrogacoes_da_chamada_somente_insercao()$definicao$);
