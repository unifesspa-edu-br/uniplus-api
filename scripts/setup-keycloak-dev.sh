#!/usr/bin/env bash
# Setup completo do ambiente DEV do Keycloak. Para HML/PRD use os scripts
# standalone (setup-cpf-matcher-flow.sh + setup-govbr-idp.sh) — este script
# é DEV-only e contém ajustes que NÃO devem rodar em HML/PRD (LDAP sintético,
# admin-cli configurado para ROPC, mock IdP gov.br).
#
# Etapas (cada uma idempotente, encapsulada em função):
#   1. wait_for_keycloak                    — probe do realm endpoint
#   2. obtain_admin_token                   — ROPC contra master realm
#   2b. disable_brute_force_protection      — desliga a proteção no ambiente local
#   3. configure_admin_cli_for_ropc         — uniplus-profile + lightweight off
#                                             (libera smoke tests via curl)
#   4. ensure_configuracao_web_client       — client OIDC do app Configuração
#                                             para ambientes já provisionados
#   4b. ensure_geo_m2m_client               — client M2M uniplus-api-selecao, com
#                                             que a API confere o endereço no Geo
#   5. reset_test_user_passwords            — 4 users de teste, senha não-temporária
#   5a. ensure_instalacao_role              — papel uniplus-instalacao no realm e
#                                             atribuição ao executor (admin); só
#                                             este papel habilita a instalação dos
#                                             primeiros gestores de acessos
#   5b. ensure_personas                     — 60 personas fictícias do portal de
#                                             documentação (api#1861), mesma senha
#   6. configure_ldap_federation_if_available — User Federation contra openldap
#                                             sintético
#   7. setup-cpf-matcher-flow.sh            — clona flow built-in,
#                                             insere uniplus-cpf-matcher,
#                                             aponta IdPs gov.br + govbr-mock
#                                             [delegado para script standalone]
#   8. setup-govbr-mock.sh                  — IdP mock para validar gov.br E2E
#                                             em ambiente local (sub=cpf)
#                                             [SKIP_GOVBR_MOCK=true desabilita]
#   9. print_smoke_test_hint                — exemplo de uso pós-setup
#
# Em DEV o "Login gov.br" efetivo é o realm fake `govbr-mock` no mesmo
# Keycloak. Em HML/PRD o IdP `govbr` aponta para o gov.br staging/produção
# real, configurado via setup-govbr-idp.sh.
#
# Os ajustes deste script não sobrevivem a `docker compose down -v` — re-rode
# após recriar o volume do Postgres.
#
# KC_URL local: localhost, 127.0.0.1 ou http://keycloak:* (nome do serviço na rede do compose, onde roda o
# serviço ambiente-init; só resolve ali). A conferência de DEV ONLY aceita os três (o nome keycloak só com AMBIENTE_LOCAL_DOCKER=true, definido pelo serviço ambiente-init). Dentro da rede, KC_PUBLIC_URL
# informa o endereço que o navegador alcança, para as URLs de login do gov.br simulado.
#
# Pré-requisitos:
#   - Stack docker no ar: docker compose -f docker/docker-compose.yml up -d
#   - JAR cpf-matcher buildado: scripts/build-keycloak-providers.sh cpf-matcher
#   - jq, curl
#
# Uso:
#   scripts/setup-keycloak-dev.sh                     # DEV completo (default)
#   SKIP_GOVBR_MOCK=true scripts/setup-keycloak-dev.sh  # sem mock IdP
#
# Variáveis de ambiente opcionais:
#   KC_URL                  (default: http://localhost:8080)
#   KC_REALM                (default: unifesspa)
#   KC_ADMIN_USER           (default: admin)
#   KC_ADMIN_PASS           (default: admin)
#   UNIPLUS_API_SELECAO_CLIENT_SECRET (default: o valor de docker/.env) — secret do
#                           client M2M do Geo; tem de ser o mesmo que a API recebe
#   INSTALACAO_EXECUTOR     (default: admin) — usuário que recebe o papel uniplus-instalacao
#   CONFIGURACAO_WEB_ORIGIN (default: http://localhost:4203) — origem do app Configuração
#                           (redirect URI e web origin do client configuracao-web)
#   TEST_PASSWORD           (default: Uni+Teste26) — vale para os 4 usuários de
#                           teste e para as personas fictícias (etapa 5b)
#
#   LDAP_HOST               (default: openldap)        — usado pelo Keycloak (rede docker)
#   LDAP_PORT               (default: 389)             — porta interna do container
#   LDAP_PROBE_HOST         (default: 127.0.0.1)       — usado pelo probe TCP do host
#   LDAP_PROBE_PORT         (default: 1389)            — porta mapeada no host
#   LDAP_BASE_DN            (default: dc=unifesspa,dc=edu,dc=br)
#   LDAP_BIND_DN            (default: cn=admin,$LDAP_BASE_DN)
#   LDAP_BIND_CREDENTIAL    (default: admin)
#   LDAP_USERS_DN           (default: ou=Users,$LDAP_BASE_DN)

set -euo pipefail

# shellcheck source=conferencia-do-keycloak-local.sh
source "$(dirname "${BASH_SOURCE[0]}")/conferencia-do-keycloak-local.sh"

# ---- Constantes e variáveis globais ----------------------------------------

KC_URL="${KC_URL:-http://localhost:8080}"
KC_REALM="${KC_REALM:-unifesspa}"
KC_ADMIN_USER="${KC_ADMIN_USER:-admin}"
KC_ADMIN_PASS="${KC_ADMIN_PASS:-admin}"
TEST_PASSWORD="${TEST_PASSWORD:-Uni+Teste26}"

readonly TEST_USERS=("admin" "gestor" "avaliador" "candidato")
readonly CONFIGURACAO_WEB_CLIENT_ID="configuracao-web"
CONFIGURACAO_WEB_ORIGIN="${CONFIGURACAO_WEB_ORIGIN:-http://localhost:4203}"
readonly INSTALACAO_ROLE="uniplus-instalacao"
INSTALACAO_EXECUTOR="${INSTALACAO_EXECUTOR:-admin}"
readonly GEO_M2M_CLIENT_ID="uniplus-api-selecao"

