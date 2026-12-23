#!/usr/bin/env bash
# Cria, na pilha local descartável, um processo de teste em que a pessoa candidata pode recorrer do resultado da classificação:
# publica o processo, envia a inscrição de pessoas fictícias e grava o resultado preliminar com o prazo de recurso.
# Só para pilha local de teste: o ato e o prazo entram por SQL, porque o resultado só se publica pela API semanas depois do edital.
#
#   API_DIR=<pasta da API>   obrigatória; precisa ter scripts/ e ser a mesma versão da API em execução
#   PRAZO=aberto|encerrado   (padrão: aberto)
#   PESSOAS="fernanda.drumond kevin.carvalho"   quem se inscreve (nomes de usuário de fake-people.json)
#   FIM_DO_PRAZO="2 days"    só com PRAZO=aberto: quanto falta para o prazo acabar (ex.: "90 seconds")
#   SEGUNDO_PRAZO="90 seconds"   opcional: publica o resultado outra vez (segundo ciclo) e abre outro prazo na mesma inscrição
#   IDENTIFICADOR_PROCESSO, NOME_PROCESSO   um identificador para cada processo; o padrão muda com PRAZO
#   PG_CONTAINER, PG_BANCO   (padrão: o único contêiner do serviço postgres; uniplus)
# Imprime no fim PROCESSO_ID=... e PRAZO_ID=... e, com SEGUNDO_PRAZO, SEGUNDO_PRAZO_ID=...
set -euo pipefail
: "${API_DIR:?informe API_DIR, a pasta da API em execução}"
PRAZO="${PRAZO:-aberto}"
FIM_DO_PRAZO="${FIM_DO_PRAZO:-2 days}"
[[ "$PRAZO" == aberto || "$PRAZO" == encerrado ]] || { echo "PRAZO deve ser aberto ou encerrado" >&2; exit 2; }
[[ "$FIM_DO_PRAZO" =~ ^[0-9]+\ (seconds|minutes|hours|days)$ ]] || { echo "FIM_DO_PRAZO inválido" >&2; exit 2; }
SEGUNDO_PRAZO="${SEGUNDO_PRAZO:-}"
[[ -z "$SEGUNDO_PRAZO" || "$SEGUNDO_PRAZO" =~ ^[0-9]+\ (seconds|minutes|hours|days)$ ]] || { echo "SEGUNDO_PRAZO inválido" >&2; exit 2; }
IDENTIFICADOR_PROCESSO="${IDENTIFICADOR_PROCESSO:-psm-2027-recurso-$PRAZO}"
NOME_PROCESSO="${NOME_PROCESSO:-Processo de teste do recurso (prazo $PRAZO)}"
PESSOAS="${PESSOAS:-fernanda.drumond kevin.carvalho}"
PERSONA_NAO_INSCRITA="${PERSONA_NAO_INSCRITA:-leandro.viana}"
# O roteiro das notas exige a variável; aqui não há arquivo do INEP.
PERSONA_FORA_DO_ARQUIVO="${PESSOAS%% *}"
PG_BANCO="${PG_BANCO:-uniplus}"

# shellcheck disable=SC1091
source "$API_DIR/scripts/roteiro-processo-teste-notas-do-enem.sh"

# Só as pessoas pedidas se inscrevem.
TODAS_AS_PESSOAS="$FAKE_PEOPLE"
FAKE_PEOPLE=$(mktemp)
trap 'rm -f "$FAKE_PEOPLE"' EXIT
jq --arg quem "$PESSOAS $PERSONA_NAO_INSCRITA" '[.[] | select(.username as $u | ($quem | split(" ")) | index($u))]' "$TODAS_AS_PESSOAS" > "$FAKE_PEOPLE"
for pessoa in $PESSOAS; do
    jq -e --arg u "$pessoa" 'any(.[]; .username == $u and .perfil == "candidato")' "$FAKE_PEOPLE" >/dev/null || fail "$pessoa não é pessoa candidata em $TODAS_AS_PESSOAS"
