---
status: "accepted"
date: "2026-12-05"
decision-makers:
  - "Tech Lead"
---

# ADR-0187: Cada convocação tem a própria habilitação

## Contexto e enunciado do problema

O UNI-REQ-0552 exige o envio do formulário de habilitação em cada chamada. O UNI-REQ-0625 permite convocar novamente a mesma inscrição em outra modalidade, conforme os itens 9.5, 9.6 e 9.14 do Edital 50/2026. A [ADR-0141](0141-respostas-da-inscricao-em-tabela.md) admite um só preenchimento por inscrição, formulário e recurso, com a versão do primeiro envio.

## Opções consideradas

- Abrir a habilitação por evento: a abertura é uma ação da pessoa candidata.
- Calcular a modalidade como resposta da inscrição: perderia a modalidade da convocação anterior.
- Guardar respostas e documentos por convocação: dificultaria o aproveitamento do que continua válido.
- Exigir unicidade por inscrição e modalidade: impediria nova convocação na mesma modalidade.
- Vincular o preenchimento à convocação, mantendo respostas e documentos vigentes por inscrição.

## Resultado da decisão

Cada convocação tem sua própria habilitação. Esta decisão emenda a [ADR-0141](0141-respostas-da-inscricao-em-tabela.md) quanto à unicidade e à versão do preenchimento de formulário de fase organizada em chamadas.

- A convocação guarda o grupo de origem da pessoa: oferta de curso e modalidade, com código e nome. A cópia é feita na criação e nunca muda; no remanejamento vale o grupo de origem (UNI-REQ-0147).
- Cada inscrição tem no máximo uma convocação ativa em cada chamada, garantida por índice único no banco. A convocação é criada somente pela chamada.
- O preenchimento de formulário de fase organizada em chamadas é ligado à convocação e guarda cópia da modalidade e da versão da chamada, conforme as [ADRs 0061](0061-referencia-cross-modulo-via-snapshot-copy.md) e [0075](0075-snapshot-do-ato-resolvido-no-instante.md). A versão não muda enquanto o preenchimento for rascunho. A unicidade do preenchimento passa a incluir a convocação.

*A Emenda 1 identifica o preenchimento pela convocação e pelo formulário.*

- O valor vigente por dado e o documento vigente por exigência continuam por inscrição. A nova convocação pede só o que muda, aproveita documento válido e mantém a aprovação anterior. Durante o período da chamada, a pessoa pode alterar resposta já enviada; o que mudou volta à análise. Termo já aceito é aceito novamente na nova convocação.

*A Emenda 1 define o prazo efetivo de cada formulário.*

- A Seleção lê a convocação por leitor do módulo Ingresso, sem evento e sem chave estrangeira entre os módulos, conforme as [ADRs 0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md) e [0056](0056-modulo-configuracao-e-read-side-via-reader.md).

## Consequências

A análise da habilitação por convocação refere a convocação e o arquivo analisado. O comprovante de envio guarda a modalidade e a versão da chamada. Formulários de outras fases não mudam.

A alteração do banco usa migration nova. A tabela de convocações está vazia, pois nenhum código grava convocações; essa condição deve ser garantida antes da migration, sem inventar modalidade para registros existentes.

*A Emenda 1 trata esta condição como estado da entrega original.*

## Emenda 1 (2026-12-12) — Preenchimento por convocação e prazo efetivo do reenvio da pré-análise

**Contexto.** Uma inscrição pode ser convocada mais de uma vez. Cada convocação tem seus próprios preenchimentos. A pré-análise pode pedir reenvio de dados de mais de um formulário, com prazos diferentes.

**Decisão.** A pré-análise é uma etapa de conferência, sem datas próprias, ligada à fase ou à etapa que produz os dados. A análise indica a etapa de conferência da qual aproveita os pedidos. Cada pedido registra o preenchimento, o campo ou a exigência, a versão recebida e o motivo. Seu prazo é o fim efetivo **daquele formulário**. Nos processos em que a fase se organiza em chamadas, a chamada da convocação fornece o período de envio, respeitado o prazo próprio do formulário. A prorrogação válida, gravada antes do fim efetivo, alcança o pedido do formulário afetado e conserva a convocação, a modalidade de origem e a versão do edital fixada no preenchimento.