LDAP_HOST="${LDAP_HOST:-openldap}"
LDAP_PORT="${LDAP_PORT:-389}"
LDAP_PROBE_HOST="${LDAP_PROBE_HOST:-127.0.0.1}"
LDAP_PROBE_PORT="${LDAP_PROBE_PORT:-1389}"
LDAP_BASE_DN="${LDAP_BASE_DN:-dc=unifesspa,dc=edu,dc=br}"
LDAP_BIND_DN="${LDAP_BIND_DN:-cn=admin,$LDAP_BASE_DN}"
LDAP_BIND_CREDENTIAL="${LDAP_BIND_CREDENTIAL:-admin}"
LDAP_USERS_DN="${LDAP_USERS_DN:-ou=Users,$LDAP_BASE_DN}"

readonly LDAP_PROVIDER_NAME="ldap-local-sintetico"
readonly LDAP_PERSON_ATTRIBUTE="uid"

# Diretório onde vivem os scripts auxiliares chamados como subprocesso
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

# Definidos durante a execução
ADMIN_TOKEN=""
API=""

# ---- Logging ---------------------------------------------------------------

log()  { printf '\033[1;36m==> %s\033[0m\n' "$*" >&2; }
ok()   { printf '\033[1;32m    OK %s\033[0m\n' "$*" >&2; }
warn() { printf '\033[1;33m!! %s\033[0m\n' "$*" >&2; }
fail() { printf '\033[1;31m✗ %s\033[0m\n' "$*" >&2; exit 1; }

require() {
    command -v "$1" >/dev/null 2>&1 || fail "Comando ausente: $1"
}

# Helpers de chamada autenticada — assumem ADMIN_TOKEN e API setados.
auth()      { curl -sf -H "Authorization: Bearer $ADMIN_TOKEN" "$@"; }
auth_json() { auth -H "Content-Type: application/json" "$@"; }

# ---- Etapa 1 — Aguarda Keycloak responder ----------------------------------

wait_for_keycloak() {
    log "Aguardando Keycloak responder em $KC_URL/realms/$KC_REALM"
    local retries=30
    while ! curl -sf "$KC_URL/realms/$KC_REALM/.well-known/openid-configuration" >/dev/null 2>&1; do
        retries=$((retries - 1))
        if [ "$retries" -le 0 ]; then
            warn "Timeout aguardando Keycloak. A stack está no ar?"
            exit 1
        fi
        printf '.'
        sleep 2
    done
    echo
    ok "Keycloak responde"
}

# ---- Etapa 2 — Token de admin no master realm ------------------------------

obtain_admin_token() {
    log "Obtendo token de admin no master realm"
    ADMIN_TOKEN=$(curl -sf -X POST "$KC_URL/realms/master/protocol/openid-connect/token" \
        -H "Content-Type: application/x-www-form-urlencoded" \
        -d "grant_type=password" \
        -d "client_id=admin-cli" \
        -d "username=$KC_ADMIN_USER" \
        -d "password=$KC_ADMIN_PASS" \
        | jq -r '.access_token // empty')
    [ -n "$ADMIN_TOKEN" ] || { warn "Falha ao obter admin token. Credenciais corretas?"; exit 1; }

    API="$KC_URL/admin/realms/$KC_REALM"
    ok "Admin token obtido"
}

# ---- Etapa 2b — Proteção contra força bruta no ambiente local -------------

disable_brute_force_protection() {
    if ! is_local_keycloak_url; then
        warn "A proteção contra força bruta não foi alterada: o Keycloak não é local."
        return
    fi

    log "Desligando a proteção contra força bruta no Keycloak local"
    local current patched
    current=$(auth "$API")
    patched=$(jq '.bruteForceProtected = false' <<<"$current")
    auth_json -X PUT "$API" -d "$patched" >/dev/null
    ok "Proteção contra força bruta desligada"
}

# ---- Etapa 3 — admin-cli configurado para ROPC com claims completos --------

configure_admin_cli_for_ropc() {
    log "Configurando admin-cli para emitir tokens ROPC com claims completos"

    local admin_cli_id
    admin_cli_id=$(auth "$API/clients?clientId=admin-cli" | jq -r '.[0].id // empty')
    [ -n "$admin_cli_id" ] || { warn "Client admin-cli não encontrado no realm $KC_REALM"; exit 1; }

    # Adiciona uniplus-profile aos default scopes (Keycloak retorna 204 se já existe)
    local up_scope_id
    up_scope_id=$(auth "$API/client-scopes" | jq -r '.[] | select(.name=="uniplus-profile") | .id')
    if [ -n "$up_scope_id" ] && [ "$up_scope_id" != "null" ]; then
        auth_json -X PUT "$API/clients/$admin_cli_id/default-client-scopes/$up_scope_id" >/dev/null
        ok "scope 'uniplus-profile' presente nos default scopes do admin-cli (cpf, nomeSocial, aud=uniplus)"
    else
        warn "Scope uniplus-profile não existe no realm — verifique a importação"
    fi

    # Desliga lightweight access tokens (admin-cli em Keycloak 26+ vem com true,
    # o que retira sub/email/atributos do access token e quebra o pipeline JWT)
    local current patched
    current=$(auth "$API/clients/$admin_cli_id")
    patched=$(echo "$current" | jq '.attributes["client.use.lightweight.access.token.enabled"] = "false"')
    auth_json -X PUT "$API/clients/$admin_cli_id" -d "$patched" >/dev/null
    ok "lightweight access token desligado em admin-cli"
}

# ---- Etapa 4 — Client web do app Configuração ------------------------------

build_configuracao_web_client_body() {
    jq -nc \
        --arg clientId "$CONFIGURACAO_WEB_CLIENT_ID" \
        --arg origin "$CONFIGURACAO_WEB_ORIGIN" \
        '{
            clientId: $clientId,
            name: $clientId,
            description: "App Configuração (Angular)",
            rootUrl: "",
            adminUrl: "",
            baseUrl: "",
            surrogateAuthRequired: false,
            enabled: true,
            alwaysDisplayInConsole: false,
            clientAuthenticatorType: "client-secret",
            redirectUris: [$origin + "/*"],
            webOrigins: [$origin],
            notBefore: 0,
            bearerOnly: false,
            consentRequired: false,
            standardFlowEnabled: true,
            implicitFlowEnabled: false,
            directAccessGrantsEnabled: false,
            serviceAccountsEnabled: false,
            publicClient: true,
            frontchannelLogout: true,
            protocol: "openid-connect",
            attributes: {
                "logout.confirmation.enabled": "false",
                "realm_client": "false",
                "oidc.ciba.grant.enabled": "false",
                "backchannel.logout.session.required": "true",
                "standard.token.exchange.enabled": "false",
                "frontchannel.logout.session.required": "true",
                "post.logout.redirect.uris": "+",
                "display.on.consent.screen": "false",
                "oauth2.device.authorization.grant.enabled": "false",
                "backchannel.logout.revoke.offline.tokens": "false",
                "dpop.bound.access.tokens": "false",
                "pkce.code.challenge.method": "S256"
            },
            authenticationFlowBindingOverrides: {},
            fullScopeAllowed: false,
            nodeReRegistrationTimeout: -1,
            defaultClientScopes: [
                "web-origins",
                "acr",
                "uniplus-profile",
                "profile",
                "roles",
                "basic",
                "email"
            ],
            optionalClientScopes: [
                "address",
                "phone",
                "organization",
                "offline_access",
                "microprofile-jwt"
            ]
        }'
}

