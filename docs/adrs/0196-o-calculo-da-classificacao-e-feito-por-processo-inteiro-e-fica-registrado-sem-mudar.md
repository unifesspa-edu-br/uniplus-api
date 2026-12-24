---
status: "accepted"
date: "2026-12-18"
decision-makers:
  - "Líder técnico"
consulted:
  - "Arquiteto sênior"
informed:
  - "Equipe Seleção"
  - "Equipe Ingresso"
---

# ADR-0196: O cálculo da classificação é feito por processo inteiro, sobre a versão publicada, e fica registrado como lista que não muda

## Contexto e enunciado do problema

A [ADR-0013](0013-classificacao-dos-candidatos-como-servicos-de-dominio-puros.md) decidiu que a classificação é feita por funções puras, sem acesso a banco, e deixou para uma ADR própria a execução e o registro do resultado. Essa ADR não foi escrita, e as entregas da classificação ([api#3920](https://github.com/unifesspa-edu-br/uniplus-api/issues/3920)) precisam dela para não contrariar as ADRs 0013, 0109, 0120, 0144, 0149 e 0175.

Em 17 e 18/12/2026 o líder técnico decidiu:

- a ordem em que as modalidades são ocupadas vem de regra do catálogo, uma por conjunto de modalidades (Portaria Normativa MEC 18/2012, art. 14, com a redação da Portaria MEC 1.127/2024);
- o quadro de remanejamento tem uma linha para cada modalidade do processo, seja da lei, seja da Unifesspa, e o cálculo lê só esse quadro;
- o cadastro de modalidades só admite alterar nome, descrição e base legal;
- entre as edições do ENEM, a comparação é feita depois da precisão ([api#2615](https://github.com/unifesspa-edu-br/uniplus-api/issues/2615));
- a importação das notas do INEP é independente da homologação das inscrições, e o PSR 2027 e a Medicina 2027 deixam de ter a fase de homologação das inscrições (decisão registrada em [uniplus-developers#975](https://github.com/unifesspa-edu-br/uniplus-developers/issues/975)).

Esta ADR registra como o cálculo é pedido, o que ele lê, o que grava e como o resultado é publicado e lido pelo Ingresso. As emendas às demais ADRs estão nos arquivos delas, datadas de 18/12/2026.

Requisitos: UNI-REQ-0232, 0233, 0174, 0504, 0496 a 0500, 0056 e 0141.

## Drivers da decisão

- O resultado publicado tem de poder ser reproduzido e explicado: quem calculou, sobre que lista de pessoas e sob qual configuração.
- A classificação decide pela configuração publicada, nunca pelo cadastro vivo (UNI-REQ-0019, [ADR-0109](0109-envelope-canonico-v2-do-congelamento.md)).
- Cada processo declara a própria ordem de ocupação e o próprio quadro de remanejamento, sem regra por tipo de processo (UNI-REQ-0015).
- A posição de uma pessoa depende de todas as outras: o cálculo é por processo inteiro, não por inscrição.
- O resultado definitivo leva em conta os julgamentos dos recursos, e a posição de quem não recorreu pode mudar.
- O Ingresso lê o resultado sem depender de mensagem entre módulos ([ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md); [ADR-0014](0014-kafka-como-bus-assincrono-inter-modulos.md), emenda de 18/12/2026).

## Opções consideradas

1. **Calcular na leitura, sem registrar.** Cada consulta recalcula a lista. Rejeitada: o resultado publicado mudaria com o cadastro e não haveria prova do que foi divulgado.
2. **Gravar só a posição final na inscrição.** Rejeitada: sobrescreve o resultado anterior, perde as causas e impede comparar o preliminar com o definitivo.
3. **Cálculo como registro completo, que só recebe linhas.** Escolhida.

## Resultado da decisão

**Escolhida:** a opção 3. O cálculo é um registro completo, por processo inteiro, e nunca é alterado depois de gravado.

1. **Pedido.** O cálculo é pedido para um item de resultado do edital, na fase que decide a classificação, e usa a versão vigente do processo, lida sob a trava do processo. *Esclarecido pela emenda de 19/12/2026 em Mais informações.* *Esclarecido também pela emenda de 2026-12-24.*
2. **Uma função para cada regra.** Cada regra citada na configuração, por código e versão, tem uma função pura. Regra citada sem função impede o cálculo.
3. **Bloco único de preenchimento das vagas.** O processo declara, num bloco só, a ordem de ocupação, o quadro de remanejamento e o momento do remanejamento, cada um citando uma regra do catálogo. Nos conjuntos fechados, a regra traz a lista de modalidades e o processo a repete. A ordem de ocupação, o quadro e as ofertas tratam das mesmas modalidades.
4. **Só o quadro do processo.** O cálculo lê apenas o quadro de remanejamento do processo. A coerência desse quadro com o cadastro de modalidades é conferida por teste sobre os dados semeados, não pelo cálculo.
5. **Quem entra no cálculo.** A fonte de participantes vem da configuração publicada: as inscrições deferidas no resultado definitivo da homologação das inscrições, quando a fase existe; senão, as inscrições enviadas até o fim das inscrições, exceto as canceladas.
6. **Um só corte da nota final.** A nota final é cortada uma única vez, sobre o valor exato da conta, na precisão e pelo método do edital (UNI-REQ-0504). A precisão admite no máximo 4 casas.
7. **Registro que não muda.** Cada cálculo é um registro completo, que só recebe linhas. Calcular de novo cria outro registro e não altera o anterior. O cálculo registra as causas de cada posição e de cada eliminação.
8. **Parecer da banca.** Na fase que publica o resultado da classificação, a banca avaliadora registra, para cada inscrição, o parecer sobre aquele cálculo, com um único motivo escolhido entre os motivos cadastrados na configuração publicada. O motivo não é digitado nem vem do cálculo. *Esclarecido pela emenda de 19/12/2026 em Mais informações.*
9. **Ato de resultado.** O ato de resultado aponta para o cálculo que publica e para os pareceres conferidos. A publicação é recusada quando as entradas mudaram depois do cálculo. Recalcular antes do preliminar exige conferir os pareceres de novo.
10. **Preliminar.** O preliminar inclui as pessoas eliminadas, com o motivo cadastrado no anexo, e abre o prazo de recurso. A pessoa consulta o próprio parecer depois da divulgação.
11. **Definitivo.** O resultado definitivo é um cálculo novo, com as decisões dos recursos aplicadas. A posição de quem não recorreu pode mudar.
12. **Leitura pelo Ingresso.** O Ingresso lê o cálculo publicado por leitura direta, sem mensagem ([ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md); [ADR-0014](0014-kafka-como-bus-assincrono-inter-modulos.md), emenda de 18/12/2026).
13. **Cadastro de modalidades.** O cadastro só admite alterar nome, descrição e base legal. Modalidade nova entra por entrega do sistema.

**Pendências abertas (decisão de negócio ainda não tomada):**

- Momento do remanejamento: quais das três formas são válidas.
- Como a segunda opção de curso ocupa a vaga que sobra.
- Empate que persiste depois de todos os critérios.
- Forma de deliberação da banca sobre o parecer e efeito de eventual divergência da banca em relação ao cálculo.
- Valor comparado entre as edições do ENEM quando há Fator de Atenuação das Desigualdades de Acesso. *Resolvida pela emenda de 2026-12-24.*

A pendência sobre a origem do motivo de cada eliminação fica resolvida pelo item 8.

## Consequências

### Positivas

- O resultado publicado é reproduzível: o cálculo, o parecer e a configuração que o geraram ficam registrados.
- O preliminar e o definitivo podem ser comparados, porque nenhum cálculo é sobrescrito.
- O Ingresso lê o definitivo sem acoplamento por mensagem.
- A homologação das inscrições deixa de ser pré-condição fixa: a classificação lê a fonte que a configuração indica.

### Negativas

- Cada novo cálculo guarda o conjunto inteiro de posições, o que aumenta o volume gravado.
- Recalcular antes do preliminar obriga a conferir os pareceres de novo.
- A posição de quem não recorreu pode mudar no definitivo, o que contraria o texto atual do UNI-REQ-0280.
- O risco de pressão de memória em processos com muitos cursos, citado na ADR-0013, continua aberto: o cálculo por processo inteiro não trata do particionamento da execução.

### Neutras

- A [ADR-0013](0013-classificacao-dos-candidatos-como-servicos-de-dominio-puros.md) continua valendo: as funções seguem puras, e a camada de aplicação lê os dados antes e grava o resultado depois.

## Confirmação

- Teste de cada função pura por regra do catálogo, incluindo o corte único e a ordem de ocupação.
- Teste que compara a sequência inteira de causas de eliminação do cálculo.
- Teste sobre os dados semeados que confere a coerência entre o quadro de remanejamento e o cadastro de modalidades.
- Teste que recusa a publicação quando as entradas mudaram e quando falta parecer conferido.
- Teste de que o cálculo gravado não é alterado por um segundo cálculo e de que o Ingresso lê só o definitivo publicado.
- Teste de que a unidade proprietária que não responde pela fase não pede nem consulta o cálculo.
- Teste de que as edições são comparadas já com o Fator.

## Prós e contras das opções

### Calcular na leitura, sem registrar

- Bom, porque não grava nada.
- Ruim, porque o resultado publicado muda com o cadastro e não há prova do que foi divulgado.

### Gravar só a posição final na inscrição

- Bom, porque é simples de ler.
- Ruim, porque perde as causas e o resultado anterior.

### Cálculo como registro completo, que só recebe linhas

- Bom, porque é reproduzível e auditável.
- Ruim, porque cada cálculo ocupa mais espaço.

## Mais informações

- Emendas de 18/12/2026 que decorrem desta ADR: [0013](0013-classificacao-dos-candidatos-como-servicos-de-dominio-puros.md), [0014](0014-kafka-como-bus-assincrono-inter-modulos.md), [0056](0056-modulo-configuracao-e-read-side-via-reader.md), [0109](0109-envelope-canonico-v2-do-congelamento.md), [0113](0113-fase-x-etapa-eixo-temporal-e-eixo-de-pontuacao.md), [0115](0115-quadro-de-vagas-materializacao-derivada-congelamento-atomico.md), [0120](0120-fonte-normativa-matriz-cascata-remanejamento.md), [0144](0144-regra-de-aplicabilidade-pertence-a-modalidade.md), [0149](0149-nota-da-etapa-por-inscricao.md), [0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md), [0172](0172-esquema-json-versionado-do-documento-de-configuracao.md), [0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md) e [0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md).
- Divergências entre o portal e estas decisões, registradas aqui sem alterar nenhum requisito (decisão do líder técnico de 18/12/2026):
  - UNI-REQ-0044, 0045, 0046, 0047 e 0048 ainda tratam a classificação como «futuro».
  - UNI-REQ-0266 e 0268 põem a AC_PCD depois das cotas da lei; a definição de 17/12/2026 a põe logo depois da ampla concorrência.
  - UNI-REQ-0174 e a Emenda 4 da ADR-0149 não dizem que a comparação entre edições é feita depois da precisão.
  - UNI-REQ-0280 diz que só muda a situação de quem teve recurso deferido; no definitivo da classificação, a posição de quem não recorreu pode mudar.
  - UNI-REQ-0584 diz que a Medicina não tem lista de espera; o Edital 51/2026 tem.
  - UNI-REQ-0032 diz que as listas de classificação trazem o nome abreviado; a configuração publicada dos dois processos declara o nome completo.
  - UNI-REQ-0056 e a ADR-0120 tratam a ordem de remanejamento só das cotas, com o destino final à parte.
  - UNI-REQ-0011 e 0140 tratam o cadastro de modalidades como conjunto aberto.
  - UNI-REQ-0175 não traz o limite de casas nem a escala comum.
  - O catálogo de eliminação diz zero «em qualquer área»; o edital fala em quatro áreas e trata a Redação por nota mínima.
  - A Portaria MEC 1.127/2024 alterou de novo o art. 14 da Portaria Normativa MEC 18/2012 (mesma ordem; inclui as escolas comunitárias do campo conveniadas); os editais citam só a alteração de 2023.
  - UNI-REQ-0233 e 0339 atribuem à banca de homologação das inscrições os atos e a decisão sobre as divergências do retorno do INEP; na decisão de 18/12/2026, a importação das notas do INEP é independente da homologação e tem banca própria (Emenda 20 da ADR-0158).
  - UNI-REQ-0232 trata a eliminação de quem não é homologado; o PSR 2027 e a Medicina 2027 deixam de ter a fase de homologação das inscrições.
- Origem: [api#3920](https://github.com/unifesspa-edu-br/uniplus-api/issues/3920).

### Emenda (2026-12-19) — lugar de publicação do resultado da classificação

**Item 1.** O cálculo do processo inteiro é pedido para o item preliminar ou definitivo do edital que publicará esse cálculo. A fase ou etapa que declara esse item deve declarar o tipo de decisão `CLASSIFICACAO`. O pedido usa a versão publicada vigente, lida sob a trava do processo.

**Item 8.** No lugar que declara o item de resultado, a banca avaliadora competente registra, para cada inscrição participante, o parecer sobre o cálculo que o item publicará, com um único motivo escolhido entre os declarados para a decisão `CLASSIFICACAO` naquele lugar, na configuração publicada.

**Consequências.** O item 9 confere o cálculo e os pareceres vinculados ao item publicado. O limite da retificação segue a [ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md), Emenda 16.

### Emenda (2026-12-21) — ordem com a AC_PCD por último e remanejamento na hora

Decisão do PO (CEPS) de 21/12/2026, registrada na [api#4039](https://github.com/unifesspa-edu-br/uniplus-api/issues/4039).

**Ordem de ocupação.** No conjunto com as cotas da Lei 12.711/2012, a ampla concorrência e a AC_PCD, a ordem é AC, LI_EP, LI_PCD, LI_Q, LI_PPI, LB_EP, LB_PCD, LB_Q, LB_PPI e AC_PCD. Ela substitui a definição de 17/12/2026, que punha a AC_PCD logo depois da ampla concorrência. A ordem nova é uma versão nova da regra de ocupação do catálogo; a versão anterior permanece.

**Momento do remanejamento.** A vaga que fica sem candidato é remanejada na hora, pelo quadro do processo, antes de o cálculo passar à modalidade seguinte. Fica resolvida a pendência «Momento do remanejamento» do item «Pendências abertas»: o catálogo oferece a regra `REMANEJAMENTO_NA_HORA`; outra forma entra como regra nova, por decisão do PO.

**Item 3.** A regra do momento é exigida quando o bloco é congelado: na primeira publicação e na análise e no envio da retificação. O rascunho pode ser salvo sem ela. A exigência da regra do momento vale também no conjunto aberto (distribuição institucional). O bloco que a versão publicada já não deixa alterar, porque o resultado da classificação foi publicado ([ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md), Emenda 16), é aceito sem a regra somente quando a retificação o devolve integralmente, como foi publicado; alterado, a falta é apontada junto com a recusa da alteração.

**Versões já publicadas.** São lidas como foram publicadas: valem a ordem da época e a regra do momento que cada uma tiver declarado, inclusive nenhuma.

**Mais informações.** Deixa de existir a divergência registrada sobre os UNI-REQ-0266 e 0268: a AC_PCD volta a ser ocupada depois das cotas da lei. O UNI-REQ-0056 ainda diz «quando houver» sobre a regra do momento; o portal precisa passar a dizer que ela é obrigatória.

### Emenda (2026-12-24) — pedido, conteúdo e parecer do cálculo registrado

**Contexto.** A ADR não dizia qual unidade pede o cálculo, o que o registro guarda quando há empate nem o que identifica as entradas. Deixava aberto o valor com que se comparam as edições do ENEM. Esta emenda decide, para a [api#3930](https://github.com/unifesspa-edu-br/uniplus-api/issues/3930), quem pede e consulta o cálculo, a gravação da modalidade e o valor comparado entre as edições. Os demais itens detalham o registro já decidido nesta ADR e o UNI-REQ-0680.

**Quem pede e consulta (item 1).** O cálculo é pedido e consultado na unidade responsável pela fase que declara o item de resultado, mesmo quando ela não é a unidade proprietária do processo. Ser a unidade proprietária não basta. Pedir e consultar têm permissões separadas. Quem está inscrito no processo é recusado. O que cada permissão mostra segue a [ADR-0153](0153-projecao-por-protecao.md). A banca vê o que precisa para dar o parecer pelas regras dela, e a pessoa candidata vê o próprio resultado depois da divulgação.

**O que é registrado (item 7).**

- O cálculo que para por empate na última vaga é registrado, com as vagas e as pessoas em disputa. Ele não tem lista de espera, não recebe parecer e não pode ser publicado.
- O cálculo que não chega ao fim por falta de nota, de dado de desempate ou do curso da lista de espera não é registrado. O pedido é recusado com a relação do que falta.
- O registro guarda, por curso, as vagas sem candidato, em disputa e não calculadas. Guarda também, por edição do ENEM comparada, as regras de eliminação atingidas, a falta de resultado no INEP e a falta à Redação.
- As entradas são identificadas pela versão da configuração, pela versão do cálculo e pelos dados usados. Mudar uma fórmula muda a versão do cálculo. Pedir de novo com as entradas do último cálculo devolve o cálculo que já existe.
- A modalidade de cada pessoa e o critério que a desempatou são gravados sem cifra individual, conforme a [ADR-0121](0121-criptografia-de-dados-sensiveis-em-repouso.md), Emenda 6.

**Comparação entre edições do ENEM.** Quando a pessoa tem direito ao Fator de Atenuação das Desigualdades de Acesso, as edições são comparadas pela nota já com o Fator, cortada na precisão do edital. É a nota que classifica. Exemplo: 800,019 e 800,011 empatam em 800,01 sem o Fator; com ele, valem 920,02 e 920,01. Fica resolvida a pendência «Valor comparado entre as edições do ENEM».

**Parecer (item 8).**

- O parecer depende de cálculo que chegou ao fim, feito sobre a versão vigente e o mais recente do item e do ciclo.

**Ato de resultado (item 9).**

- A publicação é recusada quando não há cálculo, quando ele não chegou ao fim ou quando está desatualizado. No resultado preliminar, também é recusada quando falta parecer que valha.
- Depois da publicação, os pareceres que ela conferiu não mudam.

**Consequências.** A comissão vê a disputa no próprio cálculo. Toda retificação, mesmo a de uma data, exige pedir o cálculo de novo. A forma de resolver o empate continua pendente.
