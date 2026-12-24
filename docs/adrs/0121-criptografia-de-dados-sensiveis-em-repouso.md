---
status: "proposed"
date: "2026-07-28"
decision-makers:
  - "Tech Lead (CTIC)"
consulted:
  - "Segurança da Informação"
  - "Encarregado de Proteção de Dados"
informed:
  - "Equipe de desenvolvimento (uniplus-api)"
---

# ADR-0121: Criptografia de dados sensíveis em repouso, reutilizável entre módulos

## Contexto e enunciado do problema

O critério de aceite da issue `unifesspa-edu-br/uniplus-api#878` (skeleton do módulo
Discentes) declarava o CPF "criptografado em repouso (`CpfValueConverter`)". Na prática o
`CpfValueConverter` existente (`Infrastructure.Core/Persistence/Converters/CpfValueConverter.cs`)
apenas converte `Cpf ↔ string(11 dígitos)` para o EF Core — não cifra nada, e a coluna mapeada
(`varchar(11)`) nem comportaria ciphertext autenticado. O checkbox foi marcado por engano.

O mascaramento de CPF em log já está resolvido pelo `PiiMaskingEnricher` e por `Cpf.Mascarado`
(ADR-0011) — não é objeto desta decisão. Também já existe `IUniPlusEncryptionService`
(implementações Vault Transit em produção e AES-GCM local em dev/CI), usado hoje em dois
pontos — cache de resposta de idempotência (ADR-0027) e cursor de paginação (ADR-0026) — mas
em ambos os casos cifrando um payload opaco **fora** do pipeline do EF Core, nunca um campo de
entidade rastreado pelo `ChangeTracker`.

Isso expôs uma lacuna real: não existe hoje nenhum padrão para cifrar um campo de entidade em
repouso. Como a aplicação vai crescer — mais módulos, mais campos sensíveis (e-mail, telefone,
RG, dados de saúde/PcD) —, a decisão registrada aqui precisa ser um padrão reutilizável, não uma
correção pontual do CPF do módulo Discentes.

Três incompatibilidades técnicas centrais motivam a decisão:

1. `IUniPlusEncryptionService` é assíncrono e resolvido via DI; um `ValueConverter` do EF Core
   usa expressões síncronas e a convenção atual (`HaveConversion<T>()`) exige um construtor
   sem parâmetros — não há injeção de dependência nesse ponto do pipeline.
2. O tipo de coluna atual (`varchar(11)`) não comporta ciphertext autenticado (nonce + tag +
   dados cifrados); qualquer cifragem real implica migrar para `bytea`.
3. Cifra não determinística (nonce aleatório, como já faz `LocalAesEncryptionService`) impede
   `WHERE campo = valor` e índice de igualdade sobre a coluna cifrada.

Há ainda uma restrição de adoção: `ValueObjectConventions` aplica os `ValueConverter` de forma
global por tipo de Value Object (`Cpf`, `Email`, `NomeSocial`, `NotaFinal`) e convive com módulos
que ainda mapeiam esses VOs via `OwnsOne` — conflito já registrado e diferido na
[ADR-0054](0054-naming-convention-e-strategy-migrations.md). Cifragem de campo sensível não deve
reabrir essa tensão: precisa ser política por propriedade, não característica global do tipo.

## Drivers da decisão

- confidencialidade em repouso com autenticação e nonce aleatório (não determinística);
- Domain e Application sem dependência de Vault, EF Core ou Infrastructure;
- suporte a CPF hoje, e-mail/telefone/RG/dados de saúde amanhã, sem um `switch` central por tipo;
- adoção opt-in por entidade/propriedade, nunca alteração global de todo `Cpf`/`Email`;
- igualdade/busca sobre o campo cifrado somente quando um caso de uso concreto a exigir;
- comportamento aceitável de latência e throughput, inclusive em lote;
- testes unitários sem depender de Vault, e teste de integração realista com o provedor local;
- falha fechada — indisponibilidade do serviço de criptografia nunca deve resultar em gravação
  em texto claro.