ensure_configuracao_web_client() {
    log "Garantindo client OIDC '$CONFIGURACAO_WEB_CLIENT_ID'"

    local body existing_id current patched role_payload has_role_mapping
    body=$(build_configuracao_web_client_body)
    existing_id=$(auth "$API/clients?clientId=$CONFIGURACAO_WEB_CLIENT_ID" | jq -r '.[0].id // empty')

    if [ -n "$existing_id" ]; then
        current=$(auth "$API/clients/$existing_id")
        patched=$(echo "$current" | jq --argjson new "$body" '
            .name = $new.name
            | .description = $new.description
            | .rootUrl = $new.rootUrl
            | .adminUrl = $new.adminUrl
            | .baseUrl = $new.baseUrl
            | .enabled = $new.enabled
            | .clientAuthenticatorType = $new.clientAuthenticatorType
            | .redirectUris = $new.redirectUris
            | .webOrigins = $new.webOrigins
            | .bearerOnly = $new.bearerOnly
            | .consentRequired = $new.consentRequired
            | .standardFlowEnabled = $new.standardFlowEnabled
            | .implicitFlowEnabled = $new.implicitFlowEnabled
            | .directAccessGrantsEnabled = $new.directAccessGrantsEnabled
            | .serviceAccountsEnabled = $new.serviceAccountsEnabled
            | .publicClient = $new.publicClient
            | .frontchannelLogout = $new.frontchannelLogout
            | .protocol = $new.protocol
            | .attributes = ((.attributes // {}) + $new.attributes)
            | .authenticationFlowBindingOverrides = $new.authenticationFlowBindingOverrides
            | .fullScopeAllowed = $new.fullScopeAllowed
            | .nodeReRegistrationTimeout = $new.nodeReRegistrationTimeout
            | .defaultClientScopes = $new.defaultClientScopes
            | .optionalClientScopes = $new.optionalClientScopes
        ')
        auth_json -X PUT "$API/clients/$existing_id" -d "$patched" >/dev/null
        ok "client '$CONFIGURACAO_WEB_CLIENT_ID' atualizado"
    else
        auth_json -X POST "$API/clients" -d "$body" >/dev/null
        existing_id=$(auth "$API/clients?clientId=$CONFIGURACAO_WEB_CLIENT_ID" | jq -r '.[0].id // empty')
        [ -n "$existing_id" ] || fail "Client '$CONFIGURACAO_WEB_CLIENT_ID' não foi criado"
        ok "client '$CONFIGURACAO_WEB_CLIENT_ID' criado"
    fi

    has_role_mapping=$(auth "$API/clients/$existing_id/scope-mappings/realm" \
        | jq -r '.[] | select(.name=="plataforma-admin") | .name' | head -n 1)
    if [ "$has_role_mapping" = "plataforma-admin" ]; then
        ok "scope mapping 'plataforma-admin' já presente em '$CONFIGURACAO_WEB_CLIENT_ID'"
        return
    fi

    role_payload=$(auth "$API/roles/plataforma-admin" | jq '[.]')
    auth_json -X POST "$API/clients/$existing_id/scope-mappings/realm" -d "$role_payload" >/dev/null
    ok "scope mapping 'plataforma-admin' adicionado a '$CONFIGURACAO_WEB_CLIENT_ID'"
}

# ---- Etapa 4b — Client M2M do Geo -------------------------------------------

# O secret sai do docker/.env, que também o entrega à API pelo docker-compose.yml.
geo_m2m_client_secret() {
    if [ -n "${UNIPLUS_API_SELECAO_CLIENT_SECRET:-}" ]; then
        printf '%s' "$UNIPLUS_API_SELECAO_CLIENT_SECRET"
        return
    fi
    local env_file
    env_file="$(dirname "$0")/../docker/.env"
    [ -f "$env_file" ] || fail "Defina UNIPLUS_API_SELECAO_CLIENT_SECRET ou crie docker/.env a partir de docker/.env.example"
    # Como o compose lê: sem o CR de arquivo editado no Windows e sem as aspas externas.
    sed -n 's/^UNIPLUS_API_SELECAO_CLIENT_SECRET=//p' "$env_file" | tail -n 1 \
        | tr -d '\r' | sed -E 's/^"(.*)"$/\1/; s/^'"'"'(.*)'"'"'$/\1/'
}

ensure_geo_m2m_client() {
    log "Garantindo client M2M '$GEO_M2M_CLIENT_ID' (conferência do endereço no Geo)"

    # Fora daqui o client é da infra, com o secret do Vault: o de dev não pode sobrescrevê-lo.
    if ! is_local_keycloak_url; then
        warn "KC_URL não é localhost — client '$GEO_M2M_CLIENT_ID' não foi tocado."
        return
    fi

    local secret body existing_id
    secret=$(geo_m2m_client_secret)
    [ -n "$secret" ] || fail "UNIPLUS_API_SELECAO_CLIENT_SECRET vazio em docker/.env"

    body=$(jq -nc --arg clientId "$GEO_M2M_CLIENT_ID" --arg secret "$secret" '{
        clientId: $clientId,
        name: $clientId,
        description: "API UniPlus chamando o Geo (client_credentials)",
        enabled: true,
        clientAuthenticatorType: "client-secret",
        secret: $secret,
        publicClient: false,
        bearerOnly: false,
        standardFlowEnabled: false,
        implicitFlowEnabled: false,
        directAccessGrantsEnabled: false,
        serviceAccountsEnabled: true,
        protocol: "openid-connect",
        protocolMappers: [{
            name: "audience-uniplus",
            protocol: "openid-connect",
            protocolMapper: "oidc-audience-mapper",
            consentRequired: false,
            config: {
                "included.custom.audience": "uniplus",
                "access.token.claim": "true",
                "id.token.claim": "false",
                "introspection.token.claim": "true"
            }
        }]
    }')
    existing_id=$(auth "$API/clients?clientId=$GEO_M2M_CLIENT_ID" | jq -r '.[0].id // empty')

    if [ -n "$existing_id" ]; then
        # O PUT não recria mappers: o de audiência é conferido à parte.
        auth_json -X PUT "$API/clients/$existing_id" -d "$(echo "$body" | jq 'del(.protocolMappers)')" >/dev/null
        if ! auth "$API/clients/$existing_id/protocol-mappers/models" | jq -e '.[] | select(.name=="audience-uniplus")' >/dev/null; then
            auth_json -X POST "$API/clients/$existing_id/protocol-mappers/models" -d "$(echo "$body" | jq '.protocolMappers[0]')" >/dev/null
        fi
        ok "client '$GEO_M2M_CLIENT_ID' atualizado"
    else
        auth_json -X POST "$API/clients" -d "$body" >/dev/null
        ok "client '$GEO_M2M_CLIENT_ID' criado"
    fi
}

# ---- Etapa 5 — Senhas dos usuários de teste --------------------------------

reset_test_user_passwords() {
    log "Resetando senha dos usuários de teste como não-temporária (libera ROPC)"
    local user user_id
    for user in "${TEST_USERS[@]}"; do
        user_id=$(auth "$API/users?username=$user&exact=true" | jq -r '.[0].id // empty')
        if [ -z "$user_id" ]; then
            warn "Usuário '$user' não encontrado — pulando"
            continue
        fi
        auth_json -X PUT "$API/users/$user_id/reset-password" \
            -d "$(jq -nc --arg p "$TEST_PASSWORD" '{type:"password", value:$p, temporary:false}')" >/dev/null
        auth_json -X PUT "$API/users/$user_id" -d '{"requiredActions":[]}' >/dev/null
        ok "$user — senha=$TEST_PASSWORD (não-temporária), required_actions limpos"
    done
}

# ---- Etapa 5a — Papel de instalação dos gestores de acessos ----------------

# O papel só existe no realm-export-dev-local.json; o realm `unifesspa`, que a API valida, não o traz.
# Habilita apenas a instalação dos primeiros gestores (ADR-0152), enquanto não houver gestor ativo.
# Fica no executor (`admin`), que não será gestor — é a pessoa que roda a instalação.
ensure_instalacao_role() {
    log "Garantindo o papel '$INSTALACAO_ROLE' e atribuindo a '$INSTALACAO_EXECUTOR'"

    if ! auth "$API/roles/$INSTALACAO_ROLE" >/dev/null 2>&1; then
        auth_json -X POST "$API/roles" -d "$(jq -nc --arg n "$INSTALACAO_ROLE" \
            '{name: $n, description: "Habilita só a instalação dos primeiros gestores de acessos"}')" >/dev/null
        ok "papel '$INSTALACAO_ROLE' criado"
    fi

    local role user_id
    role=$(auth "$API/roles/$INSTALACAO_ROLE")
    user_id=$(auth "$API/users?username=$INSTALACAO_EXECUTOR&exact=true" | jq -r '.[0].id // empty')
    [ -n "$user_id" ] || fail "Usuário '$INSTALACAO_EXECUTOR' não existe no realm $KC_REALM"

    # O POST de role-mappings é idempotente (204 também quando o papel já está atribuído).
    auth_json -X POST "$API/users/$user_id/role-mappings/realm" -d "[$role]" >/dev/null
    ok "'$INSTALACAO_EXECUTOR' tem '$INSTALACAO_ROLE'"
}

# ---- Etapa 5b — Personas fictícias do portal (dev local) -------------------
#
# As personas (api#1861) são usuários locais — não federados do LDAP sintético
# — do realm `unifesspa`, para uso em todo teste e exemplo desta execução.
# Fonte: cópia de `uniplus-developers/src/data/fake-people.json`, porque a
# stack local não deve depender de outro checkout em runtime.

readonly PERSONAS_FILE="$SCRIPT_DIR/../docker/keycloak/personas.json"

# A persona "privilegiada" recebe os mesmos realm roles e os mesmos client
# roles (client `uniplus-api`) do usuário `admin` do `realm-export.json` — o
# papel de acesso exato de HML não está disponível localmente.
readonly PERSONA_PRIVILEGIADA_ROLES=("admin" "plataforma-admin")

# Só os roles que este script usa para persona (privilegiada) — nunca toca em
# role de área ou outro concedido por fora deste fluxo. `candidato` entra só para
# desfazer o papel que um realm criado antes desta mudança ainda atribui à persona.
readonly PERSONA_ROLES_CONHECIDOS=("candidato" "${PERSONA_PRIVILEGIADA_ROLES[@]}")

# Substitui, não só acrescenta: remove os roles conhecidos que o user tem e
# não estão no conjunto alvo (ex.: persona que deixou de ser "privilegiado"),
# e garante os do conjunto alvo.
assign_realm_roles() {
    local user_id="$1" roles_json="$2"
    local conhecidos_json atuais a_remover

    conhecidos_json=$(printf '%s\n' "${PERSONA_ROLES_CONHECIDOS[@]}" | jq -R . | jq -sc .)
    atuais=$(auth "$API/users/$user_id/role-mappings/realm")
    a_remover=$(jq -nc \
        --argjson atuais "$atuais" --argjson alvo "$roles_json" --argjson conhecidos "$conhecidos_json" \
        '$atuais
            | map(select(.name as $n | $conhecidos | index($n) != null))
            | map(select(.name as $n | ($alvo | map(.name) | index($n)) | not))')

    if [ "$(jq 'length' <<< "$a_remover")" -gt 0 ]; then
        auth_json -X DELETE "$API/users/$user_id/role-mappings/realm" -d "$a_remover" >/dev/null
    fi
    if [ "$(jq 'length' <<< "$roles_json")" -gt 0 ]; then
        auth_json -X POST "$API/users/$user_id/role-mappings/realm" -d "$roles_json" >/dev/null
    fi
    return 0
}

# Mesma troca (substitui, não só acrescenta), mas para os roles do client
# `uniplus-api` — a persona "privilegiada" só equivale ao `admin` com os
# realm roles E os client roles dele (ex.: catálogos restritos por client
# role, como motivos de decisão recursal).
assign_client_roles() {
    local user_id="$1" client_uuid="$2" roles_json="$3"
    local atuais a_remover

    atuais=$(auth "$API/users/$user_id/role-mappings/clients/$client_uuid")
    a_remover=$(jq -nc --argjson atuais "$atuais" --argjson alvo "$roles_json" \
        '$atuais | map(select(.name as $n | ($alvo | map(.name) | index($n)) | not))')

    if [ "$(jq 'length' <<< "$a_remover")" -gt 0 ]; then
        auth_json -X DELETE "$API/users/$user_id/role-mappings/clients/$client_uuid" -d "$a_remover" >/dev/null
    fi
    if [ "$(jq 'length' <<< "$roles_json")" -gt 0 ]; then
        auth_json -X POST "$API/users/$user_id/role-mappings/clients/$client_uuid" -d "$roles_json" >/dev/null
    fi
    # `roles_json` vazio é o caso comum (persona "candidato") — sem isto, o
    # `[ ] &&` acima, como ÚLTIMO comando da função, devolveria 1 (falso) e,
    # sendo o último elo de `[ -n "$client_uuid" ] && assign_client_roles ...`
    # em upsert_persona, `set -e` encerraria o script inteiro em silêncio.
    return 0
}

# Separa "Nome Completo" em firstName (1ª palavra) / lastName (resto) — convenção
# suficiente para dado de teste; quem identifica a persona é o username.
upsert_persona() {
    local username="$1" nome="$2" nome_social="$3" cpf="$4" email="$5" roles_json="$6"
    local client_roles_json="${7:-[]}" client_uuid="${8:-}"
    local first_name last_name cpf_digits existing_id body

    # `set -e` encerra o script em qualquer `curl -f` que falhe aqui dentro —
    # esta linha garante que a última mensagem antes do abortar identifica QUAL
    # persona travou, em vez de o script morrer em silêncio no meio da etapa.
    log "Persona '$username'"

    # O token de admin do master realm costuma durar só 60s — 60 personas,
    # cada uma com várias chamadas à Admin API, podem passar disso.
    # Renovado a cada persona para nunca expirar no meio do laço.
    obtain_admin_token

    first_name="${nome%% *}"
    # Nome de uma palavra só (sem espaço): ${nome#* } devolveria o nome
    # inteiro de novo, duplicando-o como sobrenome.
    if [[ "$nome" == *" "* ]]; then
        last_name="${nome#* }"
    else
        last_name=""
    fi
    cpf_digits=$(tr -cd '0-9' <<< "$cpf")

    existing_id=$(auth "$API/users?username=$username&exact=true" | jq -r '.[0].id // empty')

    body=$(jq -nc \
        --arg u "$username" --arg f "$first_name" --arg l "$last_name" \
        --arg e "$email" --arg c "$cpf_digits" --arg ns "$nome_social" \
        '{
            username: $u, enabled: true, emailVerified: true,
            email: $e, firstName: $f, lastName: $l,
            attributes: (if $ns == "" then { cpf: [$c] } else { cpf: [$c], nomeSocial: [$ns] } end)
        }')

    if [ -n "$existing_id" ]; then
        auth_json -X PUT "$API/users/$existing_id" -d "$body" >/dev/null
    else
        auth_json -X POST "$API/users" -d "$body" >/dev/null
        existing_id=$(auth "$API/users?username=$username&exact=true" | jq -r '.[0].id')
    fi

    auth_json -X PUT "$API/users/$existing_id/reset-password" \
        -d "$(jq -nc --arg p "$TEST_PASSWORD" '{type:"password", value:$p, temporary:false}')" >/dev/null
    auth_json -X PUT "$API/users/$existing_id" -d '{"requiredActions":[]}' >/dev/null
    assign_realm_roles "$existing_id" "$roles_json"
    [ -n "$client_uuid" ] && assign_client_roles "$existing_id" "$client_uuid" "$client_roles_json"

    ok "persona '$username' configurada"
}

ensure_personas() {
    log "Provisionando as personas fictícias do portal no realm '$KC_REALM'"
    # Versionado no próprio repositório — a ausência é erro, não um caso
    # opcional (sem ele, o ambiente local fica sem as personas, em silêncio).
    [ -f "$PERSONAS_FILE" ] || fail "'$PERSONAS_FILE' não encontrado"

    local privilegiada_roles_json
    privilegiada_roles_json=$(jq -nc \
        --argjson a "$(auth "$API/roles/${PERSONA_PRIVILEGIADA_ROLES[0]}")" \
        --argjson b "$(auth "$API/roles/${PERSONA_PRIVILEGIADA_ROLES[1]}")" \
        '[$a, $b]')

    # A persona "privilegiada" só equivale ao `admin` com os client roles dele
    # também (ex.: catálogos restritos por client role), não só os realm
    # roles — lidos do próprio `admin` em vez de hardcoded, para acompanhar o
    # `realm-export.json` se o conjunto dele mudar.
    local admin_id client_uuid privilegiada_client_roles_json=""
    admin_id=$(auth "$API/users?username=admin&exact=true" | jq -r '.[0].id // empty')
    client_uuid=$(auth "$API/clients?clientId=uniplus-api" | jq -r '.[0].id // empty')
    if [ -n "$admin_id" ] && [ -n "$client_uuid" ]; then
        privilegiada_client_roles_json=$(auth "$API/users/$admin_id/role-mappings/clients/$client_uuid")
    else
        warn "não achei o usuário 'admin' ou o client 'uniplus-api' — personas privilegiadas ficam sem client roles"
        privilegiada_client_roles_json="[]"
    fi

    local total i row perfil roles_json client_roles_json
    total=$(jq 'length' "$PERSONAS_FILE")
    for ((i = 0; i < total; i++)); do
        row=$(jq -c ".[$i]" "$PERSONAS_FILE")
        perfil=$(jq -r '.perfil' <<< "$row")
        # Persona de categoria candidato não tem papel de realm: o token só a identifica.
        roles_json="[]"
        client_roles_json="[]"
        if [ "$perfil" = "privilegiado" ]; then
            roles_json="$privilegiada_roles_json"
            client_roles_json="$privilegiada_client_roles_json"
        fi
        upsert_persona \
            "$(jq -r '.username' <<< "$row")" \
            "$(jq -r '.nome' <<< "$row")" \
            "$(jq -r '.nome_social // ""' <<< "$row")" \
            "$(jq -r '.cpf' <<< "$row")" \
            "$(jq -r '.email' <<< "$row")" \
            "$roles_json" "$client_roles_json" "$client_uuid"
    done
    ok "$total personas provisionadas (senha=$TEST_PASSWORD, não-temporária)"
}

# ---- Etapa 6 — User Federation LDAP (dev local somente) --------------------
#
# A federation 'ldap-local-sintetico' é dev-only — em HML institucional o
# LDAP é configurado de outra forma e este passo é skipado.

is_local_ldap_reachable() {
    # Só faz sentido em dev local; em HML, o LDAP institucional não é o
    # nosso openldap sintético.
    is_local_keycloak_url || return 1

    # Probe TCP via /dev/tcp do bash (não exige nc).
    (timeout 2 bash -c "</dev/tcp/$LDAP_PROBE_HOST/$LDAP_PROBE_PORT") 2>/dev/null
}

build_ldap_provider_body() {
    jq -nc \
        --arg name "$LDAP_PROVIDER_NAME" \
        --arg connectionUrl "ldap://$LDAP_HOST:$LDAP_PORT" \
        --arg bindDn "$LDAP_BIND_DN" \
        --arg bindCredential "$LDAP_BIND_CREDENTIAL" \
        --arg usersDn "$LDAP_USERS_DN" \
        --arg personAttribute "$LDAP_PERSON_ATTRIBUTE" \
        '{
            name: $name,
            providerId: "ldap",
            providerType: "org.keycloak.storage.UserStorageProvider",
            config: {
                enabled: ["true"],
                priority: ["1"],
                vendor: ["other"],
                editMode: ["READ_ONLY"],
                syncRegistrations: ["false"],
                importEnabled: ["true"],
                authType: ["simple"],
                connectionUrl: [$connectionUrl],
                bindDn: [$bindDn],
                bindCredential: [$bindCredential],
                usersDn: [$usersDn],
                userObjectClasses: ["inetOrgPerson, organizationalPerson, person"],
                rdnLDAPAttribute: [$personAttribute],
                uuidLDAPAttribute: [$personAttribute],
                usernameLDAPAttribute: [$personAttribute],
                searchScope: ["1"],
                useTruststoreSpi: ["ldapsOnly"],
                connectionPooling: ["true"],
                pagination: ["true"],
                changedSyncPeriod: ["-1"],
                fullSyncPeriod: ["-1"],
                cachePolicy: ["DEFAULT"],
                batchSizeForSync: ["1000"]
            }
        }'
}

upsert_ldap_provider() {
    local body existing_id current merged location ldap_id realm_internal_id body_with_parent response
    body=$(build_ldap_provider_body) || fail "Não foi possível montar a configuração LDAP. Confira os parâmetros e tente novamente."

    response=$(auth "$API/components?type=org.keycloak.storage.UserStorageProvider&name=$LDAP_PROVIDER_NAME") ||
        fail "Não foi possível buscar a federação LDAP. Verifique o Keycloak e tente novamente."
    existing_id=$(jq -er 'if type == "array" and all(.[]; (.id | type == "string" and length > 0)) then .[0].id // "" else error("resposta inválida") end' <<<"$response") ||
        fail "Não foi possível interpretar a busca da federação LDAP. Verifique a resposta do Keycloak e tente novamente."

    if [ -n "$existing_id" ]; then
        current=$(auth "$API/components/$existing_id") ||
            fail "Não foi possível ler a federação LDAP existente. Verifique o Keycloak e tente novamente."
        jq -e 'type == "object" and (.config | type == "object")' <<<"$current" >/dev/null ||
            fail "A configuração da federação LDAP é inválida. Verifique o Keycloak e tente novamente."
        if ! jq -e --arg attribute "$LDAP_PERSON_ATTRIBUTE" \
            '.config.uuidLDAPAttribute == [$attribute]' <<<"$current" >/dev/null; then
            if ! auth -X POST "$API/user-storage/$existing_id/remove-imported-users" >/dev/null; then
                fail "Não foi possível remover as contas importadas pela federação LDAP. Verifique o Keycloak e tente novamente."
            fi
        fi
        merged=$(jq --argjson new "$body" '.config = $new.config' <<<"$current") ||
            fail "Não foi possível preparar a atualização LDAP. Confira a configuração e tente novamente."
        auth_json -X PUT "$API/components/$existing_id" -d "$merged" >/dev/null ||
            fail "Não foi possível atualizar a federação LDAP. Verifique o Keycloak e tente novamente."
        ok "User Federation '$LDAP_PROVIDER_NAME' atualizado"
        printf '%s' "$existing_id"
        return
    fi

    response=$(auth "$API/") || fail "Não foi possível ler o realm para criar a federação LDAP. Verifique o Keycloak e tente novamente."
    realm_internal_id=$(jq -er '.id | select(type == "string" and length > 0)' <<<"$response") ||
        fail "O realm não retornou um id válido. Verifique o Keycloak e tente novamente."
    body_with_parent=$(jq --arg pid "$realm_internal_id" '. + {parentId: $pid}' <<<"$body") ||
        fail "Não foi possível preparar a criação da federação LDAP. Confira a configuração e tente novamente."
    response=$(curl -sf -D - -o /dev/null -H "Authorization: Bearer $ADMIN_TOKEN" \
        -H "Content-Type: application/json" \
        -X POST "$API/components" -d "$body_with_parent") ||
        fail "Não foi possível criar a federação LDAP. Verifique o Keycloak e tente novamente."
    location=$(awk 'tolower($1) == "location:" { sub(/\r$/, "", $2); print $2; exit }' <<<"$response")
    ldap_id="${location##*/}"
    [ -n "$location" ] && [ -n "$ldap_id" ] ||
        fail "A criação da federação LDAP não retornou um id. Confira a federação no Keycloak antes de tentar novamente."
    ok "User Federation '$LDAP_PROVIDER_NAME' criado (id=$ldap_id)"
    printf '%s' "$ldap_id"
}

# upsert_ldap_mapper <ldap_provider_id> <name> <provider_id> <config_json>
upsert_ldap_mapper() {
    local ldap_id="$1" name="$2" provider_id="$3" config_json="$4"

    local existing_id body
    existing_id=$(auth "$API/components?parent=$ldap_id&name=$name" \
        | jq -r '.[0].id // empty')

    body=$(jq -nc \
        --arg name "$name" \
        --arg pid "$ldap_id" \
        --arg providerId "$provider_id" \
        --argjson config "$config_json" \
        '{
            name: $name,
            providerId: $providerId,
            providerType: "org.keycloak.storage.ldap.mappers.LDAPStorageMapper",
            parentId: $pid,
            config: $config
        }')

    if [ -n "$existing_id" ]; then
        local body_with_id
        body_with_id=$(echo "$body" | jq --arg id "$existing_id" '. + {id: $id}')
        auth_json -X PUT "$API/components/$existing_id" -d "$body_with_id" >/dev/null
        ok "ldap mapper '$name' atualizado"
    else
        auth_json -X POST "$API/components" -d "$body" >/dev/null
        ok "ldap mapper '$name' criado"
    fi
}

# Configura todos os 5 mappers padrão. Todos com read.only=true para reproduzir
# o cenário do LDAP institucional (editMode READ_ONLY).
#
# CPF vem do `employeeNumber` do LDAP — equivalente conceitual a `brPersonCPF`
# do LDAP institucional (ver docker/ldap/README.md e issue uniplus-api#217).
configure_ldap_mappers() {
    local ldap_id="$1"

    upsert_ldap_mapper "$ldap_id" "cpf" "user-attribute-ldap-mapper" '{
        "ldap.attribute": ["employeeNumber"],
        "user.model.attribute": ["cpf"],
        "read.only": ["true"],
        "always.read.value.from.ldap": ["true"],
        "is.mandatory.in.ldap": ["false"],
        "is.binary.attribute": ["false"]
    }'

    upsert_ldap_mapper "$ldap_id" "username" "user-attribute-ldap-mapper" '{
        "ldap.attribute": ["uid"],
        "user.model.attribute": ["username"],
        "read.only": ["true"],
        "always.read.value.from.ldap": ["true"],
        "is.mandatory.in.ldap": ["true"],
        "is.binary.attribute": ["false"]
    }'

    upsert_ldap_mapper "$ldap_id" "email" "user-attribute-ldap-mapper" '{
        "ldap.attribute": ["mail"],
        "user.model.attribute": ["email"],
        "read.only": ["true"],
        "always.read.value.from.ldap": ["true"],
        "is.mandatory.in.ldap": ["false"],
        "is.binary.attribute": ["false"]
    }'

    upsert_ldap_mapper "$ldap_id" "first-name" "user-attribute-ldap-mapper" '{
        "ldap.attribute": ["givenName"],
        "user.model.attribute": ["firstName"],
        "read.only": ["true"],
        "always.read.value.from.ldap": ["true"],
        "is.mandatory.in.ldap": ["false"],
        "is.binary.attribute": ["false"]
    }'

    upsert_ldap_mapper "$ldap_id" "last-name" "user-attribute-ldap-mapper" '{
        "ldap.attribute": ["sn"],
        "user.model.attribute": ["lastName"],
        "read.only": ["true"],
        "always.read.value.from.ldap": ["true"],
        "is.mandatory.in.ldap": ["false"],
        "is.binary.attribute": ["false"]
    }'
}

