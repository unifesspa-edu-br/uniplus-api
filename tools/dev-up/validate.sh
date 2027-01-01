#!/usr/bin/env bash
#
# Teste de fumaça do ambiente local (docker/docker-compose.yml + .env.example) e dos scripts que o serviço
# ambiente-init executa, sem subir o ambiente.
#
# O percurso completo (imagens, clamd, Keycloak, instalação dos gestores) leva vários minutos e baixa a base de
# assinaturas do clamd; no CI o custo e a dependência de rede externa não se justificam, e o percurso é validado
# à mão a cada mudança aqui (ver o guia do ambiente local). Esta conferência pega o que quebra em silêncio: o
# .env.example não bastar para o compose, o compose perder a API ou o ambiente-init, chave obrigatória faltando
# sem mensagem, o domínio de desenvolvimento aparecer na configuração da API e endereços não locais do Keycloak.

set -uo pipefail

RAIZ="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
TRABALHO="$(mktemp -d)"
trap 'rm -rf "$TRABALHO"' EXIT
ARQUIVO_DE_FALHAS="$TRABALHO/falhas"
: > "$ARQUIVO_DE_FALHAS"

ok()   { echo "  ok   $1"; }
erro() { echo "  FALHA $1"; echo x >> "$ARQUIVO_DE_FALHAS"; }

confere() {
    if [ "$2" = "$3" ]; then ok "$1"; else erro "$1 (esperado: '$2'; obtido: '$3')"; fi
}

echo "== shellcheck"
if command -v shellcheck >/dev/null; then
    if shellcheck -x -P SCRIPTDIR "$RAIZ/scripts/ambiente-init.sh" "$RAIZ/scripts/dev-instalar-gestores.sh" \
        "$RAIZ/scripts/diagnosticar-ambiente.sh" "$RAIZ/scripts/setup-keycloak-dev.sh" "$RAIZ/scripts/setup-govbr-mock.sh" \
        "$RAIZ/scripts/perfis-de-operacao.sh" "$RAIZ/scripts/conferencia-do-keycloak-local.sh" \
        "$RAIZ/scripts/chamadas-a-api.sh" "$RAIZ/scripts/smoke-test-cpf-matcher.sh" \
        "$RAIZ/scripts/setup-cpf-matcher-flow.sh"; then
        ok "scripts sem aviso do shellcheck"
    else
        erro "shellcheck acusou aviso"
    fi
else
    echo "  (shellcheck ausente; etapa ignorada)"
fi

echo "== consulta local de conta"
if python3 "$RAIZ/tools/test-consulta-de-conta.py"; then
    ok "consulta local de conta"
else
    erro "consulta local de conta"
fi

echo "== endereços locais do Keycloak"
criar_comandos_falsos() {
    mkdir -p "$TRABALHO/comandos"
    cat > "$TRABALHO/comandos/curl" <<'FIM'
#!/usr/bin/env bash
printf 'chamada\n' >> "$REGISTRO_DE_CHAMADAS"
exit 1
FIM
    printf '#!/usr/bin/env bash\nexit 1\n' > "$TRABALHO/comandos/docker"
    chmod +x "$TRABALHO/comandos/curl" "$TRABALHO/comandos/docker"
}

conferir_resultado_do_script() {
    local script="$1" endereco="$2" docker_local="$3" esperado="$4" status="$5"
    if [ "$esperado" = aceita ]; then
        if [ -s "$TRABALHO/chamadas" ] && ! grep -q 'DEV ONLY' "$TRABALHO/saida"; then
            ok "$script aceita $endereco (Docker: $docker_local)"
        else erro "$script deveria aceitar $endereco (Docker: $docker_local)"; fi
    elif [ "$status" -ne 0 ] && grep -q 'DEV ONLY' "$TRABALHO/saida" && \
        [ ! -s "$TRABALHO/chamadas" ] && ! grep -q 'senha-de-teste' "$TRABALHO/saida"; then
        ok "$script recusa $endereco (Docker: $docker_local)"
    else erro "$script deveria recusar $endereco sem chamada ou senha (Docker: $docker_local)"; fi
}

# Nenhuma variável de quem roda a verificação muda o resultado dos casos.
executar_em_ambiente_limpo() {
    env -i PATH="$TRABALHO/comandos:$PATH" REGISTRO_DE_CHAMADAS="$TRABALHO/chamadas" "$@"
}

conferir_execucao_do_script() {
    local script="$1" endereco="$2" docker_local="$3" esperado="$4" status ambiente=()
    [ "$docker_local" != true ] || ambiente+=(AMBIENTE_LOCAL_DOCKER=true)
    : > "$TRABALHO/chamadas"
    executar_em_ambiente_limpo KC_URL="$endereco" KC_ADMIN_PASS="senha-de-teste" "${ambiente[@]}" \
        bash "$RAIZ/scripts/$script" > "$TRABALHO/saida" 2>&1; status=$?
    conferir_resultado_do_script "$script" "$endereco" "$docker_local" "$esperado" "$status"
}

