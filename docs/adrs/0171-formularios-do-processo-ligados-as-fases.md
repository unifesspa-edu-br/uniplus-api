---
status: "accepted"
date: "2026-11-13"
decision-makers:
  - "Tech Lead"
consulted:
  - "CEPS (dono do processo)"
informed:
  - "Equipe Seleção"
  - "Equipe Configuração"
---

# ADR-0171: Formulários do processo identificados por código e ligados às fases

## Contexto e enunciado do problema

A [ADR-0137](0137-formularios-por-finalidade-e-modelos-por-tipo-de-processo.md) deu ao processo um formulário por finalidade fixa (inscrição, isenção da taxa e habilitação). O edital de Medicina 2027 pede mais de um formulário na mesma fase, como o segundo formulário da habilitação e formulários facultativos de dados complementares, e nenhum deles cabe numa finalidade. O UNI-REQ-0144 passou a descrever o processo como composto de quantos formulários forem necessários, cada um ligado a uma fase do cronograma e obrigatório ou facultativo.

Com a finalidade fixa, a mesma marca é ao mesmo tempo a identidade do formulário, a ligação dos campos com ele, a ligação com a fase e a regra de quais respostas um formulário pode usar de outro. Aceitar um segundo formulário numa fase exige mudar as quatro coisas juntas.

## Drivers da decisão

- O processo tem quantos formulários forem necessários, inclusive mais de um na mesma fase (UNI-REQ-0144).
- O que varia entre editais é configuração, não código: nenhuma lista fixa de usos de formulário.
- Os campos, termos e exigências de documento pertencem a um formulário, não a um uso.
- O snapshot congelado de cada versão publicada precisa identificar o formulário de forma estável.

## Opções consideradas

- Manter a finalidade e acrescentar novas finalidades a cada caso.
- Formulário identificado por código no processo, ligado a uma fase, obrigatório ou facultativo.

## Resultado da decisão

**Escolhida:** "Formulário identificado por código no processo, ligado a uma fase, obrigatório ou facultativo", porque a fase e a obrigatoriedade já dizem tudo o que a finalidade dizia, sem limitar quantos formulários cada fase tem.

- **Identidade:** cada formulário tem um código único no processo, que não muda depois de criado. Não há lista fixa de finalidades.
- **Fase:** o formulário fica ligado a uma fase do cronograma do processo e só é publicado se essa fase existe. Uma fase pode ter mais de um formulário.

*A Emenda 9 admite vínculo do formulário à etapa produtora.*

- **Obrigatoriedade:** cada formulário é obrigatório ou facultativo. O que a fase é (inscrição, período de isenção, habilitação) vem do cronograma, e não do formulário.
- **Pertença:** campos, grupos, termos e exigências de documento pertencem a um formulário do processo. A exigência de documento declara o formulário que a entrega, e não a finalidade, como pedia a emenda de 2026-10-04 da ADR-0137.
<!-- Cláusula alterada pela Emenda 1 (2026-11-20), no fim deste documento: o pedido de isenção reaproveita a resposta do formulário obrigatório da inscrição já enviado, mesmo com a isenção antes na ordem. -->
- **Reaproveitamento:** um formulário só usa respostas de formulário obrigatório já enviado, da mesma fase ou de fase anterior; a regra de alcance é uma só para todos os formulários.
- **Dado conhecido no ponto de uso:** o ponto de uso de uma exigência de documento é o formulário que a entrega, e o de uma regra de campo, de etapa ou de termo é o formulário dono. Um fato é conhecido no ponto quando (1) o produtor é o próprio formulário do ponto ou um que ele alcança, (2) a fase do catálogo para o fato é igual ou anterior ao momento do ponto e (3) o derivado tem todas as dependências conhecidas no ponto, pelas mesmas condições; o ciclo de dependência não é conhecido. A resposta de formulário facultativo vale só dentro dele.
<!-- Cláusula alterada pela Emenda 1 (2026-11-20), no fim deste documento: sai a regra automática que punha a isenção no momento da inscrição. -->
- **Momento da fase:** é a ordem dela no cronograma, e a fase do período de isenção ordenada antes da fase de inscrição com que abre tem o momento dessa inscrição, porque o período é contemporâneo dela; a ordenada depois mantém a própria ordem. Toda comparação entre fases usa o momento, e nunca o código ou o nome da fase.
- **Exigência:** vale em formulário obrigatório ou facultativo da mesma fase da exigência; o pedido de isenção da taxa, facultativo, exige o comprovante dele.
- **Modelos:** o modelo de formulário declara se serve à fase que coleta inscrição, caso em que traz o conjunto básico, e se é obrigatório; o processo parte dessa declaração e pode ajustá-la.
- **Continua da ADR-0137:** regras no item, produtor único por fato, termos congelados, modelos aplicados ao processo por cópia (ADR-0061) e a emenda às ADRs 0109 e 0110, pela qual o codec único do envelope vale até a primeira publicação em produção.

