---
status: "accepted"
date: "2026-08-11"
decision-makers:
  - "Tech Lead"
  - "Product Owner"
consulted:
  - "CEPS"
informed:
  - "Equipe Seleção"
  - "Equipe Plataforma"
---

# ADR-0123: Tipos de etapa configuráveis

## Contexto e enunciado do problema

`AvaliadorConformidadeLegal.AvaliarEtapaObrigatoria` comparava `EtapaProcesso.Nome`
— texto livre editável pelo administrador — contra `PredicadoObrigatoriedade
.EtapaObrigatoria.TipoEtapaCodigo`. Uma edição de rótulo podia alterar
indevidamente o resultado de conformidade legal, e duas etapas com o mesmo
propósito institucional (ex. "Prova Objetiva" e "1ª Fase — Prova") não tinham
identidade estável em comum. O enum `TipoEtapa` que a comparação deveria ter
usado estava órfão: declarado, nunca referenciado como tipo em nenhum lugar do
código.

## Drivers da decisão

- Fazer a conformidade legal depender de identidade estável, não de rótulo editorial.
- Permitir manutenção administrativa do vocabulário de tipos de etapa sem release.
- Manter a dependência cross-módulo como leitura por contrato, sem FK entre schemas.
- Não construir camada de compatibilidade para dado que não existe: o sistema não
  está em produção em nenhum ambiente.

## Opções consideradas

- Promover o enum `TipoEtapa` a entidade dentro do próprio módulo Seleção.
- Manter os tipos em Configuração, consumir por reader e congelar cópia por valor
  — mesmo padrão já estabelecido para `TipoProcesso` (ADR-0122).
- Vincular `EtapaProcesso` a `TipoFase` (também em Configuração) em vez de um
  cadastro próprio.

## Resultado da decisão

**Escolhida:** "Manter os tipos em Configuração, consumir por reader e congelar
cópia por valor", pelo mesmo motivo da ADR-0122 — separa a administração do
vocabulário da configuração do processo, sem acoplamento de banco, e mantém a
evidência histórica autocontida. A opção de vincular a `TipoFase` foi
descartada porque fase é estrutura **temporal** (o eixo do cronograma) e etapa é
componente **pontuável** (peso, caráter, nota mínima) — grandezas distintas
(ADR-0113).

*A Emenda 4 admite também etapa de conferência.*

`TipoEtapa` passa a ser cadastro de Configuração, com `Codigo`, `Nome`, descrição
opcional e `Ativo`. Apenas `plataforma-admin` pode criar, atualizar ou desativar.
O código é imutável e único inclusive entre itens desativados, comparado com
`StringComparison.Ordinal`. Diferente de `TipoProcesso`, não há token reservado
equivalente a `TODOS_OS_TIPOS` (ADR-0122, Emenda 1): todo predicado
`EtapaObrigatoria` referencia um tipo específico, nunca uma aplicabilidade universal. A leitura pública lista e obtém
somente itens ativos.

Toda definição de etapa (`DefinirEtapasCommand`) passa a exigir
`tipoEtapaOrigemId`. O handler resolve um item ativo por `ITipoEtapaReader` e
`EtapaProcesso` persiste, sem FK cross-schema, o snapshot `{origemId, codigo,
nome}` — campo **obrigatório desde a primeira migration**, sem coluna nullable
transitória: ao contrário da migração de `TipoProcesso` (enum fechado de 8
valores com mapeamento determinístico), não havia dado legado real a
preservar — o enum `TipoEtapa` nunca esteve vinculado a nenhuma linha de
`EtapaProcesso`, e o sistema não tem certame publicado em ambiente nenhum.
`AvaliarEtapaObrigatoria` passa a comparar `EtapaProcesso.TipoEtapa.Codigo`
contra `PredicadoObrigatoriedade.EtapaObrigatoria.TipoEtapaCodigo`, nunca mais o
rótulo editorial. `ObrigatoriedadeLegal` com esse predicado tem validação de
pertença a um tipo ativo no handler, na criação e na atualização; depois de
gravada, a regra guarda seu código, e a avaliação usa exclusivamente o snapshot
da etapa, não a configuração atual.

O envelope no formato padrão avança de `0.0.7` para `0.0.8`: cada item do bloco `etapas`
ganha o snapshot aninhado `tipoEtapa` (mesmo shape do bloco de topo
`tipoProcesso`), sem criar novo bloco (permanecem 24). Sem produção em nenhum
ambiente, o avanço não cria decodificador de compatibilidade retroativa — mesma
política já aplicada ao bump anterior (0.0.6→0.0.7, ADR-0122): fixture nova,
`0.0.7` deixa de ser reconhecida.