done

copiar_funcao() { eval "$2$(declare -f "$1" | sed "1s/^$1//")"; }
copiar_funcao api api_do_roteiro
copiar_funcao garantir_protecao_do_catalogo proteger_catalogo_do_roteiro
copiar_funcao definir_formulario_recurso formulario_recurso_do_roteiro

# O resultado decide a classificação, sem homologação das inscrições, e o recurso é contra a classificação.
api() {
    if [[ "$1" == PUT && "$2" == */cronograma-fases ]]; then
        local corpo homologacao
        homologacao=$(api_get "/api/configuracao/tipos-banca?limit=100" \
            | jq -r '.[] | select((.codigo | if type == "object" then .codigo else . end) == "BANCA_HOMOLOGACAO_INSCRICOES") | .id')
        corpo=$(jq -c --arg fase "$FASE_RESULTADO_ID" --arg banca "$homologacao" 'map(if .tipoFaseId != $fase then . else
            .regraDeHomologacao = null | .tiposDeDecisao = ["CLASSIFICACAO"]
            | .bancasRequeridas |= map(select(.tipoBancaId != $banca))
            | .regraRecurso.procedimentos = [{tipoDeDecisao: "CLASSIFICACAO", regraCodigo: "PROCEDIMENTO_RECURSO_RECALCULO", regraVersao: "v1"}] end)' <<< "$3")
        api_do_roteiro PUT "$2" "$corpo"
    else
        api_do_roteiro "$@"
    fi
}

escolher_motivo_da_homologacao() { :; }

# O dado da justificativa entra no catálogo antes da aprovação da proteção, que vale para todos os pendentes.
garantir_protecao_do_catalogo() {
    post_tolerante "/api/configuracao/admin/dados-candidato" "uniplus.configuracao.dado_candidato.codigo_ja_existe" '{
        "codigo": "JUSTIFICATIVA_RECURSO_CLASSIFICACAO", "nome": "Justificativa do recurso", "descricao": "Por que a pessoa discorda da classificação.",
        "dominio": "TEXTO", "cardinalidade": "VALOR_UNICO", "formato": "LIVRE", "pontoResolucao": "INSCRICAO", "escopo": "CANDIDATO",
        "classificacaoProtecao": "PESSOAL", "finalidadeTratamento": "Julgar o recurso contra o resultado.", "hipoteseLegal": "EXECUCAO_POLITICAS_PUBLICAS"}' >/dev/null
    proteger_catalogo_do_roteiro
}

definir_formulario_recurso() {
    formulario_recurso_do_roteiro
    api PUT "/api/selecao/admin/processos-seletivos/$PROCESSO_ID/formularios/RECURSO_RESULTADO/itens" '{"itens": [{
        "dadoCodigo": "JUSTIFICATIVA_RECURSO_CLASSIFICACAO", "ordem": 0, "paginaCodigo": "DADOS",
        "apresentacao": {"rotulo": "Justificativa do recurso", "tipoDeCampo": "TEXTO", "ajuda": "Explique por que você discorda do resultado."},
        "regras": {"obrigatoriedade": {"tipo": "SEMPRE"}, "restricoes": [{"tipo": "TAMANHO_TEXTO", "minimo": 20, "maximo": 5000}]}}]}' >/dev/null
    ok "justificativa incluída no formulário de recurso"
}

banco() {
    local conteiner="${PG_CONTAINER:-$(docker ps -q --filter label=com.docker.compose.service=postgres)}"
    [ "$(wc -w <<< "$conteiner")" = 1 ] || fail "informe PG_CONTAINER: há mais de um contêiner postgres, ou nenhum"
    # shellcheck disable=SC2016
    docker exec -i "$conteiner" sh -c 'exec psql -X -q -t -A -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$0" "$@"' "$PG_BANCO" "$@"
}