read_ldap_usernames() {
    local ldif="$SCRIPT_DIR/../docker/ldap/bootstrap/01-users.ldif" usernames

    [ -f "$ldif" ] || fail "Arquivo LDAP não encontrado: $ldif. Restaure o arquivo e tente novamente."
    usernames=$(awk -v attribute="$LDAP_PERSON_ATTRIBUTE" '$1 == attribute ":" { print $2 }' "$ldif") ||
        fail "Não foi possível ler as pessoas em $ldif. Confira o arquivo e suas permissões e tente novamente."
    [ -n "$usernames" ] || fail "Nenhum $LDAP_PERSON_ATTRIBUTE encontrado em $ldif. Confira o arquivo e tente novamente."
    printf '%s\n' "$usernames"
}

request_initial_ldap_sync() {
    local ldap_id="$1"; shift
    local result failed
    if ! result=$(auth -X POST "$API/user-storage/$ldap_id/sync?action=triggerFullSync"); then
        fail "Não foi possível executar a sincronização LDAP. Sincronização não confirmada para: $*. Verifique o Keycloak e o LDAP e tente novamente."
    fi
    if ! failed=$(jq -er 'if type == "object" and (.failed | type == "number") then .failed else empty end' <<<"$result"); then
        fail "A sincronização LDAP retornou uma resposta sem o número de falhas. Sincronização não confirmada para: $*. Verifique o Keycloak e tente novamente."
    fi
    printf '%s\n' "$result"
}