## Consequências

### Positivas

- Um formulário novo numa fase é configuração, não mudança de código.
- A regra de alcance das respostas fica num único lugar, e a mudança dela não se espalha.

### Negativas

- A forma do envelope congelado muda, e os processos de homologação são recriados.
- As conferências que dependiam da finalidade passam a ser feitas pela fase e pela obrigatoriedade.

## Confirmação

- Teste de domínio: dois formulários na mesma fase são aceitos, e o formulário ligado a fase fora do cronograma é recusado na publicação.
- Teste de domínio: o snapshot identifica etapas, campos e termos pelo código do formulário, com hash determinístico.

## Prós e contras das opções

### Manter a finalidade

- Bom, porque não muda o modelo atual.
- Ruim, porque cada uso novo exige código e ADR, e a fase continua sem poder ter dois formulários do mesmo uso.

### Formulário por código ligado à fase

- Bom, porque a quantidade de formulários e o uso de cada um são configuração.
- Ruim, porque exige refazer a identidade do formulário no snapshot.

## Mais informações

- Substitui a [ADR-0137](0137-formularios-por-finalidade-e-modelos-por-tipo-de-processo.md).
- UNI-REQ-0017, UNI-REQ-0084, UNI-REQ-0144 e UNI-REQ-0145.
- [ADR-0061](0061-copia-por-valor-em-vez-de-referencia.md), [ADR-0109](0109-envelope-canonico-v2-do-congelamento.md) e [ADR-0110](0110-retificacao-como-sessao-editorial.md).

## Emenda 1 (2026-11-20) — o momento da fase não tem exceção para a isenção, e o reaproveitamento segue o envio

A decisão permanece. A [ADR-0177](0177-efeito-suspensivo-por-periodo-segunda-instancia-e-guarda-da-vaga.md) retirou a regra automática que punha a isenção no momento da inscrição, e **prevalece sobre o texto anterior** dos itens "Reaproveitamento" e "Momento da fase":

- O momento da fase é a posição dela no cronograma mais a marca "no mesmo momento da anterior" (Emenda 6 da [ADR-0113](0113-fase-x-etapa-eixo-temporal-e-eixo-de-pontuacao.md)), sem exceção para a isenção.
- O reaproveitamento de resposta segue o envio já feito: o pedido de isenção reaproveita a resposta do formulário obrigatório da inscrição já enviado, mesmo quando a isenção está antes na ordem, porque só abre depois desse envio (UNI-REQ-0149). A exigência documental continua sujeita à ordem derivada.
- A exigência de documento segue a ordem derivada do cronograma (UNI-REQ-0144 e UNI-REQ-0077).
- Toda comparação entre fases continua usando o momento, e nunca o código ou o nome da fase.

## Emenda 2 (2026-11-24) — página do formulário

Em "regra de campo, de etapa ou de termo" e "identifica etapas, campos e termos", o nome da parte do formulário é página. Etapa fica só para a etapa de avaliação do processo. A decisão não muda.

## Emenda 3 (2026-11-28) — a existência do formulário da exigência é conferida na publicação

A decisão permanece. No item "Exigência", a gravação dos documentos exigidos aceita a exigência que cita um formulário que o processo ainda não tem, também na importação do documento de configuração em rascunho, porque o formulário pode ser criado depois. A falta do formulário é regra de completude ([ADR-0173](0173-regras-da-configuracao-sobre-declaracoes-parciais.md), item 2): é recusada na publicação e na retificação, junto das demais causas, e aparece no painel de conformidade. O formulário que o processo tem, ligado a outra fase que a da exigência, continua recusado já na gravação. O código de erro não muda. O banco não liga a exigência ao formulário por chave estrangeira: a existência é conferida pelo domínio na publicação e na retificação, e depois da publicação a configuração só muda por elas.

## Emenda 4 (2026-11-29) — prazo de envio próprio do formulário