## Opções consideradas

- **A. `SaveChangesInterceptor`/`IMaterializationInterceptor`** — interceptor assíncrono cifra
  antes do `SaveChangesAsync` e decifra na materialização.
- **B. `ValueConverter` com chamada bloqueante ao serviço assíncrono** — o que o próprio
  `EncryptedCpfValueConverter` escrito na branch `feature/878-skeleton-modulo-discentes` faz
  hoje, via `.GetAwaiter().GetResult()`.
- **C. Proteção explícita na fronteira de repositório/query service** — o mesmo princípio já
  usado por idempotência e cursor: a cifragem ocorre fora do pipeline de conversão do EF Core.
- **D. Cifra determinística no próprio campo** — permite `WHERE ciphertext = valor` diretamente.
- **E. Criptografia no PostgreSQL (`pgcrypto`) ou apenas no volume/disco.**

## Resultado da decisão

**Escolhida: Opção C — proteção explícita na fronteira de repositório/query service**, com
adoção opt-in por propriedade e um provedor de produção baseado em envelope encryption, porque é
a única alternativa que concilia corretamente a assincronia real do `IUniPlusEncryptionService`
com o pipeline do EF Core sem esconder I/O de rede atrás de uma chamada síncrona, e porque
mantém o Domain e a Application inteiramente alheios a Vault, EF Core e nomes de chave.

O modelo de domínio (`VinculoDiscente`, `Cpf`) permanece em texto claro apenas em memória, no
processo da aplicação. A interface de repositório exposta ao domínio continua falando a
linguagem do domínio (`Task<VinculoDiscente?> GetByIdSigaaAsync(...)`). A implementação, na
camada de Infrastructure, mapeia entre a entidade de domínio e um modelo de persistência
separado que armazena apenas o envelope cifrado (`bytea`), chamando
`IUniPlusEncryptionService.EncryptAsync`/`DecryptAsync` de forma assíncrona nesse mapeamento —
nunca dentro de um `ValueConverter` ou de um `Func` síncrono do EF Core.

A adoção é **opt-in por propriedade**, registrada explicitamente na configuração de persistência
de cada entidade — nunca uma característica global do tipo `Cpf`/`Email` via
`ValueObjectConventions`. Um novo campo sensível (Telefone, RG, dado de saúde) ganha, no máximo,
uma pequena rotina de codificação/decodificação na Infrastructure; nenhuma mudança num
`switch` central. Isso também evita reabrir o conflito `OwnsOne` × `ValueConverter` global já
diferido na ADR-0054.

Para o CPF do módulo Discentes especificamente: **precisa de índice de igualdade (blind index)**.
`VinculoDiscente` é granular por vínculo — o mesmo CPF pode aparecer em várias linhas — e o
módulo Ingresso vai consumir Discentes para detectar duplo vínculo (mesmo CPF com dois vínculos
ativos), consulta que exige localizar linhas por CPF dentro da própria tabela do Discentes.
`id_discente_sigaa` continua sendo a chave natural para o upsert da réplica em si
(`IVinculoDiscenteRepository.GetByIdSigaaAsync`), mas não resolve essa segunda consulta. Esta
decisão foi revisada em 28/07 (a versão original desta ADR presumia, incorretamente, que nenhuma
busca por CPF seria necessária). A prática se repete: praticamente todo módulo do sistema acaba
precisando de busca por igualdade sobre CPF em algum ponto — a exceção seria a regra rara, não o
padrão.

### Correlação cross-module sem chave compartilhada

A pergunta natural — "então os módulos vão comparar índice cego uns com os outros?" — já tem
resposta na arquitetura de dados existente. `ADR-0097` já proíbe FK cruzando módulo e a
arquitetura padrão de acesso cross-module é o **Reader** (ADR-0056): um módulo nunca lê a tabela
de outro diretamente, só chama uma interface que o módulo dono expõe (`I{Entidade}Reader`),
chamada in-process dentro do mesmo monólito (sem rede, sem serialização).