O preenchimento de habilitação é identificado pela convocação e pelo código do formulário. O mesmo formulário pode ter um preenchimento em cada convocação, inclusive na mesma modalidade. A Seleção consulta a convocação pelo leitor do Ingresso, sem chave estrangeira entre os módulos. Respostas e documentos vigentes continuam por inscrição, com o histórico de cada envio e a origem da versão aceita.

A API confere o fim efetivo ao iniciar e ao confirmar o reenvio. A confirmação e o encerramento decidem sobre o mesmo estado de gravação, com o relógio oficial e o fuso institucional. O arquivo cuja recepção foi confirmada no prazo segue para verificação, ainda que a verificação termine depois. Só a substituição aceita passa a valer. Sem substituição aceita, a análise usa o valor anterior. A conclusão da pré-análise libera espaço no limite do avaliador. Se houver reenvio, o mesmo avaliador pode reabrir a mesma pré-análise para revê-lo enquanto o formulário estiver aberto, sem voltar a ocupar espaço no limite. O reenvio pedido na análise, com prazo próprio, e o reenvio pelo recurso seguem suas regras específicas.

**Consequências.** A consulta informa à pessoa candidata o fim efetivo de cada pedido. A análise autorizada vê o motivo e a marca de reenvio, com o dado vigente. O aviso é efeito do pedido, por consumidor próprio, com referência opaca e sem dado pessoal na mensagem. A prova cobre duas convocações da mesma inscrição, dois formulários com fins distintos e a disputa entre confirmação, prorrogação e encerramento.