verify_ldap_users_synced() {
    local ldap_id="$1" failed="$2"; shift 2
    local username users
    local -a unsynced_usernames=()
    for username in "$@"; do
        if ! users=$(auth "$API/users?username=$username&exact=true") ||
            ! jq -e --arg username "$username" --arg ldap_id "$ldap_id" \
                'type == "array" and any(.[]; .username == $username and .federationLink == $ldap_id and .attributes.LDAP_ID[0] == $username)' \
                <<<"$users" >/dev/null 2>&1; then
            unsynced_usernames+=("$username")
        fi
    done

    if [ "${#unsynced_usernames[@]}" -gt 0 ]; then
        fail "Não foi possível confirmar a sincronização LDAP de: ${unsynced_usernames[*]}. O Keycloak informou $failed falha(s); o registro dele (docker compose logs keycloak) traz um aviso com o nome de usuário de cada uma. Corrija e tente novamente."
    fi
    if jq -en --argjson failed "$failed" '$failed > 0' >/dev/null; then
        fail "A sincronização LDAP informou $failed falha(s), mas não foi possível identificá-las por aqui. O registro do Keycloak (docker compose logs keycloak) traz um aviso com o nome de usuário de cada uma."
    fi
}

sync_and_verify_ldap_users() {
    local ldap_id="$1" result failed usernames_text
    local -a usernames=()

    usernames_text=$(read_ldap_usernames)
    mapfile -t usernames <<<"$usernames_text"
    obtain_admin_token
    result=$(request_initial_ldap_sync "$ldap_id" "${usernames[@]}")
    failed=$(jq -r '.failed' <<<"$result")
    verify_ldap_users_synced "$ldap_id" "$failed" "${usernames[@]}"
    ok "sync inicial: $(jq -c '.' <<<"$result")"
}

