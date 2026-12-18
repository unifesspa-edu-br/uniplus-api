---
status: "accepted"
date: "2026-11-29"
decision-makers:
  - "Tech Lead"
consulted:
  - "CEPS (dono do processo)"
informed:
  - "Equipe Seleção"
  - "Equipe Configuração"
  - "Equipe Frontend"
---

# ADR-0181: Data de referência por fase e idade e maioridade de cada membro da composição familiar calculadas pelo sistema

## Contexto e enunciado do problema

O sistema calcula dados a partir de datas, como a idade da pessoa candidata, sempre numa data de referência congelada na publicação, sem usar o relógio (ADR-0111). Hoje há uma única data por processo, declarada como fim das inscrições, início ou fim de uma fase, ou data específica.

A habilitação de Medicina 2027 pede documentos de renda só das pessoas da composição familiar que têm 18 anos ou mais. A pessoa responsável pelo produto decidiu em 29/11/2026 que isso se calcula pela data de nascimento informada, e não por uma pergunta "é maior de idade". A habilitação acontece meses depois da inscrição, e a idade que importa é a da data da habilitação. Com uma data só por processo, a idade na habilitação usaria a data da inscrição. E ainda não existe dado calculado por membro de grupo repetível.

## Drivers da decisão

- O que varia entre processos e fases é configuração; o que a lei fixa não se configura.
- A idade e a maioridade vêm da data de nascimento, nunca de declaração nem de valor enviado pela tela.
- A execução decide pela versão congelada e pelo valor gravado, e nunca resolve sozinha qual data usar.
- A habilitação não altera dados da inscrição.
- A data de nascimento só entra em regra configurada por meio de dado calculado (ADR-0136).

## Opções consideradas

- Manter a data única do processo.
- Cada dado calculado declara a sua data.
- Cada fase pode declarar a sua data, e a do processo vale para a fase que não declara.
- Para o membro: só a pergunta "é maior de idade"; só a idade em anos; idade em anos e maioridade, ambas calculadas.

## Resultado da decisão

**Escolhida:** data de referência por fase, com a do processo valendo na falta da da fase; idade em anos e maioridade de cada membro calculadas pelo sistema e gravadas.

- **Data da fase.** Cada fase pode declarar a sua data de referência, nas mesmas formas da data do processo. A fase que não declara usa a do processo. A data pertence à fase e sai com ela.
- **Qual data cada dado usa.** Um dado calculado a partir de data usa a data da fase em que fica conhecido no processo, a mesma fase que já decide se uma exigência pode citá-lo (UNI-REQ-0144). Como cada dado tem um único formulário que o produz (ADR-0171), cada dado tem uma única data num processo.
- **Congelamento.** Um dado calculado a partir de data só existe no processo quando alguma parte da configuração o cita (regra, exigência, condição ou desempate). Para cada dado citado, a versão publicada guarda a data concreta e a fase de que ela veio, e a falta da data recusa a publicação. O dado que nada cita não é calculado, não é gravado e não pede data. Não há data padrão do sistema, e o cálculo nunca usa o relógio. A data muda só por retificação.
- **Publicação.** Cada dado citado precisa de uma data que se resolva. A falta é recusada uma vez por data, junto com as demais causas da configuração (ADR-0174). Os códigos de erro da data de referência continuam os mesmos.
- **Idade do membro (`IDADE_MEMBRO_FAMILIA`).** Dado de sistema, em anos completos, de escopo membro, calculado pela data de nascimento do membro (`DATA_NASCIMENTO_MEMBRO_FAMILIA`) na data de referência da fase em que fica conhecido. Na ocorrência da própria pessoa candidata, usa a data de nascimento do conjunto básico, lida e não copiada. Sem data de nascimento, é indeterminada. A idade mínima de uma regra que cita a idade é condição configurada, como "60 ou mais".
- **Maioridade do membro (`MAIOR_IDADE_MEMBRO_FAMILIA`).** Dado de sistema, sim ou não, de escopo membro: sim quando a idade calculada é 18 anos ou mais. O limite é fixo, porque é o da lei (Código Civil, art. 5º: a menoridade cessa aos 18 anos completos), e não se configura. O dado mede a idade. A emancipação, por enquanto, não entra: aguarda a decisão da pessoa responsável pelo produto e pode gerar emenda a esta ADR. Sem data de nascimento, é indeterminado.
- **A pergunta "é maior de idade" sai** do catálogo e dos formulários. Quem precisa da maioridade cita o dado calculado.
- **Gravação.** Os dados citados são gravados como respostas de origem `CALCULADA`, com a data de referência usada no cálculo (ADR-0141), no envio do formulário que coleta as dependências deles, em qualquer fase; a idade e a maioridade, quando citadas, no envio do formulário que coleta a data de nascimento. A API calcula e grava; o valor desses dados nunca vem da tela.
- **Sem novo cálculo depois do envio.** A idade e a maioridade gravadas não são calculadas de novo, nem por retificação da data de referência, nem pela passagem do tempo. A exceção é a mudança da data de nascimento, por novo envio da inscrição (ADR-0141) ou por correção autorizada. Nesse caso, a idade e a maioridade são calculadas de novo **com a mesma data de referência gravada**, no mesmo ato. O histórico das respostas registra a data de nascimento e cada dado calculado cujo valor mudou; o que não mudou não gera registro (ADR-0141).
- **Dado que passa a ser citado depois do envio** (decisão do líder técnico, 29/11/2026). Quando uma retificação passa a citar um dado calculado a partir de data de um formulário já enviado, o dado é calculado e gravado na primeira vez que a regra nova precisar dele, em cada inscrição que já enviou o formulário. O cálculo usa as respostas de que o dado depende, já gravadas (na idade e na maioridade, a data de nascimento), e a data congelada na versão que passou a citar o dado, nunca o relógio, e grava a resposta `CALCULADA` com essa data de referência. É o primeiro cálculo do dado, e não um novo cálculo: a regra de não recalcular depois do envio continua valendo.
- **A habilitação não altera a inscrição.** A idade da candidata calculada na inscrição e a idade da ocorrência dela na composição familiar são dados distintos, cada um com o seu código e a sua data.
- **Proteção.** A data de nascimento do membro, a idade e a maioridade são dados pessoais de terceiro, sem cifra individual (ADR-0136, emenda de 2026-10-10). A idade e a maioridade nunca ficam menos protegidas que a data de que vêm. A finalidade e a hipótese legal passam pela aprovação da proteção de dados antes da publicação (UNI-REQ-0205). Nenhuma mensagem de erro nem registro técnico traz data, idade ou maioridade.

