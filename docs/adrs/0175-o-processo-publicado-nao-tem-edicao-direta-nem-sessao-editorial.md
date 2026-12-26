---
status: "accepted"
date: "2026-11-19"
decision-makers:
  - "Tech Lead"
consulted: []
informed:
  - "Equipe Seleção"
  - "Equipe Configuração"
---

# ADR-0175: O processo publicado não tem edição direta nem sessão editorial; a retificação entra por um envio único

## Contexto e enunciado do problema

A [ADR-0110](0110-retificacao-como-sessao-editorial.md) fez da retificação uma sessão editorial: um rascunho persistido ao lado do processo publicado, editado por rotas de gravação por dimensão com `If-Match`, descartado por uma reposição verificada ou fechado por uma conferência própria. Essa sessão exigiu uma estrutura paralela de estado (o rascunho, a revisão, o `ETag`, a base da retificação), uma segunda via de reidratação da configuração (a reposição, com sombra de verificação) e regras de gravação que só valiam sob a sessão.

A conferência única da configuração ([ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md)) e o documento de configuração versionado ([ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md)) tornam a sessão desnecessária: a retificação passa a ser uma declaração completa da configuração, conferida por inteiro contra a versão vigente e congelada numa versão nova. Manter a sessão deixaria duas formas de retificar e duas formas de conferir a mesma configuração.

## Drivers da decisão

- Uma única forma de retificar, com uma única conferência, a do congelamento.
- O processo publicado é imutável até a versão seguinte: nenhum estado editável paralelo ao congelado.
- A concorrência é decidida pelo bloqueio da linha do processo e pela chave de idempotência, e não por uma revisão que só existia por causa da sessão.
- Sem estrutura, rota ou código de erro sem emissor.

## Opções consideradas

- Manter a sessão editorial e a reposição ao lado do envio único.
- Retirar a sessão e a reposição, e retificar só pelo envio único do documento de configuração.

## Resultado da decisão

**Escolhida:** "Retirar a sessão e a reposição, e retificar só pelo envio único do documento de configuração", porque a conferência do congelamento já cobre tudo o que a sessão conferia, e a sessão só acrescentava estado e vias paralelas.

1. O processo só aceita gravação da configuração em rascunho. Publicado, a gravação é recusada com `mutacao_pos_publicacao_bloqueada`; em qualquer outro estado que não seja rascunho, com `mutacao_fora_de_estado_editavel`. A recusa precede a leitura de cadastros.
2. Não existem abrir, alterar, descartar nem fechar retificação. O processo publicado muda por uma versão nova, congelada pela retificação a partir do documento de configuração enviado de uma vez. O processo não guarda rascunho de retificação, nem revisão, nem `ETag` da configuração.
3. A leitura do envelope publicado permanece: o codec único ([ADR-0110](0110-retificacao-como-sessao-editorial.md), Emenda 2, e a emenda da [ADR-0137](0137-formularios-por-finalidade-e-modelos-por-tipo-de-processo.md)) lê e reidrata a versão corrente, conferindo a evidência congelada. A reposição da configuração congelada no processo vivo, com sombra de verificação, deixa de existir.
4. As gravações por dimensão perdem o `If-Match`: só atingem rascunho, e o controle que vale é o bloqueio da linha do processo, a chave de idempotência e a espera esgotada pelo bloqueio. O `If-Match` e o `ETag` ficam na inscrição e nas leituras do certame. *Ampliado pela Emenda 3.*
5. Três regras que a sessão aplicava na gravação passam a ser conferidas no congelamento da retificação, contra as versões publicadas: o fato que o formulário usa de outra finalidade tem de ter sido coletado em todas as versões publicadas; o fato já coletado não é retirado; o identificador legível já publicado não muda. A inclusão de motivo depois da publicação, com justificativa, e a sua retirada passam a ser conferidas pelo documento da retificação, e não por rotas de gravação.

## Consequências

### Positivas

- Uma só via de retificação e uma só conferência da configuração.
- Saem do modelo a tabela do rascunho de retificação, a revisão e o `ETag` da sessão, e com eles as rotas, os comandos e os códigos de erro da sessão.
- As rotas de gravação por dimensão ficam sem cabeçalho condicional, com um contrato mais simples.

### Negativas

- Além da inclusão e retirada de exigências de documento, a retificação pelo documento aceita apenas mudanças nos prazos de fases e etapas. *Superado pela Emenda 3.*
- O cliente que usava a sessão editorial deixa de ter rascunho de retificação persistido.

### Neutras

- A migration inicial do módulo é regerada sem a tabela do rascunho de retificação. *Superado pela ADR-0170, Emendas 2 e 3; veja a Emenda 3 desta ADR.*
- A [ADR-0110](0110-retificacao-como-sessao-editorial.md) passa a substituída; o que ela decidiu sobre codecs e identidade das filhas continua valendo como registro, no escopo do item 3.

## Confirmação

Testes de unidade fixam, por dimensão, a recusa em processo publicado e em processo encerrado e a gravação em rascunho sem `If-Match`; fixam também a recusa, no congelamento, do fato ausente de versão publicada e do fato coletado retirado, a conferência do identificador imutável e a da justificativa do motivo. Os testes de contrato do catálogo de erros e do OpenAPI garantem que nenhum código ou rota da sessão sobrevive.

## Prós e contras das opções