configure_ldap_federation_if_available() {
    log "Configurando User Federation LDAP (openldap sintético) — se openldap estiver no ar"

    if ! is_local_ldap_reachable; then
        if [ "${AMBIENTE_LOCAL_DOCKER:-false}" = "true" ]; then
            local usernames_text
            usernames_text=$(read_ldap_usernames)
            fail "openldap local não acessível. Sincronização não confirmada para: ${usernames_text//$'\n'/ }. Verifique o serviço openldap e tente novamente."
        fi
        warn "openldap local não acessível — User Federation LDAP não foi configurado."
        warn "Em dev: docker compose -f docker/docker-compose.yml up -d openldap"
        warn "Em HML/PROD: este passo é intencionalmente skipado."
        return
    fi

    local ldap_id
    ldap_id=$(upsert_ldap_provider)
    configure_ldap_mappers "$ldap_id"
    sync_and_verify_ldap_users "$ldap_id"
}

# ---- Etapa 7 — Flow first-broker-login com matching por CPF ----------------
#
# Delegado para scripts/setup-cpf-matcher-flow.sh — script standalone
# reutilizável em DEV/HML/PRD. Repassamos as credenciais e o realm via env.

configure_first_broker_login_with_cpf() {
    KC_URL="$KC_URL" KC_REALM="$KC_REALM" \
    KC_ADMIN_USER="$KC_ADMIN_USER" KC_ADMIN_PASS="$KC_ADMIN_PASS" \
        "$SCRIPT_DIR/setup-cpf-matcher-flow.sh"
}