O enum `TipoEtapa.cs`, órfão, é removido no mesmo incremento. A suíte
`AvaliadorEtapaObrigatoriaTests` verifica que a avaliação usa o código do tipo
congelado e independe de `EtapaProcesso.Nome`.

Esta decisão emenda a ADR-0056 quanto à residência de `TipoEtapa` e emenda a
ADR-0114 quanto à comparação de `EtapaObrigatoria`. Ela não altera a decisão
temporal do ruleset da ADR-0114.

## Consequências

### Positivas

- A conformidade legal por etapa obrigatória deixa de depender do texto digitado
  pelo administrador no rótulo editorial da etapa.
- Novos tipos de etapa não exigem alteração de enum nem deploy para existir na API.
- Desativar um tipo bloqueia novos vínculos, preservando referências e provas
  já congeladas.

### Negativas

- A definição de etapas e a manutenção de `ObrigatoriedadeLegal` com predicado
  `EtapaObrigatoria` fazem leitura cross-módulo adicional.
- O snapshot obrigatório sem fase de transição significa que qualquer banco local
  ou de homologação com dado incompatível com o novo schema precisa ser recriado
  ao adotar esta mudança — aceitável apenas porque não há produção.

### Neutras

- Os sete códigos legados (`PROVA_OBJETIVA`, `REDACAO`, `ENTREVISTA`,
  `ANALISE_HISTORICO`, `BANCA_HETEROIDENTIFICACAO`, `ANALISE_DOCUMENTAL`,
  `NOTA_ENEM`) são seed inicial, sem proteção especial contra desativação —
  mesmo tratamento dado aos oito códigos legados de `TipoProcesso` (ADR-0122).

## Confirmação

- Testes de API provam GET público ativo e escritas restritas a `plataforma-admin`.
- Testes de handler recusam tipo inexistente ou inativo, tanto na definição de
  etapa quanto na criação/atualização de `ObrigatoriedadeLegal`.
- Testes do avaliador provam que o rótulo editorial não interfere na conformidade
  e que nome igual ao código não substitui a identidade do tipo.
- Fitness function trava a recriação do enum e o retorno da comparação por nome.
- Round-trip do envelope `0.0.8` exige e preserva o bloco `etapas[].tipoEtapa`.

## Emenda 1 (2026-09-23) — sinalizadores do tipo congelados no snapshot

O snapshot deixa de ser `{origemId, codigo, nome}`: passa a congelar também
`admitePontuacao` e `admiteEliminacao`, os sinalizadores com que o cadastro de
tipos declara que caráter de etapa cada tipo admite. Até aqui eles eram lidos
do cadastro vivo a cada gravação que mexesse no caráter, a única exceção ao
snapshot-copy (ADR-0061) nesta configuração. Não havia decisão registrada a
favor da leitura ao vivo — só comentários de código, corrigidos junto.

*A Emenda 4 acrescenta o sinalizador `admiteConferencia`.*

**Quando os sinalizadores mudam.** A identidade do tipo congelado (origem,
código, nome) continua mudando só quando o vínculo muda. Os sinalizadores são
regravados também quando o caráter **desta** etapa muda, que é quando a
gravação já lê o tipo para conferir o caráter — com o valor lido, e com
código e nome copiados do snapshot anterior, nunca do cadastro. A regravação é
decidida por etapa, nunca pelo cache de tipos da gravação, que é compartilhado:
editar uma etapa não refresca o snapshot de outra do mesmo tipo. Vínculo e
caráter inalterados continuam sem leitura do cadastro.

**Tipo desativado.** Com o vínculo inalterado e o tipo desde então desativado,
a troca de caráter passa a ser conferida contra o snapshot, em vez de seguir
sem conferência; a recusa por tipo inativo continua dispensada nesse caso.

**Sem espelho na restauração.** A reposição de uma configuração congelada não
confere o caráter: o envelope devolve o par caráter e sinalizadores tal como
foi conferido ao congelar, e conferi-lo contra o cadastro de hoje, que pode
ter estreitado o tipo desde então, recusaria o descarte de uma retificação.

**Efeito colateral aceito.** Duas etapas do mesmo tipo, definidas em momentos
diferentes, podem congelar sinalizadores distintos. Nada compara os
sinalizadores entre etapas, então nenhuma invariante quebra.

**Envelope e leitura.** `etapas[].tipoEtapa` ganha `admitePontuacao` e
`admiteEliminacao` sob a mesma versão `0.0.21`, como trem de mudanças. O DTO
de leitura não os expõe; o contrato OpenAPI não muda. O round-trip do bloco,
exigido na Confirmação, passa a cobrir os cinco campos do snapshot.