### Manter a sessão editorial ao lado do envio único

- Bom, porque preserva o fluxo de edição incremental.
- Ruim, porque duplica o estado, a reidratação e as regras de conferência, e a sessão só edita o que o envio único declara por inteiro.

### Retirar a sessão e retificar só pelo envio único

- Bom, porque há uma conferência e uma via de retificação.
- Ruim, porque o processo publicado não muda a configuração até a retificação pelo documento existir.

## Mais informações

- Substitui a [ADR-0110](0110-retificacao-como-sessao-editorial.md). Emenda a [ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md).
- Relacionadas: [ADR-0119](0119-padrao-concorrencia-otimista-handlers-wolverine.md), [ADR-0125](0125-dominio-fonte-unica-validacao-sem-fluentvalidation-duplicado.md), [ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md).

## Emenda (2026-11-22) — projeto de testes

O catálogo de erros e os contratos OpenAPI são conferidos em `Unifesspa.UniPlus.Contratos.UnitTests`.

## Emenda 1 (2026-11-23) — codec único até a primeira publicação em produção; sai a estrutura de várias versões

Decisão do líder técnico (23/11/2026), com a nota de 23/11 da ADR-0109. O item 3 fica assim: "A leitura do envelope publicado permanece. Até a primeira publicação em produção, há um codec só, o do envelope atual, reescrito no lugar a cada mudança de forma (ADR-0110, E2.1, com o limite da ADR-0137); o leitor lê só o envelope atual. A partir da primeira publicação em produção, volta o regime da ADR-0110, D1: cada versão publicada mantém a sua leitura, e a primeira mudança de forma depois dela cria a versão nova ao lado da anterior. A reposição da configuração congelada no processo vivo, com sombra de verificação, deixa de existir."

Consequência no código: a porta `IRegistroCodecsEnvelope` continua, com o mesmo nome, e passa a ter uma implementação só, com o codec do envelope atual. Sai a estrutura de várias versões, que não tem nenhuma versão anterior em uso: as capacidades por versão, a recodificação por versão, a interface de codec por versão e a recusa `EnvelopeCodec.VersaoNaoReidratavel`, com o seu código no catálogo de erros e a sua página no portal. A recusa da versão desconhecida continua.

E a linha das consequências fica assim: "A ADR-0110 passa a substituída; o que ela decidiu sobre codecs (D1, E2.1 e E2.2, com o limite da ADR-0137) e sobre a identidade das filhas continua valendo como registro, no escopo do item 3."

## Emenda 2 (2026-12-10) — exigências de documento na retificação

A retificação aceita incluir e retirar exigências de documento em fases não concluídas. A exigência mantida deve permanecer idêntica à da versão vigente; a reincluída deve ser idêntica à última publicada com a mesma chave. A exigência incluída só entra no nível de cima ou em um grupo novo; um grupo com exigência de fase concluída não perde item. As regras de comprovação só mudam no necessário para incluir ou retirar exigências, preservando o sentido das mantidas. A fase está concluída quando todos os seus resultados definitivos foram publicados ou, se ela não publica resultado definitivo, quando seu período terminou, sobre a versão vigente no instante do comando; a divergência com o UNI-REQ-0211 fica registrada para decisão.

A chave identifica a exigência durante toda a vida do processo. Reincluí-la recupera o identificador da última versão publicada que a contém; o tipo de documento não identifica a exigência. O arquivo antes associado permanece guardado e volta a contar se ainda for válido. Não há migração: a identidade vem do envelope publicado.

Esta emenda altera a consequência negativa “Até a retificação pelo documento entrar…”: fora as exigências de documento, o documento continua aceitando somente o início e o fim de fases e etapas. *Superado pela Emenda 3.*

## Emenda 3 (2026-12-12) — alcance da retificação do processo publicado

*A Emenda 15 (2026-12-18) acrescenta a retirada e a mudança de posição de fase e de etapa que não começaram e a conferência da homologação das inscrições na retificação.*

**Contexto.** A unidade precisa completar o cronograma de um processo publicado antes das fases futuras. A retificação deve permitir que a unidade acrescente uma fase e todas as suas dependências no mesmo envio, com preservação do que já foi publicado, executado e enviado.

**Decisão.** A unidade autorizada retifica o processo por um envio único do documento integral da configuração. A retificação admite acrescentar fases futuras, cada uma com a unidade responsável declarada, e as etapas, os atos previstos, as matérias de recurso, as bancas e os formulários que compõem a configuração. Admite também acrescentar declarações de reserva por número da chamada e de manifestação de interesse para chamadas futuras. Cada inclusão entra ao fim da lista a que pertence. As partes mantidas conservam suas chaves, identificadores e posições. As referências entre partes incluídas no mesmo envio são resolvidas no conjunto resultante, dentro do próprio processo.