# ---- Etapa 8 — IdP mock gov.br (DEV only) ----------------------------------
#
# Em DEV o "Login gov.br" efetivo é o realm fake `govbr-mock`, criado pelo
# script setup-govbr-mock.sh — passa as mesmas credenciais admin via env. O
# script recusa endereço não local, salvo com ALLOW_NON_LOCALHOST_MOCK=true.
#
# SKIP_GOVBR_MOCK=true desativa esta etapa (útil quando o dev está integrando
# contra um IdP gov.br staging diretamente).

configure_govbr_mock_idp() {
    if [ "${SKIP_GOVBR_MOCK:-false}" = "true" ]; then
        log "Pulando setup do mock IdP (SKIP_GOVBR_MOCK=true)"
        return
    fi
    # TARGET_REALM precisa espelhar KC_REALM, senão o mock cria o IdP no
    # default 'unifesspa' enquanto as etapas anteriores configuraram outro
    # realm — desincronia silenciosa em runs com KC_REALM customizado.
    KC_URL="$KC_URL" TARGET_REALM="$KC_REALM" \
    KC_ADMIN_USER="$KC_ADMIN_USER" KC_ADMIN_PASS="$KC_ADMIN_PASS" \
    TEST_PASSWORD="$TEST_PASSWORD" \
        "$SCRIPT_DIR/setup-govbr-mock.sh"
}

