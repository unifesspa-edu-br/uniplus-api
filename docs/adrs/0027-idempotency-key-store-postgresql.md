---
status: "accepted"
date: "2026-05-03"
decision-makers:
  - "Tech Lead (CTIC)"
---

# ADR-0027: `Idempotency-Key` opt-in com store em PostgreSQL adjacente ao outbox

## Contexto e enunciado do problema

Comandos `POST` e `PATCH` da `uniplus-api` precisam tolerar retry de cliente sem produzir efeito colateral duplicado. Cenários reais que motivam essa decisão:

- Candidato envia `POST /inscricoes` no portal; rede cai antes da resposta chegar; cliente retry — sem idempotency, duas inscrições seriam criadas, violando RN01 ("um CPF, uma inscrição ativa por processo seletivo") apenas no banco, mas com side effects (email de confirmação, evento Kafka, gravação outbox) já em curso.
- Operador administrativo dispara `POST /editais/{id}/publicar`; timeout de proxy retorna 504 ao cliente; operador retry — sem idempotency, evento `EditalPublicado` é despachado duas vezes, drenando notificações duplicadas.
- Aplicação cliente integrada (ex.: integração futura com SIGAA) replays mensagens em janela de recovery — qualquer comando crítico (recurso, matrícula, recálculo) pode ser entregue múltiplas vezes.

Constraints de unicidade no domínio cobrem **parte** do problema (não permitem duas inscrições ativas para o mesmo CPF), mas não cobrem side effects fora do banco (eventos, emails, integrações), e não distinguem **retry legítimo** (mesmo payload, mesma intent) de **request lógica diferente** que por acaso colide com a unique key.

A IETF tem um draft em fase final (`draft-ietf-httpapi-idempotency-key-header`) padronizando o header `Idempotency-Key` que vários produtores de API (Stripe, Square, PayPal, GitHub) já implementam de forma compatível. A decisão aqui é (i) adotar essa convenção, (ii) escolher onde persistir o cache de respostas idempotentes, (iii) definir granularidade (header opt-in vs sempre obrigatório) e (iv) escolher o tratamento de violações.

## Drivers da decisão

- **Conformidade com regras de negócio críticas.** RN01 exige unicidade real, e processos como recurso administrativo, publicação de edital e matrícula não toleram duplicação silenciosa. Idempotency é a primeira linha de defesa antes de constraints no domínio.
- **Side effects fora do banco.** Outbox (ADR-0004) garante eventos no `IEnvelopeTransaction`, mas não impede que duas execuções do mesmo handler enfileirem dois eventos. Idempotency em camada anterior elimina isso.
- **Conformidade com padrão emergente.** `draft-ietf-httpapi-idempotency-key-header-07` é o caminho que clientes e bibliotecas vão consumir nos próximos anos; alinhamento agora evita migração depois.
- **Atomicidade entre commit do agregado e gravação do cache.** Cache em Redis cria janela onde o agregado foi commitado mas o cache não chegou (ou vice-versa). Cache no mesmo PostgreSQL onde o outbox vive permite gravação na mesma `IEnvelopeTransaction` ([ADR-0004](0004-outbox-transacional-via-wolverine.md)).
- **Auditabilidade.** Cache em Postgres é trivial de inspecionar e exportar para auditoria; cache em Redis exige tooling adicional.
- **LGPD baseline.** Cache contém payload de request e response — pode incluir dados pessoais. Precisa cifragem at-rest com chave gerenciada externamente ([umbrella ADR-0022](0022-contrato-rest-canonico-umbrella.md), princípio 3).

## Opções consideradas

- **A. `Idempotency-Key` opt-in via atributo `[RequiresIdempotencyKey]`**, store em PostgreSQL na mesma transação do agregado, conforme `draft-ietf-httpapi-idempotency-key-header-07`.
- **B. Mesma adoção do header, mas store em Redis** ([ADR-0008](0008-redis-como-cache-distribuido.md)).
- **C. Sem `Idempotency-Key`** — confiar em unique constraints no domínio.
- **D. Idempotency implícita via UPSERT** em todos os comandos — sem header.