- **Limites da alteração.** Ficam protegidas as fases concluídas e as partes em execução. A inclusão de partes futuras preserva a estrutura e os atos já em execução, os ciclos recursais abertos, as ofertas, as vagas, as modalidades de concorrência e a identificação do processo. Continuam valendo as proteções da taxa e dos critérios de isenção. A chamada já publicada continua regida pela versão que fixou. A inclusão ou retirada de exigências de documento segue as condições da Emenda 2.
- **Formulários.** Quem tem permissão efetiva para publicar a retificação pode acrescentar ou retirar um formulário de fase não iniciada ou em andamento. A retirada deixa de oferecê-lo na nova versão, inclusive quando há envio anterior. Envio, respostas, arquivos, aceites, comprovantes e conclusões já registradas permanecem ligados ao formulário e à versão em que ocorreram. A retirada é recusada quando resta uma exigência ligada ao formulário ou quando a configuração resultante deixa de ser publicável. Formulário obrigatório com envio continua sem poder passar a facultativo. Quem já concluiu a fase conserva a conclusão. Quando uma retirada autorizada ou a passagem autorizada a facultativo faz alguém abrangido pela nova versão cumprir os obrigatórios restantes, a conclusão é gravada uma só vez, com a nova versão e o instante da retificação.
- **Prazos.** A situação da fase é a da versão vigente no instante oficial do comando. Uma fase com resultados definitivos próprios conclui com a publicação do último. Uma fase sem definitivo conclui no fim efetivo do período, desde que tenha começado. A exceção para fase concluída permite apenas prorrogar o término de fase sem definitivo enquanto nenhuma fase posterior tiver começado. Se houver definitivo pendente, a fase ainda pode ter o término prorrogado depois do fim do período, inclusive com fase posterior iniciada por sobreposição prevista. O início de fase já iniciada e o término de fase em andamento ficam protegidos contra mudança do início e antecipação do fim. O período de isenção que começou e terminou continua sem reabertura. Aplicam-se as demais condições do UNI-REQ-0211, inclusive a conferência de encerramento dos preenchimentos quando se altera prazo de formulário já vencido. A prorrogação vale desde a divulgação da retificação.
- **Versão e gravação.** Depois da autorização e das conferências de forma que podem ser feitas sobre o pedido, o sistema obtém a trava do processo e só então confere o `If-Match` contra a versão vigente. Se a base estiver superada, responde `412`. Sob a mesma trava, confere a situação das fases, dos envios e das conclusões. Fonte indisponível impede a decisão. Configuração, nova versão congelada, ato, divulgação e conclusões decorrentes são confirmados juntos. As recusas independentes são reunidas na ordem do UNI-REQ-0429 e das ADRs 0167 e 0174.
- **Bancas.** A retificação de dezembro confere a composição e a autoridade de publicação declaradas e se as referências são válidas no conjunto. A designação das pessoas, sua vigência e eventual substituição de quem preside são conferidas na operação correspondente.
- **Motivos de decisão.** A retificação pode acrescentar motivos ativos do cadastro para tipos de decisão declarados em fase ou etapa já publicada, antes do início da avaliação no respectivo lugar, conforme o UNI-REQ-0367. Cada inclusão exige justificativa administrativa e vale a partir da nova versão divulgada. As versões e decisões anteriores permanecem preservadas. Este item apenas esclarece a regra do item 5 da decisão original e dos UNI-REQ-0124, 0285, 0366 e 0367.

**Consequências.** O UNI-REQ-0211 rege o estado das fases, a ordem das inclusões e os prazos. Os UNI-REQ-0212 e 0144 admitem a retirada autorizada com preservação dos envios e das conclusões. O UNI-REQ-0084 continua protegendo o formulário e o preenchimento na versão em que o envio ocorreu. O rascunho segue a versão aplicável e, em fase organizada em chamadas, vale a versão fixada na publicação da chamada, inclusive durante o preenchimento. A `Inicial` fica fixa. Mudança de modelo entra por migration nova que preserva os registros, conforme a ADR-0170, Emendas 2 e 3.