## Emenda 2 (2026-09-24) — origem da nota no ENEM como atributo do tipo

O Seleção reconhecia a etapa de nota do ENEM pelo código `NOTA_ENEM`, escrito no próprio
módulo: era o único comportamento chaveado por código de tipo de etapa, e contrariava a
decisão original de que o vocabulário de tipos vive no cadastro, sem código-fonte a
acompanhar cada tipo. O tipo de etapa passa a declarar no cadastro que a nota das suas
etapas vem do ENEM, e é esse atributo, congelado no snapshot, que o Seleção consulta. O
Seleção deixa de nomear qualquer código de tipo de etapa, e a fitness function trava a
volta da classe `TipoEtapaCodigo` e do literal `NOTA_ENEM`; outro código de tipo escrito
no Seleção fica a cargo da revisão.

**Identidade, não sinalizador.** O atributo segue a regra da identidade (origem, código,
nome), não a dos sinalizadores da Emenda 1: vem só da carga do cadastro, nenhuma escrita
da API o define ou altera, e o snapshot o congela junto com a identidade. Muda só quando o
vínculo da etapa muda; a regravação dos sinalizadores por troca de caráter o preserva.
Diferente dos sinalizadores, ele não restringe o que pode ser declarado: diz o que o tipo
é, como o código.

**Coerência com a pontuação.** A etapa de nota do ENEM compõe a média, então o tipo com
esse atributo precisa admitir pontuação. O cadastro recusa tirar a pontuação desse tipo, e
o banco carrega essa garantia num CHECK. O cadastro também recusa desativá-lo, o que
deixaria a etapa inconfigurável; essa recusa é só do domínio. Isso emenda a consequência
neutra de que os tipos semeados não têm proteção especial contra desativação: o tipo com
nota do ENEM passa a ter. O snapshot recusa o atributo sem pontuação, e o decodificador do envelope, por
consequência, recusa o envelope incoerente.

**Envelope, leitura e dado existente.** `etapas[].tipoEtapa` ganha o atributo sob a mesma
versão `0.0.21`, no trem de mudanças. A leitura do cadastro o expõe, para o wizard poder
tratar a etapa de nota do ENEM sem conhecer o código. As etapas congeladas antes desta
emenda ficam sem o atributo e deixam de declarar nota do ENEM: sem produção, nada a
preservar.

## Emenda 3 (2026-11-17) — no documento de configuração, os atributos do tipo de etapa são resolvidos ao ler

O documento de configuração ([ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md)) cita o tipo de etapa só pelo código e não tem gravação por dimensão. Salvar o rascunho guarda o documento sem ler o cadastro. Por isso a cópia na gravação da Emenda 1 não se aplica a ele. Os sinalizadores (`admitePontuacao`, `admiteEliminacao`) e o atributo de nota do ENEM da Emenda 2 não são gravados no rascunho. São resolvidos pelo código, junto com a identidade, na leitura única dos cadastros que a conferência faz num só instante ([ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md) §2). Isso vale no diagnóstico, na exportação e no congelamento. O caráter é conferido contra os valores dessa leitura, e a publicação os congela na versão. Dali em diante, a avaliação usa só a versão congelada.

**Retificação.** Na retificação, o código igual ao já congelado herda a cópia congelada, sinalizadores incluídos ([ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md) § Resolução). O caráter declarado é conferido contra essa cópia, mesmo se o tipo tiver sido estreitado ou desativado depois. Só o código novo ou trocado lê o cadastro.

**O que permanece.** Valem a identidade estável do tipo, a comparação da conformidade pelo código congelado, a recusa do tipo inexistente ou inativo e a coerência entre nota do ENEM e pontuação. A Emenda 1 vale para a gravação por dimensão do rascunho ([ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md) §4) enquanto essa via existir; ao retirar a via, a entrega que a retira registra que a Emenda 1 deixa de valer para a gravação. O parágrafo "Sem espelho na restauração" da Emenda 1 fica sem objeto, porque a reposição deixou de existir.

**Derivados só de leitura.** O documento pode trazer os sinalizadores e os demais derivados do tipo de etapa, da fase e do ramo por modalidade como propriedades `readOnly` opcionais. A exportação os preenche com a leitura do instante, ou com a versão congelada quando o processo está publicado, e a importação os ignora. O que vale é o código. Um derivado divergente no documento enviado nunca causa recusa e nunca altera a conferência.

## Mais informações

- UNI-REQ-0015, UNI-REQ-0087 — requisitos de produto relacionados.
- ADR-0056 — Configuração e readers cross-módulo.
- ADR-0061 — referência cross-módulo por snapshot-copy.
- ADR-0109 — envelope no formato padrão do congelamento.
- ADR-0113 — fase × etapa: eixo temporal e eixo de pontuação.
- ADR-0114 — ruleset de conformidade legal.
- ADR-0122 — tipos de processo seletivo configuráveis (precedente estrutural direto).

