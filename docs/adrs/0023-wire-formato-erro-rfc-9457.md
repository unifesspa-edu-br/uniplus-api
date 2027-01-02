---
status: "accepted"
date: "2026-05-03"
decision-makers:
  - "Tech Lead (CTIC)"
---

# ADR-0023: Wire format de erro — RFC 9457 ProblemDetails como único formato

## Contexto e enunciado do problema

Toda resposta de erro (4xx/5xx) da `uniplus-api` precisa carregar informação útil para o consumidor: causa, contexto suficiente para acionar suporte ou autocorreção, identificadores para rastreamento. Sem padronização, o frontend lida com formatos heterogêneos (alguns endpoints retornam string, outros JSON ad-hoc, outros nada além do status code), integradores externos têm que escrever um parser por endpoint e auditores não conseguem mapear códigos retornados a normas vigentes.

O `uniplus-web` já consome **RFC 7807 (Problem Details for HTTP APIs, predecessora)** parcialmente via `ApiErrorHandlerService`. A IETF publicou RFC 9457 em 2023 substituindo a 7807 com pequenas correções (notavelmente sobre extensions JSON e content-type). O `Microsoft.AspNetCore` emite ProblemDetails nativamente desde .NET 7.

A umbrella [ADR-0022](0022-contrato-rest-canonico-umbrella.md) define como princípio cross-cutting que respostas de erro não podem carregar PII e que o contrato segue padrões abertos. Esta ADR materializa esses princípios na escolha do wire format e na lista de extensions adotadas.

## Drivers da decisão

- **Padrão aberto e ubíquo.** RFC 9457 tem parsers prontos em praticamente toda stack mainstream. Frontend, integradores externos e ferramentas de monitoração (Sentry, OpenTelemetry collectors) já reconhecem `application/problem+json`.
- **Substituição da RFC 7807 já parcialmente implementada.** O frontend consome a versão antecessora — migração para 9457 é incremental, não quebra-tudo.
- **LGPD baseline (umbrella, princípio 3).** O formato escolhido precisa permitir que `detail`, `instance` e mensagens de validação sejam emitidos sem PII e sem ecoar o valor rejeitado.
- **Rastreabilidade legal.** Erros que decorrem de regra normativa (Lei 12.711/2012, Lei 14.723/2023, resoluções Unifesspa, cláusula de edital) precisam de campo opcional para vincular o erro à norma — auditores externos (CGU, TCU) e integradores institucionais (PROEG, jurídico) consomem essa informação.
- **Trace context distribuído.** Toda resposta de erro precisa carregar `traceId` no formato W3C trace context para correlação entre `uniplus-api`, `uniplus-web`, OpenTelemetry collector e dashboards Grafana ([ADR-0018](0018-opentelemetry-para-instrumentacao-do-backend.md)).
- **Conformidade com `Microsoft.AspNetCore.OpenApi`.** O formato escolhido precisa ser emitido nativamente pelo .NET 10 sem adapter custom, ou o pipeline contract-first ([ADR-0030](0030-openapi-3-1-contract-first-microsoft-aspnetcore-openapi.md)) fica mais frágil.

## Opções consideradas

- **A. RFC 9457 ProblemDetails** com `application/problem+json` e conjunto fixo de extensions (`code`, `traceId`, `errors[]`, `legal_reference`).
- **B. Envelope custom** `{ success: false, error: { ... } }` aplicado uniformemente em 4xx (e simétrico ao envelope de sucesso).
- **C. JSON:API `errors[]`** — formato com cardinalidade explícita e atributos `id`, `links`, `source`, `meta`.
- **D. Status code + body livre por endpoint** (sem padronização adicional).

## Resultado da decisão

**Escolhida:** "A — RFC 9457 ProblemDetails", porque é o único candidato que combina padrão aberto reconhecido pela IETF, suporte nativo no `Microsoft.AspNetCore`, parser pré-existente no `uniplus-web` e capacidade de extensão tipada para os campos institucionais (`legal_reference`, `traceId`, `code`).