Isso resolve a busca por CPF entre módulos **sem exigir chave/`MatchScope` compartilhado**: o
serviço de Habilitação (Ingresso), para checar duplo vínculo, chama algo como
`IVinculoDiscenteReader.ExisteVinculoAtivoDuplicadoAsync(Cpf cpf)` — uma interface exposta pelo
próprio Discentes. O CPF em texto claro passa como parâmetro do método (chamada in-process, não é
um vazamento novo); a implementação, dentro de `Discentes.Infrastructure`, calcula o índice cego
com a **chave do próprio Discentes** e compara contra a coluna `cpf_lookup_digest` da **sua
própria tabela**. Quem chama nunca vê a chave nem o ciphertext do módulo dono — só recebe o
resultado da consulta (`bool`/DTO mínimo). O mesmo vale para o padrão alternativo de cópia
(snapshot) de dado entre módulos: se um módulo mantém cópia local com `origem_id`, o índice cego
dessa cópia é calculado com a chave do módulo que a possui, no momento em que a cópia é gravada.

Uma chave compartilhada entre módulos (`MatchScope` único) só faria diferença se alguém
comparasse índices cegos de tabelas de módulos diferentes **fora** desses dois caminhos — por
exemplo, um relatório rodando `JOIN` direto entre `discentes.vinculos_de_discentes.cpf_lookup_digest`
e `ingresso.matricula.cpf_lookup_digest` via SQL cru, sem passar por nenhum Reader. Isso já
seria uma violação de isolamento por outro motivo (a mesma proibição de FK cruzando módulo da
ADR-0097) e não é um caminho sancionado. **Decisão: uma chave HMAC por módulo, nunca
compartilhada entre módulos** — a correlação acontece através do Reader, não através da chave.

Consequência prática ainda não implementada: `IUniPlusEncryptionService` hoje só expõe
`EncryptAsync`/`DecryptAsync` (cifra simétrica), não HMAC. Suportar índice cego exigirá uma nova
capacidade — provavelmente um `IBlindIndexService` ou extensão do serviço existente — que **não
foi construída nesta decisão**. Fica para quando a story de Habilitação (Ingresso) for planejada
e o índice cego do Discentes for de fato implementado; não há consumidor concreto hoje para
justificar antecipar essa capacidade.

Para produção, a evolução recomendada é **envelope encryption**: o Vault Transit passa a
proteger apenas uma chave de dados (DEK) versionada por propósito, mantida em cache por tempo
limitado; a cifragem em si roda localmente (AES-GCM, nonce aleatório por valor), reduzindo o
custo de uma chamada ao Vault por linha para uma chamada por carregamento/renovação de chave.
Essa otimização **não é implementada nesta decisão** — depende de key provisioning no Vault
Transit (trabalho de infraestrutura, `uniplus-infra`) ainda não feito. Enquanto isso, o padrão
descrito acima funciona corretamente chamando `IUniPlusEncryptionService` diretamente e de forma
assíncrona na fronteira do repositório — correto tanto com o provedor local (dev/CI, sem custo de
rede) quanto com Vault Transit (produção, pagando uma chamada de rede por valor até a otimização
de envelope ser adotada).

A topologia real de produção já está definida: o Vault fica na infraestrutura da própria
Unifesspa, e a aplicação roda **fora**, num datacenter Tier III via Kubernetes — ou seja, a
chamada ao Vault Transit atravessa uma fronteira de rede entre dois ambientes. Por isso o cache
da DEK não é só em memória do processo (que se perde a cada reinício de pod): o desenho é
**cache no nível do Kubernetes** — a chave sincronizada do Vault fica disponível como Secret do
cluster, com TTL de até 5 minutos, de forma que um pod novo (escalonamento, reinício) consegue
subir com a chave já cacheada mesmo que a comunicação com a Unifesspa esteja momentaneamente
indisponível ou com latência alta. O "catálogo" de chaves de dados citado nas perguntas
originais desta ADR não precisa de armazenamento/backup próprio: o Vault Transit já versiona
chaves nativamente (fonte de verdade durável); o Secret do Kubernetes é só um cache operacional
recarregável — perdê-lo degrada resiliência até a comunicação com o Vault ser reestabelecida, não
perde dado nem exige processo de restore dedicado.

