# Keycloak local

Este diretório contém a configuração do realm `unifesspa` usada no ambiente de desenvolvimento local.

## Por que existe um `realm-export.json` versionado

O arquivo `realm-export.json` é versionado para que qualquer pessoa do time suba o ambiente local com o realm `unifesspa` já configurado — clients OIDC, roles, client scopes, mappers e usuários de teste — sem precisar criar nada manualmente na console do Keycloak.

Isso mantém a configuração de autenticação e autorização do projeto padronizada, reproduzível e compartilhada.

> ⚠️ **Apenas para ambiente local.** Este realm contém credenciais de teste e configurações voltadas para desenvolvimento. Nunca importar este arquivo em homologação ou produção.

## Imagem do Keycloak

O Uni+ **não** usa a imagem oficial Keycloak vanilla. A imagem consumida em todos os ambientes (dev, CI, HML, PROD) é a composta publicada pelo repo [`unifesspa-edu-br/uniplus-keycloak-providers`](https://github.com/unifesspa-edu-br/uniplus-keycloak-providers):

```text
ghcr.io/unifesspa-edu-br/uniplus-keycloak
```

Componentes:

- **Base:** `quay.io/keycloak/keycloak:26.7.2` (a versão do Keycloak viva em produção)
- **JAR `cpf-matcher-*.jar`** embutido em `/opt/keycloak/providers/` — Authenticator Java SPI custom que resolve auto-link por CPF no first-broker-login do gov.br (ver [ADR-0020](../../docs/adrs/0020-identity-brokering-govbr.md))

### Tags publicadas

O esquema de tag espelha a versão do Keycloak: `v<KC>-<patch-providers>` (ex.: `26.7.2-0`), descontinuando o esquema antigo `1.0.x`.

| Tag | Quando usar |
|---|---|
| `26.7.2-0` | Release imutável (`<KC>-<patch-providers>`) — pinning estrito; consumida pelo Helm em HML/PROD |
| `26.7.2` | Soft-pin: aponta para o último patch dos providers Uni+ sobre o Keycloak 26.7.2 — usada no `docker-compose.yml` (dev) e em Testcontainers (CI), absorvendo patches sem editar a tag |
| `latest` | Móvel — evitar em ambientes reproduzíveis (compose, CI) |

A imagem é **pública** — pull sem credenciais.

### Política de pinning recomendada

| Cenário | Tag recomendada | Por quê |
|---|---|---|
| `docker-compose.yml` (dev local) | Soft-pin (`26.7.2`) | Desenvolve contra a mesma versão de Keycloak que roda em produção; absorve patches dos providers sobre o mesmo KC sem editar o compose |
| CI / Testcontainers | Soft-pin (`26.7.2`) | Parity teste/prod no pipeline JwtBearer — exercita a versão que será promovida a produção |
| HML / PROD (Helm) | Patch fixo (`26.7.2-0`) | Atualização controlada via PR de chart |

### Ciclo de release

Push de tag `v*.*.*` no repo `unifesspa-edu-br/uniplus-keycloak-providers` dispara o workflow `release.yml`, que:

1. Builda o JAR via Maven 3.9 / Eclipse Temurin 21
2. Publica o JAR no GitHub Release (artefato auditável)
3. Builda e publica a imagem composta no GHCR com as tags `26.7.2-0` (release imutável), `26.7.2` (soft-pin) e `latest`

Para devs do `uniplus-api` consumirem uma versão nova, basta atualizar a tag em `docker-compose.yml` (e Helm em HML/PROD). **Não há build manual de JAR para devs/operadores** — o consumo padrão é puxar a imagem pronta. O JAR continua publicado no Release apenas como artefato de auditoria.

## Como subir

```bash
docker compose -f docker/docker-compose.yml up -d keycloak
```

- Console admin: http://localhost:8080
- Credenciais master: `admin` / `admin` (definidas em `docker-compose.yml`)
- OIDC discovery do realm: http://localhost:8080/realms/unifesspa/.well-known/openid-configuration

## Clients configurados

| `clientId`         | Tipo                | Uso                                  | Redirect URI              |
| ------------------ | ------------------- | ------------------------------------ | ------------------------- |
| `selecao-web`      | público + PKCE S256 | App Angular **Seleção**              | `http://localhost:4200/*` |
| `ingresso-web`     | público + PKCE S256 | App Angular **Ingresso**             | `http://localhost:4201/*` |
| `portal-web`       | público + PKCE S256 | App Angular **Portal**               | `http://localhost:4202/*` |
| `configuracao-web` | público + PKCE S256 | App Angular **Configuração**         | `http://localhost:4203/*` |
| `uniplus-api`      | confidential        | Backend .NET (validação de JWT)      | —                         |

Os clients web são **públicos** (SPA) com **PKCE S256 obrigatório** — sem `client_secret`, conforme OAuth 2.1 / BCP for Browser-Based Apps.

## Client scope `uniplus-profile`

Scope compartilhado pelos clients, com dois mappers que injetam atributos do usuário como claims no ID Token, Access Token e `/userinfo`:

- `cpf` — string (tipo `String`, `multivalued: false`)
- `nomeSocial` — string

Esses claims são consumidos pelo frontend para preencher o perfil do usuário autenticado sem chamada extra ao backend.

## Roles (realm roles)

### Personas do sistema

- `admin`
- `gestor`
- `avaliador`
- `candidato`

### Roles de área organizacional (RBAC por áreas — ADR-0055 / ADR-0057)

Cada `AreaOrganizacional` do roster fechado (CEPS, PROEG, PROGEP, PLATAFORMA) projeta-se em **dois realm roles** seguindo a convenção `{codigo-lowercase}-{papel}`:

| Role | Autoridade |
| ---- | ---------- |
| `{area}-admin` | Escrita — edita catálogos cujo `Proprietario` é aquela área. |
| `{area}-leitor` | Leitura — enxerga catálogos visíveis à área, sem escrita. |

Roles atuais: `ceps-admin`, `ceps-leitor`, `proeg-admin`, `proeg-leitor`, `progep-admin`, `progep-leitor`, `plataforma-admin`, `plataforma-leitor`.

O `IUserContext.AreasAdministradas` deriva `AreaCodigo` a partir dos roles `{area}-admin` do JWT; `plataforma-admin` é tratado à parte (`IsPlataformaAdmin`) — é o bypass platform-wide, não uma área comum (ver `HttpUserContext`).

**Adicionar uma área nova** é ato de governança (ADR exigida — ADR-0055). Ao registrar uma `AreaOrganizacional` nova, provisionar os 2 roles correspondentes:

```sh
# Substituir {area} pelo código em minúsculas.
for papel in admin leitor; do
  /opt/keycloak/bin/kcadm.sh create roles -r unifesspa \
    -s name={area}-$papel \
    -s "description=Role da área {area} ({papel})"
done
```

Em dev o realm é importado de `realm-export.json` (já contém os 10 roles). Em standalone/HML/PROD o provisionamento via `kcadm.sh` acima é parte do runbook de criação de área no `uniplus-infra`.

O usuário de teste `admin` recebe `plataforma-admin` no realm de dev para permitir exercitar os endpoints admin de catálogo localmente.

## Usuários de teste

Os quatro usuários abaixo são criados pela importação do realm.

| `username`           | Email                                   | Papel        |
| -------------------- | --------------------------------------- | ------------ |
| `admin@teste`        | `admin@teste.unifesspa.edu.br`          | `admin`      |
| `gestor@teste`       | `gestor@teste.unifesspa.edu.br`         | `gestor`     |
| `avaliador@teste`    | `avaliador@teste.unifesspa.edu.br`      | `avaliador`  |
| `candidato@teste`    | `candidato@teste.unifesspa.edu.br`      | `candidato`  |

- **Senha inicial (temporária), só na importação crua do `realm-export.json`:** `Changeme!123`; no primeiro login o Keycloak exige trocar a senha (`temporary: true`).
- `scripts/setup-keycloak-dev.sh` reseta essa senha para `Uni+Teste26`, não temporária — ver "Personas fictícias" a seguir. Rodar o script **antes** de usar ROPC com qualquer um destes 4 usuários.
- Cada usuário possui atributos `cpf` (CPF sintético com DV válido) e `nomeSocial`, expostos pelo scope `uniplus-profile`.

## Personas fictícias (api#1861)

Além dos 4 usuários de teste, `scripts/setup-keycloak-dev.sh` importa no realm `unifesspa` as **60 personas fictícias** do portal de documentação (catálogo em [`uniplus-developers/docs/personas`](https://unifesspa-edu-br.github.io/uniplus-developers/personas/), dado copiado para `docker/keycloak/personas.json` — a stack local não deve depender de outro checkout em runtime). São usuários **locais, não federados do LDAP sintético** (o `openldap` deste repositório não é usado com as personas).

- **57** com perfil `candidato` (categoria da persona; sem papel de realm — o token só a identifica).
- **3** com perfil `privilegiado` (`diogo.souza`, `betina.neves`, `isabella.figueiredo`), com os mesmos realm roles (`admin`, `plataforma-admin`) **e** os mesmos client roles do client `uniplus-api` que o usuário `admin` tem — o papel de acesso exato que elas têm no Keycloak de HML não está disponível localmente.
- O e-mail de cada persona troca o domínio do catálogo (que mistura domínios reais) por `uniplus-test.local`, preservando o local-part — o mesmo domínio reservado (RFC 2606) que `scripts/generate-ldif.py` usa para os usuários sintéticos do LDAP, para que nenhuma mensagem real de SMTP (se algum dia configurado no realm local) chegue a uma caixa de terceiro.
- `cpf` e `nomeSocial` vêm do catálogo; o atributo `cpf` só é editável por administrador (regra do User Profile do realm, igual à dos 4 usuários de teste).

**Senha de todos os usuários do realm `unifesspa`: `Uni+Teste26`**, não temporária — os 4 de teste, as 60 personas e também os usuários sintéticos federados do `openldap` (`docker/ldap/bootstrap/01-users.ldif`, gerado por `scripts/generate-ldif.py`). A senha de HML é outra.

> ⚠️ O `userPassword` do LDIF só é aplicado na **primeira** inicialização do volume do `openldap` — numa stack já de pé desde antes desta mudança, os usuários sintéticos continuam com a senha antiga até `docker compose down -v` (volume do `openldap`) e um novo `up`.

> ⚠️ A senha contém `+`. Em `application/x-www-form-urlencoded` (password grant), `+` decodifica como espaço — use `curl --data-urlencode` (não `-d`) ao montar a chamada manualmente, ou a autenticação falha silenciosamente com `invalid_grant`.

```bash
TOKEN=$(curl -s -X POST 'http://localhost:8080/realms/unifesspa/protocol/openid-connect/token' \
  --data-urlencode 'grant_type=password' --data-urlencode 'client_id=admin-cli' \
  --data-urlencode 'username=fernanda.drumond' --data-urlencode 'password=Uni+Teste26' \
  | jq -r .access_token)
```

### Login por username ou email

A flag `loginWithEmailAllowed: true` do realm permite que o formulário de login aceite qualquer um dos dois identificadores:

- `admin@teste` ou `admin@teste.unifesspa.edu.br`
- (análogo para os demais usuários)

O campo `email` permanece único (`duplicateEmailsAllowed: false`) — requisito para que o email funcione como identificador de login. `registrationEmailAsUsername` fica `false`, mantendo `username` e `email` como campos distintos.

## Smoke tests via Direct Access Grants (ROPC)

Para validar o fluxo OIDC ponta-a-ponta sem subir o frontend Angular — útil em debug rápido, integração contínua local e validação de mudanças no pipeline JWT — usa-se Direct Access Grants (Resource Owner Password Credentials) contra o client `admin-cli`.

O `realm-export.json` reflete configuração de produção: senhas temporárias, `admin-cli` com lightweight access tokens (sem `sub`/`email`/atributos) e sem o scope `uniplus-profile`. Para destravar ROPC, rode o script de setup pós-import:

```bash
scripts/setup-keycloak-dev.sh
```

O script é idempotente e aplica via Admin API (sem alterar `realm-export.json`):

| Patch | Por quê |
|---|---|
| Atribui `uniplus-profile` ao `defaultClientScopes` do `admin-cli` | Sem isso, tokens emitidos via `admin-cli` não carregam `cpf`/`nomeSocial` nem `aud=uniplus` (validação de audience falha nas APIs) |
| Seta `client.use.lightweight.access.token.enabled=false` em `admin-cli` | Em Keycloak 26+, `admin-cli` vem com lightweight tokens — só `iss`/`azp`/`sid`/`scope`. Sem `sub`/`email`/atributos, o pipeline JWT rejeita |
| Reseta senha dos 4 usuários de teste como `temporary=false` e limpa `requiredActions` | Senhas temporárias forçam `UPDATE_PASSWORD` action no primeiro login; ROPC quebra com 401 `invalid_grant` |

Os ajustes vivem só na memória do Keycloak — `docker compose down -v` reverte tudo. Re-rode o script após recriar o volume do Postgres.

### Exemplo de fluxo completo

```bash
# 1. Keycloak e LDAP no ar + setup pós-import (o `docker compose up` completo já roda esse setup no ambiente-init)
docker compose -f docker/docker-compose.yml up -d openldap keycloak
scripts/setup-keycloak-dev.sh

# 2. Token de candidato (--data-urlencode, não -d: a senha tem '+', que -d não escapa)
TOKEN=$(curl -s -X POST 'http://localhost:8080/realms/unifesspa/protocol/openid-connect/token' \
  --data-urlencode 'grant_type=password' --data-urlencode 'client_id=admin-cli' \
  --data-urlencode 'username=candidato' --data-urlencode 'password=Uni+Teste26' \
  | jq -r .access_token)

# 3. Endpoints autenticados
curl -s -H "Authorization: Bearer $TOKEN" http://localhost:5202/api/profile/me | jq
```

Resposta esperada de `/api/profile/me`:

```json
{
  "userId": "c1787064-fc4b-481a-9cbe-d8715932d4a0",
  "name": "Usuário Candidato",
  "email": "candidato@teste.unifesspa.edu.br",
  "cpf": "24843803480",
  "nomeSocial": "Candidato Teste",
  "perfis": [],
  "timestamp": "2026-04-25T01:06:24.367+00:00"
}
```

> ⚠️ Em produção, ROPC **não deve ser usado** — frontends Angular usam Authorization Code com PKCE (clients `selecao-web`, `ingresso-web`, `portal-web`, `configuracao-web`). Os patches deste script são exclusivamente de ergonomia para desenvolvimento e CI local.

## User Federation LDAP (sintético, dev local)

Para testar Identity Brokering com matching de CPF contra users LDAP-federados, o ambiente local sobe um **OpenLDAP sintético** (`docker/ldap/`) e o `setup-keycloak-dev.sh` registra o User Federation no realm de forma idempotente.

```bash
# Sobe OpenLDAP local + Keycloak
docker compose -f docker/docker-compose.yml up -d openldap keycloak

# Registra User Federation no realm + sync inicial
scripts/setup-keycloak-dev.sh
```

As pessoas são identificadas pelo `uid` do LDAP. O preparo confere cada conta e falha informando os usuários que não sincronizaram; se não conseguir identificá-los, consulte `docker compose logs keycloak`.

Resultado: 10 users sintéticos importados no realm, 7 com CPF de 11 dígitos + 3 com CPF de 10 dígitos (simulando bug do LDAP institucional).

Detalhes em [`../ldap/README.md`](../ldap/README.md) — origem dos dados, como regenerar, atributo `employeeNumber` no lugar de `brPersonCPF`, credenciais.

> Não confundir com o **LDAP institucional Unifesspa** — este OpenLDAP local existe **apenas** em `docker-compose` para dev local. Não é replicação do institucional, não tem dados reais, e não deve ser referenciado em config de HML/PROD.

## Identity Provider gov.br (ADR-029)

O gov.br é registrado no realm `unifesspa` como Identity Provider externo OIDC, permitindo que candidatos façam login via Login Único com CPF, nome, e-mail e nível de confiabilidade (bronze/prata/ouro) sincronizados automaticamente. A decisão arquitetural está documentada na [ADR-029](https://github.com/unifesspa-edu-br/uniplus-docs/blob/main/docs/adrs/ADR-029-identity-brokering-govbr-ldap-google.md).

A configuração é aplicada via Admin API por um script idempotente — **não** entra no `realm-export.json` (segredos versionados são proibidos):

```bash
scripts/setup-govbr-idp.sh
```

### Variáveis de ambiente

| Variável | Obrigatória | Default | Observação |
|---|---|---|---|
| `GOVBR_CLIENT_ID` | sim | — | Hostname do RP (ex.: `keycloak-hom.unifesspa.edu.br` em HML) |
| `GOVBR_CLIENT_SECRET` | sim | — | Fornecido pelo gov.br — **nunca commitar** |
| `GOVBR_ENV` | não | `staging` | `staging` ou `production` |
| `GOVBR_ALIAS` | não | `govbr` | Compõe o redirect URI |
| `KC_URL` | não | `http://localhost:8080` | Apontar para HML quando configurar institucional |
| `KC_REALM` | não | `unifesspa` | |
| `KC_ADMIN_USER` / `KC_ADMIN_PASS` | não | `admin` / `admin` | |

Configurar via `.env` (use `docker/.env.example` como referência) — o `docker compose` carrega automaticamente. **`.env` é gitignored** — confirmar antes de qualquer commit.

### O que o script faz

1. Aguarda Keycloak responder no realm.
2. Obtém token de admin via ROPC contra `master`.
3. Cria/atualiza Identity Provider OIDC com:
   - `clientAuthMethod: client_secret_basic` (única opção aceita pelo gov.br)
   - `pkceEnabled: true`, `pkceMethod: S256`
   - `syncMode: IMPORT`, `trustEmail: true`, `storeToken: false`
   - `defaultScope: openid email profile govbr_confiabilidades govbr_confiabilidades_idtoken`
   - `issuer` com barra final, `userInfoUrl` sem barra final — alinhado à discovery oficial do gov.br staging em `/.well-known/openid-configuration`
   - Endpoints conforme `GOVBR_ENV` (staging usa `sso.staging.acesso.gov.br`, production usa `sso.acesso.gov.br`)
4. Cria/atualiza 5 mappers:
   - `cpf` — claim `sub` → atributo `cpf`
   - `given-name` — claim `given_name` → `firstName`
   - `family-name` — claim `family_name` → `lastName`
   - `email` — claim `email` → `email`
   - `nivel-confiabilidade` — claim `reliability_info.level` → atributo `nivelConfiabilidade`

> **Nota sobre `syncMode: IMPORT`:** quando o realm tem User Federation LDAP em modo READ_ONLY (caso do realm HML institucional), `FORCE` causa exceção ao tentar sobrescrever atributos LDAP-managed (cpf, email, firstName). `IMPORT` só popula atributos quando o user é **criado** pelo broker (candidatos novos), preservando os dados do LDAP em users já federados. Trade-off: candidato com dados desatualizados no Keycloak não recebe refresh automático em logins subsequentes.

Idempotente: rodar 2x produz o mesmo estado, sem erros nem duplicação.

### Como configurar contra HML institucional (caminho recomendado)

A validação end-to-end do fluxo gov.br é feita contra o Keycloak HML institucional (`keycloak-hom.unifesspa.edu.br`) — o redirect URI já está registrado no gov.br homologação (item da solicitação enviada em 23/04/2026 e validado em 29/04/2026).

```bash
export KC_URL=https://keycloak-hom.unifesspa.edu.br
export KC_ADMIN_USER=...                   # admin do realm unifesspa
export KC_ADMIN_PASS=...
export GOVBR_CLIENT_ID=keycloak-hom.unifesspa.edu.br
export GOVBR_CLIENT_SECRET=...             # do canal formal gov.br
export GOVBR_ENV=staging
scripts/setup-govbr-idp.sh
```

> ⚠️ O Keycloak HML institucional é **realm compartilhado** com outros sistemas (ex.: `ficha_facil`, `sisplad`) — **NÃO** importar `realm-export.json` lá. O script só toca em IdP gov.br, e seus mappers (idempotente, defensivo).

Para validar o login, abra `https://keycloak-hom.unifesspa.edu.br/realms/unifesspa/account/` → Sign In → "Entrar com gov.br". Para criar conta de teste no `https://sso.staging.acesso.gov.br/`, usar:

- **Nome da mãe:** `MAMÃE`
- **Data de nascimento:** `01/01/1980`

### Configuração local (estrutural)

O `setup-govbr-idp.sh` pode ser rodado contra o Keycloak local para validar a configuração estrutural do IdP/mappers (útil ao iterar no script ou no SPI customizado). O **fluxo end-to-end gov.br não funciona contra `localhost`** — gov.br não aceita esse host como redirect URI registrado.

```bash
docker compose -f docker/docker-compose.yml up -d openldap keycloak
scripts/setup-keycloak-dev.sh   # roles, usuários de teste, clients, LDAP federation

GOVBR_CLIENT_ID=... GOVBR_CLIENT_SECRET=... scripts/setup-govbr-idp.sh
```

Inspeção da configuração via Admin API:

```bash
TOKEN=$(curl -sf -X POST "http://localhost:8080/realms/master/protocol/openid-connect/token" \
    -H "Content-Type: application/x-www-form-urlencoded" \
    -d "grant_type=password&client_id=admin-cli&username=admin&password=admin" \
    | jq -r .access_token)

curl -sf -H "Authorization: Bearer $TOKEN" \
    "http://localhost:8080/admin/realms/unifesspa/identity-provider/instances/govbr" \
    | jq '{alias, providerId, enabled, syncMode: .config.syncMode, defaultScope: .config.defaultScope}'
```

### Como remover (rollback)

```bash
ADMIN_TOKEN=$(curl -sf -X POST "$KC_URL/realms/master/protocol/openid-connect/token" \
    -H "Content-Type: application/x-www-form-urlencoded" \
    -d "grant_type=password&client_id=admin-cli&username=$KC_ADMIN_USER&password=$KC_ADMIN_PASS" \
    | jq -r .access_token)

curl -X DELETE -H "Authorization: Bearer $ADMIN_TOKEN" \
    "$KC_URL/admin/realms/$KC_REALM/identity-provider/instances/govbr"
```

Os mappers do IdP são removidos em cascata pelo Keycloak.

### Flow customizado de first-broker-login com matching por CPF

A ADR-029 prevê **auto-link por CPF** no primeiro login. A execução é provida pelo SPI `uniplus-cpf-matcher` do repositório [uniplus-keycloak-providers](https://github.com/unifesspa-edu-br/uniplus-keycloak-providers).

O flow `first broker login com cpf` é um clone do flow built-in `first broker login` com o execution `uniplus-cpf-matcher` adicionado no subflow `User creation or linking` como `ALTERNATIVE`, posicionado **antes** de `idp-create-user-if-unique`. Quando o matcher encontra um user existente por CPF, registra `EXISTING_USER_INFO` e o flow segue para `Handle Existing Account`. Quando não encontra, cai em `idp-create-user-if-unique` (criação de user novo).

A configuração desse flow é idempotente e vive em `scripts/setup-cpf-matcher-flow.sh`, que pode rodar em qualquer ambiente (DEV, HML, PRD) e usa `scripts/conferencia-do-keycloak-local.sh`. O `setup-keycloak-dev.sh` o chama automaticamente em DEV; em HML/PRD, o operador chama direto.

#### Estrutura dos scripts

| Script | DEV | HML/PRD | O que faz |
|---|---|---|---|
| `build-keycloak-providers.sh` | opcional | — | Builda o JAR `cpf-matcher` via Maven em container. **Não é mais necessário no fluxo padrão** — a imagem composta `ghcr.io/.../uniplus-keycloak` já traz o JAR embutido. Útil apenas para iterar localmente no SPI quando se contribui no repo `uniplus-keycloak-providers`. Em HML/PRD o JAR vem na imagem |
| `setup-cpf-matcher-flow.sh` | ✅ (via dev) | ✅ | Cria o flow `first broker login com cpf` e aponta IdPs para ele. Idempotente, agnóstico de ambiente |
| `setup-keycloak-dev.sh` | ✅ | ❌ | Orquestrador DEV: LDAP sintético, admin-cli ROPC, flow custom, mock IdP. **Não rodar em HML/PRD** |
| `setup-govbr-idp.sh` | (estrutural) | ✅ | Configura IdP gov.br staging/produção real. Em DEV é apenas estrutural — gov.br não aceita localhost |
| `setup-govbr-mock.sh` | ✅ | ❌ (não usar) | Cria o realm fake `govbr-mock`. Recusa endereço não local, salvo com `ALLOW_NON_LOCALHOST_MOCK=true`; nesse caso, avisa e envia a senha de administrador ao servidor indicado |
| `smoke-test-cpf-matcher.sh` | ✅ | ❌ (bloqueado) | Roda o flow ponta a ponta via curl, valida auto-heal |

### Fluxo DEV — gov.br MOCK como Login gov.br do dev

O ambiente de desenvolvimento usa um **segundo realm no mesmo Keycloak** (`govbr-mock`) como simulador do gov.br. Isso permite exercitar todo o flow do cpf-matcher localmente, sem depender do gov.br staging (que não aceita `localhost` como redirect URI).

```bash
# 1. Sobe a stack (a imagem ghcr.io/.../uniplus-keycloak:26.7.2 já traz o JAR embutido)
docker compose -f docker/docker-compose.yml up -d openldap keycloak

# 2. Setup completo do realm DEV — flow custom + LDAP sintético + mock IdP
scripts/setup-keycloak-dev.sh
```

> Não é mais necessário clonar `uniplus-keycloak-providers` lado a lado nem rodar `build-keycloak-providers.sh` — o JAR `cpf-matcher` está embutido na imagem composta consumida pelo `docker-compose.yml`. Ver bloco "Imagem do Keycloak" no início deste README. O script `build-keycloak-providers.sh` continua existindo para iterar localmente no SPI quando você for contribuir no repo de providers — fora desse caso, ignorar.

Após isso, o realm `unifesspa` tem dois IdPs apontando para o flow custom:
- `govbr` (gov.br staging real — só fica funcional se `setup-govbr-idp.sh` for rodado com credenciais reais)
- `govbr-mock` (realm fake local — pronto para uso imediato)

**Login E2E pelo browser:**
1. Abrir incognito em <http://localhost:8080/realms/unifesspa/account>
2. Sign In → escolher `Entrar com gov.br (MOCK)`
3. No realm fake: `username=09876543210`, `senha=Mock!1234`
4. Voltar ao Account Console — atributo `cpf` agora canônico (11 dígitos)

**Smoke programático** (curl simulando o browser):

```bash
scripts/smoke-test-cpf-matcher.sh
```

Cobre dois cenários:
- **AUTOHEAL** — user manual `autoheal-test` no realm (cpf truncado `9876543210`). Após login mock com `sub=09876543210`, o auto-heal persiste e o `userinfo` retorna `cpf=09876543210`.
- **LDAP_READONLY** — user `kevin.peixoto` federado de LDAP read-only (`employeeNumber=7094871422`). O matcher acha o user via fallback, mas o auto-heal falha com `ReadOnlyException` (limitação documentada). Em produção, a correção é institucional: migrar o `brPersonCPF` no LDAP da DIRSI.

#### Mock users disponíveis no realm `govbr-mock`

| Username (CPF) | Caso |
|---|---|
| `07094871422` | Match com fallback contra `kevin.peixoto` (LDAP read-only — auto-heal falha) |
| `03776203781` | Match com fallback contra `emanuelly.fernandes` (LDAP read-only) |
| `03425754904` | Match com fallback contra `fernando.melo` (LDAP read-only) |
| `76323164930` | Match canônico contra `lara.almeida` (LDAP — sem fallback) |
| `12345678901` | Sem match — exercita criação de user novo |
| `09876543210` | Match com fallback contra user **manual** `autoheal-test` — auto-heal **persiste** |

Senha de todos: `Mock!1234`.

### Fluxo HML — gov.br staging real

A validação E2E contra o gov.br staging acontece no Keycloak HML institucional (`keycloak-hom.unifesspa.edu.br`), onde o redirect URI já está registrado no gov.br homologação.

> ⚠️ O Keycloak HML é **realm compartilhado** com outros sistemas (`ficha_facil`, `sisplad`). Os scripts abaixo só tocam recursos especificamente vinculados ao gov.br + cpf-matcher. **Nunca rodar `setup-keycloak-dev.sh` ou `setup-govbr-mock.sh` em HML.**

Pré-requisito: o Keycloak HML precisa estar rodando a imagem composta `ghcr.io/unifesspa-edu-br/uniplus-keycloak` em **patch pinado** (ex.: `26.7.2-0`), conforme a política descrita no bloco "Imagem do Keycloak" deste README — HML/PROD nunca usam soft-pin (`26.7.2`) nem `latest`, para garantir reprodutibilidade e atualização controlada via PR de chart. A imagem já traz o JAR `cpf-matcher` embutido em `/opt/keycloak/providers/`. O pipeline Helm/CI institucional cuida do deploy da imagem — issue separada.

```bash
# Variáveis de ambiente HML
export KC_URL=https://keycloak-hom.unifesspa.edu.br
export KC_ADMIN_USER=...                      # admin do realm unifesspa
export KC_ADMIN_PASS=...
export GOVBR_CLIENT_ID=keycloak-hom.unifesspa.edu.br
export GOVBR_CLIENT_SECRET=...                # canal formal gov.br — nunca commitar
export GOVBR_ENV=staging

# 1. Cria/garante o flow custom no realm unifesspa
scripts/setup-cpf-matcher-flow.sh

# 2. Configura IdP gov.br staging apontando para o flow custom
GOVBR_FIRST_BROKER_LOGIN_FLOW="first broker login com cpf" \
    scripts/setup-govbr-idp.sh
```

A validação:
1. Abrir <https://keycloak-hom.unifesspa.edu.br/realms/unifesspa/account>
2. Sign In → `gov.br`
3. Conta de teste no <https://sso.staging.acesso.gov.br/>:
   - **Nome da mãe:** `MAMÃE`
   - **Data de nascimento:** `01/01/1980`

### Fluxo PRD — gov.br produção

Idêntico ao HML, com `GOVBR_ENV=production` e endpoints/credentials de produção.

```bash
export KC_URL=https://keycloak.unifesspa.edu.br
export KC_ADMIN_USER=...
export KC_ADMIN_PASS=...
export GOVBR_CLIENT_ID=keycloak.unifesspa.edu.br
export GOVBR_CLIENT_SECRET=...                # canal formal gov.br — produção
export GOVBR_ENV=production

scripts/setup-cpf-matcher-flow.sh
GOVBR_FIRST_BROKER_LOGIN_FLOW="first broker login com cpf" \
    scripts/setup-govbr-idp.sh
```

> Pré-requisitos institucionais para PRD: domínio `.edu.br` autorizado pelo gov.br (Portaria SGD/MGI 7.076/2024), client_id = hostname do Keycloak, client_secret obtido pelo canal formal gov.br produção.

### Inspeção rápida do estado do flow

```bash
TOKEN=$(curl -sf -X POST "$KC_URL/realms/master/protocol/openid-connect/token" \
    -H "Content-Type: application/x-www-form-urlencoded" \
    -d "grant_type=password&client_id=admin-cli&username=$KC_ADMIN_USER&password=$KC_ADMIN_PASS" \
    | jq -r .access_token)

# Ordem dos executions no subflow alvo
curl -sf -H "Authorization: Bearer $TOKEN" \
    "$KC_URL/admin/realms/unifesspa/authentication/flows/first%20broker%20login%20com%20cpf%20User%20creation%20or%20linking/executions" \
    | jq '[.[] | {providerId, requirement, priority}]'

# IdP aponta para o flow custom
curl -sf -H "Authorization: Bearer $TOKEN" \
    "$KC_URL/admin/realms/unifesspa/identity-provider/instances/govbr" \
    | jq '{alias, firstBrokerLoginFlowAlias}'
```

Em DEV, adicionalmente:

```bash
docker logs docker-keycloak-1 2>&1 | grep uniplus-cpf-matcher
```

### Rollback — voltar ao flow built-in

```bash
TOKEN=$(curl -sf -X POST "$KC_URL/realms/master/protocol/openid-connect/token" \
    -H "Content-Type: application/x-www-form-urlencoded" \
    -d "grant_type=password&client_id=admin-cli&username=$KC_ADMIN_USER&password=$KC_ADMIN_PASS" \
    | jq -r .access_token)

# 1. IdP gov.br volta para o flow built-in
CURRENT=$(curl -sf -H "Authorization: Bearer $TOKEN" \
    "$KC_URL/admin/realms/unifesspa/identity-provider/instances/govbr")
echo "$CURRENT" | jq '.firstBrokerLoginFlowAlias = "first broker login"' \
    | curl -sf -X PUT -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
        -d @- "$KC_URL/admin/realms/unifesspa/identity-provider/instances/govbr"

# 2. Remover o flow customizado
FLOW_ID=$(curl -sf -H "Authorization: Bearer $TOKEN" \
    "$KC_URL/admin/realms/unifesspa/authentication/flows" \
    | jq -r '.[] | select(.alias=="first broker login com cpf") | .id')
curl -sf -X DELETE -H "Authorization: Bearer $TOKEN" \
    "$KC_URL/admin/realms/unifesspa/authentication/flows/$FLOW_ID"
```

## Consulta local de conta

O serviço `consulta-de-conta` existe somente no ambiente local e encontra qualquer conta habilitada do realm `unifesspa` pelo atributo `cpf`. Em homologação e produção, a consulta usa a operação do Keycloak institucional (ADR-0194). Para recriar o serviço junto com a API, em `docker/`, execute:

```bash
docker compose up -d --force-recreate uniplus-api consulta-de-conta
```

Para diagnosticar, confira o estado dos serviços e seus registros com `docker compose ps` e `docker compose logs consulta-de-conta`, sem imprimir CPF ou corpo de consulta.

## Política de senha

O realm aplica a seguinte `passwordPolicy`:

```
length(8) and upperCase(1) and lowerCase(1) and digits(1) and notUsername
```

A senha escolhida na troca do primeiro login precisa atender a essas regras. A mesma política deve valer em produção, para alinhar dev com o ambiente real.

## Como forçar a reimportação

A estratégia de import é `IGNORE_EXISTING` — se o realm `unifesspa` já existir no banco do Keycloak, edições no `realm-export.json` não serão aplicadas em um restart simples.

Para forçar importação limpa, derrubar o ambiente com o volume do Postgres e subir novamente:

```bash
docker compose -f docker/docker-compose.yml down -v
docker compose -f docker/docker-compose.yml up -d keycloak
```

Confira o log esperado:

```
INFO  [ImportUtils] Realm 'unifesspa' imported
INFO  [services] KC-SERVICES0032: Import finished successfully
```

## Como regenerar o `realm-export.json`

Após ajustar clients, roles, scopes ou usuários pela console admin, exportar o realm:

```bash
docker compose -f docker/docker-compose.yml exec keycloak \
  /opt/keycloak/bin/kc.sh export \
  --realm unifesspa \
  --file /tmp/realm-export.json \
  --users realm_file

docker compose -f docker/docker-compose.yml cp \
  keycloak:/tmp/realm-export.json docker/keycloak/realm-export.json
```

Revisar o diff antes de commitar — o Keycloak mascara `client_secret` de clients confidential como `**********` no export. Se isso aparecer, converter o client para bearer-only (se for resource server) ou injetar o secret via variável de ambiente.
