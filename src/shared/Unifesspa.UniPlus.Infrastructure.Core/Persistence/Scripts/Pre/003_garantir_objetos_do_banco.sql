-- Gatilhos, restrições e índices que os scripts dos módulos declaram são conferidos no catálogo e só mudam quando faltam ou
-- diferem: retirá-los e criá-los de novo a cada subida esperaria toda transação aberta na tabela e, enquanto isso, pararia
-- as leituras novas dela. A troca acontece na transação do script, sem intervalo em que a tabela fique sem a proteção.
--
-- A definição é escrita como o próprio PostgreSQL a devolve, com os nomes completos. Se ele a escrever de outra forma depois
-- de criar o objeto, sai um aviso: o objeto está certo, mas seria trocado de novo a cada subida.
CREATE SCHEMA IF NOT EXISTS plataforma;

CREATE OR REPLACE FUNCTION plataforma.avisar_definicao_diferente(p_nome text, p_esperada text, p_atual text) RETURNS void
LANGUAGE plpgsql
SET search_path = pg_catalog
AS $$
BEGIN
    IF p_atual IS DISTINCT FROM p_esperada THEN
        RAISE WARNING 'A definição de % no script não é a que o banco devolve; será trocada a cada subida. Esperada: %. Do banco: %.',
            p_nome, p_esperada, p_atual;
    END IF;
END;
$$;

-- Cria o gatilho ausente, troca o diferente e reabilita o desabilitado.
CREATE OR REPLACE FUNCTION plataforma.garantir_gatilho(p_tabela regclass, p_nome name, p_definicao text) RETURNS void
LANGUAGE plpgsql
SET search_path = pg_catalog
AS $$
DECLARE
    v_atual text;
    v_habilitado boolean;
BEGIN
    SELECT pg_get_triggerdef(oid), tgenabled = 'O' INTO v_atual, v_habilitado
    FROM pg_trigger WHERE tgrelid = p_tabela AND tgname = p_nome AND NOT tgisinternal;

    IF v_atual = p_definicao AND v_habilitado THEN
        RETURN;
    END IF;
    IF v_atual IS NOT NULL THEN
        EXECUTE format('DROP TRIGGER %I ON %s', p_nome, p_tabela);
    END IF;
    EXECUTE p_definicao;

    SELECT pg_get_triggerdef(oid) INTO v_atual
    FROM pg_trigger WHERE tgrelid = p_tabela AND tgname = p_nome AND NOT tgisinternal;
    PERFORM plataforma.avisar_definicao_diferente(p_nome, p_definicao, v_atual);
END;
$$;

-- Cria a restrição ausente e troca a diferente, a não validada e a chave estrangeira com a conferência desabilitada.
CREATE OR REPLACE FUNCTION plataforma.garantir_restricao(p_tabela regclass, p_nome name, p_definicao text) RETURNS void
LANGUAGE plpgsql
SET search_path = pg_catalog
AS $$
DECLARE
    v_atual text;
    v_desabilitada boolean;
BEGIN
    SELECT pg_get_constraintdef(c.oid),
           EXISTS (SELECT 1 FROM pg_trigger t WHERE t.tgconstraint = c.oid AND t.tgenabled <> 'O')
    INTO v_atual, v_desabilitada
    FROM pg_constraint c WHERE c.conrelid = p_tabela AND c.conname = p_nome;

    IF v_atual = p_definicao AND NOT v_desabilitada THEN
        RETURN;
    END IF;
    EXECUTE format('ALTER TABLE %s %sADD CONSTRAINT %I %s', p_tabela,
        CASE WHEN v_atual IS NULL THEN '' ELSE format('DROP CONSTRAINT %I, ', p_nome) END, p_nome, p_definicao);

    SELECT pg_get_constraintdef(oid) INTO v_atual FROM pg_constraint WHERE conrelid = p_tabela AND conname = p_nome;
    PERFORM plataforma.avisar_definicao_diferente(p_nome, p_definicao, v_atual);
END;
$$;

-- Cria o índice ausente e troca o diferente e o inválido. O índice de que uma chave estrangeira depende não se retira: a chave
-- só existe sobre índice único e válido daquelas colunas, e a proteção é a mesma.
CREATE OR REPLACE FUNCTION plataforma.garantir_indice(p_tabela regclass, p_nome name, p_definicao text) RETURNS void
LANGUAGE plpgsql
SET search_path = pg_catalog
AS $$
DECLARE
    v_indice regclass;
    v_atual text;
    v_valido boolean;
BEGIN
    SELECT i.indexrelid, pg_get_indexdef(i.indexrelid), i.indisvalid INTO v_indice, v_atual, v_valido
    FROM pg_index i JOIN pg_class c ON c.oid = i.indexrelid
    WHERE i.indrelid = p_tabela AND c.relname = p_nome;

    IF v_atual = p_definicao AND v_valido THEN
        RETURN;
    END IF;
    IF v_indice IS NOT NULL THEN
        BEGIN
            EXECUTE format('DROP INDEX %s', v_indice);
        EXCEPTION WHEN dependent_objects_still_exist THEN
            PERFORM plataforma.avisar_definicao_diferente(p_nome, p_definicao, v_atual);
            RETURN;
        END;
    END IF;
    EXECUTE p_definicao;

    SELECT pg_get_indexdef(i.indexrelid) INTO v_atual
    FROM pg_index i JOIN pg_class c ON c.oid = i.indexrelid
    WHERE i.indrelid = p_tabela AND c.relname = p_nome;
    PERFORM plataforma.avisar_definicao_diferente(p_nome, p_definicao, v_atual);
END;
$$;

CREATE OR REPLACE FUNCTION plataforma.retirar_restricao(p_tabela regclass, p_nome name) RETURNS void
LANGUAGE plpgsql
SET search_path = pg_catalog
AS $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = p_tabela AND conname = p_nome) THEN
        EXECUTE format('ALTER TABLE %s DROP CONSTRAINT %I', p_tabela, p_nome);
    END IF;
END;
$$;