### Forma da resposta

Toda resposta 4xx ou 5xx é emitida com `Content-Type: application/problem+json` e corpo conforme RFC 9457. Os campos obrigatórios da RFC permanecem com a semântica da norma:

- **`type`** (URI) — referência à página do catálogo público em `developers.uniplus.unifesspa.edu.br/erros/{code}`. Enquanto o portal não está deployado, a `uniplus-api` emite uma URN provisória `urn:uniplus:problem:{code}` (RFC 8141), que migra para URI HTTPS sem breaking change na ativação do portal.
- **`title`** — frase curta em pt-BR, estável por `code` (não muda entre instâncias do mesmo erro).
- **`status`** — código HTTP, redundante com a linha de status mas exigido pela RFC para clientes que só leem o body.
- **`detail`** — frase em pt-BR explicando a instância específica do erro. **Não pode** ecoar valores rejeitados, refletir nomes de classes/exceptions internas nem expor caminhos de arquivo. Quando não há informação adicional além do `title`, omitir o campo.
- **`instance`** — identificador opaco gerado por request, nunca CPF, número de inscrição ou identificador externo (princípio LGPD da umbrella + [ADR-0019](0019-proibir-pii-em-path-segments-de-url.md)). A escolha do esquema de geração (ULID, GUID v7, snowflake) cabe à camada de implementação.

> **Emenda (2026-12-08) — o pedido cancelado pelo cliente sai sem corpo se a resposta não começou.** A [ADR-0189](0189-cancelamento-pelo-cliente-so-com-prova-na-duvida-e-erro.md) decide quando um pedido abortado é cancelamento pelo cliente. Nesse caso, se a resposta ainda não começou, ela sai sem corpo e com status 499; se já começou, permanecem o status e o corpo enviados. Todo outro 4xx ou 5xx continua com corpo `application/problem+json`.

### Extensions adotadas

Extensions obrigatórias em toda resposta de erro:

- **`code`** (string) — identificador estável da causa, regex `^[a-z]+(\.[a-z_]+)+$`, namespace `uniplus.<modulo>.<razao>` (ex.: `uniplus.edital.nao_encontrado`, `uniplus.cpf.invalido`). É a chave primária de troubleshooting, observabilidade e do catálogo público.
- **`traceId`** (string) — `trace-id` do W3C trace context (32 caracteres hex). É o `trace-id` do contexto W3C da requisição (o mesmo do header `traceparent` que a API recebeu ou iniciou); a API não escreve `traceparent` na resposta, porque o corpo já entrega o valor. Sem atividade de tracing corrente, o valor é gerado só para correlação com o log e não corresponde a span. Permite cruzar erro com span no Tempo/Grafana.

Extensions condicionais:

- **`errors`** (array) — presente, em qualquer status, quando há mais de uma causa ou quando alguma causa aponta um campo; uma única causa sem campo não leva `errors[]` (emenda de 2026-11-17, abaixo). Cada elemento contém `field` (o campo que a causa aponta: caminho em notação de pontos, ex.: `inscricao.candidato.cpf`, ou, nos endpoints do documento da configuração, o ponteiro JSON descrito na emenda abaixo; sai sem a chave quando a causa não aponta campo), `code` (próprio do nível de campo, mesma taxonomia do `code` raiz), `message` (pt-BR genérica) e `type` (a URI do catálogo público para o `code` do próprio item). **Nunca** carrega `value` ou qualquer reflexo do dado rejeitado.
- **`legal_reference`** (objeto) — presente quando o erro decorre de regra normativa rastreável. Campos: `norma_id` (ex.: `lei-14.723-2023`), `artigo` (ex.: `art.5,§2`), `clausula_edital` (ex.: `edital-2026-1.cap-3.item-7`), `edital_snapshot_id` (referência ao snapshot congelado dos parâmetros do edital). Todos os subcampos são opcionais entre si — basta um para a extension fazer sentido.

