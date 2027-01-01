---
status: "proposed"
date: "2026-10-31"
decision-makers:
  - "Tech Lead (CTIC)"
consulted:
  - "Proteção de dados da Unifesspa (DPO) — consulta a enviar"
informed:
  - "Equipe Uni+"
---

# ADR-0153: Projeção por proteção — um DTO classificado, permissão por natureza e classificação, e acesso auditado

## Contexto e enunciado do problema

A [ADR-0081](0081-lgpd-by-design-dto-por-permissao.md) fez da projeção por permissão o controle primário de proteção do dado pessoal, com um DTO específico por permissão e o mascaramento na serialização como defesa secundária. Esse desenho supõe que os campos de cada resposta são conhecidos em compilação.

A inscrição não é assim. As respostas do formulário são fatos cadastrados em tempo de execução, cuja classificação e hipótese legal vêm do catálogo ([ADR-0136](0136-catalogo-de-fatos-do-candidato-administravel.md)), e cada arquivo enviado tem a classificação do seu tipo de documento (UNI-REQ-0183). A ADR-0136 deixou isso pendente na seção "Proteção dos valores": como a projeção e a decisão de acesso alcançam fatos cuja classificação não está num DTO escrito à mão.

A consulta administrativa da inscrição (#2168) devolve respostas e arquivos de classes diferentes, e quem consulta pode ter permissão para uma classe e não para outra. Com cinco classes (`Publico`, `Interno`, `Pessoal`, `Identificador`, `Sensivel`) e duas naturezas (dado e arquivo), um DTO por combinação de permissões não se sustenta. Hoje, uma única permissão de consulta da inscrição cobre todo o dado, o arquivo não sensível de qualquer classe sai pela permissão de documentos pessoais, e a listagem registra a decisão sobre o processo, não sobre a inscrição.

O problema é garantir que cada resposta administrativa exponha só os itens que a permissão de quem consulta autoriza, item a item, para dado e arquivo, com o acesso ao dado protegido auditado, num mecanismo único que todo endpoint administrativo use.

## Drivers da decisão

- O dado que a pessoa não pode ver é omitido, seja sensível, seja pessoal.
- Um mecanismo único, integrado à permissão, sem endpoint nem DTO por permissão.
- O arquivo (documento enviado) tem permissão própria, separada da do dado (campo e resposta).
- O dado protegido segue a regra de acesso auditado do arquivo.
- Dados cadastrados em tempo de execução são protegidos sem código novo.
- Os próximos módulos que mostram dado da pessoa (Ingresso, concessão de benefício e de bolsa, concurso) usam o mesmo mecanismo.
- Falha fechada: o que não tem classificação, permissão ou base legal não sai.

## Opções consideradas

- **A**: Serialização que omite ou mascara conforme o solicitante, como controle primário (opção A da ADR-0081).
- **B**: Um DTO por permissão (decisão vigente da ADR-0081).
- **C**: Filtro genérico por papel sobre uma entidade única de saída (opção C da ADR-0081).
- **D**: Projeção por proteção: um DTO administrativo cuja classificação é declarada por atributo e por item; um projetor central que, depois de decidido o acesso ao resource, decide cada item pelo par (natureza, classificação) no ponto de decisão único; serialização como defesa secundária, que omite.

## Resultado da decisão

**Escolhida:** "D — projeção por proteção", porque é a única que alcança os fatos cadastrados em tempo de execução sem multiplicar DTOs e mantém a decisão por permissão e contexto ([ADR-0078](0078-modelo-de-autorizacao-pbac-abac.md)) como controle primário.

Não é a opção C: a decisão é por permissão e contexto, pedida ao ponto de decisão único, e o tipo de saída só é construído pelo projetor. Não é a opção A: o serializador continua sendo defesa secundária.

### Escopo

Vale para as rotas administrativas, inclusive exportação e relatório. O titular fica fora: acessa os próprios dados sem concessão ([ADR-0152](0152-governanca-das-concessoes-de-acesso.md)). A exceção é a leitura feita pelas partes de um pedido de concessão, registrada com a fonte `titularidade` desde a [ADR-0166](0166-registro-da-leitura-das-partes-do-pedido-por-titularidade.md).

*A Emenda 7 distingue a consulta individual e a validação pública da declaração.*

### Vocabulário

No Uni+, **recurso** é termo de negócio: o recurso contra uma decisão, o recurso de acessibilidade, o recurso da etapa. O alvo técnico de uma decisão de acesso (o processo, a inscrição, o arquivo, o cadastro) é o **resource**, e o código de permissão segue o formato `{módulo}:{resource}:{ação}`. A decisão sem alvo próprio, inclusive a tomada por unidade, usa o tipo fixo `operacao`.

### Dois níveis de decisão

> O acesso ao resource é decidido antes da busca. A visibilidade de cada item é decidida antes da montagem da resposta.

1. **Acesso ao resource.** O endpoint barra no processo. O handler lê só o vínculo da inscrição (processo, situação, versão do formulário e cursos, sem decifrar nada); inscrição inexistente, de outro processo ou em rascunho responde sempre 404, e o registro segue a tabela do resource inexistente (seção "Acesso auditado"). Com o vínculo confirmado, decide `selecao:inscricoes:consultar` sobre a inscrição; sem permissão, responde 404 e nada do conteúdo é carregado.
2. **Visibilidade do item.** Com o acesso concedido, a inscrição é carregada, e cada item só entra na resposta se a permissão do seu par (natureza, classificação) for concedida. A projeção é feita no handler, sobre o que foi carregado, sem consulta condicional por classe.

A garantia é de **saída**: nada sai sem a permissão do par, e onde há máscara explícita, como o CPF, sai a forma mascarada. As exceções são a consulta da conta pelo CPF informado, na emenda de 17/12/2026 abaixo, e os nomes da inscrição nas três consultas da emenda de 21/12/2026 abaixo; para esses nomes, a permissão também precede a leitura e a decifragem. Esta decisão não promete que o item deixa de ser lido ou decifrado: o dado em claro na memória da aplicação é aceito. Fora da resposta, o canal de vazamento é log e telemetria, cobertos pelo mascaramento de log já em vigor.

O item omitido sai inteiro, sem indicador nem contagem. A decisão é sempre pedida ao ponto de decisão único, nunca lida das permissões efetivas que servem à interface.

**Forma da resposta.** Os campos fixos da entidade são propriedades tipadas, omitidas quando não permitidas; as respostas do formulário são itens tipados, todos da mesma forma, com rótulo e descrição congelados no processo e com `tipo` (como ler o valor) e `componente` (como exibir) sempre preenchidos pela API a partir do que o processo congelou. O identificador sai mascarado pela API, nunca em claro, com `podeRevelar` calculado por uma consulta de capacidade que não gera registro. Os dois nomes da emenda de 21/12/2026 saem completos nas consultas ali previstas e, no detalhe, têm `podeRevelar` igual a `false`.

### Permissão por natureza e classificação

Cada módulo declara, no seu catálogo ([ADR-0151](0151-catalogo-de-permissoes-em-codigo-por-modulo.md)), uma permissão de consulta para cada par (natureza, classificação). A natureza é **dado** (campo e resposta) ou **arquivo** (documento enviado), vocabulário compartilhado declarado no próprio `[Permissao]`. Só a permissão que declara natureza participa da projeção; as ações (importar notas, gerar envio ao INEP) continuam decididas no endpoint.

Na Seleção:

| Natureza | Classificação | Permissão |
|---|---|---|
| — | acesso ao resource | `selecao:inscricoes:consultar` (passa a sensibilidade `Interno`) |
| Dado | Público | `selecao:dados-publicos:consultar` |
| Dado | Interno | `selecao:dados-internos:consultar` |
| Dado | Pessoal | `selecao:dados-pessoais:consultar` |
| Dado | Identificador | `selecao:dados-identificadores:consultar` (o valor mascarado; os nomes da emenda de 21/12/2026 saem completos) |
| — | revelar o valor completo | `selecao:dados-identificadores:revelar` (ação, natureza `Nenhuma`, decidida no endpoint com a do par (dado, identificador); a pedido; substitui `selecao:inscricoes:revelar-cpf`) |
| — | emitir o comprovante de inscrição | `selecao:inscricoes:emitir-comprovante` (ação, natureza `Nenhuma`, classificação `Sensivel` porque o comprovante reúne dado sensível decifrado; decidida no endpoint junto com `inscricoes:consultar`, também para a inscrição cancelada) |
| Dado | Sensível | `selecao:dados-sensiveis:consultar` |
| Arquivo | Público | `selecao:documentos-publicos:consultar` |
| Arquivo | Interno | `selecao:documentos-internos:consultar` |
| Arquivo | Pessoal | `selecao:documentos-pessoais:consultar` |
| Arquivo | Identificador | `selecao:documentos-identificadores:consultar` (#2151) |
| Arquivo | Sensível | `selecao:documentos-sensiveis:consultar` |

- `selecao:inscricoes:consultar` passa a liberar só o acesso ao resource, sem nenhum item. A situação e as ofertas escolhidas são dado `Publico` e saem com `dados-publicos`, como qualquer outro; não há regra fixa para classe baixa no código. **Exceção, o `id` da inscrição:** é o identificador técnico do resource, e não dado do candidato. Sai sempre que o acesso ao resource é concedido, na listagem e no detalhe, sem decisão de classe e sem registro próprio, porque é com ele que a pessoa abre o que já pode abrir. Nenhum dado de classe sai pelo acesso ao resource; a coluna `selecao.inscricoes.id` segue `Publico` no arquivo de classificação. O processo (`id` e nome) é dado do processo, de leitura aberta depois da publicação, e também sai para quem tem o acesso ao resource. No detalhe também saem sempre, sem decisão de classe, `podeEmitirComprovante`, que é capacidade de quem consulta, e `numeroDoUltimoComprovante`, que é metadado da ordem de emissão sem dado do candidato.
- **Dado e arquivo são sempre permissões à parte:** a cópia de um documento real nunca sai por permissão de dado nem pela de acesso ao resource.
- **Nome:** `selecao:<natureza>-<classificação>:<ação>`. `revelar` marca a entrega a pedido, um registro por vez.
- **Por módulo, não por resource** (`dados-sensiveis`, não `inscricao-dados-sensiveis`): o alcance vem da permissão do resource, da unidade e, para a banca, da designação. Se surgir caso real de ver o sensível num resource e não em outro, a unicidade passa a aceitar o par por resource, declarado como exceção.
- **Unicidade:** em cada módulo, um par aponta para no máximo uma permissão de consulta. Par sem permissão significa que ninguém vê o item, e ele é omitido. A conferência roda na subida e entra na lista da ADR-0151.
- **Classificação não resolvida vale como `Sensivel`.**
- O arquivo `Publico` existe para a obra pública exigida pelo processo, como o artigo publicado. Mostrá-lo a quem não é servidor é publicação, ato do processo com rota própria, fora do projetor administrativo.
- A avaliação cega fica atendida por construção: quem recebe `dados-publicos` e `documentos-publicos`, sem `dados-pessoais` e sem `dados-identificadores:consultar`, não vê nome nem CPF mascarado.

### De onde vem a classificação

Um único resolvedor responde qual é a proteção de cada item:

| Item | Classificação | Conhecida em |
|---|---|---|
| Coluna fixa | declarada no modelo do EF | compilação |
| Dado coletado | a do fato, congelada na publicação | publicação |
| Dado derivado | a do derivado, congelada na publicação ([ADR-0154](0154-classificacao-da-modalidade-e-dos-opt-ins.md)) | publicação |
| Arquivo | a da exigência, congelada do tipo de documento (UNI-REQ-0183) | publicação |
| Valor derivado no DTO | declarada onde o valor nasce, com a transformação | compilação |

*A Emenda 7 também trata a classificação do arquivo da designação.*

- **Valor derivado:** o identificador mascarado (o CPF no padrão `***.999.999-**`, os demais com máscara total) mantém a classe `Identificador` e é decidido pelo par (dado, `Identificador`), com `dados-identificadores:consultar`; já não sai por `dados-pessoais`. A fonte sem transformação nunca sai, salvo o nome civil e o nome social da inscrição, que saem completos nas três consultas da emenda de 21/12/2026, e o CPF, que sai completo nas bancas de análise documental e de pré-análise da habilitação (emenda de 2026-12-24, item 4).
- **Classificação no modelo:** declarada por extensão Fluent na configuração do EF, o único lugar que alcança de forma uniforme records da Infrastructure, owned types e shadow properties, no mesmo padrão da [ADR-0124](0124-comentarios-schema-postgresql-via-hascomment-ef-core.md). Toda entidade declara uma classificação padrão, e a propriedade só é anotada quando difere. Os membros de auditoria (`CreatedBy`, `UpdatedBy`, `DeletedBy`) são classificados `Pessoal` uma vez, pela interface ou pela base. O owned type com dado pessoal declara a própria classificação, sem herdar a do dono. Coluna sem classificação resolvida reprova a conferência.
- **Inscrição:** padrão `Interno`; situação e ofertas `Publico` (o `id` sai pelo acesso ao resource); o índice cego do CPF `Identificador`; o dono da inscrição, quem a cancelou e o motivo do cancelamento `Pessoal`.
- **Teste do arquivo de referência:** o mapa coluna → classificação de todo o modelo fica num arquivo versionado, e qualquer mudança reprova o teste até o arquivo ser atualizado, de modo que todo rebaixamento aparece no diff. Rebaixar a classificação de coluna fixa exige aprovação do Representante do controlador, registrada no PR.
- **O DTO administrativo declara a própria classificação**, por atributo na propriedade de coluna fixa e por item em cada resposta, documento e valor derivado. Uma conferência na subida garante que a propriedade lida direto da fonte não fica abaixo da classificação dela.
- Classificar, expor e cifrar são decisões diferentes: a cifra em repouso continua sendo da [ADR-0121](0121-criptografia-de-dados-sensiveis-em-repouso.md).

### Base legal do item

A base legal do item de fato é a do próprio fato, congelada na publicação, como a exigência já congela a do tipo de documento. A base legal justifica tratar aquele dado para aquela finalidade; a permissão só exige que ela exista quando devolve dado sensível. Item `Sensivel` sem base legal congelada não sai.

### Revelação a pedido

Revelar é consulta de dado protegido, com a mesma decisão e o mesmo registro. `selecao:dados-identificadores:revelar` vale para qualquer campo classificado como `Identificador` (CPF, número do RG, do passaporte, do registro nacional migratório), sempre a pedido e um registro por vez, como manda a ADR-0152. **Revelar exige também a permissão da classe em que o item aparece** (para o identificador, `dados-identificadores:consultar`): quem só pode revelar, sem ver o item, não revela. O detalhe traz só a forma mascarada, para quem tem `consultar`; o valor real nunca sai sem pedido. A exceção são os dois nomes da inscrição, que saem completos no detalhe e nas listas previstas na emenda de 21/12/2026.

**Item do identificador.** Aparece, mascarado, só para quem tem a permissão da classe, e leva `podeRevelar: true` quando a pessoa também tem a de revelar (os dois nomes da emenda de 21/12/2026 saem completos e com `podeRevelar: false`); sem a da classe o item é omitido, mesmo para quem pode revelar. O `podeRevelar` vem de uma consulta de capacidade, sem registro. Resposta ausente ou vazia não gera item, para ninguém, e em grupo repetível há um item por ocorrência respondida.

**Ordem na rota.** A revelação pela consulta administrativa exige primeiro `inscricoes:consultar` na unidade dona, sobre a inscrição; depois decide a permissão da classe e `revelar`, e só então procura a resposta do campo. Sem qualquer das três, a resposta existente e a ausente dão o mesmo 404, e a recusa é registrada: sem a consulta, só a negativa dela; sem a classe, só a negativa da classe; nada é registrado como revelado. A abertura de documento segue a mesma ordem. Quem atua por uma banca alcança a inscrição por `selecao:avaliacoes:consultar` no lugar de `inscricoes:consultar`, na unidade que conduz a fase, e só se estiver designado à banca do ato; depois vêm a classe e `revelar`, como na consulta administrativa. Consultar a avaliação ou a classe sozinhas nunca revela.

Não há caso especial: o campo é referido pelo código do fato, mais a ocorrência quando está em grupo, numa operação única (`POST …/inscricoes/{inscricaoId}/campos/{fatoCodigo}/revelacao`), que substitui a revelação do CPF. O código do fato na rota não é dado pessoal ([ADR-0019](0019-proibir-pii-em-path-segments-de-url.md)). Todo dado da pessoa é fato coletado, e a inscrição guarda só o que é da entidade: o CPF fica só na resposta `CPF`, cifrado uma vez; o índice cego do CPF fica na inscrição, para a unicidade e o cruzamento com o INEP, e nunca é projetado.

### Acesso auditado

O acesso ao dado protegido segue a regra do arquivo: fica registrado, sem o conteúdo, no registro de decisão de acesso.

- **O registro significa "acesso autorizado à classe naquela inscrição", e não "dado entregue".** Para não denunciar o dado, o detalhe pede sempre as decisões de todas as classes de dado, inclusive `Identificador`, e de todas as classes de arquivo, sem olhar o conteúdo.
- **O projetor registra só a decisão permitida.** A negativa do projetor vira omissão silenciosa, porque quem perguntou foi o sistema, e registrá-la produziria falsas tentativas. Continuam registradas com os dois resultados a decisão de acesso ao resource, que é a tentativa real, e a revelação, que é pedido explícito.
- **O valor completo fica fora do "sempre":** o `podeRevelar` vem da consulta de capacidade, que não registra; a decisão de revelar só é pedida quando o valor é pedido. O registro da revelação leva o código do fato e a ocorrência.
- Ver os metadados do arquivo na lista (resource = inscrição) e abrir o arquivo (resource = arquivo) são registros distintos.
- **Listagem:** um registro por inscrição exibida. A decisão é uma só, sobre o processo (na lista de inscritos ainda sem linha no retorno do INEP, sobre o contexto da banca do ato), e dela saem os registros, cada um com a inscrição. Cada registro leva a decisão de classificação mais alta efetivamente exercida na linha (da mais alta para a mais baixa entre as pedidas: `dados-sensiveis`, `dados-identificadores`, `dados-pessoais`, `dados-internos`, `dados-publicos`; a classe do identificador entra pelo CPF da linha e, nas consultas da emenda de 21/12/2026, também pelos nomes, que dividem a mesma entrada); `inscricoes:consultar` só quando a linha não exerceu classificação nenhuma (na lista do INEP, a permissão do ato da banca no lugar de `inscricoes:consultar`). No detalhe vale o mesmo: o acesso ao resource registra o acesso, e cada decisão de classificação permitida registra o que foi exercido.
- **A política de registro está num tipo só, e o ponto de decisão só decide.** Quem avalia o acesso não grava; quem grava aplica a política, que recebe as decisões avaliadas e a intenção de quem perguntou. O pedido que pode ser recusado grava a decisão que o autorizou (a primeira, havendo alternativas) ou, se nenhuma autorizou, as negativas, em qualquer sensibilidade. A decisão permitida só grava a partir de `Pessoal`, para que a operação do dia a dia não dependa do broker. A etapa de aprovação grava todas as permissões que habilitaram a aprovação. A projeção grava toda classe permitida exercida, de qualquer sensibilidade, e nunca a negada. A listagem grava uma entrada por inscrição exibida. A consulta de capacidade nunca grava, e o token que não identifica o solicitante não gera registro, só o `401`. O registro leva em `resultado` o valor correspondente: `permitido`, `negado` ou `impedido`.
- **Toda negativa por falta de permissão é registrada no ponto que recusa o pedido**, em qualquer módulo e sensibilidade: o filtro de borda e a decisão do handler que responde 403 ou 404. Com alternativas (a permissão principal ou a de "em alguma unidade"), se uma permite nenhuma negativa é publicada, e se todas negam publica-se a de cada uma. A alternativa que exige concessão em unidade e só encontrou concessão global é negada com o motivo `concessao_em_unidade_exigida`. O impedimento por inscrição também é publicado. A pergunta de capacidade (escolher a visão, montar o catálogo, `podeRevelar`, a classe omitida na projeção) não é negativa e não grava; quando o resultado dela leva à recusa do pedido, publicam-se as negativas que a fundamentam, como no catálogo de proteção. O token sem identidade completa não gera registro, só o `401`.
- **Resource inexistente.** O processo da rota que não existe não gera registro: sem unidade, não há sobre o que decidir. Com o processo existente, a inscrição inexistente, de outro processo ou em rascunho, pedida sem a permissão da rota (`inscricoes:consultar` no detalhe; na revelação, a da classe e `revelar`, e só a primeira negada é registrada) na unidade dona, publica a negativa com o motivo real e **sem o id do resource**, e a resposta é o mesmo 404; a ausência do id é o que permite ao registro de auditoria reconhecer a sondagem. Com a permissão da rota, é link errado e nada é publicado. O documento da inscrição inexistente continua sem registro: a permissão da rota depende da classificação do documento, que não existe.
- **Falha ao publicar uma negativa responde 503**, como a do permitido sensível, e nenhuma negativa se perde do registro de auditoria. Com o broker fora, quem tem permissão abaixo de `Pessoal` continua trabalhando, e só quem é recusado vê "serviço indisponível" em vez de "acesso negado".
- **Falha ao gravar o registro recusa a requisição**, nunca vira omissão. Na listagem, a página só sai depois de gravados todos os registros, num conjunto que não fica pela metade nem duplica em nova tentativa. A gravação durável registra também o ator.
- **O registro vai para um tópico Kafka próprio, fora da base da aplicação**, publicado de forma síncrona: a requisição só segue depois de o broker confirmar a escrita replicada (`acks=all`, produtor idempotente), e sem confirmação a requisição é recusada. A credencial da aplicação só escreve no tópico. A base da aplicação não guarda o registro de auditoria, para que quem alcança a base não alcance o registro e para que o registro de auditoria não dispute a base com o negócio. O outbox transacional ([ADR-0004](0004-outbox-transacional-via-wolverine.md)) não serve aqui, porque grava primeiro na base da aplicação. Cada registro leva uma chave derivada do acesso, que deixa o consumo idempotente ([ADR-0014](0014-kafka-como-bus-assincrono-inter-modulos.md)).
- **A chave da mensagem é a execução do servidor** (uma por requisição HTTP), de modo que todos os conjuntos de uma requisição caem na mesma partição, na ordem de publicação. Entre requisições não há garantia de ordem: o instante é informação temporal aproximada, e nenhum consumidor previsto precisa dessa ordem. O `requestId` não serve de chave porque o cliente o controla. Um conjunto com execuções diferentes é erro de programação e lança antes de produzir.
- **Cabeçalhos `uniplus.*`** (e `traceparent`; não há `content-type`, porque o envelope do Confluent já identifica o formato): tipo, versão do schema, execução, instante de produção, client OIDC, quantidade, resultado (`permitido`, `negado`, `impedido` ou `misto`) e sensibilidade máxima do conjunto. Nunca levam o ator, o nome, o e-mail, o CPF, o `requestId` do cliente nem o identificador de inscrição ou o código do fato, porque as ferramentas de inspeção do broker os exibem sem a proteção do conteúdo.
- **O valor é Avro, pelo padrão da [ADR-0051](0051-apicurio-schema-registry-avro-wolverine.md), com esquema versionado:** o `LoteDoRegistroDeAcesso.avsc` embutido no projeto do contrato de autorização, a classe escrita à mão, o serializador do Confluent sobre o Apicurio Registry (Apache 2.0, já na stack local, por ser a infraestrutura só de software open source e gratuito) e os instantes em `timestamp-micros` ([ADR-0165](0165-instantes-em-microssegundos-e-ordem-de-registro.md)). Só entra mudança compatível para trás na `v1` (campo opcional novo, com default nulo); mudança incompatível cria a `v2` e muda o cabeçalho de versão. Sensibilidade, resultado, motivo da negativa e fonte são texto, e não enum Avro: o enum do Avro específico do .NET exige o identificador igual ao símbolo, e os valores padrão são snake_case; e um símbolo novo quebraria o leitor antigo. O esquema é registrado na subida, e a API não depende do registry para subir: com o Apicurio fora, a subida segue com aviso e o serializador registra o mesmo esquema no primeiro conjunto, como a ADR-0051 decidiu; enquanto o registry não responde, a gravação falha como a falha do broker (503) em até o prazo de confirmação, aplicado à serialização e, em seguida, à confirmação do broker, de modo que a requisição espera no máximo o dobro dele, sem dar nada como gravado.
- **O armazenamento consultável é um serviço à parte**, que consome o tópico e guarda os registros numa base própria; a consulta da proteção de dados ("quem acessou esta inscrição") lê dele. É decisão própria, posterior a esta.
- Isso muda o contrato do registro: hoje ele não condiciona o veredito, registra toda decisão e não sabe gerar vários registros de uma decisão. A mudança é a da #2162, que **bloqueia** o projetor.
- O detalhe responde com `Cache-Control: no-store` e não é pré-carregado pela interface a partir da listagem.

### Serialização como defesa secundária

Um modificador do serializador lê a classificação declarada no DTO e as decisões já tomadas na requisição, e **omite** o campo classificado sem decisão permitida, sem pedir a decisão de novo. O alcance é global e por tipo: o modificador está instalado em toda serialização, e só age em tipo que declara classificação, por `[ProtegidoComo]` ou por derivar de `ItemClassificado`. Esses tipos ficam no namespace convencionado `*.DTOs.Administrativos` de cada módulo, e a convenção é conferida na revisão. As respostas, que hoje trafegam como dicionário, viram itens que carregam natureza e classificação, porque o modificador não filtra entradas de dicionário. A defesa na serialização não alcança exportação nem *streaming*; esses caminhos passam pelo projetor.

### Lugar do mecanismo

- **`shared`:** o vocabulário de natureza e a conferência de unicidade; a classificação no modelo, a conferência do modelo e o teste do arquivo de referência, para todo `DbContext`; o contrato do item classificado (natureza, classificação, base legal); o núcleo do projetor (decide por par, omite, registra); a porta pela qual cada módulo responde qual é a sua permissão para cada par; a serialização defensiva.
- **Módulo:** o resolvedor dos próprios itens, a implementação da porta com o enum de permissões dele e a montagem do DTO. Um módulo novo escreve só esses dois.
- **Item lido de outro módulo por reader ([ADR-0056](0056-modulo-configuracao-e-read-side-via-reader.md)):** o reader entrega o item classificado, e o consumidor o projeta pela própria permissão. A base legal é a do uso pelo consumidor, registrada para a finalidade dele, e não a congelada na Seleção.

### Exportação e relatório

Passam pelo projetor, na aplicação. View de banco está descartada: o banco não decide permissão nem registra acesso, e o dado cifrado não se lê no banco. A "visão controlada" da emenda 1.3 da ADR-0081 é lida como esta projeção.

### Ponto de extensão: banca avaliadora

A banca não é desenhada aqui, mas a base não a bloqueia:

- o resource da banca é a avaliação da inscrição na etapa, com só os fatos e documentos que a etapa declara analisar; a seleção desses fatos e documentos vem do resource, e as permissões de classificação continuam por módulo;

*A Emenda 7 inclui a avaliação da convocação por banca na habilitação.*

- o escopo é a designação da banca (processo, fase, etapa e código da banca), fato da Seleção conferido a cada acesso por verificação de contexto declarada na permissão; revogar a designação corta o acesso na hora;
- a concessão de quem integra a banca é na unidade da fase ou da etapa da banca, conforme a [ADR-0159](0159-acao-interna-da-fase-decidida-na-unidade-responsavel-pela-fase.md), e a concessão de quem integra a banca da própria fase também é na unidade da fase;
- a decisão de acesso não considera escopo de negócio: a concessão diz o que a pessoa pode fazer, em que unidade e até quando, e o escopo de negócio entra pela verificação do módulo. Por isso a chamada e o processo deixam de ser escopo de concessão na decisão de acesso, em trabalho próprio: o escopo de negócio da concessão excepcional da [ADR-0084](0084-concessao-excepcional-e-atuacao-institucional-server-side.md) (processo, fase, banca) passa à designação, e a concessão excepcional fica com unidade e tipo de resource.

A designação de banca de fase ou de etapa referencia a identidade comum em `bancas`, conforme a [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md); a verificação da designação vigente continua necessária a cada acesso.

### Aprovação da proteção de dados como pré-condição

Todo tipo de documento e todo fato do catálogo, em qualquer classificação, passa pela aprovação do Representante do controlador na criação e quando muda a classificação, a hipótese legal ou a finalidade, inclusive o catálogo semeado. No fato de sistema, a classificação, a hipótese legal e a finalidade deixam de ser fixas na semente: a semente dá só o valor inicial, e a mudança passa pela tela e pela mesma aprovação; a definição que o código do sistema calcula ou lê continua travada. O Representante aprova, recomenda ajuste ou devolve o item ao administrador, sempre com justificativa no ato de devolução; o item fica na situação devolvida. O gestor de proteção de dados pode registrar manifestação técnica, sem decidir. O projetor respeita a classificação como está, então esse fluxo é o que impede, por exemplo, um laudo cadastrado como `Interno` por engano. Ele entra **no mesmo deploy** do projetor. As permissões sobre dado pessoal, identificador ou sensível seguem a dupla aprovação da ADR-0152.

*A Emenda 7 exige aprovação expressa para a consulta nominal por código.*

### Contrato

Sem produção nem integrador, as mudanças de contrato (respostas como itens tipados, identificador mascarado, itens omitidos, revelação por campo no lugar da revelação do CPF, `selecao:inscricoes:revelar-cpf` fora do catálogo, o `contaId` de quem abriu a retificação fora da resposta) entram na versão `v1` do contrato, sem incremento de versão, registradas no PR. A política de mudança incompatível do princípio 5 da [ADR-0022](0022-contrato-rest-canonico-umbrella.md) e da [ADR-0028](0028-versionamento-per-resource-content-negotiation.md) passa a valer com o primeiro integrador.

## Consequências

### Positivas

- Um fato novo no catálogo é protegido pela sua classificação, sem DTO nem código novo.
- Dado e arquivo de cada classe têm permissão própria, e a avaliação cega sai por construção.
- O acesso ao dado protegido é auditável por inscrição, inclusive na listagem.
- O núcleo serve aos próximos módulos, que escrevem só o resolvedor e a porta.

### Negativas

- Onze permissões de consulta na Seleção, e os perfis precisam combiná-las.
- A listagem grava um registro por inscrição exibida.
- O dado lido e decifrado continua na memória da aplicação; a garantia é só de saída.
- A classificação da coluna fica longe da classe; as conferências do modelo e do DTO cobrem a divergência.
- O projetor depende da #2162, da classificação no modelo e do fluxo de aprovação da proteção de dados.

### Neutras

- A cifra em repouso continua com a ADR-0121, e a forma das respostas da inscrição com a [ADR-0141](0141-respostas-da-inscricao-em-tabela.md).

## Confirmação

- Conferência na subida: unicidade do par (natureza, classificação) em cada módulo, em todas as classes.
- Conferência do modelo: toda coluna mapeada resolve classificação; teste do arquivo de referência do mapa coluna → classificação.
- Conferência do DTO: a propriedade lida direto não fica abaixo da fonte; o valor derivado vale pela classificação própria, com a transformação declarada.
- Teste do acesso ao resource: inscrição de outro processo, inexistente ou em rascunho responde 404; sem a permissão da rota a negativa é registrada sem o id do resource, com ela nada é registrado; na recusa, nada do conteúdo é carregado.
- Teste de exposição (BOPLA) do mecanismo: sem a permissão do par, o item não aparece; com ela, aparece.
- Teste da avaliação cega: com `dados-publicos` e sem `dados-pessoais` nem `dados-identificadores:consultar`, detalhe e listagem não trazem nome nem CPF mascarado, e o fato e o documento `Publico` aparecem.
- Teste da base legal: item `Sensivel` sem base legal congelada não sai.
- Teste do contrato: todo item traz `tipo` e `componente`; o identificador sai mascarado, e o cálculo do `podeRevelar` não grava registro.
- Teste dos nomes da emenda de 21/12/2026: nas três consultas, o nome cifrado é lido com a permissão no contexto do ato, e fica fora da resposta, sem ser decifrado, quando a pessoa não a tem, inclusive quando só pode revelar; a preferência pelo nome social vale; os números de documento seguem mascarados; o registro de acesso não se repete entre nome e CPF; e a entrega é recusada quando o registro falha. Nas duas listas, vale a classe mais alta entre os nomes e as versões do processo.
- Teste do registro: no detalhe, as decisões de todas as classes, inclusive a do dado `Identificador`, são pedidas e só a permitida é registrada; a revelação registra os dois resultados e o código do fato, e quem só pode revelar não revela; a listagem grava um registro por inscrição com a decisão mais alta exercida; a falha de gravação recusa a requisição.
- Teste da mensagem: a chave é a execução, os cabeçalhos têm os valores esperados e nenhum leva dado do ator, e o conjunto serializado valida contra o schema versionado, com o mesmo conjunto de propriedades.

## Prós e contras das opções

### A — Serialização como controle primário

- Bom, porque é um ponto só.
- Ruim, porque é contornada por exportação, *streaming* ou outra serialização, como a ADR-0081 já registrou.

### B — DTO por permissão

- Bom, porque o que não é projetado não vaza.
- Ruim, porque não alcança fatos cadastrados em tempo de execução e exige um DTO por combinação de permissões.

### C — Filtro por papel sobre entidade única

- Bom, porque há um só tipo de saída.
- Ruim, porque o papel não acompanha a granularidade da permissão e do contexto.

### D — Projeção por proteção

- Bom, porque decide item a item pela permissão, com a classificação que o próprio dado carrega, e serve a todo módulo.
- Ruim, porque exige classificar todo o modelo, mudar o contrato do registro e manter mais permissões.

Descartados também, dentro da opção escolhida: a permissão de acesso ao resource liberando a classe baixa (seria regra fixa fora do catálogo); permissão por resource (multiplica permissões sem caso real); view de banco para relatório (o banco não decide nem registra); um registro por página com a lista de inscrições (não responde quem viu uma inscrição e muda o contrato do registro); registrar a negativa do projetor marcada como sondagem (guarda o que ninguém consulta); classificação por marcador de inclusão no modelo (falha aberta).

## Mais informações

- **Emenda a [ADR-0081](0081-lgpd-by-design-dto-por-permissao.md):** o DTO por permissão é substituído pelo DTO único classificado, com o projetor como controle primário; a defesa secundária passa de mascarar a omitir; a "visão controlada" da emenda 1.3 é a projeção na aplicação.
- **Emenda a [ADR-0151](0151-catalogo-de-permissoes-em-codigo-por-modulo.md):** o `[Permissao]` declara a natureza, e a unicidade do par entra nas conferências da subida.
- **Responde à pendência da [ADR-0136](0136-catalogo-de-fatos-do-candidato-administravel.md)** ("Proteção dos valores"): o fato cadastrado em tempo de execução é projetado pela classificação e pela base legal congeladas no processo. O armazenamento e a cifra seguem a ADR-0141 e a ADR-0121.
- **Emenda à governança da [ADR-0136](0136-catalogo-de-fatos-do-candidato-administravel.md)**: a classificação do fato de sistema deixa de ser fixa na semente e passa à aprovação do Representante do controlador.
- [ADR-0152](0152-governanca-das-concessoes-de-acesso.md) não muda: a revelação a pedido segue a regra do CPF dela, agora para todo identificador.
- [ADR-0078](0078-modelo-de-autorizacao-pbac-abac.md): ponto de decisão único e verificações de contexto; a chamada, listada lá entre os escopos da concessão, sai da decisão de acesso pela banca acima.
- [ADR-0084](0084-concessao-excepcional-e-atuacao-institucional-server-side.md): a concessão excepcional deixa de ser escopada por processo, chamada ou banca; esse escopo passa à designação, e a concessão fica com unidade e tipo de resource.
- [ADR-0082](0082-nome-social-publico-nome-civil-pessoal.md): o nome social e o nome civil são `Pessoal` na consulta administrativa; o que a ADR-0082 chama de público é a forma de identificação nos pontos de publicação, que não passa pelo projetor.
- [ADR-0154](0154-classificacao-da-modalidade-e-dos-opt-ins.md): classificação da modalidade e congelamento da classificação do derivado.
- [ADR-0022](0022-contrato-rest-canonico-umbrella.md) e [ADR-0028](0028-versionamento-per-resource-content-negotiation.md): contrato sem incremento de versão enquanto não há integrador.
- Issues: #2162 (registro durável, decidir sem registrar a negativa, consulta de capacidade sem registro, registros em conjunto), #2151 (permissões dos arquivos `Publico`, `Interno` e `Identificador`), #2168 (detalhe da inscrição), #2169 (padronização do tipo de resource).
- UNI-REQ-0130, UNI-REQ-0183 e UNI-REQ-0184.
- Emendada pela [ADR-0162](0162-separacao-das-atribuicoes-de-governanca.md): a aprovação da proteção do catálogo é do Representante do controlador, com manifestação técnica não bloqueante do gestor de proteção de dados; a consulta dos registros de acesso pela proteção de dados é do gestor de proteção de dados e fica para incremento posterior.

## Emenda: manifestação técnica na proteção do catálogo de tipos de documento e de fatos do candidato (#2366)

A [ADR-0163](0163-manifestacao-tecnica-por-ciclo-na-protecao-do-catalogo.md) emenda a seção "Aprovação da proteção de dados como pré-condição". O circuito de aprovação de cada tipo de documento e de cada fato ganha o número do ciclo, que avança a cada reinício de item já solicitado, e o estado das manifestações técnicas do ciclo. O ato da aprovação passa a guardar a justificativa, que é obrigatória na aprovação e no ajuste diante de manifestação desfavorável vigente.

## Emenda: leitura das partes de um pedido de concessão registrada por titularidade (#2389)

A [ADR-0166](0166-registro-da-leitura-das-partes-do-pedido-por-titularidade.md) emenda a seção "Escopo". A leitura feita pelo solicitante ou pelo beneficiário de um pedido de concessão (a fila dos próprios pedidos, o detalhe, o histórico do pedido e o anexo) deixa de ficar fora do registro de acesso: cada item exibido gera um registro permitido com a fonte (`fonteGrant`) `titularidade` e a permissão `autorizacao:pedidos:ler-proprios`, código fixo fora do catálogo de permissões e não concedível, e a falha ao gravar responde 503 sem dado, como nas demais leituras registradas. A parte que tem `autorizacao:pedidos:consultar` continua registrada por essa permissão. As demais leituras do titular, como as próprias inscrições, continuam fora. O schema do tópico continua na `v1`.

## Emenda: valor do registro de acesso em Avro

O valor da mensagem do registro de acesso deixa de ser JSON com JSON Schema e passa a ser Avro, como os demais eventos do Kafka ([ADR-0051](0051-apicurio-schema-registry-avro-wolverine.md)). A decisão está no item "O valor é Avro" da seção do registro; o JSON Schema versionado em `contracts/kafka/registro-de-acesso` foi retirado, e o esquema Avro embutido é a fonte única do contrato.

## Emenda (2026-11-22) — projeto de testes

A classificação das colunas é conferida em `Unifesspa.UniPlus.Contratos.UnitTests`; a convenção de namespace dos DTOs é conferida na revisão.

## Emenda — aprovação das referências

Os testes comparam o resultado à referência aprovada e indicam o arquivo obtido quando há divergência. A aprovação e a cópia para o arquivo versionado são explícitas, conforme o [procedimento de referências](../../CONTRIBUTING.md#aprovação-de-referências-de-teste).

## Emenda (2026-11-24) — vocabulário da proteção do catálogo

Códigos: situação `DEVOLVIDA`; decisões e atos `APROVACAO`, `AJUSTE_RECOMENDADO` e `DEVOLUCAO`; pareceres `RECOMENDA_APROVACAO`, `RECOMENDA_AJUSTE` e `RECOMENDA_NAO_USO`; perfil `GESTOR_DE_PROTECAO_DE_DADOS`.

## Emenda 7 (2026-12-12) — Proteção dos registros da banca e validação pública da declaração

**Contexto.** O trabalho da banca reúne informações de naturezas diferentes. A fundamentação publicada atende à pessoa avaliada, o termo assinado pertence à designação e a validação da declaração atende a quem recebe o código de conferência.

**Decisão.** Na habilitação, o alvo do acesso da banca é a avaliação da convocação naquela banca, no contexto do processo, da fase e da etapa, quando houver. O Uni+ decide a permissão efetiva, a unidade, o alcance sobre o objeto e a designação vigente antes de carregar conteúdo protegido. A projeção administrativa decide separadamente por natureza e classificação e audita a leitura permitida. A autoria interna do parecer e os votos ficam sujeitos ao alcance e à proteção correspondentes. Avaliações, votos, marcações e aspectos sensíveis associados à pessoa avaliada recebem cifra individual conforme a ADR-0121. A descrição genérica de um critério declarado no edital é configuração. A aplicação do critério a uma pessoa recebe a proteção da avaliação.

A consulta da própria pessoa candidata confere titularidade e publicação antes de ler a fundamentação entregue. Sua resposta inclui os campos previstos na ADR-0150 e omite autoria, votos e identificadores que permitam atribuí-los a alguém. A consulta administrativa autorizada e a resposta individual usam projeções próprias. A lista pública de resultados segue sua finalidade e seu contrato.

O modelo em branco do termo é material de cadastro de acesso autorizado. O PDF preenchido e assinado é um arquivo da designação, por integrante, tratado como sensível, cifrado individualmente no armazenamento privado e associado à sua referência de integridade. Nome, e-mail institucional e vínculo de designação são dados pessoais. A leitura do arquivo exige, além do alcance sobre a designação, permissão correspondente à natureza e à classificação do arquivo. O acesso ao modelo e ao PDF fica fora do acervo público. O aceite de acesso da ADR-0183 é uma obrigação própria.

A validação pública da declaração é uma projeção específica, com a finalidade de comprovar a participação. O código válido permite devolver **somente nome do integrante, banca, processo seletivo e data da emissão**. CPF, inclusive mascarado, fica fora da resposta. A autorização pública se limita a essa consulta por código e depende de aprovação expressa da finalidade, da base legal e dos quatro campos pelo Representante do controlador, com manifestação técnica da proteção de dados conforme a governança vigente. A decisão do líder técnico sobre o conteúdo da página precede essa aprovação e tem alcance de produto.

O PDF assinado é ligado à pessoa na portaria, conforme a Emenda 2 da ADR-0188. A proteção e a leitura não mudam.

**Consequências.** O termo assinado, o parecer interno e a declaração completa não ficam disponíveis pela consulta pública. A validação usa resposta própria, sem pesquisa nominal, sem cache público e sem incorporar dados de outras consultas. Os testes cobrem a recusa antes da leitura protegida, a omissão por campo, a ausência de autoria no texto e nos metadados da fundamentação e a resposta pública restrita aos quatro campos.

**Referências e alcance.** Rege proteção nas issues [#3710](https://github.com/unifesspa-edu-br/uniplus-api/issues/3710), [#3698](https://github.com/unifesspa-edu-br/uniplus-api/issues/3698), [#3715](https://github.com/unifesspa-edu-br/uniplus-api/issues/3715), [#3716](https://github.com/unifesspa-edu-br/uniplus-api/issues/3716) e [#3717](https://github.com/unifesspa-edu-br/uniplus-api/issues/3717). UNI-REQ-0650, 0652, 0653, 0657 e 0664. ADRs-0078, 0081, 0121, 0146, 0159, 0162, 0183 e 0188. [Atribuições da governança](0162-separacao-das-atribuicoes-de-governanca.md#L45)

## Emenda (2026-12-15) — projeção administrativa do cadastro de assinantes

**Contexto.** O cadastro de assinantes de Configuração (ADR-0193) guarda CPF e contatos cifrados.

**Decisão.** A gestão do cadastro recebe nome, unidade, situação, estado do aceite, **CPF mascarado** (`***.999.999-**`, UNI-REQ-0576) e contatos pela projeção administrativa, depois da decisão de acesso e da permissão `configuracao:assinantes:manter` na unidade. A mesma permissão cobre as classes de contato e de CPF mascarado; o CPF completo não sai nessa projeção. A leitura dos contatos e do CPF mascarado fica registrada no registro de acesso, com a identidade de quem leu, antes de a resposta ser liberada. O leitor entre módulos e a consulta de oferta da Seleção não devolvem CPF nem contato.

**Consequências.** Teste negativo de exposição para a gestão sem permissão, para a unidade errada e para o leitor entre módulos.

## Emenda (2026-12-17) — consulta da conta pelo CPF completo para designar na banca

**Contexto.** A regra da máscara impediria quem designa integrante de banca de consultar a conta pelo CPF completo. Decisão do líder técnico de 17/12/2026; UNI-REQ-0576, UNI-REQ-0650 e UNI-REQ-0676 ([api#3867](https://github.com/unifesspa-edu-br/uniplus-api/issues/3867)).

**Decisão.** Na consulta de conta para designação (ADR-0194), `selecao:bancas:designar`, na unidade responsável pela fase (ADR-0159), vale para qualquer banca dessa unidade, sem atribuição à banca, e autoriza exclusivamente a projeção do identificador da conta, do nome para exibição e do CPF completo **informado no pedido**, nunca lido de cadastro. A exceção à máscara vale só para essa operação; `selecao:dados-identificadores:revelar` não é exigida nem substituída, e nenhuma outra tela ou lista passa a mostrar o CPF completo por causa dela. A decisão de acesso vem antes de qualquer leitura de conta. O DTO da resposta fica fora de `*.DTOs.Administrativos`, porque a permissão é a da operação.

O registro restrito de acesso guarda também o desfecho da consulta (conta encontrada, nenhuma conta disponível ou busca não executada), inclusive nas recusas anteriores à busca, e a banca solicitada quando o contexto não se resolve. Para busca que chega ao Keycloak, o início é registrado antes da leitura e o resultado antes da resposta; se o registro falhar, a resposta é 503 sem dado da conta. O CPF, o índice do CPF, o nome e o identificador da conta procurada ficam fora do registro. O contrato Avro v1 ganha um campo opcional, com valor padrão nulo, para esses dados; `resultado` continua sendo a decisão de acesso.

**Consequências.** Teste negativo de exposição: sem permissão, com permissão só em outra unidade e com CPF sem conta (e a contraprova: permissão na unidade alcança outra banca da mesma unidade), nenhum CPF em log, métrica, rastreamento, mensagem de erro, URL, cache de idempotência nem registro de acesso. A resposta tem `Cache-Control: no-store` e o CPF viaja só no corpo de um POST.

## Emenda (2026-12-18) — número da inscrição na apuração da homologação das inscrições

**Contexto.** A pessoa titular da banca de homologação das inscrições decide cada inscrição a partir da apuração e precisa localizar a inscrição na tela. O número da inscrição é dado `Interno`, e o perfil da banca não tem `selecao:dados-internos:consultar`; conceder essa permissão abriria todo dado `Interno` em todas as consultas que ela alcança. O número continua sendo dado pessoal para a LGPD, pois pode ser cruzado com uma lista nominal. Os UNI-REQ-0287, UNI-REQ-0338 e UNI-REQ-0339 e a ADR-0158 autorizam a banca a decidir as inscrições da sua competência com base na apuração ([api#2327](https://github.com/unifesspa-edu-br/uniplus-api/issues/2327)).

**Decisão.** Na consulta da apuração da homologação das inscrições, o par (dado, `Interno`) é decidido por `selecao:inscricoes:emitir-parecer-de-homologacao-inscricao`, na unidade responsável pela fase (ADR-0159), com a designação vigente na banca (ADR-0078). É a exceção por consulta prevista em «Por módulo, não por resource». O catálogo, a porta de permissões do módulo e os perfis não mudam, e nenhuma outra consulta passa a mostrar o número por causa dessa permissão. A consulta devolve só o número, sem nome, CPF ou nota, e só das inscrições da competência da banca: o recorte vale antes de apurar, buscar por número, contar e paginar, de modo que buscar o número de outra banca dá o mesmo resultado vazio de buscar um número que não existe. A resposta leva `Cache-Control: no-store`, e o filtro por número fica fora de log e de telemetria. O registro de acesso guarda a permissão do parecer, o tipo e o identificador da inscrição, nunca o valor do campo.

**Consequências.** A finalidade e a base legal dessa projeção passam pela aprovação do Representante do controlador, conforme a governança vigente (ADR-0162). Os testes cobrem: quem tem só `selecao:dados-internos:consultar` não vê o número nessa consulta; quem tem só a permissão do parecer não vê o número em nenhuma outra consulta; a inscrição fora da competência da banca não aparece nem na busca nem na contagem; a revogação vale na requisição seguinte; e o registro de acesso não contém o número.

## Emenda (2026-12-20) — justificativa da escolha da linha do retorno do INEP

**Contexto.** A [ADR-0149, Emenda 7](0149-nota-da-etapa-por-inscricao.md#emenda-7-2026-12-19--escolha-da-linha-do-retorno-do-inep-por-curso) determina que a justificativa seja guardada cifrada, sem declarar sua classe. Por precedente, ela foi declarada `Sensivel`. A banca de importação do ENEM com o perfil Intercâmbio de dados com o INEP, sem `selecao:dados-sensiveis:consultar`, não conseguia reler o que havia escrito. A justificativa é um texto livre escrito pela banca para explicar a escolha da linha do retorno do INEP. Ela não pede nem deve conter dado pessoal sensível. Por isso, o líder técnico a reclassificou.

**Decisão.** O líder técnico decidiu em 20/12 mudar a classificação para `Identificador`. Na lista e na consulta de um conflito, o texto decifrado é lido no mesmo acesso e registro por inscrição que o nome e o CPF mascarado, somente com `selecao:dados-identificadores:consultar`. Sem essa permissão, o campo é omitido sem indicador. A cifra e a chave não mudam. O POST não devolve o texto, pois sua resposta vai ao cache de idempotência sem conferência da permissão de identificador.

**Consequências.** A mudança rebaixa a classe de uma coluna fixa. A aprovação do arquivo de referência exigido pelo teste desta ADR depende do Representante do controlador no PR e estava pendente na data da decisão. Os testes devem verificar que o cifrador não é chamado sem permissão, que o texto aparece apenas com permissão, que há um registro por inscrição e que o texto não aparece em registro técnico nem em `ToString` da resposta.

## Emenda (2026-12-21) — nome completo nas consultas administrativas da inscrição

**Contexto.** O nome civil (`NOME`) e o nome social (`NOME_SOCIAL`) do candidato podem estar classificados como `Identificador` na versão publicada do processo. Quem opera a consulta precisa identificar a pessoa pelo nome completo. Decisão do líder técnico de 21/12/2026, registrada na [api#4034](https://github.com/unifesspa-edu-br/uniplus-api/issues/4034).

**Decisão.** O nome civil e o nome social do candidato, quando classificados como `Identificador`, podem sair completos em três consultas: a lista de inscrições do processo, a lista de inscritos ainda sem linha no retorno do INEP e o detalhe administrativo da inscrição. A pessoa precisa ter acesso à consulta e a permissão efetiva `selecao:dados-identificadores:consultar` no contexto do ato. Na lista do processo e no detalhe, vale a unidade responsável pelo processo. Na consulta do INEP, vale a unidade responsável pela fase e a designação vigente na banca que opera o ato. Sem a permissão, o nome fica fora da leitura e da resposta, sem indicar se há valor gravado. A permissão `selecao:dados-identificadores:revelar`, sozinha, é insuficiente.

Nas duas listas, o nome de exibição segue a escolha registrada na inscrição, conforme a ADR-0082: usa-se o nome social quando `DESEJA_NOME_SOCIAL` é sim e existe nome social preenchido; nos demais casos, usa-se o nome civil, se preenchido. O detalhe apresenta as respostas em seus próprios campos, com o nome social apenas quando escolhido. O nome completo recebido no detalhe tem `podeRevelar` igual a `false`. A exceção vale para os dois nomes do candidato fora de grupos repetíveis. Números de documento continuam mascarados nas consultas e saem completos somente no pedido de revelação, com as permissões já exigidas.

**Consequências.** O registro de acesso ao nome usa a inscrição e a decisão de acesso, sem guardar o valor pessoal e sem duplicar o registro do CPF da mesma consulta. Nas listas, há uma entrada por inscrição exibida. No detalhe, a entrada do par dado identificador é compartilhada pelo nome e pelo CPF da mesma classe. As decisões sobre o acesso à inscrição e os demais pares mantêm seus registros próprios. A entrega depende da confirmação do registro. Nome civil e nome social ficam fora de logs, telemetria, mensagens de erro e mensagens de auditoria. A proteção em repouso, as regras de divulgação pública e os contratos publicados continuam regidos pelas decisões vigentes.

## Emenda (2026-12-24) — lista dos convocados da proposta de chamada

**Contexto.** A unidade responsável pela fase precisa conferir quem será convocado antes de publicar a chamada. A consulta da proposta só traz totais, e a emenda de 2026-12-21 limita o nome completo a três consultas administrativas da inscrição ([api#2249](https://github.com/unifesspa-edu-br/uniplus-api/issues/2249)).

**Decisão.** A lista dos convocados da proposta de chamada passa a ser a quarta consulta em que o nome da pessoa candidata sai completo, mesmo classificado como `Identificador`. Ela traz um curso por vez e só as pessoas que a chamada vai convocar. A permissão vale na unidade responsável pela fase (ADR-0159):

| Dado | Classe | Permissão |
|---|---|---|
| Número da inscrição, modalidades em que concorreu, modalidade da convocação e modalidade da vaga | `Interno` | `ingresso:convocacoes:consultar` |
| Nota final, ordem de classificação, ordem de preenchimento da vaga e tipo da convocação | `Pessoal` | `ingresso:convocacoes:consultar` |
| Se a pessoa tem vínculo ativo com a universidade | `Pessoal` | `ingresso:convocacoes:consultar` |
| Nome e CPF mascarado | `Identificador` | `ingresso:dados-identificadores:consultar` |
| Se pediu o FADA | `Sensivel` | `ingresso:dados-sensiveis:consultar` |
| Se a convocação está sem banca que a avalie, sem dizer a banca, a etapa nem a causa | `Sensivel` | `ingresso:dados-sensiveis:consultar` |

O pedido do FADA é a resposta da pessoa ao dado que a versão vigente do edital cita para decidir quem recebe o acréscimo, pelo que ela havia enviado até o cálculo do resultado; sem esse dado na versão, o campo não vem. Ele é `Sensivel` porque o edital pode citar qualquer resposta de sim ou não, inclusive uma sensível. A lista mostrará o vínculo ativo quando o sistema tiver de onde lê-lo. Os dois ficam fora do resumo da proposta e não mudam a publicação. A marca de convocação sem banca também fica fora do resumo e não muda a publicação. Ela é `Sensivel` porque o destino depende também da condição da etapa (ADR-0172), que pode usar respostas da inscrição; sem a permissão, as bancas não são consultadas e o campo não vem.

A classe de cada item é a do dado que a resposta mostra, e não a da coluna de onde ele é lido. A modalidade em que a pessoa concorre é `Interno` (ADR-0154): diz em que reserva ela concorre, não qual é a condição dela, e é publicada nas listas de resultado. As colunas do comprovante e do cálculo que guardam a modalidade continuam classificadas como `Sensivel`, e por isso o campo das modalidades concorridas não declara coluna de origem.

Sem a permissão da classe, o dado é omitido, sem indicação, e não é lido nem decifrado. O nome segue a ADR-0082: sai o nome social quando a pessoa o prefere, sem indicar a preferência e sem trazer o nome civil. O campo do nome não declara a coluna de origem: `valor_cifrado` é `Sensivel` porque guarda qualquer resposta, a classe do nome é a do próprio dado, e ele sai completo, sem transformação que autorize declarar classe abaixo da coluna. O CPF sai da API já mascarado, e o completo não sai nem se revela nesta consulta. Há um registro de acesso por inscrição, com a classe mais alta que a linha mostra, gravado antes da decifragem; sem o registro, nada é entregue. A resposta leva `Cache-Control: no-store`.

Publicar a chamada passa a exigir também as três permissões da tabela, porque quem publica precisa poder ver os dados de quem convoca. A publicação não entrega esses dados: das três, só a recusa fica no registro de acessos.

**Consequências.** As duas permissões novas (dado identificador e dado sensível) ficam no perfil «Conferência da lista de convocados», separado do de publicação, e a concessão passa pelo Representante do controlador (ADRs 0152 e 0162). O servidor garante que quem publica pode ver a lista, não que a abriu. Os testes cobrem a omissão e a ausência de leitura por classe, o registro único por inscrição, a falha do registro e o nome social sem indicação do nome civil.

## Emenda (2026-12-24) — dados das pessoas na consulta da classificação e nos arquivos do resultado

**Contexto.** A unidade responsável pela fase confere o cálculo da classificação, resolve as pendências que o impedem e confere os arquivos do resultado antes de publicá-los. Para isso, precisa localizar cada inscrição e identificar a pessoa. O número da inscrição é dado `Interno`. O nome pode estar classificado como `Identificador` na versão publicada. As modalidades, ao lado da pessoa, revelam a cota e são tratadas como dado `Sensivel`. Outros dados revelam o mesmo de forma indireta. Exemplo: num curso com 20 vagas de ampla concorrência, quem está na 35ª posição e aparece como «classificada» provavelmente entrou por cota. O critério que desempatou duas pessoas também pode revelar a renda. A emenda de 2026-12-21 permite o nome completo em três consultas, e nenhuma delas é a da classificação ([api#3930](https://github.com/unifesspa-edu-br/uniplus-api/issues/3930), [api#3932](https://github.com/unifesspa-edu-br/uniplus-api/issues/3932)).

**Decisão.** As regras das partes 1 e 2 valem na unidade responsável pela fase do item. Quem está inscrito no processo é recusado. O nome segue a ADR-0082: sai o nome social quando a pessoa o preferiu. O CPF não sai em nenhum caso.

### 1. Consulta do cálculo e consulta das pendências

- **Número da inscrição.** O par (dado, `Interno`) é decidido por `selecao:classificacao:consultar`. É a exceção por consulta prevista em «Por módulo, não por resource». Nenhuma outra consulta passa a mostrar o número por causa dessa permissão.
- **Dados pessoais do resultado.** Pela mesma exceção, `selecao:classificacao:consultar` mostra a opção de curso, a posição, as notas, o acréscimo, as edições do ENEM comparadas, o empate que nenhum critério resolve, se a pessoa foi eliminada e as causas da eliminação. As regras de eliminação do cálculo tratam só de nota e de falta, e por isso não revelam a cota.
- **Nome.** O nome civil e o nome social classificados como `Identificador` podem sair completos na consulta do cálculo, com `selecao:dados-identificadores:consultar`. A consulta das pendências continua sem nome.
- **Dados que revelam cota ou renda.** Saem só com `selecao:dados-sensiveis:consultar`: as modalidades, a situação da pessoa no curso, a vaga ocupada, a disputa pela última vaga, a colocação na lista de espera e o critério do desempate. O critério exige a permissão sempre, mesmo quando é uma nota, para que a falta do campo não indique que ele trata de renda.
- **Filtro.** Filtrar por um desses dados exige a mesma permissão. Sem ela, o pedido é recusado com 403. O filtro das pessoas eliminadas continua permitido.
- **Campo omitido.** O detalhe do cálculo informa, uma vez para a consulta inteira, se quem consulta pode ver o nome e se pode ver os dados que revelam cota ou renda. A informação vem da permissão de quem consulta, e nunca de existir ou não o dado de uma pessoa. O item omitido continua saindo sem indicador próprio.
- As respostas levam `Cache-Control: no-store`.

### 2. Arquivo do resultado ainda não publicado

- **O que é.** O arquivo é gerado pelo sistema e reúne dados do cálculo. Não é documento enviado pelo candidato. Por isso, valem as permissões de dado, e não as de documento.
- **Quem abre.** Exige, em conjunto, `selecao:documentos-da-fase:publicar`, `selecao:dados-identificadores:consultar` e `selecao:dados-sensiveis:consultar`. Faltando uma, a resposta é 404. Não há versão parcial do arquivo.
- **O que as três permissões cobrem.** Nesses arquivos, e só neles, cobrem também o número da inscrição, a nota, a situação e o motivo.
- **Registro.** O acesso é registrado para cada inscrição do arquivo antes da entrega do endereço, que é temporário. Se o registro falhar, a resposta é 503, sem endereço.
- **Guarda.** O arquivo fica em armazenamento privado. A lista comum de documentos a publicar não o mostra, não o abre e não o remove. O arquivo não aproveitado é apagado.

### 3. Arquivo do resultado já publicado

- **Quem lê.** Qualquer pessoa, sem conta, sem permissão e sem registro de acesso. A projeção desta ADR não se aplica: valem a forma do nome declarada na divulgação publicada do processo (ADR-0082) e as regras do acervo público (ADR-0132).
- **Forma do nome.** O nome completo só sai quando a divulgação publicada o declara, com justificativa.
- **Quando se torna público.** Somente depois que a publicação é efetivada. O arquivo publicado é o mesmo que foi conferido.
- **Depois de publicado.** A correção do ato não apaga o arquivo antigo, que continua público com o aviso de correção (UNI-REQ-0635). Retirá-lo exige ato deliberado, nos termos da ADR-0132.

**Consequências.** Quem só consulta a classificação vê a posição e a nota, mas não sabe quem foi classificado: para isso, precisa da permissão de dados sensíveis. Quem publica documentos da fase não passa a ver dados pessoais só por isso: precisa receber também as duas permissões de dados. Essas permissões valem para os demais dados da mesma classe nas outras consultas que a pessoa já alcança na unidade, e por isso devem ser concedidas a poucas pessoas. O registro de acesso guarda uma entrada por inscrição, sem o valor do campo. A finalidade e a base legal passam pela aprovação do Representante do controlador (ADR-0162).

Os testes cobrem:

- quem só consulta a classificação vê o número, a posição, a nota e se a pessoa foi eliminada;
- a mesma pessoa não vê nome, modalidade, situação, vaga, disputa, colocação na lista de espera nem critério do desempate;
- sem a permissão de dados sensíveis, o filtro por situação ou modalidade é recusado, e o das pessoas eliminadas funciona;
- o critério do desempate é omitido também quando é uma nota;
- `selecao:classificacao:consultar` não mostra o número em outra consulta;
- a falta de cada uma das três permissões impede abrir o arquivo;
- a permissão em outra unidade não vale;
- quem está inscrito no processo é recusado;
- a falha do registro impede a entrega do endereço;
- o arquivo não pode ser lido sem conta antes da publicação efetivada;
- nenhum arquivo contém CPF, nem o nome civil de quem preferiu o nome social.

## Emenda (2026-12-24) — o que as bancas da habilitação veem

**Contexto.** Regras anteriores desta ADR impediam a banca de ver dados e documentos de que precisa. Para as bancas da habilitação, elas deixam de valer.

**Decisão.**

1. A banca vê todos os dados e documentos de que precisa para a análise dela, das pessoas encaminhadas a ela, enquanto durar a designação.
2. Todo integrante vê a lista completa da banca: número da inscrição, nome, modalidade, chamada, situação e com quem está cada pessoa. A lista tem busca por nome ou número.
3. Na análise documental, o avaliador abre o cadastro que está com ele; a presidência e a vice abrem todos. Na banca com votação, todos os integrantes abrem.
4. O cadastro mostra o nome civil e o social. Na análise documental e na pré-análise documental, mostra também o CPF completo da pessoa candidata e, quando se pede documento da família, o nome e o CPF completo dos familiares, porque a banca confere cada dado com o documento enviado. As demais bancas não recebem CPF nem dado da família no cadastro; quem tem a permissão de revelar pode ver o CPF completo da pessoa candidata, um por vez. Todo acesso é registrado.
5. O documento que não abre aparece com aviso. O parecer é recusado se esse documento precisa ser julgado.
6. Quem se declara impedido não abre o cadastro, não precisa explicar o motivo e continua vendo o nome na lista.
7. Até o encerramento, cada um vê só o próprio voto, inclusive a presidência.
8. Quem indica a banca vê, pelo número da inscrição, as pessoas que esperam a indicação. Na avaliação biopsicossocial, vê também o tipo de deficiência, o CID, o laudo médico e o laudo psicológico, e nenhum outro dado.

Nas ações sobre as bancas de uma etapa, a unidade é a definida na [ADR-0159](0159-acao-interna-da-fase-decidida-na-unidade-responsavel-pela-fase.md), Emenda 3.

## Emenda (2026-12-24) — relação das pessoas de cada análise para quem indica a banca

**Decisão.** O item 8 da emenda de 24/12/2026 sobre o que as bancas da habilitação veem passa a ser: «Quem tem a permissão de indicar a banca, na unidade que cuida dela, vê a relação das pessoas de cada análise, inclusive de quem ainda não concluiu o envio: número da inscrição, nome, modalidade, curso, cidade do local de oferta, chamada, situação e a banca de cada uma. Para quem não pode ser encaminhado por faltar um dado na inscrição, vê esse motivo, sem o dado que falta. A relação tem busca por nome ou número. Na avaliação biopsicossocial, a relação mostra também as deficiências informadas na inscrição, de todas as pessoas dela, com filtro por deficiência. O CID e os laudos não abrem para quem só indica a banca. Não vê outro dado.»

**Referências.** [api#4271](https://github.com/unifesspa-edu-br/uniplus-api/issues/4271).

## Emenda (2026-12-24) — voto sigiloso na heteroidentificação, na avaliação biopsicossocial e no julgamento do recurso

**Contexto.** A Emenda 7 protege os votos, mas não diz o que os integrantes da banca veem uns dos outros depois da votação.

**Decisão.**

1. O voto é sigiloso também depois do encerramento. Cada integrante, inclusive a presidência, vê só o próprio voto, com a lista de conferência e a observação que preencheu.
2. Durante a votação, a banca vê quantos votos foram dados, sem saber de quem. Encerrada a votação que decide, vê o resultado e o placar.
3. Encerrada a votação que decide, a presidência e o vice leem as observações, separadas por voto favorável e desfavorável, sem nome, lugar na banca, horário ou ordem que identifique quem escreveu.
4. Nenhuma consulta mostra quem deu cada voto a quem integra a banca ou julga o recurso, mesmo que a pessoa tenha outra permissão no sistema.
5. No julgamento do recurso, cada integrante também vê só o próprio voto, antes e depois do encerramento. A banca vê quantos votos foram dados, sem nome nem função, e, encerrada a votação, o resultado e o placar.

O sistema continua a guardar quem deu cada voto, com a proteção da Emenda 7.

**Consequências.** As consultas de resultado, as da auditoria e as do recurso deixam de mostrar a autoria do voto a quem integra a banca. A banca que julga o recurso abre a gravação da discussão, em que se ouve a opinião de cada integrante; isso não muda o que as consultas mostram.

## Emenda (2026-12-24) — pessoas convocadas para a avaliação biopsicossocial

**Contexto.** A composição dessa banca depende da deficiência de quem será avaliado, e as equipes precisam saber disso antes do encaminhamento.

**Decisão.** Desde a publicação da chamada, quem tem designação vigente em banca de avaliação biopsicossocial do processo e a permissão correspondente vê as pessoas convocadas que passam por essa avaliação: nome, número da inscrição, modalidade da convocação e deficiência informada na inscrição. O laudo, o CID e os demais dados só abrem na banca à qual a pessoa foi encaminhada. Cada consulta registra quem acessou e de quem são os dados.

**Consequências.** Esta consulta é exceção à regra de que a banca só vê as pessoas encaminhadas a ela. Encerrada a designação, o acesso termina.

## Emenda (2026-12-26) — relação dos recursos para quem indica a banca

**Contexto.** Quem indica a banca precisa saber que recursos esperam a indicação e quais modalidades a banca atende.

**Decisão.** Quem tem a permissão de indicar a banca, na unidade que cuida dela, vê a relação dos recursos que aguardam banca: número da inscrição, nome, modalidade, chamada, data do recurso e análise contestada. Na análise sem banca dedicada, vê também qual banca deu o parecer. Não vê o texto, as respostas, os documentos nem o motivo do recurso, a deficiência, os laudos, nem quem avaliou a pessoa. Cada consulta fica registrada, como a da relação das pessoas de cada análise.

**Consequências.** Não há permissão nova. A descrição de `selecao:bancas:indicar` passa a citar os recursos.

**Referências.** UNI-REQ-0474 e 0477. [api#4307](https://github.com/unifesspa-edu-br/uniplus-api/issues/4307).

## Emenda (2026-12-26) — quem deu o parecer, para quem atribui o recurso

**Contexto.** O edital diz se o recurso é de quem avaliou ou só de outra pessoa, e a presidência pode designá-lo ou redesigná-lo. Para isso, precisa saber quem avaliou.

**Decisão.** Na banca em que uma só pessoa decide o recurso, quem conduz a banca (presidência, vice ou quem os substitui) vê, em cada recurso dela, o nome de quem deu o último parecer e o de quem o substitui em exercício. Exige a permissão de conduzir o julgamento, na unidade e na banca, e designação em exercício, conferidas antes da leitura. O nome recebe a proteção e a cifra aplicáveis à avaliação, e cada consulta fica registrada. Ele não vai à pessoa candidata, à unidade que indica a banca, a mensagem de erro nem a registro técnico. Nada muda para os demais integrantes, que continuam vendo com quem está cada pessoa, nem no sigilo dos votos.

**Consequências.** Na banca que declara o impedimento de quem avaliou, nada muda: a recusa continua sem dizer quem avaliou.

## Emenda (2026-12-26) — dados das pessoas na agenda das bancas

**Contexto.** A agenda reúne as sessões de cada banca e as pessoas convocadas que ainda não têm sessão. Quem marca e quem conduz as sessões precisa reconhecer cada pessoa. Quem marca precisa também saber o curso, o local, a modalidade e a deficiência (decisão do líder técnico de 26/12/2026).

**Decisão.**

1. A agenda mostra, de cada pessoa encaminhada à banca, o número da inscrição e o nome. Quando a pessoa preferiu o nome social, é ele que aparece.
2. Quem marca as sessões vê também o Gmail que recebe o convite, o curso, o local de oferta, a modalidade e o tipo de deficiência declarado pela pessoa, sem laudo nem documento. Esses dados servem para escolher data, lugar e o apoio de que a pessoa precisa. O tipo de deficiência é dado pessoal sensível, e a permissão de dado sensível é conferida antes de lê-lo. A modalidade é dado interno ([ADR-0154](0154-classificacao-da-modalidade-e-dos-opt-ins.md)): diz em que reserva a pessoa concorre, e não qual é a deficiência dela. Para vê-la, basta a permissão de agendar. A quem integra a banca, em qualquer função, basta a designação em exercício para ver também o tipo de deficiência, só na agenda dela. Cada consulta fica registrada.
3. Na unidade que cuida das bancas, quem tem a permissão de agendar vê a agenda de todas as bancas dela e as pessoas que ainda não têm sessão.
4. A presidência e a vice, ou quem as substitui, veem o mesmo, só da própria banca. Os demais integrantes, que avaliam as pessoas, veem as sessões da própria banca com os mesmos dados de cada participante, menos o Gmail.

**Consequências.** A permissão de agendar, sozinha, não mostra esses dados em outra consulta. A permissão de dado sensível continua a valer, como já dispõe esta ADR, em toda consulta que a pessoa alcança por outras permissões.

## Emenda (2027-01-01) — arquivo do resultado da habilitação ainda não publicado

**Contexto.** O resultado da habilitação de uma chamada também é publicado como arquivo gerado pelo sistema, conferido e assinado antes da publicação.

**Decisão.** A regra do arquivo do resultado ainda não publicado (§ 2 da emenda de 24/12/2026 sobre a classificação) vale também para o arquivo do resultado da habilitação, preliminar e definitivo: as mesmas três permissões, na unidade responsável pela fase, a recusa de quem está inscrito no processo, a resposta 404 para quem não as tem, o registro do acesso por inscrição antes da entrega do endereço e a guarda em armazenamento privado. Nesse arquivo, e só nele, as três permissões cobrem o número da inscrição, o nome, o curso da convocação, a situação de cada análise, o motivo do indeferimento e os itens do edital descumpridos.