## Consequências

### Positivas

- padrão reutilizável, sem transformar `CpfValueConverter`/`ValueObjectConventions` numa
  responsabilidade criptográfica global;
- compatibilidade natural com chamadas assíncronas, injeção de dependência e cancelamento —
  nenhum `.GetAwaiter().GetResult()` escondendo I/O de rede;
- ciphertext autenticado e não determinístico (`bytea`, AEAD);
- igualdade/busca suportada apenas quando um caso de uso a exigir, com o vazamento de
  frequência/igualdade documentado explicitamente nesse momento;
- caminho de evolução para envelope encryption sem mudar a interface de repositório consumida
  pelo domínio;
- testável sem depender de Vault real em toda a suíte (fake determinístico de
  `IUniPlusEncryptionService` nos testes unitários; provedor local real via Testcontainers na
  integração).

### Negativas

- entidades protegidas exigem um modelo de persistência explícito, separado da entidade de
  domínio — mais código do que mapear a entidade diretamente;
- qualquer leitura/escrita que hoje contornasse o repositório e acessasse o `DbContext` bruto
  passa a expor apenas o envelope cifrado, nunca o valor claro — reforça a necessidade de todo
  acesso passar pelo repositório;
- sem a otimização de envelope encryption, o provedor Vault Transit paga uma chamada de rede por
  valor cifrado/decifrado — aceitável para os volumes atuais, mas a ser revisitado se a réplica
  de Discentes crescer o suficiente para tornar isso um gargalo real de sincronização;
- contexto autenticado por linha/campo (AAD específico, além do nome da chave) não é suportado
  pela assinatura atual de `IUniPlusEncryptionService.EncryptAsync/DecryptAsync` — ampliar isso é
  trabalho futuro que afeta também os dois consumidores existentes (idempotência, cursor).

### Neutras

- o `CpfValueConverter` atual continua existindo, sem alteração, para as propriedades que
  deliberadamente permanecem em texto claro (uso já validado em outros módulos);
- o mascaramento de log da ADR-0011 não é alterado por esta decisão — são controles
  complementares (confidencialidade em repouso vs. exposição em log).

## Confirmação

- teste de integração (Testcontainers) provando que a coluna `bytea` da entidade protegida nunca
  contém os 11 dígitos do CPF em texto claro, mesmo inspecionando via SQL cru;
- teste de integração provando que o mesmo CPF persistido em duas linhas produz envelopes
  diferentes (nonce aleatório);
- teste de arquitetura ou revisão manual garantindo que nenhum `ValueConverter`/interceptor do
  EF Core chama `IUniPlusEncryptionService` de forma síncrona (`.Result`/`.GetAwaiter().GetResult()`).

## Prós e contras das opções

### A. `SaveChangesInterceptor`/`IMaterializationInterceptor`

- Bom, porque centraliza parte do comportamento no pipeline do EF e o caminho de gravação pode
  de fato aguardar o serviço assíncrono.
- Ruim, porque a materialização do EF e os `ValueConverter` continuam síncronos — não há um
  ponto simétrico e seguro para aguardar o Vault na leitura; alternar o mesmo membro rastreado
  entre texto claro e cifrado interfere em snapshots e detecção de mudança; consultas e updates
  em lote podem contornar o interceptor.

### B. `ValueConverter` com chamada bloqueante (`.GetAwaiter().GetResult()`)

- Bom, porque é o caminho mais direto de implementar — foi o que a branch já tentou.
- Ruim, porque bloqueia uma thread do pool numa chamada de rede real ao Vault a cada linha
  materializada; sob carga esgota o thread pool e piora exatamente o cenário de indisponibilidade
  que se quer evitar. Rejeitada.