> **Emenda (2026-11-17) — a presença do `errors[]`, o item sem `field` e o `field` como ponteiro JSON nos endpoints do documento da configuração.**
>
> **Presença do `errors[]`.** No lugar de "presente apenas em erros de validação (status 422)", o `errors[]` **vai na resposta quando há mais de uma causa ou quando alguma causa aponta um campo, em qualquer status**. Uma única causa sem campo não leva `errors[]`: o `code` e o `detail` da raiz já são a causa. Uma única causa com campo leva `errors[]` com um item. Com mais de uma causa, o `code` e o `detail` da raiz são os da primeira, que é também o primeiro item do array.
>
> **Item sem `field`.** A causa que não aponta campo **sai sem a chave `field`**, e não com `field: null`, em todo endpoint, inclusive na gravação por dimensão. A chave ausente é a única forma de dizer "sem campo".
>
> **O `field` do documento da configuração.** A conferência única da configuração ([ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md)) devolve, de uma vez, todas as causas que impedem congelar o documento ([ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md)). Nos endpoints do documento, `errors[].field` é o **ponteiro JSON (RFC 6901)** do trecho que a causa aponta, com os nomes que o esquema publicado dá aos campos e a **posição numérica no documento enviado** em cada lista: `/cronograma/fases/2/unidadeResponsavelCodigo`, `/formularios/0/itens/3/fatoCodigo`. O ponteiro nunca usa chave de negócio. A posição é a do documento enviado, que é o guardado e o exportado: nesses endpoints o pedido é o próprio documento, e a conversão traduz a posição canônica, em que a conferência trabalha, para a posição de origem. O texto vazio (`""`) é o ponteiro da **raiz do documento**, nunca "sem campo". O `field` em notação de pontos, descrito acima, continua valendo para a gravação por dimensão ([ADR-0125](0125-dominio-fonte-unica-validacao-sem-fluentvalidation-duplicado.md)), em que o campo é o do corpo do pedido.
>
> A causa que não corresponde a trecho do documento (o catálogo, a aprovação de proteção, o pedido da retificação) segue a regra do item sem `field`. A causa que aponta uma coleção da qual o item foi retirado aponta a coleção.
>
> **Decisão registrada:** cada item de `errors[]` **traz** `type`, a URI do catálogo montada por `problemTypeUriFactory.Build(code)` a partir do `code` do próprio item, para que o cliente chegue à página do erro sem montar a URI. O membro é obrigatório no contrato OpenAPI e vale também para os itens que uma resposta de sucesso traz como diagnóstico (uniplus-api#4006).
>
> **Emenda (2026-11-17) — o código de catálogo e a chave que o documento da configuração cita sem existir.**
>
> A emenda anterior trata a causa de catálogo como causa sem `field`. Isso vale para a causa que não nasce de um campo do documento. A [ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md) manda o documento citar o catálogo por código e as partes por chave local, e por isso o código de catálogo ou a chave citados que não existem **são causas da configuração e apontam o campo que os cita**.
>
> - Cada causa traz, em `errors[].field`, o ponteiro JSON (RFC 6901) do campo que cita o código ou a chave, na **posição em que o item veio no documento enviado**.
> - A `message` descreve a regra violada e não repete o valor digitado.
> - A chave inexistente tem um código geral, que serve a todas as partes do documento; o que distingue a parte é o campo apontado.
> - Não bloqueiam o salvamento do rascunho: aparecem no diagnóstico e recusam a publicação.
> - A falta de `field` continua só para a causa que não nasce de um campo do documento.
>
> **Emenda (2026-11-20) — a identificação do item nas recusas da configuração.**
>
> **Contexto.** Nas recusas da publicação e da retificação, o `field` aponta o item da lista pela posição (emenda de 2026-11-17, acima). Entre a recusa e a nova leitura, outra pessoa pode gravar o processo e mudar as posições, e o cliente passa a apontar outro item.
>
> **Decisão.** Nas recusas da publicação e da retificação, que saem da conferência da configuração ([ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md)), cada item de `errors[]` cujo `field` passa por uma fase do cronograma, uma etapa ou um recurso da etapa traz o membro `identificadores`: uma lista de objetos `{ "lista": ..., "identificador": ... }`, um para cada um desses itens, na ordem em que aparecem no `field`. `lista` é o nome da lista como aparece no `field` (`fases`, `etapas`, `recursos`). `identificador` é o código do tipo de fase, para a fase, e o identificador opaco do item, para a etapa e o recurso; nenhum identificador é reaproveitado para outro item. Exemplos: `[{"lista":"fases","identificador":"INSCRICAO"}]` e `[{"lista":"etapas","identificador":"<id da etapa>"},{"lista":"recursos","identificador":"<id do recurso>"}]`. O identificador nunca é dado pessoal. O `field` continua sendo o ponteiro com a posição e sem chave de negócio, e o item de outra lista no caminho continua identificado só pela posição. O item cujo `field` não passa por nenhum desses três, a raiz da resposta e os demais endpoints não trazem o membro, que sai omitido, nunca `null` nem lista vazia. Esta emenda acrescenta o membro ao item de `errors[]` descrito acima (`field`, `code` e `message`) e é a decisão que a regra das extensões adicionais, abaixo, exige; vale só para este membro.
>
> **Consequências.** O cliente localiza a fase, a etapa ou o recurso mesmo depois de outra gravação. O identificador que não existe mais não aponta outro item, porque nenhum é reaproveitado: a recusa vai para o item anterior do caminho que ainda existe (a etapa, para o recurso retirado) ou, se nenhum existir, para a lista. O componente `ProblemDetails` do OpenAPI passa a descrever o item de `errors[]`, com `field`, `code`, `message` e `identificadores`, como a [ADR-0030](0030-openapi-3-1-contract-first-microsoft-aspnetcore-openapi.md) exige para as extensões desta ADR.
>
> **Emenda (2026-11-21) — a identificação da banca nas recusas da configuração.**
>
> **Contexto.** A emenda de 2026-11-20 limita o membro `identificadores` à fase do cronograma, à etapa e ao recurso da etapa. Com várias bancas do mesmo tipo na fase ou na etapa, a posição da banca muda quando outra é retirada ou reordenada, e o cliente passa a apontar outra banca. Desde que a banca tem identidade permanente, congelada no envelope ([ADR-0109](0109-envelope-canonico-v2-do-congelamento.md), Emenda 4), o `Id` dela é estável entre gravações e versões.
>
> **Decisão.** O membro `identificadores` passa a valer também para a banca da fase e para a da etapa. Cada item de `errors[]` cujo `field` passa por uma banca traz, depois dos itens da fase ou da etapa, mais um objeto `{ "lista": ..., "identificador": ... }`, na ordem em que a banca aparece no `field`. `lista` é o nome da lista como aparece no `field`: `bancasRequeridas` na fase e `bancas` na etapa. `identificador` é o identificador opaco da banca; nenhum identificador é reaproveitado para outra banca. Exemplos: `[{"lista":"fases","identificador":"INSCRICAO"},{"lista":"bancasRequeridas","identificador":"<id da banca>"}]` e `[{"lista":"etapas","identificador":"<id da etapa>"},{"lista":"bancas","identificador":"<id da banca>"}]`. O `p` do `field` (`bancasRequeridas[p]`, `bancas[p]`) é a posição da banca na ordem canônica do envelope, e o identificador sai da banca nessa mesma posição. O identificador nunca é dado pessoal. O `field` continua sendo o ponteiro com a posição e sem chave de negócio. A causa que se refere à fase ou à etapa inteira, e não a uma banca, continua sem o identificador da banca. O membro continua omitido, nunca `null` nem lista vazia, no item cujo `field` não passa por fase, etapa ou banca, na raiz da resposta e nos demais endpoints. A gravação do cronograma e das etapas continua sem o membro. O componente `ProblemDetails` do OpenAPI não muda: `lista` já é texto livre.
>
> **Consequências.** O cliente localiza a banca mesmo depois de outra gravação. A banca que não existe mais não aponta outra, porque nenhum identificador é reaproveitado: a recusa fica com a fase ou a etapa.
>
> **Emenda (2026-11-25) — o campo da causa na leitura da configuração publicada.**
>
> **Contexto.** As regras do domínio dão às causas o nome do campo do pedido de gravação, mas o documento publicado usa outras chaves: por exemplo, `fatoElegibilidadeCodigo` no pedido e `codigoDoDadoDeElegibilidade` no documento.
>
> **Decisão.** Na leitura do documento publicado, cada causa vem sob o caminho do item no documento. O campo indicado pela regra do domínio só acompanha esse caminho quando é uma chave do documento; caso contrário, a causa aponta o próprio item. A causa que não pertence a um único item, como uma incoerência entre blocos, sai sem campo. A leitura devolve todas as causas do item, cada uma com seu campo, e para no primeiro item recusado. Um campo que começa por índice entre colchetes se junta ao caminho sem ponto, como em `exibicao[0][1].valor`.
>
> **Consequências.** Nenhum caminho aponta uma chave ausente do documento. Não se constrói uma tabela de correspondência entre o nome do pedido e a chave do documento: não há quem a use; se um dia houver, será outra decisão. As mensagens e os códigos de erro não mudam.
>
> **Emenda (2026-11-26) — a recusa que cita item de catálogo o nomeia pelo nome legível.**
>
> **Contexto.** Recusas sobre item de catálogo citavam o código interno do item, que o usuário não conhece; a ADR pede `message` genérica, sem dado pessoal e sem repetir o valor enviado.
>
> **Decisão.** `detail` e `errors[].message` identificam o item de catálogo pelo nome legível que o catálogo lhe dá no instante da recusa, nunca pelo código nem por identificador interno. O nome de um item de catálogo não é dado pessoal nem repete o valor enviado. Nenhum membro novo entra no corpo. Havendo vários itens recusados, a resposta traz uma causa por item. A causa que aponta um campo segue a posição do item no pedido ou no documento enviado; as causas sem `field`, dentro de cada tipo de recusa, seguem a ordem ordinal dos códigos do catálogo. Tipos de recusa diferentes não se reordenam entre si.
>
> **Consequências.** O cliente mostra a mensagem como veio. O nome é o do instante da recusa. As recusas que ainda citam código de catálogo se ajustam quando forem alteradas.
>
> **Emenda (2026-11-27) — a recusa do pedido de publicação ou de retificação aponta o campo do pedido.**
>
> **Contexto.** O documento do edital e os anexos do edital vêm no pedido de publicação ou de retificação, e não no documento da configuração. A emenda de 2026-11-17 deixava a recusa que não nasce de campo do documento sem `field`. Sem o identificador na mensagem, a pessoa não sabe qual documento ou anexo corrigir.
>
> **Decisão.** A recusa que nasce do pedido de publicação ou de retificação, fora do documento da configuração, aponta o campo do pedido em notação de pontos, sem ponteiro JSON: `documentoEditalId` para o documento do edital e `anexos[i].documentoId` para o anexo, em que `i` é a posição do anexo no pedido. Com vários anexos recusados, a resposta traz uma causa por anexo. A `message` diz o que se espera e nunca cita o identificador recebido. O código da modalidade é termo oficial do edital e pode ser citado, junto da descrição quando houver; isso ajusta a emenda de 2026-11-26 só nesse ponto.
>
> **Consequências.** O ponteiro JSON continua sendo só o campo do documento da configuração. O cliente localiza o anexo recusado pela posição que enviou.
>
> **Emenda (2026-11-28) — a recusa de vínculo com o catálogo na gravação das exigências aponta o campo.**
>
> **Contexto.** A recusa de vínculo com o catálogo na gravação das exigências de documento passa a apontar o campo.
>
> **Decisão.** Nos pedidos em que a recusa aponta o campo, sai uma causa por item e por campo que o cita (dois valores desativados na mesma condição são duas causas, uma para cada valor), pelo tipo e depois pela posição; sem campo, continua uma por item, na ordem dos códigos.
>
> **Consequências.** O mesmo dado citado duas vezes gera duas causas.
>
> **Emenda (2026-12-07) — os anexos do edital: posição na publicação, ordem única das recusas e o anexo repetido.**
>
> **Contexto.** Os anexos deixaram de vir no pedido de publicação, por decisão do líder técnico de 06/12/2026 (veja a nota da ADR-0103): a publicação usa a lista guardada no processo, e só a retificação continua trazendo os anexos. A emenda de 2026-11-27 falava da posição no pedido. O envio da lista de anexos, a publicação e a retificação devolviam as mesmas recusas em ordens diferentes, e o anexo repetido saía numa causa só, no campo `anexos`.
>
> **Decisão.** Na publicação, a recusa de anexo aponta `anexos[i].documentoId` ou `anexos[i].nome`, sendo `i` a posição na lista guardada; na retificação e no envio da lista (`PUT processos-seletivos/{id}/edital/anexos`), a posição no pedido. Nos três caminhos, as recusas dos anexos seguem uma só ordem: a quantidade acima do máximo, no campo `anexos`; depois cada anexo, na sua posição, com a recusa do documento antes da do nome; depois a repetição; por fim, a lista incompleta no envio da lista e o período na publicação e na retificação. O documento que aparece em mais de um anexo gera uma causa por ocorrência a mais, em `anexos[i].documentoId`, mesmo quando o anexo tem outra recusa. Coincidir com o documento principal não torna o anexo repetido: sai a recusa do próprio documento (não encontrado, não confirmado ou finalidade incompatível), no campo em que ele não é aceito. O nome é conferido mesmo quando o documento do anexo está ausente ou não é encontrado, no que não depende da extensão do arquivo (vazio, longo demais, caractere proibido, caractere de controle ou Unicode incompleto), em `anexos[i].nome`. Os espaços das pontas do nome são retirados antes da conferência. A falta do documento de um anexo na retificação é recusa da forma do pedido: as faltas de todos os anexos saem juntas, antes das demais recusas dos anexos.
>
> **Consequências.** O cliente localiza cada anexo pela posição que a lista tem na tela. O código da resposta é o da primeira recusa nessa ordem. Os códigos não mudam.

Extensions adicionais não definidas aqui são proibidas em V1 sem ADR de extensão. Extensions que carregam dado pessoal são proibidas por princípio (umbrella, princípio 3).

### Mensagens em pt-BR e mascaramento

`title`, `detail` e `errors[].message` são em português do Brasil. `code` e `traceId` são identificadores técnicos; `errors[].field` usa o nome que o corpo do pedido ou o esquema publicado do documento dá ao campo. Quando o erro ocorre em campo que naturalmente conteria PII (CPF, email, nome), a mensagem nunca ecoa o valor — só descreve a regra violada.

### Esta ADR não decide

- Como `DomainError` (Application/Domain) é convertido em ProblemDetails — decisão na [ADR-0024](0024-mapeamento-domain-error-http.md).
- Como a versão do recurso entra no `Content-Type` em respostas de sucesso — decisão na [ADR-0028](0028-versionamento-per-resource-content-negotiation.md). Respostas de erro permanecem em `application/problem+json` independente da versão do recurso.
- Como a estrutura de catálogo público em `/erros/{code}` é construída — decisão na ADR-0001 do `uniplus-developers`.

> **Emenda (2026-11-17) — a base do `type` é a do portal publicado.** O `type` aponta para a página do catálogo em `https://unifesspa-edu-br.github.io/uniplus-developers/erros/{code}`, o endereço em que o portal está no ar, configurado em `ProblemType:BaseUri` e conferido pelos testes de integração contra a constante do contrato. A URN provisória `urn:uniplus:problem:{code}` acabou: o portal está implantado e a `uniplus-api` não a emite. Se a instituição passar a publicar o catálogo sob o domínio institucional, muda a configuração e o portal juntos, e a constante do contrato nos testes acompanha.

## Consequências

### Positivas

- **Parser único no consumidor.** `uniplus-web` consolida o tratamento via `ApiErrorHandlerService` evoluído para 9457 e os integradores externos não precisam de parser custom.
- **Rastreabilidade fim-a-fim.** `code` + `traceId` + `instance` cobrem três níveis distintos: causa (taxonomia), span de tracing distribuído e instância única para suporte.
- **Auditabilidade legal.** `legal_reference` é o gancho que permite ao auditor ou à PROEG/jurídico cruzar resposta de erro com norma sem ler código-fonte.
- **Suporte nativo do .NET 10.** `Microsoft.AspNetCore` emite ProblemDetails sem adapter custom; transformer pipeline da OpenAPI propaga as extensions adotadas para o spec ([ADR-0030](0030-openapi-3-1-contract-first-microsoft-aspnetcore-openapi.md)).

### Negativas

- **Custo de governança da taxonomia `code`.** Cada novo código público é registrado no mapper ([ADR-0024](0024-mapeamento-domain-error-http.md)) e recebe descrição no mesmo PR da API. O portal gera a página `/erros/{code}` a partir dos contratos da API ([ADR-0178](0178-texto-publico-dos-erros-na-api.md)).
- **`legal_reference` depende de input externo.** Conteúdo normativo das entradas iniciais do catálogo aguarda input de PROEG/PROEX/CEPS/jurídico. CTIC publica drafts e refina conforme o input chega — não bloqueia a ADR.
- **Migração do consumidor.** O `ApiErrorHandlerService` do `uniplus-web` consome 7807 hoje; precisa ser ajustado para 9457 (ADR-0011 do `uniplus-web` cobre o adapter).

### Neutras

- O wire format de sucesso é decidido em ADR separada ([ADR-0025](0025-wire-formato-sucesso-body-direto.md)) e independe desta — adoptar 9457 para erro não obriga adotar envelope para sucesso.
- A escolha aqui não restringe extensions futuras na V2 — uma nova extension entra via ADR de extensão sem invalidar esta.

## Confirmação

1. **Spectral rule no CI.** Toda response com status `4xx` ou `5xx` no spec OpenAPI deve referenciar o schema `ProblemDetails` definido com as extensions desta ADR. Detalhamento da pipeline na [ADR-0030](0030-openapi-3-1-contract-first-microsoft-aspnetcore-openapi.md).
2. **PII regex linter no CI.** Escaneia o spec OpenAPI por padrões `value`, `cpf`, `email` em response shapes de erro — falha o build se aparecer ([umbrella ADR-0022](0022-contrato-rest-canonico-umbrella.md), princípio 3).
3. **Smoke test Postman/Newman.** Suite no CI dispara cenários de erro conhecidos e verifica `Content-Type: application/problem+json`, presença de `code` válido (regex), `traceId` (32 hex chars) e ausência de PII no `detail`.
4. **Fitness test ArchUnit.** Verificação de que controllers retornam apenas `ProblemDetails` (via `IDomainErrorMapper`) ou o tipo do recurso — detalhamento na [ADR-0024](0024-mapeamento-domain-error-http.md).

## Mais informações

- [ADR-0022](0022-contrato-rest-canonico-umbrella.md) — umbrella do contrato canônico V1.
- [ADR-0024](0024-mapeamento-domain-error-http.md) — mapeamento `DomainError → HTTP` (consumidor desta decisão).
- [ADR-0011](0011-mascaramento-de-cpf-em-logs.md) — baseline LGPD em logs (mesmo princípio aplicado a wire format).
- [ADR-0019](0019-proibir-pii-em-path-segments-de-url.md) — PII em URLs (referência cruzada para `instance`).
- [ADR-0018](0018-opentelemetry-para-instrumentacao-do-backend.md) — origem do `traceId` em W3C trace context.
- [RFC 9457 — Problem Details for HTTP APIs](https://www.rfc-editor.org/rfc/rfc9457.html).
- [RFC 7807 — Problem Details for HTTP APIs (predecessora)](https://www.rfc-editor.org/rfc/rfc7807.html).
- [RFC 8141 — Uniform Resource Names (URNs)](https://www.rfc-editor.org/rfc/rfc8141.html) — base do `urn:uniplus:problem:{code}` provisório.
- [W3C Trace Context](https://www.w3.org/TR/trace-context/) — formato do `traceId`.

### Emenda — posição em arquivo lido por linhas (2026-11-29)

A leitura do retorno do INEP recusa o arquivo inteiro na primeira divergência; a posição apenas no detalhe obrigaria o cliente a interpretar o texto. Em qualquer endpoint que recebe arquivo lido por linhas, a causa originada numa linha aponta o campo do pedido que contém o arquivo (no INEP, `field: "arquivo"`) e seu item em `errors[]` inclui `posicaoNoArquivo`: `linha` inteira a partir de 1 e `coluna` inteira a partir de 1, omitida para causa da linha inteira. Sem posição, o membro é omitido, nunca nulo. Ele nunca contém o valor da célula.

O cliente localiza a causa sem interpretar a mensagem, que continua indicando a posição; o componente `ProblemDetails` no OpenAPI descreve o membro conforme a ADR-0030 e os códigos não mudam. Hoje a regra se aplica ao retorno do INEP. Foram descartadas a posição no topo (reservado a dados da resposta inteira), no texto de `field` e em `identificadores` (cujo significado é outro e cujos valores são texto).

> **Emenda (2026-11-30) — a identificação do formulário nas recusas da configuração.**
>
> **Contexto.** As emendas de 2026-11-20 e 2026-11-21 limitam o membro `identificadores` à fase, à etapa, ao recurso e à banca. Nas recusas da publicação e da retificação cujo `field` passa por um formulário (`/formularios/{p}/…`), a posição muda quando outro formulário é criado ou retirado, e o cliente passa a apontar outro formulário. O formulário tem código único no processo, que não muda depois de criado (ADR-0171), e é por esse código que o documento da configuração o nomeia.
>
> **Decisão.** O membro `identificadores` passa a valer também para o formulário. Cada item de `errors[]` cujo `field` passa por um formulário traz `{ "lista": "formularios", "identificador": "<código do formulário>" }`. Exemplo: `[{"lista":"formularios","identificador":"INSCRICAO"}]`. O código nunca é dado pessoal. O `field` continua sendo o ponteiro com a posição. Os itens dentro do formulário continuam identificados só pela posição. O membro continua omitido, nunca `null` nem lista vazia: na recusa que aponta a lista dos formulários sem posição; na parte que a leitura do documento recusou; na gravação; nos demais endpoints. O `ProblemDetails` do OpenAPI muda só na descrição de `identificador`.
>
> **Consequências.** O cliente localiza o formulário mesmo depois de outra gravação. O formulário retirado não aponta outro, e a recusa fica na lista. Um formulário criado depois com o mesmo código é, no documento, o mesmo formulário. Os códigos de erro não mudam; as descrições dos códigos afetados dizem quando a resposta traz o membro.

### Emenda — posição no texto formatado (2026-12-04)

A emenda de 2026-11-29 vale também para o texto formatado (ADR-0184), lido por linhas. Cada recusa do formato aponta o campo do texto (no termo, `field: "texto"`) e traz `posicaoNoArquivo` com `linha`, inteira a partir de 1, da linha do texto normalizado em que o elemento recusado começa. A `coluna` é omitida, porque a API e a web não medem a coluna do mesmo jeito. A mensagem continua citando a linha e nunca repete o trecho enviado. O nome do membro e os códigos não mudam; a descrição do membro no `ProblemDetails` do OpenAPI passa a dizer "arquivo ou texto enviado". Foi descartado um membro novo para a linha do texto, que repetiria o significado de `posicaoNoArquivo`.

### Emenda — nome de anexo repetido no edital (2026-12-10)

Nas recusas dos anexos do edital, a recusa de nome repetido vem logo após a de documento repetido. Na retificação sem lista, nomes repetidos herdados apontam o campo `anexos`, antes da recusa do período.