**Contexto.** Os documentos de uma fase podem ir junto com o formulário de dados ou num formulário próprio para cada banca, na mesma fase, e o envio próprio da banca pode ter prazo menor que o da fase. Até aqui todo formulário abria e fechava com a fase (UNI-REQ-0144), e a configuração não tinha onde declarar outro prazo.

**Decisão.** A decisão permanece, com este acréscimo ao item "Fase":

- O formulário pode declarar o início e o fim do envio, cada um opcional, na mesma forma de instante em UTC do período da fase. O que ele não declara vem da fase. O prazo resolvido é o início declarado ou, na falta, o início da fase, e o fim declarado ou, na falta, o fim da fase.

*A Emenda 9 prevê prazo herdado da chamada na habilitação.*

- Não existe marca de modo de entrega: a forma de entrega sai do formulário que a exigência de documento cita.
- A versão publicada guarda, em cada formulário, o início e o fim declarados e o prazo resolvido. O resolvido é o que vale para abrir e fechar o envio, para a alteração do que foi enviado e para o momento em que o documento passa a contar como apresentado. O declarado é o que a exportação da versão devolve, para que a retificação que muda o período da fase leve junto o prazo herdado.

*A Emenda 9 trata o prazo herdado e o efeito da prorrogação.*

- A gravação aceita qualquer prazo. A publicação e a retificação o conferem, junto das demais causas da configuração (ADR-0174), logo depois da conferência da fase dos formulários. As recusas saem por formulário, na posição dele no documento, e dentro do formulário nesta ordem: início antes do início da fase; fim depois do fim da fase; início depois do fim, conferido com os valores resolvidos. A conferência que depende de um extremo que a fase não tem não é feita. Também não são conferidos o formulário sem fase, o formulário com fase fora do cronograma e o de fase com período invertido, porque essas faltas têm recusa própria. O instante igual ao início ou ao fim da fase está dentro do período.
- O painel de conformidade ganha um item derivado da mesma conferência. O item fica pendente, e não aprovado, quando a fase do formulário que declara prazo não pôde ser julgada.

**Consequências.**

- O envio próprio de uma banca é configuração, sem código por tipo de fase ou de processo.
- O envelope da versão publicada muda de forma e de hash. Ele é editado no lugar, sem leitor da forma antiga, porque não há produção.

*A Emenda 9 remete à ADR-0175 para preservar as versões publicadas.*

- Três códigos de erro novos, com texto público no contrato de descrições de erros e página no portal.

## Emenda 5 (2026-11-30) — prazo do formulário obrigatório da inscrição

**Decisão.** Por decisão do líder técnico em 30/11/2026, e no mesmo sentido da ADR-0179, a publicação e a retificação recusam, com `uniplus.selecao.formulario_processo.prazo_menor_que_inscricao`, prazo de envio que não abranja todo o período da inscrição no formulário obrigatório que a inscrição responde. Os demais formulários, como os de banca e habilitação, mantêm seus prazos próprios.

**Consequência.** Cada formulário recebe envio somente no seu prazo próprio ou, na falta dele, no prazo da fase; fora desse prazo, o envio é recusado com `envio_fora_do_prazo`.

*A Emenda 9 também admite prazo herdado da chamada.*

## Emenda 6 (2026-12-05) — modalidade de concorrência no modelo

**Decisão.** Por decisão do líder técnico em 05/12/2026, o modelo pode citar a modalidade de concorrência em condição de item, página, termo e documento, em qualquer posição, e é gravado sem conhecer as modalidades. Na aplicação ao processo, é preciso haver distribuição de vagas, cada modalidade citada deve ser ofertada e a condição deve vir depois dos dados de que a modalidade depende.

Modalidade citada e não ofertada é recusada com sua identificação. Citar o valor de modalidade é exceção consciente à regra geral de não ecoar valor rejeitado da ADR-0022, pois ele vem do cadastro de modalidades do processo, é configuração e não dado de pessoa. No documento do modelo, a cláusula "igual a" de valor não ofertado e o documento por opção cujo dado não tem nenhuma opção ofertada pelo processo são recusados. Se todas as opções ofertadas forem excetuadas pelo modelo, o documento não gera regra nem recusa, pois a exceção é decisão do modelo. Um modelo serve a um tipo específico de documento que comprova algo específico; se o processo não oferece aquilo, o modelo não faz sentido nele, e descartar a exigência em silêncio é perigoso. Em qualquer gravação ou aplicação, a mensagem cita o valor de modalidade como "código — nome" quando o cadastro vivo o contém. A alteração da distribuição que retiraria modalidade citada continua recusada e informa qual modalidade.