### C. Proteção explícita na fronteira de repositório/query service (escolhida)

- Bom, porque combina naturalmente com DI, cancelamento e chamadas assíncronas; torna explícitos
  os pontos onde o texto claro entra e sai da persistência; aceita fakes pequenos em teste.
- Ruim, porque exige um modelo de persistência separado da entidade de domínio para toda
  propriedade protegida, e disciplina para impedir que caminhos alternativos acessem o
  `DbContext` bruto.

### D. Cifra determinística no próprio campo

- Bom, porque consulta e unicidade diretas sobre a coluna cifrada são simples.
- Ruim, porque revela repetições e frequência — CPF tem domínio pequeno e estrutura conhecida,
  o que facilita confirmação por dicionário a quem obtiver acesso ao banco. Não recomendada como
  padrão; exigiria decisão de segurança específica e justificativa por campo.

### E. Criptografia no PostgreSQL (`pgcrypto`) ou apenas no volume/disco

- Bom, porque criptografia de volume protege mídia e snapshots perdidos, com baixa mudança no
  domínio.
- Ruim, porque nenhuma das duas protege contra leitura lógica por credencial/administrador do
  banco, nem resolve igualdade/rotação; `pgcrypto` exige que a chave ou o texto claro cheguem ao
  servidor de banco, o que enfraquece o Vault Transit como fronteira criptográfica. Continua
  válida como defesa em profundidade complementar, não como substituta desta decisão.

## Decisões tomadas em 28/07 (fecham as questões originalmente em aberto)

A versão original desta ADR deixou quatro perguntas em aberto para Segurança da Informação e
o Encarregado de Proteção de Dados. Revisão com o responsável técnico do projeto fechou as quatro:

1. **Busca por igualdade sobre CPF** — sim, é a regra, não a exceção: praticamente todo módulo
   do sistema acaba precisando dela em algum ponto (ex.: Habilitação, no Ingresso, consultando
   duplo vínculo no Discentes). Resolvida via **Reader cross-module (ADR-0056)** com **chave HMAC
   por módulo, nunca compartilhada** — ver seção "Correlação cross-module sem chave
   compartilhada" acima. Não presumir mais que um módulo não precisa de índice cego só porque o
   caso de uso ainda não foi mapeado.
2. **DEK em cache com TTL** — aceito, TTL de até 5 minutos. O mecanismo não é cache em memória do
   processo isolado: é **cache no nível do Kubernetes** (Secret sincronizado do Vault), desenhado
   para a topologia real de produção (Vault na infraestrutura da Unifesspa, aplicação rodando
   fora, em datacenter Tier III via Kubernetes) — garante que pods novos subam mesmo com falha de
   comunicação ou latência alta entre os dois ambientes.
3. **Fronteiras de categoria de chave** — uma chave HMAC/AEAD por **módulo e por categoria**
   (ex.: `uniplus-discentes-identificadores-aesgcm`, não uma `uniplus-pii-identifiers-aesgcm`
   única compartilhada entre módulos) — consequência direta da decisão 1: como a correlação
   cross-module passa pelo Reader, nenhum módulo precisa comparar índice cego com o de outro, e
   chave por módulo é suficiente e mais isolada. **Ainda em aberto**: o desenho exato de
   mounts/policies do Vault por ambiente (dev/homologação/produção) — proposta é seguir a mesma
   fronteira de cluster/namespace que o Kubernetes já vai ter por ambiente, mas isso precisa ser
   confirmado com quem desenha o provisionamento no `uniplus-infra`.
4. **Catálogo de chaves embrulhadas** — não precisa de armazenamento/backup próprio. O Vault
   Transit já é a fonte de verdade durável (versiona chaves nativamente); o Secret do Kubernetes é
   só cache operacional recarregável.