**Referências e alcance.** Rege a [api#3713](https://github.com/unifesspa-edu-br/uniplus-api/issues/3713), usa os vínculos da [api#3701](https://github.com/unifesspa-edu-br/uniplus-api/issues/3701) e depende do período e da prorrogação da chamada da [api#2249](https://github.com/unifesspa-edu-br/uniplus-api/issues/2249). UNI-REQ-0344, 0550, 0552, 0625 e 0642–0645. [Prazo na API atual](../../src/selecao/Unifesspa.UniPlus.Selecao.Application/Services/PrazoDoFormularioResolver.cs#L20) · [Chamada atual](../../src/ingresso/Unifesspa.UniPlus.Ingresso.Domain/Entities/Chamada.cs#L15) · [Unicidade atual do preenchimento](../../src/selecao/Unifesspa.UniPlus.Selecao.Infrastructure/Persistence/Configurations/PreenchimentoDoFormularioRecordConfiguration.cs#L68)

### Complemento (2026-12-13)

**Contexto.** Na pré-análise, cada pedido acompanha o prazo do seu formulário. Uma chamada pode ser prorrogada depois de publicada e sua fila é preparada após a publicação.

**Decisão.** A pré-análise se liga à fase ou etapa produtora e usa o fim efetivo do formulário do preenchimento analisado. A fase organizada em chamadas recebe do Ingresso o período de envio da própria chamada, respeitando o prazo específico do formulário. Uma prorrogação válida e divulgada antes do fim efetivo alcança o pedido afetado e conserva chamada, modalidade e versão do edital. A API confere o prazo ao iniciar e ao confirmar. Confirmação, prorrogação e encerramento disputam o mesmo estado de gravação. Recepção confirmada no prazo pode ser verificada depois do fim. Reabrir a pré-análise exige prazo ainda aberto. A análise com data limite própria e o recurso seguem seus procedimentos.

O Ingresso fixa a versão do edital na publicação. O evento da chamada publicada materializa o encaminhamento na Seleção. A abertura do preenchimento pela pessoa continua a consultar a convocação pelo leitor do Ingresso.

**Consequências.** A consulta devolve o fim de cada pedido. A prova cobre dois formulários com prazos distintos, prorrogação de só um, duas chamadas da mesma inscrição, retificação concorrente e confirmação concorrente com o encerramento. A #2249 passa a incluir a prorrogação da mesma chamada. A ADR-0175 precisa explicitar a alteração do prazo próprio do formulário e a distinção entre prorrogação tempestiva e reabertura posterior.

Na publicação, a leitura final da versão e a retificação disputam a mesma trava do processo. Se a retificação vencer, a chamada usa a nova versão após reconferência; se a chamada vencer, conserva a anterior. O Ingresso fixa o destino de cada convocação antes de publicar a chamada, pela modalidade de origem, inclusive no remanejamento, e pela competência congelada na versão do edital. Com uma única banca elegível, o destino é direto. Em `AUTOMATICA`, o sistema percorre a lista oficial da chamada e, em cada competência, alterna as bancas elegíveis na ordem declarada no edital. Em `MANUAL`, a unidade responsável pela fase, com permissão efetiva, indica os destinos antes da publicação, com autoria e instante. O Ingresso reconfere os destinos sob a mesma trava usada pela retificação. Na ausência da declaração, aplica-se a regra cabível na versão fixada. A prorrogação conserva a versão e os destinos.

A tabela `selecao.encaminhamentos_entre_bancas` e o campo `encaminhamentosEntreBancas` entram depois do corte de 15/12/2026, na próxima mudança de banco que já precisar acontecer, sem parada só para isso. Até lá, a convocação vai direto à única banca da competência. `formaDeAtribuicaoAosAvaliadores` entra no corte, com o limite (uniplus-api#3712).

Quando cabível, o encaminhamento conserva o recorte por categoria documental; a ausência de lista de modalidades significa atender todas. A banca de recurso é resolvida segundo a competência, a configuração e os impedimentos recursais da versão fixada.

Na mesma transação da publicação, o Wolverine registra no outbox `ChamadaPublicada`, com identificadores opacos e o encaminhamento decidido. O consumidor próprio da Seleção grava o conjunto em `encaminhamentos_da_convocacao`, com FK à versão e à identidade permanente em `selecao.bancas`. Chamada e convocação são referências por valor entre módulos. O leitor do Ingresso fornece o grupo de origem gravado. A fila sinaliza processamento pendente até a gravação do conjunto. Reentrega com o mesmo conteúdo é inócua; divergência entre o evento e o registro existente é falha observável, inclusive se a chave `(convocacao_id, banca_id)` já existir.

### Complemento (2026-12-15) — envio com o cadastro em análise

Quando o formulário declara «Não» em `permiteEnviarComOCadastroEmAnalise` (ADR-0171, Emenda 10), a atribuição ativa do cadastro, a confirmação do envio e o encerramento do prazo decidem sobre o mesmo estado de gravação. A operação lê a opção na versão do edital fixada pela chamada da convocação, e não na versão vigente do processo. Com a opção em «Não», a pré-análise em andamento, reaberta ou devolvida impede o novo envio até a conclusão, sem exceção por proximidade do fim do prazo nem por saída ou substituição do avaliador. Concluída, a pessoa pode alterar e enviar tudo até o fim efetivo do formulário, enquanto nenhum avaliador da análise estiver com o cadastro. O pedido feito na análise libera só os itens pedidos, conforme o seu procedimento. A recepção de arquivo confirmada no prazo pode terminar a verificação depois, e só a substituição aceita produz efeito.

## Emenda 2 (2026-12-23) — Prorrogação da chamada

**Contexto.** A Emenda 1 trata a prorrogação válida como fato que alcança os pedidos, sem dizer quem pode adiar o envio de uma chamada, até quando e com que registro.

**Decisão.** A unidade responsável pela fase pode adiar o fim do envio da chamada, só antes de ele terminar, com motivo. Cada prorrogação fica registrada sem alteração posterior e alcança todos os convocados, sem mudar a versão do edital nem o grupo de vagas de origem. A chamada não é publicada se um formulário obrigatório da fase ficar sem prazo de envio. A prorrogação toma a trava exclusiva do processo. Quem decide pelo período da chamada, como o envio, o encerramento e a atribuição de cadastros, trava o processo antes de ler o período. A chamada publicada é um registro da fase: inicia-a no instante da publicação quando as anteriores já estão concluídas, como os demais registros, e impede a retirada dela do cronograma em qualquer caso. A Seleção a lê pelo leitor do Ingresso. A chamada não conta como avaliação iniciada.

**Consequências.** O fim do envio só pode ser adiado, nunca antecipado, e o início não muda. Encerrado o envio, não há como adiar. O formulário com data própria no edital não é alcançado pela prorrogação: a data dele só muda por retificação.

**Referências e alcance.** [api#2249](https://github.com/unifesspa-edu-br/uniplus-api/issues/2249), UNI-REQ-0344.

Nas ações sobre as bancas de uma etapa, a unidade é a definida na [ADR-0159](0159-acao-interna-da-fase-decidida-na-unidade-responsavel-pela-fase.md), Emenda 3.

## Emenda 3 (2026-12-24) — Modo de distribuição das pessoas entre as bancas

**Contexto.** O complemento de 13/12/2026 da Emenda 1 lê do edital a forma de encaminhamento entre as bancas e, na falta dela, aplica a regra da versão fixada pela chamada. O modo de distribuição organiza o trabalho das bancas e pode mudar depois de publicado o edital.

**Decisão.** A unidade responsável pela fase define, na operação das bancas, o modo de distribuição das pessoas de cada análise: automático ou manual. No automático, o sistema encaminha cada pessoa à banca confirmada e completa que tem menos pessoas candidatas da chamada e, no empate, segue a ordem das bancas no edital. No manual, a unidade indica a banca de cada pessoa. A definição exige permissão efetiva na unidade da fase ([ADR-0159](0159-acao-interna-da-fase-decidida-na-unidade-responsavel-pela-fase.md)), não cria versão do edital e é aceita com o processo já publicado. A análise é identificada como define a emenda de 2026-12-24 da [ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md).

Sem definição, vale o modo manual em todas as análises, e a consulta avisa a unidade. A análise com uma só banca segue a mesma regra.

A mudança do modo vale para quem ainda não tem banca na análise. Quem já foi encaminhado continua na mesma banca. Quando o modo passa de manual a automático, quem espera é distribuído entre as bancas confirmadas e completas. Quando passa de automático a manual, quem espera aguarda a indicação da unidade.

Cada mudança é um registro que não se altera, com autor, instante, modo anterior e modo novo. Quem define informa a revisão que leu. Se outra pessoa mudou o modo depois disso, a definição é recusada e a resposta informa o modo em vigor.

A definição trava o processo para leitura e depois a primeira banca da análise, na ordem da [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md). O encaminhamento e a indicação da banca leem o modo depois de tomar as mesmas travas, na mesma transação. Definir o modo não é ato da banca e não impede retirá-la na retificação.

Esta emenda substitui, no complemento de 13/12/2026, a declaração da forma de encaminhamento no edital, a regra aplicada na ausência dela e a previsão da tabela `selecao.encaminhamentos_entre_bancas` e do campo `encaminhamentosEntreBancas`.

**Consequências.** Mudar o modo não exige retificação. A análise sem modo definido espera a indicação da unidade. A mudança do modo não gera evento: o encaminhamento lê o modo em vigor.

**Referências e alcance.** [api#4277](https://github.com/unifesspa-edu-br/uniplus-api/issues/4277), [api#4271](https://github.com/unifesspa-edu-br/uniplus-api/issues/4271) e [api#3711](https://github.com/unifesspa-edu-br/uniplus-api/issues/3711); UNI-REQ-0651.

## Emenda 4 (2026-12-24) — A pessoa vai às bancas quando conclui o envio

**Contexto.** Antes, a banca de cada pessoa era definida na publicação da chamada, quando ainda não se sabe quem vai enviar os documentos.

**Decisão.**

1. A pessoa vai às bancas quando conclui o envio, isto é, quando enviou todos os formulários obrigatórios.
2. Em cada análise por que passa, ela vai a uma só banca, entre as confirmadas e completas que atendem à modalidade dela.
3. Quem define a banca é o modo que a unidade configurou na operação das bancas, mesmo quando só há uma banca: no automático, o sistema encaminha à que tem menos pessoas candidatas da chamada e, no empate, segue a ordem do edital; no manual, a unidade indica. Sem definição, vale o manual.
4. Enviar de novo não muda a banca.
5. Se nenhuma banca estiver pronta, o envio vale e a pessoa espera. Quando uma banca fica pronta, ela passa a receber pessoas pela regra do item 3. Quem já está em outra banca não muda.
6. A banca só começa antes do fim do prazo se ela tiver configuração que permita isso, bloqueando novos envios. Em geral, só a pré-análise.
7. A publicação da chamada não define a banca de ninguém. Se faltar banca ou ela estiver incompleta, o sistema avisa a unidade, e a chamada é publicada.

**Consequências.** Uma falha no encaminhamento não desfaz o envio, e o sistema tenta de novo sem repetir o encaminhamento.

## Emenda 5 (2026-12-24) — sigilo da banca de destino

A banca de destino de uma convocação é dado sensível. A banca só é lida por quem tem permissão efetiva e designação nela e por quem tem a permissão de indicar a banca, na unidade responsável pela fase; a indicação de falta de banca, por quem tem permissão para dados sensíveis na consulta da proposta.

A chamada fixa a versão do edital, mas não a lista de conferência escolhida pela unidade ([ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md)).

*Acrescentado em 2026-12-26:* Quem tem a permissão de agendar as sessões, na unidade que cuida das bancas, também lê a banca das pessoas encaminhadas a ela.

## Emenda 6 (2026-12-24) — entrevista marcada quando a pessoa conclui o envio

**Contexto.** Escolher a banca sem olhar a agenda pode mandar a pessoa a uma banca sem horário, havendo outra livre.

**Decisão.** Na análise em modo automático cuja banca faz entrevista por videoconferência, o sistema define a banca e o horário juntos, quando a pessoa conclui o envio. Ele marca o primeiro horário livre entre as bancas confirmadas e completas que atendem à modalidade dela. Se mais de uma banca tem esse horário, vai para a que tem menos pessoas candidatas da chamada e, no empate, segue a ordem do edital. Sem horário livre, o envio vale, a pessoa espera sem banca e aparece para a unidade como «sem horário».

Nessas análises, esta regra vale no lugar da forma de escolher a banca prevista na emenda do modo de distribuição. Nas demais, nada muda.

**Consequências.** O encaminhamento e a entrevista são gravados juntos. A análise sem duração de entrevista informada e a banca sem horários cadastrados não recebem pessoas no automático. Uma falha não desfaz o envio, e o sistema tenta de novo sem repetir a marcação.

## Emenda 7 (2026-12-26) — o modo de distribuição vale também para o recurso

**Contexto.** A Emenda 3 define o modo de distribuição das pessoas entre as bancas de cada análise. O recurso contra essa análise também precisa ir a uma banca.

**Decisão.** O modo definido para a análise vale também para o recurso contra ela. Sem definição, vale o manual. A unidade não define um modo separado para o recurso, e a tela em que ela escolhe o modo informa isso.

A mudança do modo vale para o recurso que ainda não tem banca. Quando o modo passa de manual a automático, o sistema distribui os que esperam. Quando passa de automático a manual, eles aguardam a indicação da unidade. O encaminhamento e a indicação leem o modo depois de tomar as travas da Emenda 3. A escolha da banca segue a [ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md), Emenda 26.

**Consequências.** Quem escolhe o modo manual assume também a indicação da banca de cada recurso.

**Referências.** UNI-REQ-0474 e 0651. [api#4205](https://github.com/unifesspa-edu-br/uniplus-api/issues/4205).

## Emenda 8 (2027-01-01) — Devolução da pré-análise concluída

**Contexto.** A Emenda 1 trata da reabertura da pré-análise pelo próprio avaliador, para rever o reenvio. Ela não diz até quando a pré-análise concluída pode ser devolvida nem se o cadastro devolvido conta no limite. A banca de pré-análise não exige presidência.

**Decisão.** A presidência ou o vice-presidente da banca de análise que usa a pré-análise, com designação vigente, pode devolvê-la depois de concluída, com justificativa. A devolução exige prazo de envio ainda aberto. Se a pré-análise confere mais de um formulário, vale o fim efetivo mais tardio entre eles. Esse fim serve só para aceitar a devolução: o reenvio de cada item continua a seguir o prazo do próprio formulário. Depois de publicado o resultado da banca de análise, a devolução é recusada, mesmo com o prazo aberto.

O cadastro devolvido volta a estar sob análise e conta no limite de quem fica com ele. A reabertura que não ocupa espaço no limite, prevista na Emenda 1, é só a do avaliador que revê o reenvio.

A banca de análise ou a de pré-análise encerrada pela unidade impede a devolução. O limite de cadastros de quem fica com a pré-análise, mesmo cheio, não a impede.

**Consequências.** Encerrado o prazo de todos os formulários conferidos, a pré-análise não volta a ser aberta, nem por reabertura nem por devolução. A conclusão anterior continua guardada. A prova cobre dois formulários com fins diferentes, a devolução depois do prazo, a devolução depois do resultado publicado e a contagem do cadastro devolvido no limite.

**Referências e alcance.** [api#3715](https://github.com/unifesspa-edu-br/uniplus-api/issues/3715), UNI-REQ-0642, 0643, 0645, 0646 e 0647. A autoridade do vice-presidente segue a [ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md).