**Consequência.** O modelo da inscrição com prova só se aplica a processo que oferta a condição de atendimento Lactante, para o documento `CERTIDAO_NASCIMENTO` da lactante, e ao menos uma condição que exige `LAUDO_MEDICO`, um por condição ofertada, exceto Lactante e Pessoa idosa. Caso contrário, a aplicação é recusada e o processo ou o modelo deve ser ajustado. A regra geral de citação de dados calculados pelo sistema no modelo será tratada em emenda seguinte.

## Emenda 7 (2026-12-05) — o conjunto básico é reconferido e recopiado ao congelar

Ao publicar e ao retificar, o sistema reconfere e recopia no formulário o conjunto básico de dados do candidato como o código o define naquele momento. Os itens, a ordem e os rótulos da seção básica vêm do código. Se o formulário já estiver igual, ele não muda e o conteúdo congelado permanece idêntico.

O dado já coletado mantém a proteção da recópia do catálogo, e sua retirada continua recusada. As recusas são acumuladas nesta ordem: cadastro do item básico no catálogo, seção e páginas, estrutura final, cópias dos itens do autor e unidades das fases.

O painel do rascunho simula essa recópia em memória, sem gravar. A recusa sobre parte que a recópia acrescentou aponta a lista do formulário no documento (`/formularios/k/itens`); a parte que o documento já trazia mantém a posição dela nele.

A reconferência do conjunto não roda quando a leitura recusou parte do formulário que o guarda ou da lista de formulários: o dado que a leitura tirou do formulário não seria reposto para repetir a recusa que a leitura já deu.

## Emenda 8 (2026-12-05) — dados calculados nas regras do formulário

**Decisão.** O modelo pode citar dado calculado do catálogo. O modelo de inscrição recusa o dado conhecido só depois da inscrição com `ModeloFormulario.DadoConhecidoDepoisDaInscricao`; a recusa `GrafoFormulario.CitaAtributoDoCandidato` deixa de existir. No processo, o dado precisa ser calculado e conhecido até o formulário, depois das respostas de que depende. Uma dependência pode ser outro dado calculado.

Na aplicação do modelo, as recusas independentes são somadas nesta ordem: dado inexistente no catálogo; valor não ofertado; dado que o processo não calcula; dado conhecido só em fase posterior; citação antes das respostas necessárias. A última inclui resumo citado antes do grupo e círculo de dependências. A recusa de dado que o processo não calcula dispensa as conferências posteriores para esse dado. Se a fase do catálogo não consta do cronograma ou o formulário não tem fase, a conferência da fase fica para a publicação ([ADR-0173](0173-regras-da-configuracao-sobre-declaracoes-parciais.md)).

A modalidade de concorrência citada em regra é a união das modalidades das opções escolhidas (UNI-REQ-0164). A modalidade da segunda opção (`MODALIDADE_SEGUNDA_OPCAO`) é citável à parte, depende da modalidade e só existe em processo com duas opções. Ela é calculada antes da avaliação do formulário; sem segunda opção escolhida, é não informada. Um círculo de dependências é recusado. O resumo de grupo repetível ocupa a posição do grupo e pode ser citado depois dele.

Valores conhecidos de modalidade, modalidade da convocação, opções do processo ou do catálogo podem aparecer em mensagem como “código — nome”, ampliando a exceção à [ADR-0022](0022-contrato-rest-canonico-umbrella.md). Valor fora da lista conhecida não é repetido: a mensagem aponta o campo e lista as opções aceitas.

**Consequências.** Dados calculados e resumos cadastrados podem ser citados conforme essas condições. A gravação direta do formulário do processo ainda não reconhece o resumo de grupo; a publicação confere o conjunto. A semente da habilitação cita a modalidade da convocação. A mensagem de valor fora do domínio no validador de predicados ainda precisa ser ajustada à decisão acima.

## Emenda 9 (2026-12-12) — Formulário ligado à etapa que produz os dados e prazo efetivo da pré-análise

**Contexto.** Uma fase pode ter vários formulários. Quando uma etapa específica produz os dados que a pré-análise confere, a fase do formulário sozinha não identifica essa origem.

**Decisão.** O formulário mantém seu código único e a ligação à fase. Quando coleta dados de uma etapa produtora, declara também `etapaProdutoraChave`. A etapa referida pertence ao mesmo processo e é coerente com a fase do formulário. A exigência documental continua pertencendo ao formulário que a entrega. A ligação com a etapa produtora indica a origem dos dados e preserva a identidade do formulário.