# ---- Etapa 9 — Hint de smoke test ------------------------------------------

print_smoke_test_hint() {
    # Endereços que o host alcança: dentro do compose, KC_URL é http://keycloak:8080 e só resolve na rede do compose.
    local keycloak_publico="${KC_PUBLIC_URL:-$KC_URL}"
    local api_publica="${API_PUBLIC_URL:-http://localhost:${API_PORT:-5200}}"
    local ldap_publico="${LDAP_PUBLIC_URL:-ldap://$LDAP_PROBE_HOST:$LDAP_PROBE_PORT}"
    echo
    log "Setup DEV concluído. Caminhos de validação:"
    cat <<EOF >&2

  ── Login direto via ROPC (sem broker) ──
  TOKEN=\$(curl -s -X POST '$keycloak_publico/realms/$KC_REALM/protocol/openid-connect/token' \\
    --data-urlencode 'grant_type=password' --data-urlencode 'client_id=admin-cli' \\
    --data-urlencode 'username=candidato' --data-urlencode 'password=$TEST_PASSWORD' \\
    | jq -r .access_token)
  # --data-urlencode, não -d: a senha tem '+', que -d não escapa (vira espaço).

  curl -s -H "Authorization: Bearer \$TOKEN" $api_publica/api/profile/me | jq

  ── Login via gov.br MOCK (E2E do cpf-matcher) ──
  Browser:   $keycloak_publico/realms/$KC_REALM/account → "Entrar com gov.br (MOCK)"
             user: 09876543210  senha: Mock!1234
  Smoke:     scripts/smoke-test-cpf-matcher.sh

  ── Inspeções rápidas ──
  ldapsearch -x -H $ldap_publico \\
    -b $LDAP_USERS_DN \\
    -D '$LDAP_BIND_DN' -w '$LDAP_BIND_CREDENTIAL' \\
    '(objectClass=inetOrgPerson)' uid cn employeeNumber

EOF
}

# ---- Entry point -----------------------------------------------------------

main() {
    require jq
    require curl

    # SAFETY: este script é DEV ONLY. Aplica patches que NÃO devem rodar em
    # HML/PRD: reescreve `defaultClientScopes` e `lightweight access token` do
    # admin-cli (compartilhado com ficha_facil/sisplad em HML), sobrescreve
    # senhas dos 4 users de teste, configura LDAP federation contra OpenLDAP
    # sintético. Para HML/PRD use setup-cpf-matcher-flow.sh + setup-govbr-idp.sh.
    if ! is_local_keycloak_url; then
        warn "setup-keycloak-dev.sh é DEV ONLY — KC_URL='$KC_URL' não é localhost."
        warn "Patches deste script (admin-cli, senhas de teste, LDAP) afetam realms"
        warn "compartilhados em HML/PRD. Para HML/PRD use:"
        warn "  scripts/setup-cpf-matcher-flow.sh"
        warn "  scripts/setup-govbr-idp.sh"
        warn "Defina ALLOW_NON_LOCALHOST_DEV=true para forçar (ciente do risco)."
        [ "${ALLOW_NON_LOCALHOST_DEV:-false}" = "true" ] || exit 1
    fi

    wait_for_keycloak
    obtain_admin_token
    disable_brute_force_protection
    configure_admin_cli_for_ropc
    ensure_configuracao_web_client
    ensure_geo_m2m_client
    reset_test_user_passwords
    ensure_instalacao_role
    ensure_personas
    configure_ldap_federation_if_available
    configure_first_broker_login_with_cpf
    configure_govbr_mock_idp
    print_smoke_test_hint
}

main "$@"