conferir_ambiente_de_aceite() {
    local endereco="$1" esperado="$2" resultado=falso
    if executar_em_ambiente_limpo API_URL=http://localhost:5200 bash -uc \
        "source \"\$1\"; if [ \"\$2\" != ausente ]; then KC_URL=\"\$2\"; fi; ambiente_de_aceite_local" \
        _ "$RAIZ/scripts/chamadas-a-api.sh" "$endereco"; then resultado=verdadeiro; fi
    confere "ambiente de aceite com Keycloak $endereco" "$esperado" "$resultado"
}

criar_comandos_para_matcher() {
    cat > "$TRABALHO/comandos/curl" <<'FIM'
#!/usr/bin/env bash
case "$*" in
    *openid-configuration*) printf '{}\n' ;;
    *protocol/openid-connect/token*) printf '{"access_token":"token"}\n' ;;
    */executions*) printf '[{"id":"matcher","providerId":"uniplus-cpf-matcher","priority":1,"requirement":"ALTERNATIVE"},{"id":"create","providerId":"idp-create-user-if-unique","priority":2}]\n' ;;
    */authentication/flows*) printf '[{"id":"flow","alias":"first broker login com cpf"}]\n' ;;
    *) exit 1 ;;
esac
FIM
}

criar_docker_para_matcher() {
    cat > "$TRABALHO/comandos/docker" <<'FIM'
#!/usr/bin/env bash
printf 'chamada\n' >> "$REGISTRO_DE_CHAMADAS"
FIM
}

conferir_log_do_matcher() {
    local endereco="$1" esperado="$2" resultado=nao status
    : > "$TRABALHO/chamadas"
    executar_em_ambiente_limpo KC_URL="$endereco" bash "$RAIZ/scripts/setup-cpf-matcher-flow.sh" > "$TRABALHO/saida" 2>&1; status=$?
    [ -s "$TRABALHO/chamadas" ] && resultado=sim
    confere "setup-cpf-matcher-flow.sh conclui com $endereco" 0 "$status"
    confere "consulta ao log com $endereco" "$esperado" "$resultado"
}

if command -v jq >/dev/null; then
    criar_comandos_falsos
    for endereco in http://localhost:8080 http://127.0.0.1:8080; do
        conferir_execucao_do_script setup-govbr-mock.sh "$endereco" false aceita
        conferir_execucao_do_script smoke-test-cpf-matcher.sh "$endereco" false aceita
    done
    for endereco in http://localhost:8080@outro-host:8080 http://127.0.0.1:8080@outro-host:8080; do
        conferir_execucao_do_script setup-govbr-mock.sh "$endereco" false recusa
    done
    conferir_execucao_do_script setup-govbr-mock.sh http://keycloak:8080 false recusa
    conferir_execucao_do_script setup-govbr-mock.sh http://keycloak:8080 true aceita
    conferir_execucao_do_script setup-govbr-mock.sh http://keycloak:8080@outro-host:8080 true recusa
    conferir_execucao_do_script smoke-test-cpf-matcher.sh http://localhost:8080@outro-host:8080 false recusa
    conferir_execucao_do_script smoke-test-cpf-matcher.sh http://keycloak:8080 false recusa
    conferir_execucao_do_script smoke-test-cpf-matcher.sh http://keycloak:8080 true aceita
    conferir_execucao_do_script setup-keycloak-dev.sh http://localhost:8080@outro-host:8080 false recusa
    conferir_ambiente_de_aceite http://localhost:8080 verdadeiro
    conferir_ambiente_de_aceite http://localhost:8080@outro-host:8080 falso
    conferir_ambiente_de_aceite ausente falso
    criar_comandos_para_matcher
    criar_docker_para_matcher
    conferir_log_do_matcher http://localhost:8080@outro-host:8080 nao
    conferir_log_do_matcher http://localhost:8080 sim
else
    erro "jq é necessário para conferir os endereços locais do Keycloak"
fi

echo "== .env.example reúne as variáveis do compose"
COMPOSES=("$RAIZ/docker/docker-compose.yml" "$RAIZ/docker/docker-compose.override.example.yml")
usadas=$(grep -ohE '\$\{[A-Za-z_][A-Za-z0-9_]*' "${COMPOSES[@]}" | sed -E 's/^\$\{//' | sort -u)
definidas=$(grep -E '^[A-Za-z_][A-Za-z0-9_]*=' "$RAIZ/docker/.env.example" | cut -d= -f1 | sort -u)
confere "toda variável que os compose usam está no .env.example" "" "$(comm -23 <(echo "$usadas") <(echo "$definidas"))"