# $1=ciclo $2=há quanto tempo saiu $3=fim do prazo em SQL. Imprime o id do prazo.
gravar_resultado_e_prazo() {
    banco -v processo="$PROCESSO_ID" -v item="fase:$FASE_RESULTADO_ID|RESULTADO_CLASSIFICACAO|PRELIMINAR" -v ciclo="$1" -v identificador="$IDENTIFICADOR_PROCESSO" <<SQL
BEGIN;
INSERT INTO selecao.atos_do_processo
    (id, processo_seletivo_id, tipo_codigo, tipo_nome, assinante, data_do_ato, publicado_em, identificador_no_endereco_web_da_unidade_administradora,
     identificador_legivel_do_processo, documento_principal_id, item_do_edital, ciclo_do_item, publicacao_substituida_id, created_at)
SELECT uuidv7(), :'processo', 'RESULTADO_CLASSIFICACAO', 'Resultado da classificação', 'Responsável fictício', current_date, now() - interval '$2',
       'ceps', :'identificador', (SELECT id FROM selecao.documentos_a_publicar WHERE processo_seletivo_id = :'processo' ORDER BY created_at LIMIT 1),
       :'item', :ciclo, (SELECT id FROM selecao.atos_do_processo
                         WHERE processo_seletivo_id = :'processo' AND item_do_edital = :'item' AND ciclo_do_item = :ciclo - 1), now()
WHERE NOT EXISTS (SELECT 1 FROM selecao.atos_do_processo
                  WHERE processo_seletivo_id = :'processo' AND item_do_edital = :'item' AND ciclo_do_item = :ciclo);
INSERT INTO selecao.prazos_de_recurso (id, processo_seletivo_id, ato_id, versao_configuracao_id, inicio_da_admissao, inicio_da_contagem, fim_exclusivo)
SELECT uuidv7(), a.processo_seletivo_id, a.id,
       (SELECT v.id FROM selecao.versoes_configuracao v WHERE v.processo_seletivo_id = a.processo_seletivo_id ORDER BY v.numero_versao DESC LIMIT 1),
       a.publicado_em, a.publicado_em, $3
FROM selecao.atos_do_processo a
WHERE a.processo_seletivo_id = :'processo' AND a.item_do_edital = :'item' AND a.ciclo_do_item = :ciclo
  AND NOT EXISTS (SELECT 1 FROM selecao.prazos_de_recurso p WHERE p.ato_id = a.id);
COMMIT;
SELECT p.id FROM selecao.prazos_de_recurso p JOIN selecao.atos_do_processo a ON a.id = p.ato_id
WHERE a.processo_seletivo_id = :'processo' AND a.item_do_edital = :'item' AND a.ciclo_do_item = :ciclo;
SQL
}

publicar_o_preliminar() {
    log "Gravar o resultado preliminar e o prazo de recurso ($PRAZO)"
    local prazo segundo=""
    if [ "$PRAZO" = aberto ]; then
        prazo=$(gravar_resultado_e_prazo 1 "1 hour" "now() + interval '$FIM_DO_PRAZO'")
    else
        prazo=$(gravar_resultado_e_prazo 1 "3 days" "now() - interval '1 hour'")
    fi
    exigir_id "prazo de recurso" "$prazo"
    if [ -n "$SEGUNDO_PRAZO" ]; then
        segundo=$(gravar_resultado_e_prazo 2 "1 minute" "now() + interval '$SEGUNDO_PRAZO'")
        exigir_id "segundo prazo de recurso" "$segundo"
    fi
    ok "prazo de recurso $PRAZO gravado; pessoas inscritas: $PESSOAS"
    echo "PROCESSO_ID=$PROCESSO_ID"
    echo "PRAZO_ID=$prazo"
    [ -z "$segundo" ] || echo "SEGUNDO_PRAZO_ID=$segundo"
}

main
publicar_o_preliminar