## Consequências

### Positivas

- Cada fase avalia a idade na data que o edital fixa para ela, sem código por fase.
- A maioridade deixa de depender de declaração e segue a lei.
- A execução e a classificação leem o valor gravado; o resultado não muda com o tempo nem com uma retificação posterior ao envio.

### Negativas

- A versão congelada, o formulário apresentado à tela e o contexto da execução passam de uma data a um conjunto de datas por dado. Os processos de homologação são recriados.
- A tela repete o cálculo para mostrar e esconder campos; a API calcula de novo no envio e não aceita o valor da tela.
- A data de referência guardada na versão publicada entra até 01/12/2026, antes da primeira produção. A coluna da data de referência na tabela de respostas entra na `Inicial` gerada de novo antes de 02/12/2026 (ADR-0141).

### Neutras

- O documento de configuração continua na versão 1: a data da fase é propriedade opcional nova.
- O critério de pessoa idosa usa a data da FAIXA_ETARIA.

## Confirmação

- Teste de domínio: a fase com data própria usa a sua; a sem data usa a do processo; a data que cita fase fora do cronograma é recusada na gravação e na publicação.
- Teste da publicação: cada causa é recusada; duas causas independentes vêm juntas, na ordem da família e da fase; a falta da data usada por dois dados sai uma vez.
- Teste da versão congelada: cada dado citado aparece com a data e a fase de que veio; o dado que nada cita não aparece.
- Teste de processo sem regra de idade: o processo que coleta a data de nascimento, não cita idade nem maioridade e não declara data de referência é publicado, e nenhuma idade é calculada nem gravada.
- Teste do cálculo: véspera, dia e dia seguinte ao aniversário de 18 anos, para idade e maioridade; sem data de nascimento; na ocorrência da pessoa candidata.
- Teste de gravação: o envio grava a idade e a maioridade como `CALCULADA`, com a data de referência; o valor enviado pela tela não é aceito.
- Teste sem novo cálculo: uma retificação da data de referência depois do envio não muda os valores gravados.
- Teste de dado citado por retificação depois do envio: na inscrição que já enviou o formulário, o dado é calculado e gravado na primeira vez que a regra nova precisa dele, com a data de nascimento gravada e a data congelada na versão da retificação; com o relógio em outra data, o resultado é o mesmo; a segunda leitura usa o valor gravado.
- Teste de correção e de novo envio: mudar a data de nascimento, por correção autorizada ou por novo envio da inscrição, recalcula a idade e a maioridade com a data de referência gravada, e o histórico registra a data de nascimento e cada dado calculado cujo valor mudou; a idade ou a maioridade que não mudou não gera registro; preparar ou retirar arquivo não recalcula esses dados.
- Teste por membro: a exigência que cita a maioridade vale para o membro de 18 anos e não para o de 17.
- Teste de registro técnico: nenhum componente registra data de nascimento, idade ou maioridade.