Consequência ainda não implementada: o índice cego do Discentes (coluna `cpf_lookup_digest`,
serviço de HMAC — hoje `IUniPlusEncryptionService` só cifra/decifra, não calcula HMAC — e o
`IVinculoDiscenteReader` que a Habilitação vai consumir) fica para quando aquela story for
planejada. Registrar aqui evita repetir a análise, não antecipa a implementação sem consumidor
concreto.

## Mais informações

- `src/shared/Unifesspa.UniPlus.Infrastructure.Core/Persistence/Converters/CpfValueConverter.cs`
- `src/shared/Unifesspa.UniPlus.Infrastructure.Core/Persistence/Converters/ValueObjectConventions.cs`
- `src/shared/Unifesspa.UniPlus.Infrastructure.Core/Cryptography/IUniPlusEncryptionService.cs`
- `src/shared/Unifesspa.UniPlus.Infrastructure.Core/Logging/PiiMaskingEnricher.cs`
- [ADR-0011](0011-mascaramento-de-cpf-em-logs.md) — mascaramento de CPF em log (controle
  complementar, não alterado por esta decisão)
- [ADR-0026](0026-paginacao-cursor-opaco-cifrado.md) e
  [ADR-0027](0027-idempotency-key-store-postgresql.md) — usos existentes de
  `IUniPlusEncryptionService`, ambos fora do pipeline do EF Core
- [ADR-0054](0054-naming-convention-e-strategy-migrations.md) — conflito diferido entre
  `ValueObjectConventions` e `OwnsOne`
- issues `unifesspa-edu-br/uniplus-api#878`, `#874`, `#876`

## Emenda 1 (2026-10-10) — índice cego implementado, versão de chave fixa (UNI-REQ story de Inscrição)

A story de inscrição do candidato (issue #1856) deu o consumidor concreto que faltava: a unicidade
de CPF por processo seletivo precisa localizar um valor cifrado sem decifrar toda a tabela. Os dois
parágrafos que afirmavam não haver consumidor concreto deixam de valer; a capacidade foi construída.

**Trechos substituídos.** O parágrafo que começa com "Consequência prática ainda não implementada:
`IUniPlusEncryptionService` hoje só expõe `EncryptAsync`/`DecryptAsync`..." (seção "Resultado da
decisão") e o parágrafo "Consequência ainda não implementada: o índice cego do Discentes..." (seção
"Prós e contras") são substituídos por 1.1 a 1.3. O restante da ADR permanece vigente — em especial,
a decisão de uma chave HMAC por módulo (nunca compartilhada) e a correlação cross-module só via
Reader não mudam.

### 1.1 — `IUniPlusBlindIndexService`, par do `IUniPlusEncryptionService`

`IUniPlusBlindIndexService.ComputarAsync(keyName, valor)` cobre a lacuna: devolve um HMAC
determinístico do valor, sem decifrar nada. Registrado em `AddUniPlusEncryption` pelo mesmo
`Provider` do serviço de cifra — trocar o provider troca os dois serviços juntos, nunca um sem o
outro. Provider `local`: HMAC-SHA256 com subchave derivada de `LocalKey` por HKDF-SHA256 (`info =
"uniplus-indice-cego:" + keyName"`), nunca a `LocalKey` diretamente. Provider `vault`:
`transit/hmac/<keyName>/sha2-256`, descartando o prefixo `vault:vN:` da resposta — só o HMAC é
gravado no banco.

### 1.2 — Versão da chave HMAC é fixa, não acompanha a mais recente

Diferente da cifra (que decifra qualquer versão histórica automaticamente), o índice cego usado como
chave de busca não pode trocar de versão em silêncio: girar a chave no Vault mudaria todos os índices
já gravados, e buscas por valores antigos deixariam de encontrar a linha correspondente sem erro
nenhum — só resultados que somem. `BlindIndexKeyVersion` (configuração, default `1`) fixa a versão
usada; trocá-la exige recalcular o índice de toda linha existente antes de atualizar a configuração
(procedimento em `docs/guia-config-cifragem.md`, seção "Índice cego").