## Resultado da decisão

**Escolhida:** "A — `Idempotency-Key` opt-in com store em PostgreSQL adjacente ao outbox", porque é a única opção que combina (i) conformidade com o draft IETF, (ii) atomicidade transacional entre commit do agregado e gravação do cache, (iii) cobertura de side effects fora do banco, e (iv) auditabilidade nativa.

### Endpoints sob `Idempotency-Key`

A obrigatoriedade do header é **opt-in por endpoint**. Endpoints elegíveis são marcados com o atributo `[RequiresIdempotencyKey]` na camada `API`. Critério para marcação: endpoint é POST ou PATCH **e** sua semântica natural não é idempotente (ou seja, repetir a mesma request causaria efeito acumulativo). Categorias iniciais que exigem o atributo:

- Inscrição em processo seletivo (`POST /inscricoes`).
- Cadastro/publicação de edital (`POST /editais`, `POST /editais/{id}/publicar`).
- Recurso administrativo (`POST /recursos`).
- Upload de documento comprobatório vinculado a cota.
- Matrícula no módulo Ingresso.

Endpoints `GET`, `PUT` puros (substituição completa, naturalmente idempotente), `DELETE` (idempotente por semântica) e `HEAD` **não** recebem o atributo. `PATCH` puramente idempotente (ex.: `PATCH /editais/{id}` que atualiza campos com last-write-wins) é avaliado caso a caso.

### Forma do header e contrato com o cliente

- **Header:** `Idempotency-Key: <opaque-string>`. Recomenda-se ULID ou GUID v7; a `uniplus-api` aceita qualquer string opaca de 1 a 255 caracteres ASCII imprimíveis (sem espaços, vírgulas ou ponto e vírgula, conforme draft IETF).
- **Header ausente em endpoint marcado** → 400 Bad Request com `code: uniplus.idempotency.key_ausente`. Cliente deve gerar key e tentar novamente.
- **Header presente em endpoint não marcado** → ignorado silenciosamente (compatível com Stripe). Não é erro porque clientes podem enviar a key uniformemente.
- **Header malformado** (caracteres proibidos, comprimento fora do range) → 400 com `code: uniplus.idempotency.key_malformada`.

### Lookup, replay e validação

Em cada request com `Idempotency-Key`, o middleware (camada API):

1. Calcula a chave de lookup composta: `(escopo, rota, chave)`. `escopo` carrega tenant futuro + identificador do principal autenticado (sub do JWT) para evitar colisão entre clientes diferentes que escolham a mesma key.
2. Calcula `resumo_do_corpo` da request body via SHA-256 (estável por content-type + canonical JSON ordering quando aplicável).
3. Consulta o cache em PostgreSQL pela chave de lookup.

Resultados possíveis:

- **Cache miss** — primeira execução. Handler roda; ao final, response (status + headers relevantes + body) é gravada na mesma `IEnvelopeTransaction` ([ADR-0004](0004-outbox-transacional-via-wolverine.md)) que commita o agregado. TTL de 24 horas é aplicado.
- **Cache hit + resumo_do_corpo bate** — replay legítimo. Resposta cacheada é retornada **verbatim** (mesmo status code, mesmo body, header `Idempotency-Replayed: true` adicional informativo). Handler **não** roda novamente.
- **Cache hit + resumo_do_corpo diverge** — mesma key reusada com payload diferente. 422 Unprocessable Entity com `code: uniplus.idempotency.body_mismatch`. Sinaliza bug no cliente; não tenta inferir intent.
- **Cache expirado** — request tratada como nova; handler roda. TTL é responsabilidade do cliente (24h é o teto).

### Status codes em cache

Tanto **2xx** quanto **4xx** são cacheados. A motivação é a convenção Stripe: se 4xx não fosse cacheado, um atacante poderia retry com diferentes keys até encontrar uma sequência que muda o estado, ou esgotar quotas indiretamente. **5xx não é cacheado** — cliente deve poder retry após falha transitória do servidor.