## Mais informações

- **Emenda à ADR-0136:** os dados de sistema ganham `DATA_NASCIMENTO_MEMBRO_FAMILIA`, `IDADE_MEMBRO_FAMILIA` e `MAIOR_IDADE_MEMBRO_FAMILIA`; a data entra em regra só por meio de dado calculado relativo à data da fase em que fica conhecido.
- **Emenda à ADR-0111:** a data congelada passa a ser uma por dado calculado a partir de data que a configuração cita, a da fase em que ele fica conhecido. Sem data, a publicação é recusada.
- **Emenda à ADR-0138:** a regra de um subitem pode citar o dado calculado da mesma ocorrência quando as dependências dele são subitens anteriores ou dados da pessoa candidata.
- Ajuste da api#2688: no lugar da pergunta, os dois dados calculados; os dados de fonte de renda também terminam em `_MEMBRO_FAMILIA`.
- UNI-REQ-0075, 0143, 0144, 0146, 0151, 0205 e os requisitos da composição familiar e da idade.
- ADR-0111, ADR-0136, ADR-0138, ADR-0141, ADR-0171, ADR-0172 e ADR-0174.

## Emenda (2026-11-30) — onde entra a coluna da data de referência

A produção sobe de banco novo em 02/12/2026, e até lá a `Inicial` pode ser gerada de novo (ADR-0170).

- **Decisão.** A coluna `data_de_referencia` e a estrutura de respostas da ADR-0141 entram na `Inicial` gerada antes de 02/12/2026, e não numa migration somada.
- **Consequência.** Nenhuma migration a somar para a estrutura de respostas. Os históricos da ADR-0141 entram depois, numa migration somada.

## Emenda (2026-11-30) — de que formulário é a resposta calculada

Toda resposta `CALCULADA`, venha ou não de data, pertence ao preenchimento de um formulário tirado da versão publicada. É o formulário que, na fase em que o dado fica conhecido (UNI-REQ-0144), coleta uma das dependências dele, direta ou pela cadeia de dados calculados, contadas as derivações de todas as ofertas do processo. Se mais de um formulário da inscrição se encaixa, vale o de menor código, porque eles são enviados juntos. Se nenhuma dependência é coletada, vale o formulário da inscrição que produz o CPF, que a publicação sempre garante. O formulário dono de cada dado calculado é resolvido na publicação, com o catálogo, pela mesma regra que decide em que fase o dado fica conhecido, e fica guardado na versão publicada; o envio só o lê. O caso de mais de um formulário de fase posterior enviado em separado fica para a decisão do envio de formulário de fase posterior (api#2212).

## Emenda (2026-12-02) — idade na data do envio

Por decisão do líder técnico de 02/12/2026, o catálogo ganha o dado calculado `IDADE_NA_DATA_DO_ENVIO`: os anos completos da data de nascimento até o dia do envio, no fuso do período de inscrição. No rascunho, vale o dia do salvamento ou o da leitura. No primeiro envio, vale o dia do envio, gravado como data de referência da resposta calculada (ADR-0141). No novo envio e na correção autorizada, vale o dia gravado no primeiro envio, também quando a data de nascimento muda. O dado não depende da data de referência do processo: citá-lo não exige data na publicação, e ele não entra na lista dos dados que dependem de data. A conta de anos completos é a mesma da `FAIXA_ETARIA`, numa função só; o nascido em 29 de fevereiro completa anos em 28 de fevereiro no ano que não é bissexto, como nas datas-limite. A `FAIXA_ETARIA` não muda.

## Emenda (2026-12-14) — novo envio e arquivos preparados

Para alinhar o recálculo ao modo de alteração da inscrição, depois do primeiro envio a data de nascimento só muda por novo envio aceito ou por correção autorizada. Preparar ou retirar arquivo não muda respostas nem recalcula idade ou maioridade. No ato que altera a data, o recálculo conserva a data de referência gravada e o histórico registra somente os valores que mudaram, conforme a [ADR-0141](0141-respostas-da-inscricao-em-tabela.md).

## Emenda (2026-12-18) — dado calculado introduzido por retificação

Quando uma retificação introduz um dado calculado para inscrição já enviada, o primeiro ato bem-sucedido que precisa dele o grava sob a trava com a data daquela retificação, conservada nas correções seguintes. Na apuração da homologação, o dado citado pelo enquadramento da condição (UNI-REQ-0265) que a inscrição ainda não gravou é calculado com a data de referência da primeira versão divulgada, a partir da versão fixada da inscrição, que traz o dado; a gravação avança a revisão da inscrição, e quem perde a disputa para outro escritor não grava. A idade na data do envio que a inscrição não gravou fica indeterminada, porque o dia do envio não se reconstrói depois.