### 1.3 — Primeiro consumidor

Unicidade de CPF por processo seletivo na inscrição do candidato (Seleção) — valida que não há duas
inscrições com o mesmo CPF no mesmo certame sem decifrar a coluna cifrada inteira para comparar.

### Mais informações da emenda

- Implementação: `src/shared/Unifesspa.UniPlus.Infrastructure.Core/Cryptography/IUniPlusBlindIndexService.cs`,
  `LocalHmacBlindIndexService.cs`, `VaultTransitBlindIndexService.cs` — issue #1856.
- Guia de configuração: `docs/guia-config-cifragem.md`, seção "Índice cego (`IUniPlusBlindIndexService`)".
- A manifestação formal do Encarregado de Proteção de Dados sobre o uso do índice cego para CPF
  (memorando de 2026-10-09) é anexada a esta emenda quando chegar.

## Emenda 2 (2026-10-21) — cifra do arquivo enviado pelo candidato

O documento que o candidato envia para atender uma exigência da inscrição (issue #2036) é dado pessoal e,
no caso do laudo, sensível. O conteúdo selado no armazenamento é cifrado com a chave de dado sensível que
a Seleção já tem (`uniplus-selecao-sensiveis-aesgcm`), por uma porta da Application implementada na
Infrastructure. Não há chave por arquivo, nem chave nova no Vault: a cifra individual que o parecer da
Encarregado de dados de 13/10/2026 pede é a do envelope autenticado de cada arquivo. O SHA-256 do
conteúdo em claro, gravado na confirmação, é conferido ao decifrar, e o objeto trocado por outro registro
não abre. A verificação do antivírus acontece antes, com o conteúdo ainda em claro na memória, e o objeto
do envio, em claro, é apagado na confirmação. O nome original do arquivo não é guardado.

## Emenda 3 (2026-10-22, proposta pela ADR-0146) — o arquivo do candidato é cifrado pelo armazenamento

Se a [ADR-0146](0146-cifra-e-verificacao-dos-arquivos-do-candidato-no-armazenamento.md) for aceita, a emenda 2
deixa de valer: o conteúdo do arquivo enviado pelo candidato não é cifrado pela aplicação nem lido pela API. A
cifra fica no MinIO (SSE-KMS, chave do KES guardada no Vault), com uma chave de dados por objeto, que é a cifra
individual do parecer do Encarregado de dados de 13/10/2026, aprovada por ele. A verificação do antivírus
passa a um verificador que lê direto do armazenamento. O restante desta ADR, a cifra de campo na fronteira do
repositório e o índice cego, não muda.

## Emenda 4 (2026-11-25) — remoção do conversor de CPF e da convenção global de conversores

O `CpfValueConverter` e a convenção `ValueObjectConventions`, citados no contexto, nas consequências e em "Mais informações", foram removidos (issue #2914, emenda 2 da ADR-0054): nenhuma propriedade os usava. Deixa de valer o item das consequências neutras segundo o qual o `CpfValueConverter` "continua existindo, sem alteração", e os dois caminhos de arquivo de "Mais informações" que apontam para eles não existem mais. A decisão desta ADR não muda: a cifra de campo sensível é adotada por propriedade, na fronteira do repositório, e nunca como característica de todas as propriedades de um tipo. O CPF é gravado só cifrado, pelos repositórios do Discentes e da Seleção; não há mapeamento de CPF em texto claro.

## Emenda 5 (2026-12-11) — Uma chave de cifra para o comprovante da inscrição

A área cifrada do comprovante da inscrição reúne os dados de identificação e os dados sensíveis de cifra individual em um único conteúdo. Como exceção à decisão 3, todos os dados dessa área usam a chave `uniplus-selecao-sensiveis-aesgcm`. O HMAC existente, calculado com sua própria chave, vincula o conteúdo ao comprovante.

O repositório decifra a área inteira para conferir o comprovante. A aplicação decide quais dados cada pessoa recebe. O uso da mesma chave reúne essas categorias sob a mesma proteção criptográfica, conforme decisão do líder técnico. As respostas gravadas individualmente na inscrição seguem a divisão por categoria.

## Emenda 6 (2026-12-24) — a modalidade da pessoa e o critério do desempate ficam sem cifra individual no cálculo da classificação

**Contexto.** O cálculo da classificação grava as modalidades em que cada pessoa concorre, a da vaga que ela ocupa, a que está em disputa e a da lista de espera. A modalidade pode indicar cor ou raça, renda ou deficiência.

O cálculo grava também o critério que desempatou a pessoa: a ordem dele no edital, o código e a versão da regra e, quando for o caso, a área do ENEM. O critério pode ser uma condição sobre um dado da pessoa, como a renda. Exemplo: se o edital dá prioridade a quem tem renda até certo limite e esse critério decidiu o empate, o registro indica que a pessoa de cima atende à condição e a de baixo não.

Os dois dados são classificados como `Sensivel`. A regra do projeto é a cifra individual do dado sensível.

**Decisão.** Como exceção, a modalidade da pessoa e o critério do desempate são gravados sem cifra individual no registro do cálculo da classificação. As condições são:

- os dois continuam classificados como `Sensivel`. O critério tem essa classe sempre, mesmo quando é uma nota ou a idade, para que a classe não indique que ele trata de renda;
- nas consultas administrativas, os dois só saem ao lado da pessoa para quem tem a permissão de consultar dados sensíveis, além da permissão da própria consulta. A própria pessoa, a banca e os arquivos do resultado seguem as regras da [ADR-0153](0153-projecao-por-protecao.md);
- o mesmo limite de consulta vale para a situação da pessoa no curso, a vaga ocupada, a disputa pela última vaga e a colocação na lista de espera, quando ligadas a uma pessoa. As quantidades por curso e modalidade não identificam pessoa e não entram nesta condição;
- do desempate, o registro guarda só a ordem, o código, a versão e a área. Não guarda o texto da condição, a renda, a data de nascimento, a resposta da pessoa nem o identificador da pessoa com quem ela empatou;
- nenhum dos dois aparece em log nem em mensagem de erro;
- a condição que dá direito à modalidade e o documento que a comprova não são gravados no cálculo e continuam com a proteção que têm. O mesmo vale para o dado usado no desempate.

A exceção vale só para o registro do cálculo da classificação. Outro uso precisa de decisão própria.

**Por quê.** Os motivos são diferentes para cada dado.

- **Modalidade.** O banco precisa filtrar e ordenar as listas por ela. O comprovante da inscrição já guarda as modalidades sem cifra individual.
- **Critério do desempate.** O registro diz qual regra do edital decidiu, e não o valor do dado da pessoa. Ele é gravado para explicar a posição sem refazer o cálculo. O que ele revela é indireto e depende de comparar a pessoa com a que está logo acima. O acesso já é limitado pela permissão e pela classe. Cifrá-lo é possível, porque o banco não filtra nem ordena por ele, mas exigiria decifrar um valor por pessoa desempatada em cada lista, com pouca proteção a mais.

**Consequências.** Quem lê o banco diretamente vê a modalidade e o critério do desempate ligados ao identificador da inscrição, sem nome nem CPF da pessoa candidata nas tabelas do cálculo. Junto com o edital e as posições, o critério pode indicar a faixa de renda das duas pessoas comparadas. Cifrar a modalidade depois exigiria mudar chaves e índices dessas tabelas. Cifrar o critério exigiria mudar só as colunas dele.

A [ADR-0154](0154-classificacao-da-modalidade-e-dos-opt-ins.md), se aceita, reclassifica os fatos do catálogo e não estas colunas. Baixar a classe da modalidade nelas exige mudança no código e aprovação do Representante do controlador. Só então a exceção deixa de ser necessária para a modalidade. Para o critério do desempate, ela continua necessária.