echo "== compose"
if command -v docker >/dev/null && docker compose version >/dev/null 2>&1; then
    cp "$RAIZ/docker/.env.example" "$TRABALHO/env.dev"
    compor() { docker compose --env-file "$TRABALHO/env.dev" -f "$RAIZ/docker/docker-compose.yml" "$@"; }
    if compor config -q 2>"$TRABALHO/erro"; then
        ok "o .env.example basta para o docker-compose.yml"
    else
        erro "docker compose recusou o .env.example: $(head -c 300 "$TRABALHO/erro")"
    fi
    confere "o compose traz a API, o Geo, o verificador e o ambiente-init" "true" \
        "$(compor config --format json | jq -r '.services | has("uniplus-api") and has("geo-api") and has("verificador") and has("clamd-verificador") and has("ambiente-init")')"
    if docker compose --env-file "$TRABALHO/env.dev" -f "$RAIZ/docker/docker-compose.yml" \
        -f "$RAIZ/docker/docker-compose.override.example.yml" config -q 2>"$TRABALHO/erro"; then
        ok "o override de exemplo (stack completo) é válido"
    else
        erro "docker compose recusou o override de exemplo: $(head -c 300 "$TRABALHO/erro")"
    fi
    # .env antigo, sem POSTGRES_USER: o compose recusa e nomeia a chave, antes de subir qualquer serviço.
    grep -v '^POSTGRES_USER=' "$RAIZ/docker/.env.example" > "$TRABALHO/env.antigo"
    saida=$(docker compose --env-file "$TRABALHO/env.antigo" -f "$RAIZ/docker/docker-compose.yml" config -q 2>&1); status=$?
    confere ".env sem chave obrigatória: o compose recusa" "1" "$status"
    case "$saida" in
        *POSTGRES_USER*) ok ".env sem chave obrigatória: a mensagem nomeia a chave" ;;
        *) erro "a mensagem não nomeia POSTGRES_USER: $saida" ;;
    esac
else
    echo "  (docker compose ausente; etapa ignorada)"
fi

echo "== diagnóstico do ambiente"
# O diagnóstico precisa aceitar o override de exemplo do stack completo e recusar o override antigo, que
# definia a API por inteiro.
DIAG="$TRABALHO/diag"
mkdir -p "$DIAG/scripts" "$DIAG/docker"
cp "$RAIZ/scripts/diagnosticar-ambiente.sh" "$DIAG/scripts/"
cp "$RAIZ"/docker/docker-compose.yml "$RAIZ"/docker/docker-compose.override.example.yml "$RAIZ/docker/.env.example" "$DIAG/docker/"
cp "$DIAG/docker/.env.example" "$DIAG/docker/.env"
cp "$DIAG/docker/docker-compose.override.example.yml" "$DIAG/docker/docker-compose.override.yml"
ANTIGO="redefine serviço que agora vive"
"$DIAG/scripts/diagnosticar-ambiente.sh" >"$TRABALHO/diag.log" 2>&1
if grep -q "o override não redefine serviço do compose base" "$TRABALHO/diag.log"; then
    ok "o diagnóstico aceita o override de exemplo"
else
    erro "o diagnóstico não aceitou o override de exemplo: $(grep -E 'FALHA' "$TRABALHO/diag.log" | head -n2)"
fi
printf 'services:\n  uniplus-api:\n    build:\n      context: ..\n' > "$DIAG/docker/docker-compose.override.yml"
"$DIAG/scripts/diagnosticar-ambiente.sh" >"$TRABALHO/diag.log" 2>&1
if grep -q "$ANTIGO" "$TRABALHO/diag.log"; then
    ok "o diagnóstico acusa o override antigo"
else
    erro "o diagnóstico não acusou o override antigo"
fi

echo "== domínio de desenvolvimento fora de HML e produção"
# Os domínios locais só existem no compose de desenvolvimento (docker/, nunca implantado: HML e produção usam
# o chart do uniplus-infra). Nenhuma configuração do código os traz.
vazamentos=$(grep -rlE 'teste\.unifesspa\.edu\.br|uniplus-test\.local' "$RAIZ/src" 2>/dev/null | grep -E 'appsettings' || true)
confere "nenhum appsettings traz o domínio local" "" "$vazamentos"

echo
falhas=$(wc -l < "$ARQUIVO_DE_FALHAS")
if [ "$falhas" -gt 0 ]; then
    echo "$falhas falha(s)."
    exit 1
fi
echo "Todas as conferências passaram."
