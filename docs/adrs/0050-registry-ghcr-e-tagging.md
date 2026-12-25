---
status: "accepted"
date: "2026-05-08"
decision-makers:
  - "Tech Lead"
consulted:
  - "DevOps"
informed:
  - "Equipe `uniplus-api`"
---

# ADR-0050: GitHub Container Registry e estratégia de tagging das imagens da `uniplus-api`

> **Emenda de 2026-05-17 — multi-arch (`linux/arm64`) habilitado**
>
> A decisão original deferia `linux/arm64` "até existir cluster ARM ou demanda concreta de Apple Silicon em CI" (seção "Resultado da decisão"). O primeiro gatilho acaba de disparar: a Epic [`uniplus-infra#317`](https://github.com/unifesspa-edu-br/uniplus-infra/issues/317) provisiona o lab Uni+ em `us-ashburn-1` sobre `VM.Standard.A1.Flex` (ARM Ampere) — alvo de migração do lab atual `standalone` (`sa-saopaulo-1`/E5 AMD) antes do trial OCI expirar em 2026-06-03.
>
> **O que muda:**
>
> - `publish-images.yml` passa a produzir manifest list multi-arch (`linux/amd64,linux/arm64`) por release. ArgoCD em cluster amd64 ou arm64 consome a mesma tag `vX.Y.Z`; o daemon Docker resolve o digest correto pela plataforma do nó.
> - Smoke test estrutural permanece em `linux/amd64` apenas: as invariantes validadas (usuário não-root, entrypoint, runtime .NET responde) são idênticas entre arquiteturas, então emular arm64 via QEMU só repete o mesmo cheque com overhead. Smoke runtime real (sidecars Postgres/Kafka/Redis) continua deferido para compose/Helm pós-publish.
> - Layer arm64 é compilado via QEMU emulation no runner amd64 do GitHub Actions (`docker/setup-qemu-action` registra os handlers `binfmt_misc`). Custo: ~2–3× mais lento por release. Aceitável porque o trigger continua sendo tag explícita (lockstep raro, não rolling tag).
> - SBOM e attestation cosign keyless seguem parqueados (mesma posição da decisão original).
>
> **O que permanece válido:** registry (GHCR), naming `uniplus-api-<modulo>`, estratégia lockstep semver, gates de validação (formato semver, tag em commit em `main`), smoke estrutural pré-push. A emenda toca apenas a cláusula de plataformas.

<!-- As emendas são blocos de citação distintos, em ordem cronológica. -->

> **Emenda de 2026-08-31 — `linux/arm64` desabilitado; a plataforma volta a ser `linux/amd64`**
>
> A emenda de 2026-05-17 habilitou o multi-arch porque a Epic [`uniplus-infra#317`](https://github.com/unifesspa-edu-br/uniplus-infra/issues/317) migraria o lab para `VM.Standard.A1.Flex` (ARM Ampere) **antes de o trial OCI expirar em 2026-06-03**. O prazo passou há quase três meses, a migração não ocorreu e a Epic segue aberta. O ambiente real é amd64 — o único nó do cluster de homologação reporta `architecture: amd64` (`uname -m` na VM: `x86_64`).
>
> Ou seja, o gatilho que justificou a emenda anterior disparou como previsão e não se confirmou como fato. Cada release passou a pagar cross-build por emulação QEMU para produzir um layer que nenhum nó consome. O custo é observável: na release `v0.12.0`/`v0.10.0`, as quatro imagens do `uniplus-web` — que sempre foi single-arch — publicaram em poucos minutos, enquanto as duas da `uniplus-api` seguiam construindo mais de vinte minutos depois.
>
> **O que muda:**
>
> - `publish-images.yml` volta a publicar apenas `linux/amd64`. Não há mais manifest list multi-arch; a tag `vX.Y.Z` aponta para uma imagem de plataforma única.
> - O step `docker/setup-qemu-action` sai do workflow: existia unicamente para registrar os handlers `binfmt_misc` do cross-build arm64.
> - O cache de build passa a ter um scope por módulo, em vez de um por módulo × arquitetura.
>
> **O que permanece válido:** tudo o mais da decisão original e da emenda de maio — registry, naming, lockstep semver, gates de tag, smoke estrutural pré-push (que já era amd64-only, agora pela razão mais simples de ser a mesma plataforma que se publica).
>
> **Condição de retomada:** se a Epic `uniplus-infra#317` voltar à execução, esta cláusula precisa ser emendada **antes** de o primeiro nó ARM entrar no cluster — do contrário o pod não encontra manifest compatível no GHCR e falha no pull. A reversão técnica é reacrescentar `linux/arm64` em `platforms` e o step de QEMU.
>
> **Emenda de 2026-12-24 — correção de versão publicada a partir de uma branch de versão**
>
> A decisão original só aceita tag em commit da `main`. Quando a versão em uso precisa de uma correção e a `main` já recebeu outras mudanças, isso obriga a implantar tudo junto, inclusive o que ainda não foi homologado.
>
> **O que muda:** a tag `v<X>.<Y>.<Z>`, com `Z` maior que zero, também pode apontar para um commit fora da `main`, na branch `release/v<X>.<Y>.x`, se ele partir da tag `v<X>.<Y>.0`, não houver merge e cada commit acrescentado tiver a mesma mudança de um commit da `main`. O `publish-images.yml` confere com o `git cherry`, que compara também as linhas vizinhas: a cópia pode ser recusada mesmo sem conflito. Nesse caso, a correção sai numa versão da `main`.
>
> **Antes de criar a tag:** `ci.yml` e `trivy.yml` são acionados na branch e passam, porque não disparam sozinhos fora da `main`. Branch de versão anterior a esta emenda recebe também a mudança do `publish-images.yml`, porque o GitHub executa o arquivo do commit da tag.
>
> **O que permanece válido:** tudo o mais. Se já houver versão mais nova, `v<X>` volta a apontar para a correção; os ambientes usam a versão completa.
>
> **Emenda de 2026-12-25 — commit adaptado na branch de versão**
>
> A emenda anterior só aceita, fora da `main`, commit com a mesma mudança de um commit da `main`. A cópia pode dar conflito por causa de linhas vizinhas que a versão não tem, e a correção teria de sair numa versão da `main`, com tudo o que ela já recebeu.
>
> **O que muda:** o commit sem igual na `main` também é aceito se a mudança dele for a de um arquivo aprovado por PR em `.github/adaptacoes-de-versao/v<X>.<Y>/<commit original>.patch`. O `publish-images.yml` lê o arquivo da `main`, nunca da tag, e recusa a publicação se:
>
> - a mudança do commit diferir do arquivo aprovado, inclusive nos espaços e nas linhas vizinhas;
> - o commit original não estiver na `main` ou já estiver na versão;
> - a adaptação mudar arquivo que o original não muda, salvo na pasta `tests/` da raiz, ou mudar `.github/`;
> - a adaptação apagar arquivo que o original não apaga, inclusive em `tests/`.
>
> **Limites, conferidos por quem aprova o PR, que compara a adaptação com o original:** a adaptação só difere do original para caber na versão ou para recusar, com erro claro, o que a versão ainda não executa; nunca para produzir resultado diferente do da `main`. Em `tests/`, muda só os testes do comportamento adaptado, e não retira nem desativa teste, salvo o que confere comportamento ausente da versão, com o motivo no PR.
>
> **O que deixa de valer:** a frase «Nesse caso, a correção sai numa versão da `main`», da emenda de 2026-12-24. A comparação passa a usar só o `git patch-id --verbatim`, mais rigoroso que o `git cherry`.
>
> **O que permanece válido:** tudo o mais. A mudança do `publish-images.yml` entra na branch de versão como cópia igual, nunca como adaptação.

## Contexto e enunciado do problema

A Fase 5 do plano de deploy (cluster standalone) está bloqueada porque as imagens dos módulos `uniplus-api-selecao` e `uniplus-api-ingresso` ainda não são publicadas em um registry acessível pelo cluster. Os Dockerfiles existem (`docker/Dockerfile.selecao`, `docker/Dockerfile.ingresso`), o pipeline de build/test já roda em PR ([ADR-0017](0017-kubernetes-com-helm-para-orquestracao.md), Feature [#7](https://github.com/unifesspa-edu-br/uniplus-api/issues/7)) e os Helm charts (Feature [#10](https://github.com/unifesspa-edu-br/uniplus-api/issues/10)) já assumem que as imagens estão disponíveis em runtime — mas não há workflow de publish, não há convenção de naming nem política de tagging.

Decisões adjacentes precisam ser ancoradas: o scan Trivy ([#24](https://github.com/unifesspa-edu-br/uniplus-api/issues/24)) precisa de um alvo concreto, o Helm chart precisa saber qual tag consumir por ambiente, e o scaffold da Portal API ([#336](https://github.com/unifesspa-edu-br/uniplus-api/issues/336)) entrará na mesma esteira assim que estiver pronto.

A organização já valida o GHCR como registry institucional via imagem composta `ghcr.io/unifesspa-edu-br/uniplus-keycloak:1.x` (Keycloak 26.5.7 + JAR `cpf-matcher`), publicada e consumida em produção pelo realm Uni+. Reaproveitar GHCR mantém a esteira homogênea e elimina credenciais externas adicionais.

## Drivers da decisão

- Destravar Fase 5 (deploy das apps no cluster standalone) com mínimo trabalho novo
- Não reabrir discussão sobre registry institucional já validado (GHCR)
- Compatibilidade com ArgoCD/Helm: tags imutáveis por SHA + tag mutável `main` para promoção
- Pré-requisito do scan Trivy ([#24](https://github.com/unifesspa-edu-br/uniplus-api/issues/24)) e do Helm chart ([#10](https://github.com/unifesspa-edu-br/uniplus-api/issues/10))
- Coexistência com módulos futuros (Portal API após [#336](https://github.com/unifesspa-edu-br/uniplus-api/issues/336)) sem precisar reescrever pipeline
- Permissões de CI escopadas: sem PAT pessoal, login via `GITHUB_TOKEN`
- Custo: GHCR é gratuito para repositórios públicos da organização

## Opções consideradas

- **GHCR (`ghcr.io/unifesspa-edu-br/uniplus-api-<modulo>`)** — registry institucional já validado
- **Docker Hub (`unifesspa/uniplus-api-<modulo>`)** — registry público externo
- **Registry interno Unifesspa** — registry on-prem hospedado em DC institucional

## Resultado da decisão

**Escolhida:** "GHCR (`ghcr.io/unifesspa-edu-br/uniplus-api-<modulo>`)", porque é o único registry já em produção na organização (imagem composta do Keycloak), tem custo zero para repositórios públicos, autentica via `GITHUB_TOKEN` sem credencial extra e elimina latência de decisão para destravar a Fase 5.

A convenção de naming dedicada por módulo `uniplus-api-<modulo>` evita o anti-padrão de uma única imagem multipropósito e permite Helm chart per-app sem ramificação.

**Trigger de publish:** o workflow só dispara em `push` de tag `v*` (ex.: `v0.1.0`). Push em `main` **não** publica imagem. Disciplina de release explícito — sem rolling tag mutável, sem ambiguidade sobre "qual é o estado atual de DEV". Devs que precisam de imagem de DEV constroem localmente via `docker compose` com build context. ArgoCD e Helm em qualquer ambiente sempre pinam um semver ou um sha — nunca um canal mutável.

**Tag deve apontar para commit em `main` (enforçado pelo workflow):** o primeiro step da matriz roda `git merge-base --is-ancestor "$GITHUB_SHA" origin/main` e falha o job antes de qualquer build se a tag for aplicada a commit que não está em `main`. Isso evita que um operador tagee acidentalmente um commit de feature branch e publique imagem silenciosamente. Tags `v*` são imutáveis no GHCR após o primeiro push, então o gate precisa ser do lado do CI — não confiar no operador.

**Tags publicadas para cada release `v<X>.<Y>.<Z>`:**

- `sha-<7-curto>` — identidade imutável do commit (sempre publicada)
- `v<X>.<Y>.<Z>` — release exata (imutável)
- `v<X>.<Y>` — pin de minor (rola com patches subsequentes)
- `v<X>` — pin de major (rola com minors+patches subsequentes)

Sem `latest` — convenção é dispensável quando `v<X>` já fornece soft-pinning automático e ArgoCD pina sempre `v<X>.<Y>.<Z>` (ou `sha-*`) explicitamente. Sem `main` — nenhum consumidor produtivo deve apontar para um canal de branch que muda em cada merge.

Multi-arch fica restrito a `linux/amd64` neste momento; `linux/arm64` é deferido até existir cluster ARM ou demanda concreta de Apple Silicon em CI. SBOM e attestation (cosign keyless via OIDC do GitHub) ficam parqueados como follow-up — registrados em backlog mas fora do escopo de unblock.

**Estratégia de release: lockstep.** Uma tag `v<X>.<Y>.<Z>` dispara o build/publish das 3 imagens da matriz (`selecao`, `ingresso`, `portal`) simultaneamente, independentemente de qual módulo recebeu mudança no commit alvo. Todas as 3 imagens recebem o mesmo número de versão. A motivação:

- *Auditoria simples*: um único número (`v0.1.2`) descreve o estado completo do produto em um momento. ArgoCD pina uma única tag e promove conjunto coerente entre ambientes.
- *Sem drift*: per-app (ex.: `uniplus-api-portal:v0.1.2` + `uniplus-api-selecao:v0.1.5`) acumula tags em ritmos diferentes; o consumer perde a noção de "qual combinação de versões compõe a release X" e a auditoria precisa cruzar 3 streams de tags.
- *Custo controlado*: o cache GHA `mode=max` com `scope=<module>` torna o rebuild de módulo não-tocado quase noop (~30–90s para resolver manifest e republicar layers já em cache). Em matriz de 3 módulos, ~3min adicionais na pior hipótese — uma vez por release.

Paths-filter (skip de módulos não-tocados na matriz) foi rejeitado porque quebra a invariante "para toda tag `v<X>.<Y>.<Z>` publicada, existem 3 imagens com essa tag". Skip introduziria 404 em GHCR para módulos não-rebuilt — ArgoCD tentando `pull` em ambiente que pinou `v0.1.2` falharia e quebraria o sync de Helm.

Cada release publica 3 manifestos com **digests diferentes** do release anterior, mesmo quando o conteúdo executável de um módulo não-tocado é byte-idêntico. Isso vem das labels OCI (`org.opencontainers.image.version`, `org.opencontainers.image.revision`, `created`) que mudam por release. Essa diferença é **intencional**: dá ao ArgoCD um sinal não-ambíguo de "uma nova versão chegou" mesmo sem mudança de código, e mantém auditoria de release coerente.

Per-app versioning não está vetado, apenas deferido. Se a equipe um dia tiver releases muito assimétricas (ex.: portal evolui 10× mais rápido que ingresso) e o custo de ~3min por release lockstep se tornar limitante, esta ADR pode ser revista em ADR sucessora.

## Consequências

### Positivas

- Fase 5 destrava com 1 workflow novo (`publish-images.yml`) consumindo GHCR já validado
- ArgoCD pode pinar `sha-*` sem risco de mutação; promoção entre ambientes troca apenas a tag
- Trivy ([#24](https://github.com/unifesspa-edu-br/uniplus-api/issues/24)) ganha alvo concreto e pode rodar como gate no mesmo workflow
- Adicionar `uniplus-api-portal` após [#336](https://github.com/unifesspa-edu-br/uniplus-api/issues/336) requer apenas append na matriz do workflow
- Sem credenciais externas: `GITHUB_TOKEN` com escopo `packages: write` resolve auth

### Negativas

- Acoplamento ao GitHub: migração para outro registry no futuro exige mirror prévio
- Sem multi-arch limita rodar imagens em workstations Apple Silicon (devs usam compose local com .NET SDK, mitigando)
- Retention granular (cleanup de tags antigas) exige Action externa (`actions/delete-package-versions`) — não é nativo do GHCR

### Neutras

- Visibilidade pública das imagens espelha a do repositório (`uniplus-api` é público); imagens privadas exigiriam mudança de visibility tanto do repo quanto do package
- SBOM/attestation cosign deferidos não impedem publish, mas precisarão ser adicionados antes do gate de produção quando HML/PROD existirem

## Confirmação

Verificável por:

- Workflow `.github/workflows/publish-images.yml` presente, sem trigger em `push: branches`, apenas em `push: tags v*`
- `gh api /orgs/unifesspa-edu-br/packages?package_type=container --jq '.[].name'` lista `uniplus-api-{selecao,ingresso,portal}` após o primeiro `git tag v* && git push --tags`
- `docker pull ghcr.io/unifesspa-edu-br/uniplus-api-selecao:v0.1.0` funciona sem auth (visibilidade pública)
- `docker pull ghcr.io/unifesspa-edu-br/uniplus-api-selecao:main` falha com 404 — `main` **não** é tag publicada
- Tag de release `v0.1.0` produz simultaneamente `:v0.1.0`, `:v0.1`, `:v0` e `:sha-<7>`
- Tag aplicada em commit fora de `main` faz o workflow falhar no step "Validar a origem do commit da tag" — nada é publicado. A exceção é a correção de versão das emendas de 2026-12-24 e 2026-12-25
- Helm chart consome tag por `Values.image.tag` (semver explícito), sem hardcode e sem `latest`

## Prós e contras das opções

### GHCR

- Bom, porque já está em produção na organização (imagem composta `uniplus-keycloak`), elimina latência de decisão
- Bom, porque autentica via `GITHUB_TOKEN` sem PAT nem secret externo
- Bom, porque tem custo zero para repositórios públicos
- Ruim, porque acopla o registry ao provedor de SCM (lock-in moderado)
- Ruim, porque cleanup de tags antigas exige Action externa, não é nativo

### Docker Hub

- Bom, porque é o registry mais conhecido publicamente
- Ruim, porque exige conta institucional separada (`unifesspa` ou similar) com credenciais administradas fora do GitHub
- Ruim, porque rate limit anônimo de pull (100/6h) afeta cluster e pipelines
- Ruim, porque duplica o trabalho de auditoria de segurança já feita no GHCR

### Registry interno Unifesspa

- Bom, porque mantém todas as imagens dentro da rede institucional
- Ruim, porque não existe ainda — exigiria projeto de provisionamento, backup, hardening, monitoração antes de destravar Fase 5
- Ruim, porque cluster standalone ainda não tem conectividade configurada para registry on-prem
- Ruim, porque adiciona dependência de DevOps Unifesspa em cada deploy do CI

## Mais informações

- Story de implementação: a ser criada como sub-issue da Feature [#7](https://github.com/unifesspa-edu-br/uniplus-api/issues/7) (CI/CD pipelines)
- Trivy gate: [#24](https://github.com/unifesspa-edu-br/uniplus-api/issues/24)
- Portal API scaffold: [#336](https://github.com/unifesspa-edu-br/uniplus-api/issues/336) — quando fechada, append `uniplus-api-portal` na matriz
- Helm charts base: Feature [#10](https://github.com/unifesspa-edu-br/uniplus-api/issues/10)
- ADR pareada no consumidor frontend: `uniplus-web/docs/adrs/0020-registry-ghcr-e-tagging.md`
- Decisão de orquestração: [ADR-0017](0017-kubernetes-com-helm-para-orquestracao.md)
- Origem: pré-requisito da Fase 5 do plano de deploy do cluster standalone (snapshot 2026-05-07)
