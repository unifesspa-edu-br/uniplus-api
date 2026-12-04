#!/usr/bin/env bash
# chamadas-a-api.sh — mensagens e chamada à API comuns aos roteiros de perfis. Lido com `source`; não roda sozinho.
#
# A chamada à API manda o token pelo arquivo de configuração do curl, e não pela linha de comando, onde outros
# usuários da máquina poderiam lê-lo. Exige a variável API_URL.

log()  { printf '\033[1;36m==> %s\033[0m\n' "$*" >&2; }
ok()   { printf '\033[1;32m    OK %s\033[0m\n' "$*" >&2; }
warn() { printf '\033[1;33m!! %s\033[0m\n' "$*" >&2; }
fail() { printf '\033[1;31m✗ %s\033[0m\n' "$*" >&2; exit 1; }

# A lista de aceites pendentes só responde à mídia própria; sem ela a API devolve 406.
MIDIA_DAS_PENDENCIAS_DO_TERMO="application/vnd.uniplus.aceite-pendente.v1+json"

idem() { cat /proc/sys/kernel/random/uuid; }

# Chamada como uma pessoa; falha com o corpo da recusa. $1=passo $2=token $3=método $4=caminho $5=corpo
como() {
    local passo="$1" token="$2" metodo="$3" caminho="$4" corpo="${5:-}" resp status
    local args=(-sS -w '\n%{http_code}' -X "$metodo" "$API_URL$caminho")
    [ "$metodo" = GET ] || args+=(-H "Idempotency-Key: $(idem)")
    [ -z "$corpo" ] || args+=(-H "Content-Type: application/json" -d "$corpo")
    resp=$(curl "${args[@]}" -K <(printf 'header = "Authorization: Bearer %s"\n' "$token"))
    status=$(tail -n1 <<< "$resp")
    case "$status" in
        2??) sed '$d' <<< "$resp" ;;
        *) fail "$passo: $metodo $caminho → $status: $(sed '$d' <<< "$resp" | head -c 600)" ;;
    esac
}

# Confere os endereços antes de obter um token para o aceite automático.
ambiente_de_aceite_local() {
    { [[ "${API_URL:-}" =~ ^http://(localhost|127\.0\.0\.1):[0-9]+/?$ ]] || \
        { [ "${API_URL:-}" = "http://uniplus-api:8080" ] && [ "${AMBIENTE_LOCAL_DOCKER:-}" = true ]; }; } && \
    { [[ "${KC_URL:-}" =~ ^http://(localhost|127\.0\.0\.1):[0-9]+/?$ ]] || \
        { [ "${KC_URL:-}" = "http://keycloak:8080" ] && [ "${AMBIENTE_LOCAL_DOCKER:-}" = true ]; }; }
}

exigir_ambiente_de_aceite_local() {
    ambiente_de_aceite_local || fail "aceite o termo pela tela e rode de novo."
}

# Aceita as pendências do termo de confidencialidade da pessoa autenticada no ambiente local.
aceitar_termo_no_ambiente_local() {
    exigir_ambiente_de_aceite_local
    local token="$1" pendencias ids id resposta status
    resposta=$(curl -sS -w '\n%{http_code}' -H "Accept: $MIDIA_DAS_PENDENCIAS_DO_TERMO" \
        -K <(printf 'header = "Authorization: Bearer %s"\n' "$token") \
        "$API_URL/api/autorizacao/aceites-pendentes") \
        || fail "não foi possível consultar as pendências do termo."
    status=$(tail -n1 <<< "$resposta")
    case "$status" in
        2??) pendencias=$(sed '$d' <<< "$resposta") ;;
        *) fail "não foi possível consultar as pendências do termo (HTTP $status)." ;;
    esac
    jq -e -R -s '
        try (fromjson | type == "array" and all( .[];
            type == "object" and (.tipo.codigo | type == "string" and length > 0) and
            (.versao.id | type == "string" and test("^[0-9a-fA-F-]{36}$")))) catch false
    ' <<< "$pendencias" >/dev/null \
        || fail "a lista de aceites pendentes não segue o contrato esperado."
    ids=$(jq -r '[.[] | select(.tipo.codigo == "TERMO_DE_CONFIDENCIALIDADE") | .versao.id] | unique | .[]' <<< "$pendencias")
    [ -n "$ids" ] || return 0
    while IFS= read -r id; do
        como "o aceite do termo" "$token" POST "/api/autorizacao/termos-de-responsabilidade/versoes/$id/aceites" >/dev/null \
            || fail "não foi possível aceitar o termo."
    done <<< "$ids"
}
