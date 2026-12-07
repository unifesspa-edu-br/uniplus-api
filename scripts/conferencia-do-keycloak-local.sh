#!/usr/bin/env bash
# Confere se o endereço do Keycloak é local; carregado com source.

is_local_keycloak_url() {
    # Um endereço com usuario@host aponta para o host após o @.
    [[ "${KC_URL:-}" =~ ^http://(localhost|127\.0\.0\.1):[0-9]+(/.*)?$ ]] ||
        { [[ "${AMBIENTE_LOCAL_DOCKER:-}" == true ]] &&
            [[ "${KC_URL:-}" =~ ^http://keycloak:[0-9]+(/.*)?$ ]]; }
}