**Referências.** UNI-REQ-0211, 0212, 0144, 0084 e 0429. [api#3158](https://github.com/unifesspa-edu-br/uniplus-api/issues/3158) · [api#3706](https://github.com/unifesspa-edu-br/uniplus-api/issues/3706) · [api#3707](https://github.com/unifesspa-edu-br/uniplus-api/issues/3707) · [api#3708](https://github.com/unifesspa-edu-br/uniplus-api/issues/3708) · [api#3159](https://github.com/unifesspa-edu-br/uniplus-api/issues/3159) · [api#2211](https://github.com/unifesspa-edu-br/uniplus-api/issues/2211)

## Emenda 4 (2026-12-13) — referência a banca e versão congelada

A forma coordenada `0.0.60` congela a chave e o UUID das referências aceitas. A leitura histórica usa exclusivamente a versão gravada.

A retificação é um envio único, sem rascunho de retificação, com a mesma conferência em conjunto e a mesma gravação da publicação. A existência e o alcance da banca citada são diagnóstico na configuração editável e no processo em rascunho; na publicação e na retificação, são conferidos em conjunto, na ordem de entrada. A recusa de código de catálogo inexistente no cadastro segue a regra vigente.

O alcance da retificação segue a Emenda 3. Quando ela incluir bancas, usa o mesmo plano de identidades das bancas da edição do rascunho, e a conferência usa a configuração resultante, sob a trava do processo e o `If-Match` vigentes, antes do congelamento. A versão publicada usa a cópia congelada, mesmo quando a banca deixa a configuração vigente; a exportação projeta as chaves. A única `0.0.60` coordenada segue a ADR-0109, Emenda 16.

## Emenda 5 (2026-12-13) — banca incluída em fase ou etapa já existente

**Contexto.** A Emenda 3 admite acrescentar bancas junto com fases futuras, mas não dizia se a retificação pode incluir uma banca numa fase ou etapa que já existe. Em 10/12/2026, o LT decidiu para os formulários que só a fase encerrada fica fixa. A coordenação estende essa regra às bancas.

**Decisão.** Na retificação, a banca incluída numa fase ou etapa já existente é recusada quando a fase está concluída; nas fases não iniciadas ou em curso é aceita. A banca que continua mantém o identificador e a posição no seu tipo; a banca nova recebe a posição seguinte à maior já existente do mesmo tipo, e a ordem em que aparece no documento serve apenas para apontar as recusas.

- **Recusa:** `uniplus.selecao.retificacao.banca_nova_em_fase_concluida` (422, «Banca nova em fase já concluída»), conferida em conjunto com as demais causas, conforme a ADR-0174.
- **Fase concluída:** a situação da fase segue a Emenda 3. Para a banca de etapa, vale a situação da fase a que a etapa pertence.
- **Identidade:** a banca incluída usa o mesmo plano de identidades das bancas da Emenda 4, sob a trava do processo e o `If-Match` vigentes. As bancas mantidas conservam o UUID e a chave local.

**Consequências.** A proteção das fases concluídas da Emenda 3 passa a cobrir a inclusão de banca. Se o LT decidir de outro modo para as bancas, esta emenda é revista.

**Referências.** [api#3707](https://github.com/unifesspa-edu-br/uniplus-api/issues/3707) · ADR-0174 · ADR-0175, Emendas 3 e 4.

## Emenda 6 (2026-12-13) — retirada e mudança das perguntas do formulário de inscrição

**Contexto.** O item 5 da decisão proíbe a retificação de retirar um dado já coletado. Isso impede corrigir uma pergunta publicada por engano, mesmo quando nada na versão nova a usa. O UNI-REQ-0212 decide que a retificação pode acrescentar e retirar pergunta e que não muda de lugar a pergunta já respondida. Em 13/12/2026, o líder técnico pediu que a retificação permita retirar a pergunta e corrigir o texto de ajuda e as opções, nas condições abaixo.

**Decisão.** Esta emenda vale para o formulário de inscrição, o único que a API confere hoje para dado já coletado. O formulário com envio de outra fase, como a habilitação, mantém a regra do item 5 para o dado e o lugar das perguntas até que a API registre o envio por formulário e por versão (api#2211); então uma emenda própria estende a regra. A retirada de formulário inteiro de fase não concluída segue a Emenda 3 e a api#2230, sem mudança aqui.

- **Retirar pergunta é aceito**, salvo enquanto a configuração resultante ainda usa o dado: em outro formulário, em regra de formulário que o cita ou em exigência de documento. A recusa diz qual formulário, regra ou exigência usa o dado. Retirar um formulário inteiro segue a mesma regra para as perguntas dele.
- **Mudar de lugar é recusado**: o dado que o formulário de inscrição já coleta não passa de pergunta avulsa para campo de grupo, nem o contrário, nem de um grupo para outro no mesmo formulário. Passar a pergunta para outro formulário é retirá-la de um e acrescentá-la em outro, e vale a regra de retirada.
- **Texto de ajuda e opções:** a retificação aceita mudar o texto de ajuda da pergunta e o texto, a orientação e a ordem das opções (UNI-REQ-0159). A definição do dado já coletado (tipo, origem das opções e formato; UNI-REQ-0144) continua como foi publicada; a proteção só muda para uma mais forte, conforme o UNI-REQ-0159. Acrescentar ou desativar opção só vale no catálogo, para processos novos e para dado que o processo ainda não usou. Na retificação, o conjunto de códigos das opções de um dado já coletado fica como foi publicado; só o texto, a orientação e a ordem, com os mesmos códigos, são aceitos (UNI-REQ-0159).
- **Conjunto básico:** continua protegido pela Emenda 7 da ADR-0171. A recópia que retiraria dado já coletado do conjunto básico segue recusada.
- **Recusas:** `uniplus.selecao.retificacao.dado_ja_coletado_mudado_de_lugar` (422) para a mudança de lugar; a mensagem diz a pergunta e o formulário. `uniplus.selecao.retificacao.dado_ja_coletado_removido` passa a ser emitido só pela recópia do conjunto básico. As recusas são conferidas em conjunto com as demais causas, conforme a ADR-0174, e se somam. Na ordem única, a mudança de lugar vem antes das recusas de regra de formulário e de exigência de documento que ficaram sem o dado.
- **Painel de conformidade:** o item `formulario_dado_ja_coletado_mudado_de_lugar` representa a conferência de mudança de lugar e sai da mesma conferência da retificação. O item `formulario_dado_ja_coletado_removido` deixa de existir, porque a recópia do conjunto básico já tem item próprio.
- **Respostas:** a resposta gravada no rascunho é comparada sempre com a versão que o rascunho adota. O rascunho que adota a versão sem a pergunta perde a resposta nessa adoção, e se a pergunta volta depois ela é pedida de novo. O rascunho que passa direto da versão antiga para a que tem a pergunta de volta mantém a resposta, se a definição da pergunta não mudou. A edição ainda não salva na tela segue o UNI-REQ-0580, sem mudança. A inscrição já enviada mantém a resposta e a versão em que foi dada.

**Consequências.** A coleta da inscrição passa a ser corrigível depois da publicação, sem perder o que já foi enviado. Para o formulário de inscrição, a proteção do dado coletado, no item 5, deixa de proibir a retirada e passa a proibir só a mudança de lugar e a saída de dado do conjunto básico. A configuração resultante é conferida em memória, com a mesma preparação na análise e no envio da retificação. Nenhuma mudança de modelo é necessária.

**Referências.** [api#2233](https://github.com/unifesspa-edu-br/uniplus-api/issues/2233) · UNI-REQ-0212, UNI-REQ-0144, UNI-REQ-0084, UNI-REQ-0580 · ADR-0171, Emenda 7 · ADR-0174 · ADR-0175, Emenda 3.

## Emenda 7 (2026-12-13) — alteração de fase futura e de suas bancas e publicações

**Contexto.** A unidade pode precisar ajustar uma fase já publicada antes de seu início, inclusive a composição de uma banca existente e a autoridade de suas publicações. As Emendas 3 a 6 estabelecem o envio único, as proteções e a preservação das identidades, mas não explicitam todas essas alterações.

**Decisão.** Sobre a versão publicada vigente, a retificação de uma fase que ainda não começou aceita, no mesmo documento integral:

- antecipar ou adiar as datas de início e de fim da fase, respeitadas as demais condições de prazo e de início aplicáveis;
- indicar, trocar ou retirar a etapa de conferência que serve à análise da fase (`etapaDePreAnaliseChave`);
- mudar a composição e o modo de decidir de uma banca mantida, preservando sua chave, seu identificador e sua posição;
- mudar a lista de conferência de uma banca mantida, inclusive trocá-la por uma nova cópia do cadastro de listas de conferência (ADR-0172, emenda de 14/12/2026), preservando a chave, o identificador e a posição da banca. Isso vale para a lista declarada no edital. A lista escolhida pela unidade é trocada sem retificação ([ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md));
- retirar uma banca que não tenha designação, atribuição, ato ou outro vínculo operacional que impeça a retirada; a existência de vínculo impeditivo causa a recusa;
- incluir assinantes e indicar a banca publicadora em itens previstos ainda sem execução.

As demais partes mantidas conservam suas chaves, identificadores e posições. A configuração resultante, inclusive as referências e a competência da banca indicada, é conferida em conjunto. Permanecem as proteções de fases concluídas e partes em execução, as regras para chamadas que já fixaram uma versão e as demais condições das Emendas 3 a 6. A inclusão de banca em fase ou etapa existente continua regida pela Emenda 5.

**Consequências.** Mudar essa indicação numa fase que já começou é recusado com `fase_em_andamento_alterada`, e numa fase concluída com `fase_concluida_alterada`. A retificação permite ajustar o trabalho futuro sem substituir a identidade da banca mantida nem apagar vínculos operacionais. A situação da fase e os vínculos são conferidos sobre a versão vigente sob a trava do processo, com a verificação de `If-Match` e a gravação conjunta previstas na Emenda 3. No envio do documento integral, as travas seguem a [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md), Emenda 7. A prova cobre antecipação e adiamento, mudança da banca com identidade preservada, retirada aceita e recusada por vínculo impeditivo e inclusão de assinantes e publicadora em itens sem execução.

## Emenda 8 (2026-12-15) — lista de assinantes na retificação

**Contexto.** Um item previsto pode precisar de outra composição de assinantes após o início ou a conclusão da fase.

**Decisão.** A retificação da versão publicada vigente pode incluir, substituir ou reordenar assinantes de item previsto ainda sem emissão registrada nem publicação, mesmo em fase iniciada ou concluída. A lista continua declarada na fase. A conferência alcança todos os itens atingidos, inclusive os de etapas que usam a fase. A retificação confere o `If-Match` e a execução dos itens sob a mesma trava do processo usada para registrar a emissão.

**Consequências.** Cada emissão já registrada conserva a versão e a lista que a regeram. As condições da Emenda 7 para a banca publicadora continuam valendo. A retirada da lista e a conferência das posições estão na Emenda 13.

## Emenda 9 (2026-12-15) — entrega faseada da regra de formulários da Emenda 3

**Contexto.** A Emenda 3 define o alcance dos formulários na retificação. A retirada de formulário obrigatório e a passagem a facultativo geram conclusões decorrentes e dependem da consulta dos envios sob a trava do processo, entregues pela api#3159.

**Decisão.** A regra da Emenda 3 não muda. Na entrega da api#3708, a retificação aceita acrescentar formulário, retirar formulário facultativo e passar formulário de facultativo a obrigatório. Retirar formulário obrigatório e passá-lo a facultativo recebem `AlteracaoAindaNaoAceita`, com ou sem envio anterior, até a api#3159 entregar, na mesma operação, a consulta dos envios sob a trava, a recusa específica de obrigatório com envio e as conclusões decorrentes.

**Consequências.** O erro específico de formulário obrigatório com envio, seu registro no contrato e sua página no portal entram com a api#3159. A ADR-0171 não muda, porque define só os dois estados do formulário.

## Emenda 10 (2026-12-16) — declaração de impedimento e banca responsável do item na retificação

**Contexto.** A Emenda 7 lista o que a retificação de fase que ainda não começou aceita em banca mantida e em item previsto, e não cita a declaração de impedimento de quem avaliou (`impedeQuemAvaliouDeJulgarORecurso`, ADR-0172) nem a mudança da banca responsável do item (`bancaResponsavelChave`).

**Decisão.** A retificação de fase que ainda não começou aceita mudar a declaração de impedimento de banca mantida, incluindo passar a ausente. Aceita também indicar, trocar e retirar a `bancaResponsavelChave` de item previsto que ainda não foi publicado, porque o documento é de substituição integral e omitir o campo retira a declaração (ADR-0172). Em fase em andamento ou concluída, as duas mudanças recebem `fase_em_andamento_alterada` ou `fase_concluida_alterada`. Mudar a banca responsável de item já publicado recebe `alteracao_ainda_nao_aceita`, com texto que cita só o código do ato.

**Consequências.** A banca citada continua conferida junto com a configuração resultante (existência e alcance), e a lista `bancasQuePublicamChaves` segue recusada. Nenhum código de erro novo.

## Emenda 11 (2026-12-16) — público da etapa e modalidades da banca na retificação

**Contexto.** A retificação precisa permitir que uma fase ainda não iniciada passe a declarar o público das etapas e as modalidades das bancas, sem alterar a identidade das partes mantidas.

**Decisão.** Na fase ainda não iniciada, a retificação pode incluir ou alterar a condição de público de etapa mantida e as modalidades de banca mantida, preservando a chave, o identificador e a posição de cada uma. As declarações são obrigatórias e a configuração resultante é conferida conforme as ADRs [0172](0172-esquema-json-versionado-do-documento-de-configuracao.md) e [0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md), com os controles da Emenda 3.

Em fase iniciada ou concluída, a proteção da fase prevalece: quando uma dessas declarações estiver ausente na versão vigente, a ausência é mantida como está, sem recusa por ela e sem exigir a declaração nova para retificar outro assunto. Quando a declaração já existir, sua alteração é recusada pelas regras existentes: `fase_em_andamento_alterada` para fase iniciada e `fase_concluida_alterada` para fase concluída.

**Lista de modalidades da banca mantida.** A retificação de fase que ainda não começou aceita incluir, trocar e retirar a lista `modalidadesDaConvocacao` de banca mantida, de fase ou de etapa (pela situação da fase, como na Emenda 5); a banca mantém chave, identificador e posição, e omitir a lista retira a declaração. A lista passa pela mesma resolução no cadastro e pelas mesmas conferências de cobertura e de sobreposição da publicação, sobre a configuração resultante e em conjunto com as demais recusas. Em fase em andamento ou concluída, a mudança recebe `fase_em_andamento_alterada` ou `fase_concluida_alterada`. Em fase protegida, também é recusada a tentativa de incluir uma condição antes ausente, mantendo-se a ausência.

**Consequências.** Nenhum código de erro novo e nenhuma migration. A retificação de outro assunto não fica impedida pela declaração histórica ausente de uma fase protegida. As demais proteções da fase e as conferências aplicáveis continuam valendo.

## Emenda 12 (2026-12-16) — posição das bancas que ficam depois da retirada

**Contexto.** A Emenda 7 diz que as demais partes mantidas conservam suas posições, e a leitura da configuração exige que as bancas de cada tipo tenham posições seguidas, de 1 até o total, sem lacuna. Retirar uma banca do meio da lista deixaria a posição dela vazia.

**Decisão.** Depois da retirada de uma banca, as bancas que ficam do mesmo tipo mantêm a chave, o identificador e a ordem relativa que tinham, e a posição de cada uma passa a ser a sequência contínua de 1 até o total. A retirada não troca a ordem entre as bancas que ficam, e a troca de ordem continua não aceita na retificação. A banca retirada não é apagada: a identidade dela guarda a versão em que saiu, e a chave local dela continua ocupada, de modo que nenhuma banca nova a reutiliza.

**Consequências.** A ordem em que os recursos passam de uma banca para a outra (ADR-0158) não muda. Nenhum código de erro novo além da recusa da retirada de banca com designação de pessoa.

## Emenda 13 (2026-12-16) — retirada da lista de assinantes e conferência das posições na retificação

**Contexto.** A Emenda 8 permite incluir, substituir e reordenar assinantes de item previsto sem emissão registrada nem publicação, mas não diz como retirar a lista de uma fase, quais posições são conferidas nem qual recusa vale quando o item já foi executado. O documento da retificação é integral, e a forma congelada `0.0.63` omite a chave quando a fase está sem lista (ADR-0109, Emenda 19).

**Decisão.** Decisão do líder técnico (16/12/2026).

- **Retirada.** O documento integral retira a lista de assinantes de uma fase quando omite a chave `assinantes`. No documento editável, a lista vazia tem o mesmo efeito e é tratada como ausência. Para manter a lista, o documento a reenvia por inteiro.
- **Mesmo limite para toda mudança.** Incluir, substituir, reordenar e retirar assinantes respeitam o mesmo limite: nenhum item atingido pode ter emissão registrada ou publicação, em qualquer situação da fase, inclusive iniciada ou concluída. A banca publicadora segue a Emenda 10.
- **Conferência.** A configuração resultante confere todas as posições das listas alteradas. A lista mantida idêntica não é conferida de novo contra o cadastro.
- **Recusa por item executado.** A mudança que atinge item com emissão registrada ou publicação é recusada com o código `uniplus.selecao.retificacao.item_executado_com_assinatura_alterada` (422). A recusa identifica o ato e o campo da lista, sem nome nem código de conta.

**Consequências.** A versão anterior e as emissões já registradas conservam a autoridade: cada emissão guarda a versão e a lista que a regeram. Quando a retirada é aceita, a versão nova omite a chave. O código de erro da recusa por item executado está decidido e entrará no contrato da API quando a recusa for implementada (api#3759). Nenhuma migration.

## Emenda 14 (2026-12-18) — motivos de decisão na retificação onde a avaliação já começou

**Contexto.** A retificação de processo publicado confere a cobertura de motivos e a declaração do tipo de decisão sobre a configuração inteira, como a publicação. Onde a avaliação já começou, o motivo novo não entra mais (UNI-REQ-0124 e UNI-REQ-0285), de modo que a exigência pedia o que a regra proíbe incluir e o processo ficava sem como ser retificado, mesmo em assunto alheio aos motivos.

**Decisão.** Decisão do líder técnico (18/12/2026). Na retificação, a cobertura de motivos e a declaração do tipo de decisão não são cobradas no lugar em que a avaliação já começou, pelo mesmo critério que recusa a inclusão e a retirada de motivo naquele lugar. A ausência fica como está, na mesma linha da Emenda 11. Nos demais lugares, e em toda fase ou etapa que a retificação inclui, a conferência é integral e continua recusando com `cobertura_insuficiente` e `tipo_de_decisao_nao_declarado`. A retificação que acrescenta a homologação das inscrições a uma fase em que a avaliação não começou continua exigindo o motivo favorável no mesmo envio.

A situação da avaliação é a da versão publicada vigente, lida no instante do comando, sob a mesma trava das demais conferências; a conferência do envio, a análise da retificação e o painel dão a mesma resposta. A primeira publicação do processo não muda.

**Consequências.** Nenhum código de erro novo, nenhuma mudança de contrato e nenhuma migration. A ordem das demais recusas segue a ADR-0174. Fica fora desta emenda o lugar já existente, ainda sem avaliação iniciada e sem o tipo de decisão declarado: a retificação não aceita declarar o tipo numa fase existente, e nenhum processo publicado tem essa situação hoje.

## Emenda 15 (2026-12-18) — retirada e posicionamento de fase e etapa que não começaram, e conferência da homologação das inscrições

**Contexto.** Uma retificação precisa substituir uma fase futura por outra anterior à classificação e mudar o vínculo de uma etapa que ainda não começou, como na troca da homologação das inscrições pela importação das notas do INEP no PSR e na Medicina de 2027 (decisão do líder técnico de 18/12/2026, [uniplus-developers#975](https://github.com/unifesspa-edu-br/uniplus-developers/issues/975)). Além disso, a homologação das inscrições passa a ter sempre preliminar, recurso e definitivo (ADR-0158, Emenda 20), e a retificação precisa conferir essa regra.

**Decisão.** Esta emenda complementa a Emenda 3.

- **Retirada e inserção.** O documento integral pode retirar fase ou etapa ainda não iniciada, inserir fase futura na posição exigida pelo cronograma e ligar uma etapa não iniciada a outra fase também futura. As fases mantidas conservam identidade e ordem relativa. A etapa movida conserva chave e identificador.
- **Posição das partes.** Nesse ponto, esta emenda prevalece sobre a regra da Emenda 3 de que cada inclusão entra ao fim da lista e de que as partes mantidas conservam as posições: a fase futura incluída entra na posição que o cronograma exige, e as partes mantidas conservam identidade e ordem relativa.
- **Ordem de remanejamento.** A retificação aceita trocar a ordem de remanejamento publicada (`ordemDeRemanejamento`) pelo bloco `preenchimentoDasVagas` da [ADR-0196](0196-o-calculo-da-classificacao-e-feito-por-processo-inteiro-e-fica-registrado-sem-mudar.md), sem alterar o remanejamento já publicado: as versões que o congelaram continuam regidas por ele.
- **Condições da retirada.** A retirada exige ausência de período já aberto, atos, registros, emissões, divulgações e vínculos impeditivos. Banca retirada segue o registro de saída e as travas da [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md). Os motivos do lugar retirado deixam de valer na nova versão. O conjunto resultante é conferido por inteiro.
- **Homologação das inscrições.** A retificação confere a homologação das inscrições em todas as fases da configuração resultante, inclusive as mantidas. A fase cuja retirada for autorizada deixa de integrar a conferência da nova versão. As versões anteriores permanecem consultáveis. A conferência não autoriza alteração em parte cujo estado ou vínculo impeça a mudança.

**Consequências.** A análise é indicativa, e o envio reconfere a versão, o início e os vínculos sob as travas vigentes. Versão, ato, divulgação e efeitos sobre as declarações são confirmados juntos. As leituras da versão anterior conservam o cronograma e os motivos que ela publicou. A proteção de fase ou etapa iniciada abrange a encerrada e vale mesmo sem resultado divulgado. A ordem das recusas segue a [ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md), emenda de 18/12/2026.

**Referências.** [api#3920](https://github.com/unifesspa-edu-br/uniplus-api/issues/3920), [api#3960](https://github.com/unifesspa-edu-br/uniplus-api/issues/3960).

## Emenda 16 (2026-12-19) — mudança do preenchimento das vagas já publicado

**Contexto.** A Emenda 15 autorizou trocar a ordem antiga pela declaração do preenchimento. Esta emenda trata da mudança de uma declaração de preenchimento já publicada.

**Decisão.** A retificação aceita substituir `preenchimentoDasVagas` já publicado até o primeiro registro local de publicação de um item preliminar ou definitivo cuja própria fase ou etapa, na versão publicada vigente, declare o tipo de decisão `CLASSIFICACAO`. O registro já conta mesmo que a confirmação central ou a divulgação esteja pendente. Por decisão do líder técnico de 19/12/2026, isso inclui a prova objetiva: seu primeiro resultado publicado bloqueia a mudança. A classificação importada publicada em lugar que não declara `CLASSIFICACAO`, como o `RESULTADO_FINAL` do exemplo «resultado importado», fica fora da regra por enquanto.

A análise é indicativa e o envio reconfere a versão e os registros sob a trava do processo. O documento integral devolve o bloco inteiro para preservá-lo. A omissão do bloco é retirada integral e não é aceita; sem resultado publicado recebe a recusa `uniplus.selecao.preenchimento_das_vagas.nao_declarado`, e com resultado, o código desta emenda. A troca da ordem antiga continua aceita conforme a Emenda 15, mesmo após esse registro, e somente nessa troca se exige preservar o remanejamento da ordem antiga.

**Consequências.** A configuração resultante passa pelas conferências vigentes. Vagas e modalidades das ofertas e os bytes e resumos das versões anteriores são preservados. A mudança após o limite recebe `uniplus.selecao.retificacao.preenchimento_das_vagas_com_resultado_da_classificacao_nao_muda` no envio, com HTTP 422, na posição das alterações fora do alcance ([ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md)), junto das demais causas independentes. O formato do documento e o esquema do banco permanecem os mesmos. A publicação do cálculo confere as entradas, inclusive o preenchimento usado, conforme o item 9 da ADR-0196.

## Emenda 17 (2026-12-24) — troca da versão da ordem de alocação já publicada

**Contexto.** A regra de ordem de alocação do bloco `classificacao` diz quando a vaga que sobra vai à segunda opção de curso, e a regra do momento do remanejamento, no bloco `preenchimentoDasVagas`, diz quando ela vai a outra modalidade. As duas precisam combinar ([ADR-0196](0196-o-calculo-da-classificacao-e-feito-por-processo-inteiro-e-fica-registrado-sem-mudar.md), emenda sobre a segunda opção de curso). A Emenda 16 aceita mudar a segunda, mas a retificação recusa qualquer mudança em `classificacao`; por isso o processo publicado não teria como passar à combinação nova.

**Decisão.** A retificação aceita trocar a versão da regra de ordem de alocação por outra versão do mesmo código que esteja no catálogo. O limite é o da Emenda 16: até o primeiro registro local de publicação de um item preliminar ou definitivo cuja própria fase ou etapa, na versão publicada vigente, declare o tipo de decisão `CLASSIFICACAO`. Trocar o código da regra ou qualquer outro campo de `classificacao` continua recusado.

A regra nova é copiada do catálogo para a configuração, como na publicação. A combinação com o momento do remanejamento é conferida sobre a configuração resultante; por isso, quando a troca exige mudar também o momento, as duas mudanças vão no mesmo documento. A análise é indicativa, e o envio reconfere a versão e os registros sob a trava do processo.

**Consequências.** Depois do limite, a troca recebe `uniplus.selecao.retificacao.ordem_de_alocacao_com_resultado_da_classificacao_nao_muda` (HTTP 422). A combinação contraditória recebe `uniplus.selecao.preenchimento_das_vagas.alocacao_nao_combina_com_o_momento` (HTTP 422). A primeira sai na posição das alterações fora do alcance; a segunda, na conferência do preenchimento das vagas da configuração resultante. As duas se somam às demais causas independentes ([ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md)). O cálculo feito antes da troca precisa ser refeito para ser publicado, conforme o item 9 da ADR-0196. As versões anteriores conservam a regra com que foram publicadas. O formato do documento e o esquema do banco não mudam; as regras novas entram no catálogo por migration de dados.

## Emenda 18 (2026-12-24) — mudança da unidade das bancas da etapa

**Decisão.** A retificação pode incluir, trocar ou retirar a unidade que cuida das bancas de uma etapa cuja fase não começou, mesmo com bancas e encaminhamentos gravados. Na fase iniciada ou concluída, a mudança é recusada com os códigos já existentes, junto com as demais recusas que não dependem dela.

## Emenda 19 (2026-12-24) — banca cadastrada pela unidade na retificação

**Decisão.** A retificação não retira nem renumera banca cadastrada.

**Referências.** [ADR-0199](0199-a-unidade-cadastra-as-bancas-de-cada-analise.md).

## Emenda 20 (2026-12-26) — quem recebe o recurso, redesignação e edital dos itens na retificação

**Decisão.** Em banca mantida, a retificação aceita declarar, trocar e retirar `bancaQueJulgaORecurso`, `criterioDeAtribuicaoDoRecurso`, `presidenciaPodeRedesignarAnalise` e `presidenciaPodeRedesignarRecurso`, com a mesma regra de tempo da declaração de impedimento (Emenda 10): só na fase que ainda não começou. Em fase em andamento ou concluída, a mudança recebe os códigos já existentes. A retificação aceita também declarar, trocar e retirar `identificacao.tipoDeAtoDeReferenciaDaAnalise`; o parecer já registrado conserva a publicação que citou.