O início e o fim próprios podem ser declarados separadamente. O limite omitido usa o da fase ou, na habilitação organizada em chamadas, o da chamada da convocação, conforme a ADR-0187. O reenvio da pré-análise usa o fim efetivo desse formulário. Quando o fim é herdado, a prorrogação válida da origem alcança o formulário. Quando é explícito, sua alteração depende de retificação admitida pela ADR-0175. O prazo só é estendido para pedido de reenvio quando a prorrogação foi formalizada antes do vencimento aplicável.

**Consequências.** Formulários da mesma fase podem ter origens e fins distintos. A exportação devolve os limites declarados, preservando a diferença entre prazo próprio e herdado. A conferência de vínculo entra na família de referências do formulário. A conferência do prazo usa os limites resolvidos e a ordem da Emenda 4.

**Referências e alcance.** Rege o vínculo de formulário da [api#3701](https://github.com/unifesspa-edu-br/uniplus-api/issues/3701) e a fonte do prazo na [api#3713](https://github.com/unifesspa-edu-br/uniplus-api/issues/3713). UNI-REQ-0144, 0344, 0642 e 0643. ADRs-0172, 0175 e 0187. [Identidade e fase no esquema do formulário](../../contracts/selecao/configuracao/v1/formulario.schema.json#L12)

## Emenda 10 (2026-12-15) — envio com o cadastro em análise

**Contexto.** Com a pré-análise dentro do período de envio, a pessoa candidata pode alterar dados e reenviar enquanto o prazo estiver aberto, mesmo com um avaliador já trabalhando no cadastro. Algumas unidades preferem que, a partir desse momento, só se envie o que o avaliador pedir. Decisão do líder técnico de 15/12/2026: a regra continua a mesma, e o bloqueio só existe por opção de configuração.

**Decisão.** O formulário que recebe os dados declara `permiteEnviarComOCadastroEmAnalise`, com o rótulo «Permite enviar com o cadastro em análise». Ausente, vale «Sim». A declaração fica no formulário porque formulários da mesma fase podem ter prazos e regras de envio diferentes. A retificação aceita declarar ou mudar essa opção em formulário mantido de fase não concluída; a nova versão a congela e as anteriores permanecem como foram gravadas.

Com o prazo efetivo aberto, a pessoa candidata pode alterar e enviar de novo. Com «Não», o envio comum é recusado enquanto houver trabalho ativo, assumido por avaliador, na pré-análise ou na análise daquele preenchimento. Cadastro livre, só reservado ou com o trabalho concluído fica fora dessa condição, exceto o da pré-análise reaberta ou devolvida. Na pré-análise com a opção em «Não», quem já enviou o formulário não o envia de novo enquanto a pré-análise está em andamento, reaberta ou devolvida. A espera vai até a conclusão, mesmo nas últimas horas do prazo e mesmo que o avaliador tenha saído da banca ou esteja substituído (decisão do líder técnico de 01/01/2027). O primeiro envio não é barrado, e o recebimento de arquivos não muda. Concluída a pré-análise, a pessoa pode alterar e enviar tudo até o fim efetivo do formulário, enquanto nenhum avaliador da análise estiver com o cadastro. O pedido de reenvio feito na análise libera só os itens pedidos, conforme o seu procedimento. A alteração aceita volta à análise conforme o UNI-REQ-0625. A API informa à própria pessoa o motivo e, no pedido feito na análise, os itens liberados, sem identificar quem analisa.

**Consequências.** A opção entra no esquema do formulário (ADR-0172), na entidade do formulário do processo e na tela do formulário, e é congelada com a versão, na forma coordenada `0.0.60` (ADR-0109, Emenda 16). A operação lê a opção na versão aplicável ao preenchimento, inclusive a fixada pela chamada (ADR-0187). No `PUT` integral, o cliente devolve a opção que quer conservar. Os processos publicados na `0.0.59` mantêm o comportamento «Sim».

**Referências.** UNI-REQ-0023, 0625, 0642 a 0645 e 0666. [api#3701](https://github.com/unifesspa-edu-br/uniplus-api/issues/3701) · [api#3700](https://github.com/unifesspa-edu-br/uniplus-api/issues/3700) · [api#3713](https://github.com/unifesspa-edu-br/uniplus-api/issues/3713) · [api#2212](https://github.com/unifesspa-edu-br/uniplus-api/issues/2212)