> **Emenda ([ADR-0110](0110-retificacao-como-sessao-editorial.md) D6) — `412` e `428` são a exceção: não são armazenáveis.**
>
> Eles não são **resultado da operação** — a operação **não executou**. São falhas de **precondição da requisição**, avaliadas antes de o handler rodar.
>
> Cachear um `412` **prende o cliente legítimo**: ele releria o `ETag`, corrigiria o `If-Match`, retentaria com a mesma `Idempotency-Key` — e receberia o **412 em replay, por 24 horas**. A precondição envenenaria a idempotência.
>
> E não protege de nada. A motivação anti-abuso acima é sobre *retry com **keys diferentes** até achar uma sequência que muda o estado*; cachear a resposta de **uma** key não impede isso — o atacante troca a key de qualquer modo.
>
> Para o **428**, a [RFC 6585 §3](https://www.rfc-editor.org/rfc/rfc6585.html#section-3) já o resolve: a resposta depende de um header **ausente** — armazená-la é incoerente.
>
> Efeito no filtro: `412` e `428` **liberam a reserva** (como as `>= 500`), em vez de completar a entrada. E o header **`ETag` passa a ser persistido** junto de `Content-Type` e `Location` — sem ele, o replay de uma abertura não devolveria a precondição da chamada seguinte.

A segunda exceção tem a mesma forma da primeira — um status abaixo de 500 cuja resposta, guardada, prende quem deveria poder repetir — e alcança parte do `409`:

> **Emenda ([ADR-0134](0134-conflito-retentavel-declarado-nao-ocupa-a-chave-de-idempotencia.md)) — o `409` que a resposta declara retentável também não é armazenável.**
>
> O status 409 nomeia duas coisas. O conflito que descreve um **estado que permanece** — o código já está ocupado, a sigla já existe — é guardado com razão: repetir não muda nada, e um replay tardio depois que o obstáculo saiu criaria o registro que o cliente acredita não ter criado.
>
> O conflito que descreve uma **corrida que já passou** — duas escritas concorrentes sobre o mesmo agregado — é o oposto: a mensagem manda recarregar e tentar de novo, e guardá-la por 24 h nega ao cliente a única saída que o status oferece.
>
> Quem distingue os dois não é o filtro, é quem produziu o erro: a declaração vive no mapeamento do código (`DomainErrorMapping.RetryableConflict`) e viaja no envelope como `retryable: true`. O default é durável, e na ausência de declaração a resposta é guardada.
>
> Efeito no filtro: um `409` que declara `retryable: true` **libera a reserva** (como `412`/`428` e as `>= 500`). O gatilho é o **status**, nunca o media type.
>
> **Emenda (2026-10-29) — armazena-se a resposta que reflete mutação persistida; a resposta `4xx` produzida dentro do MVC libera a chave.**
>
> O critério é este, e não uma lista de status: o filtro guarda a resposta que **reflete uma mutação a confirmar**, para que a repetição não execute a mutação novamente. Uma recusa não executou a operação. Guardá-la prende o cliente legítimo, que corrige a causa — a permissão foi concedida, o `ETag` relido, a credencial completada — e repete a mesma chave por até 24 horas. O argumento anti-abuso do parágrafo original não sustenta o contrário: ele trata de repetir com **chaves diferentes**, que guardar a resposta de **uma** chave não impede. As exceções acima ([ADR-0110](0110-retificacao-como-sessao-editorial.md) D6 para `412`, `428` e `400` com `If-Match`; [ADR-0134](0134-conflito-retentavel-declarado-nao-ocupa-a-chave-de-idempotencia.md) para o `409` retentável) são instâncias deste critério, não exceções a ele.
>
> A classe `4xx` é um **proxy** do critério, não a definição: o `4xx` que o handler devolve **depois de gravar** estado também é armazenado. O produtor pode declará-lo no mapeamento do código (`DomainErrorMapping.RecusaAposGravacao`), reconhecido pelo tipo `RespostaDeRecusaAposGravacao`; quando a gravação depende do estado encontrado durante a operação, ela também pode sinalizá-la no pedido atual. O filtro guarda a resposta sem campo novo no envelope. São hoje `uniplus.autorizacao.pedido.perfil_alterado` (o pedido volta ao gestor e a decisão fica registrada), `uniplus.autorizacao.pedido.prazo_vencido` (idem, quando o prazo definido pelo gestor vence antes da aprovação da proteção de dados), `uniplus.autorizacao.instalacao.codigo_invalido` (a tentativa gasta uma das tentativas da instalação) `uniplus.autorizacao.instalacao.ja_ha_gestor` (a instalação é cancelada) e `uniplus.autorizacao.pedido.termo_exigido` (o pedido é devolvido, porque o perfil passou a exigir o termo de responsabilidade depois da criação; ADR-0162).
>
> Efeito no filtro: toda resposta `4xx` produzida dentro do MVC **libera a reserva** (como as `>= 500`), salvo a que declara `RecusaAposGravacao`; o `2xx` continua armazenado. A distinção entre `409` durável e `409` retentável deixa de decidir o filtro (o campo `retryable` segue no envelope, para o cliente). A exceção não tratada desfaz a operação e o filtro tenta liberar a reserva antes de propagá-la; a espera esgotada pela trava segue a emenda abaixo.
>
> **Consequência aceita.** Reusar a chave com **corpo diferente** depois de um `4xx` já não devolve `422` de divergência de corpo: sem entrada, o corpo novo executa. É o efeito pretendido (corrigir e tentar de novo), e afrouxa o `draft-ietf-httpapi-idempotency-key-header`, que trata o reúso da chave com carga diferente como erro do cliente independentemente do desfecho anterior.
>
> **Emenda (2026-11-14) — a espera esgotada pela trava guarda a recusa na chave.**
>
> A recusa `503` `uniplus.concorrencia.espera_esgotada` nasce antes da mutação: o banco abortou a transação e nada foi gravado. Isso não basta para liberar a chave, porque a repetição só tem o mesmo significado quando a requisição **nomeia o alvo** ([ADR-0134](0134-conflito-retentavel-declarado-nao-ocupa-a-chave-de-idempotencia.md)): a operação que age sobre "o que está valendo" ou que lê o estado depois da trava pode, depois da corrida perdida, agir sobre o que o vencedor mudou.
>
> A recusa é **guardada** pela chave, sem `Retry-After`. A mesma chave recebe a mesma recusa, e o cliente relê o estado e envia de novo, com uma nova chave onde a rota exige `Idempotency-Key`; onde não exige, não há chave a trocar e a resposta só manda reler e enviar de novo. É um `5xx` armazenado, exceção ao "`5xx` não é cacheado" acima. O contrato declara o `503` em toda mutação marcada com `EmiteEsperaEsgotadaPelaTrava`.

### Cifragem at-rest

O payload do cache (request body + response body) pode conter PII (CPF, nome social, email do candidato). Cifragem AES-GCM com chave gerenciada externamente (HashiCorp Vault transit em produção; fixture local em CI), mesma infraestrutura usada pelo cursor de paginação ([ADR-0026](0026-paginacao-cursor-opaco-cifrado.md)). Chave nunca sai do gerenciador. Rotação de chave não invalida entradas existentes — TTL de 24 horas as expira naturalmente.

### Esta ADR não decide

- Schema exato da tabela `chaves_de_idempotencia` (índices, particionamento, política de cleanup) — tarefa de implementação.
- Algoritmo exato de canonicalização de JSON para `resumo_do_corpo` — sugestão razoável é `RFC 8785 JSON Canonicalization Scheme`, decisão final na implementação.
- Política de cleanup de entradas expiradas (job periódico vs `pg_cron` vs partition drop) — implementação.
- Headers cacheados além de `Content-Type` e `Location` — caso a caso na implementação.

### Atualização — idempotência module-aware (monólito modular)

O design original assumia **um módulo por processo**: `AddIdempotency<TDbContext>` registrava um filtro global (`MvcOptions.Filters`) e um `IIdempotencyStore` único. No **monólito modular** (vários módulos co-hospedados num processo, banco único com schema-por-módulo) a premissa quebra em dois pontos: o `PostConfigure<MvcOptions>` é acumulativo (N módulos ⇒ N filtros globais; o 2º filtro vê a reserva do 1º e responde 409) e o registro não-keyed de `IIdempotencyStore` faz o "último vence" (todos gravam no schema do último módulo).

Correção (compatível com standalone) — a idempotência passa a ser **por módulo**:

- O filtro é genérico (`IdempotencyFilter<TDbContext>`) e injeta o store concreto `EfCoreIdempotencyStore<TDbContext>`; **não há registro não-keyed de `IIdempotencyStore`**.
- `AddIdempotency<TDbContext, TApiMarker>(configuration)` registra o store do módulo e uma `IApplicationModelConvention` que aplica o filtro **apenas aos controllers do assembly do módulo** (`TApiMarker`), de forma idempotente — em vez de um filtro global.
- Cada controller recebe exatamente um filtro, ligado ao `TDbContext` do seu módulo e, portanto, à tabela `chaves_de_idempotencia` no schema correto; a fronteira de módulo (extração futura) é preservada.

Invariante travada por fitness test no host (`IdempotenciaCoHostingTests`): nenhum filtro de idempotência é global, e cada endpoint `[RequiresIdempotencyKey]` tem exatamente um filtro, fechado no `DbContext` do seu próprio módulo.

## Consequências

### Positivas

- **Retry seguro.** Clientes (frontend, integradores externos) podem retry com confiança em qualquer cenário de timeout/network/proxy 5xx, sem risco de duplicação semântica.
- **Conformidade com RN01.** Inscrição duplicada por retry deixa de ser vetor; constraint de unicidade no domínio passa a ser última linha de defesa, não primeira.
- **Atomicidade.** A operação, o outbox e a resposta guardada são confirmados na mesma transação, conforme a emenda de 2026-12-08.
- **Auditabilidade.** Cache em Postgres é inspecionável via SQL para suporte e auditoria sem tooling extra.
- **Convergência com mercado.** Comportamento idêntico a Stripe/Square/PayPal facilita integração de clientes que já implementam o padrão.

### Negativas

- **Duração das travas.** As travas da operação permanecem até a resposta ser cifrada e guardada.
- **Carga adicional no Postgres.** Cada pedido idempotente exige acesso adicional ao banco para reservar e consultar a chave e guardar a resposta. Mitigação: índice em `(escopo, rota, chave)` e TTL agressivo (24h); volume do cache fica limitado por janela.
- **Complexidade de cleanup.** Entradas expiradas precisam de job periódico ou estratégia de particionamento. Sem cleanup, tabela cresce indefinidamente.
- **Cifragem adiciona latência.** Cifragem/decifragem por request idempotente acrescenta ~ms por chamada à infraestrutura de chave. Aceitável dado o ganho de segurança.
- **Carga cognitiva no consumidor.** Cliente precisa saber gerar key estável e quais endpoints exigem o header. Documentação no portal e biblioteca de cliente (futuro Angular client codegen) atenuam.

### Neutras

- A infraestrutura de chave (Vault) é a mesma usada por [ADR-0026](0026-paginacao-cursor-opaco-cifrado.md) — não introduz dependência nova; só estende o uso.
- Endpoints existentes do `EditalController` precisam ser anotados quando refatorados como pilot — escopo do PR de migração.

## Confirmação

1. **Spectral rule no CI** — endpoints declarados no spec OpenAPI com método `POST`/`PATCH` que tenham `[RequiresIdempotencyKey]` declaram parâmetro de header `Idempotency-Key` como required. Endpoints sem o atributo não declaram esse header como required.
2. **Fitness test ArchUnit** — controllers cujo nome/anotação indique categoria de comando crítico (registrar, publicar, criar recurso, criar matrícula, fazer upload comprobatório) carregam `[RequiresIdempotencyKey]`. Listagem das categorias mantida em arquivo de configuração do teste; novas categorias entram via PR.
3. **Smoke E2E (Postman/Newman)** — cenários cobrem (a) primeira request retorna response normal; (b) replay com mesma key + mesmo body retorna response idêntica + `Idempotency-Replayed: true`; (c) replay com mesma key + body diferente retorna 422 com `uniplus.idempotency.body_mismatch`; (d) request com header malformado retorna 400 com `uniplus.idempotency.key_malformada`; (e) request sem header em endpoint marcado retorna 400 com `uniplus.idempotency.key_ausente`.
4. **Auditoria de cache** — relatório SQL periódico (suporte/segurança) verifica padrões de uso anormal: alta taxa de body_mismatch indica bug de cliente; alta taxa de cache hit em curto intervalo indica retry storm.

## Mais informações

- [ADR-0022](0022-contrato-rest-canonico-umbrella.md) — umbrella (princípio 3 LGPD aplicado ao payload do cache).
- [ADR-0023](0023-wire-formato-erro-rfc-9457.md) — wire format dos erros 400/422 desta ADR.
- [ADR-0004](0004-outbox-transacional-via-wolverine.md) — origem da mesma `IEnvelopeTransaction` onde o cache é gravado.
- [ADR-0026](0026-paginacao-cursor-opaco-cifrado.md) — usa a mesma infraestrutura de chave externa.
- [ADR-0007](0007-postgresql-18-como-banco-primario.md) — banco onde o cache vive.
- [ADR-0008](0008-redis-como-cache-distribuido.md) — opção B rejeitada referencia esta ADR.
- [draft-ietf-httpapi-idempotency-key-header-07](https://datatracker.ietf.org/doc/html/draft-ietf-httpapi-idempotency-key-header-07).
- [Stripe — Idempotent Requests](https://docs.stripe.com/api/idempotent_requests) — referência operacional para comportamento de cache de 4xx e replay verbatim.
- [RFC 8785 — JSON Canonicalization Scheme (JCS)](https://www.rfc-editor.org/rfc/rfc8785.html) — sugestão para canonicalização de body usada no `resumo_do_corpo`.

## Emenda (2026-11-24) — colunas em português e situação gravada pelo código

Decisão do líder técnico (24/11/2026). As colunas da tabela das chaves de idempotência são `escopo`, `rota`, `chave`, `resumo_do_corpo`, `situacao_http_da_resposta`, `cabecalhos_da_resposta`, `corpo_da_resposta_cifrado` e `expira_em`. A situação da reserva é gravada pelo código `EM_PROCESSAMENTO` ou `CONCLUIDA` (ADR-0176, emenda 4), e nunca por número. O cabeçalho HTTP `Idempotency-Key` não muda.

## Emenda (2026-12-08) — transação única e posse da reserva

A reserva é gravada antes da operação, em transação curta. A operação, as mensagens do outbox e a resposta cifrada são confirmadas juntas, depois de a resposta ser montada. O envio das mensagens e as ações previstas para depois da confirmação ocorrem após essa confirmação. Se a operação lançar uma exceção ou a gravação da resposta falhar, a transação é desfeita e o filtro tenta liberar a reserva. Se a liberação falhar, a reserva pode ser recuperada após vencer, desde que o corpo corresponda e a linha não esteja presa.

A operação prende a linha da reserva e só a conclui pelo seu identificador. Uma reserva em processamento vence pela validade nela gravada, de dois minutos por padrão. Depois de vencida, pode ser substituída por outra, com novo identificador, se a linha não estiver presa e o corpo corresponder. Enquanto a linha estiver presa, o prazo não retira a exclusividade da operação. Corpo diferente recebe `422`, inclusive em reserva abandonada. Reservas anteriores com validade de 24 horas só podem ser substituídas ao vencer essa validade. Uma resposta concluída vence pela validade da resposta; depois de vencida, o pedido é tratado como novo. Não há coluna nova nem migration para esses prazos.

O prazo da operação aceita é de cinco minutos por padrão, inclusive após o cancelamento pelo cliente. A espera pela cifra ou decifra é limitada a dez segundos por padrão. Os prazos são configuráveis, assim como a validade da resposta.

A recusa que grava estado é confirmada e guardada com a operação; a recusa sem gravação libera a chave. Na espera esgotada pela trava, a operação é desfeita e a resposta é guardada em transação própria; se a reserva já tiver sido recuperada por outro pedido, a resposta é devolvida sem ser guardada.