## Emenda 4 (2026-12-12) — Caráter Conferência

**Contexto.** A pré-análise confere o que a pessoa candidata enviou durante o prazo do formulário e pode pedir correção. Os três caracteres existentes exigem pontuação, eliminação ou ambas.

**Decisão.** A etapa admite o quarto caráter `CONFERENCIA`, com o nome **Conferência** e a descrição «Confere o que a pessoa candidata enviou e pode pedir correção; não pontua nem elimina.» O tipo de etapa declara explicitamente se admite esse caráter. Um tipo pode admitir conferência sem admitir pontuação ou eliminação. A etapa com esse caráter só confere e solicita correção. Fica sem nota, eliminação, deferimento, indeferimento, parecer ou consequência. A etapa de pré-análise tem bancas próprias, com a função **Confere e pede reenvio, sem decidir**, e recebe a unidade da fase responsável. O comportamento decorre da capacidade copiada do tipo, do caráter e da função da banca. Esta cláusula emenda também a descrição de etapa da ADR-0113.

A cópia dos sinalizadores na gravação por dimensão e a resolução dos atributos no rascunho por documento seguem a Emenda 3 desta ADR, inclusive na retificação e no congelamento. Sinalizadores enviados pelo autor são ignorados; os campos que os exibem na exportação são somente leitura.

**Consequências.** Cadastro, restrições do banco, domínio e leitura da versão congelada passam a aceitar `CONFERENCIA`. Os outros caracteres e a exigência de pontuação para o tipo cuja nota vem do ENEM conservam seu sentido. A prova cobre também a publicação direta do rascunho por documento e a retificação com mudança apenas de caráter.

**Referências e alcance.** Rege a [api#3701](https://github.com/unifesspa-edu-br/uniplus-api/issues/3701), em conjunto com UNI-REQ-0246 e 0642 e ADRs-0061, 0113, 0172, 0175 e 0190. A gravação por dimensão já usa essa distinção. A via por documento hoje lê e materializa de outro modo. [Caráter atual](/home/jeferson/Projects/workspaces/uniplus/repositories/uniplus-api/src/selecao/Unifesspa.UniPlus.Selecao.Domain/Enums/CaraterEtapa.cs:11) · [Cópia na gravação por dimensão](/home/jeferson/Projects/workspaces/uniplus/repositories/uniplus-api/src/selecao/Unifesspa.UniPlus.Selecao.Application/Commands/ProcessosSeletivos/MontagemDasEtapas.cs:97) · [Leitura por documento](/home/jeferson/Projects/workspaces/uniplus/repositories/uniplus-api/src/selecao/Unifesspa.UniPlus.Selecao.Domain/ProcessosSeletivos/LeituraDoDocumento/LeituraDasEtapas.cs:27)

## Emenda 5 (2026-12-26) — A etapa de conferência admite parecer preliminar, que não decide

**Contexto.** A Emenda 4 diz que a etapa de caráter Conferência fica sem parecer. Quem faz a pré-análise precisa registrar, além do motivo de cada pedido de reenvio, uma avaliação em texto que oriente a pessoa candidata e a banca de análise. Decisão do líder técnico de 23/12/2026.

**Decisão.** Na frase da Emenda 4 «Fica sem nota, eliminação, deferimento, indeferimento, parecer ou consequência», sai a palavra «parecer». A etapa continua sem nota, eliminação, deferimento, indeferimento, consequência e recurso.

Quem está com o cadastro pode registrar um **parecer preliminar**: um motivo e um texto opcional, com ou sem pedido de reenvio, que não aceita resultado nem consequência. O motivo é um dos desfavoráveis da análise documental ligada à pré-análise, usado sem indeferir. Ele não substitui o motivo de cada pedido, que também é obrigatório. A pessoa candidata o vê quando a pré-análise é concluída, junto com os pedidos. A banca de análise o vê e pode decidir de outra forma. Reaberta e concluída de novo a pré-análise, vale o texto novo, e o anterior fica no histórico.

**Proteção.** O motivo e o texto têm cifra individual desde a primeira gravação e ficam fora de eventos, registros do sistema e métricas. Leem-no a própria pessoa candidata (depois da conclusão), quem tem o cadastro ou conduz a pré-análise e a banca de análise, com permissão. A resposta à pessoa candidata não identifica quem escreveu.

**Referências.** UNI-REQ-0642, 0645 e 0625. [api#4227](https://github.com/unifesspa-edu-br/uniplus-api/issues/4227).
