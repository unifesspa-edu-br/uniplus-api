---
status: "proposed"
date: "2026-11-16"
decision-makers:
  - "Tech Lead"
consulted: []
informed:
  - "Equipe Seleção"
  - "Equipe Configuração"
---

# ADR-0174: Conferência única da configuração do processo, com todas as causas

## Contexto e enunciado do problema

A conferência de que um processo pode ser congelado era uma cadeia de verificações que devolvia a primeira causa. O painel de conformidade, a retificação e a publicação tinham listas próprias de regras, com ordens e textos que podiam divergir. O diagnóstico precisa mostrar todas as causas independentes de uma vez ([ADR-0125](0125-dominio-fonte-unica-validacao-sem-fluentvalidation-duplicado.md)) e as declarações parciais já produzem recusas próprias ([ADR-0173](0173-regras-da-configuracao-sobre-declaracoes-parciais.md)).

## Drivers da decisão

- Uma ordem única de conferência para gravação, painel e congelamento.
- Todas as causas independentes numa só resposta, sem causa duplicada nem exceção.
- Uma regra só deixa de avaliar a unidade cujo dado foi recusado; o item que não pôde ser verificado nunca fica aprovado por omissão.
- O agregado não guarda um estado derivado da própria conferência.

## Opções consideradas

- Manter as cadeias de primeira causa e acrescentar os assuntos novos ao lado.
- Conferir a configuração por acumulação, com uma configuração apta a congelar que só existe sem causas.

## Resultado da decisão

**Escolhida:** "Conferir a configuração por acumulação, com uma configuração apta a congelar que só existe sem causas", porque é a única forma de dar a mesma ordem e o mesmo texto a todos os consumidores.

1. A configuração apta a congelar só existe quando a conferência não tem causa. A conferência devolve a configuração apta ou o conjunto de causas, nunca os dois, e a configuração apta carrega apenas o identificador do processo.
2. Os cadastros que a conferência lê (catálogos, referências, tipos de documento e fatos protegidos) entram como um único valor, lidos uma vez, num instante único, pela camada de aplicação. O domínio não lê porta. Os motivos de decisão escolhidos entram nesse valor com a situação do motivo de origem no cadastro e o número da versão que nasce: o processo congela a cópia feita na escolha, e a conferência só lê do cadastro se o motivo continua ativo, sem refazer a cópia.
3. A ordem dos assuntos de regra é única: identificação, conformidade por item, declarações, referências de regra, conjunto, completude, procedimentos de recurso, bancas, correção independente, tipos de ato, cascata, as condições que a canonicalização exige e os motivos de decisão escolhidos. No assunto dos motivos, a ordem é o motivo desativado no cadastro, o motivo de um tipo que a fase ou a etapa não declara e a cobertura por lugar; o motivo recusado por uma das duas primeiras não conta para a cobertura. Quando a leitura recusou uma fase ou etapa inteira, ou a lista dos tipos de decisão de uma delas, não se sabe quais lugares declaram um tipo: o assunto não recusa o motivo desse lugar nem aponta que nenhum lugar declara o tipo, e os itens do painel que dependem disso ficam pendentes. Cada assunto é uma função que devolve todas as suas causas, e a ordem é a da concatenação delas em `CausasQueImpedemCongelar`; uma regra que lê o dado que outra recusou deixa de avaliar dentro do próprio predicado. A conferência do estado (status, motivo, versão anterior) é conflito, e não causa da configuração: fica fora dessa ordem, em `OrigemDoCongelamento`, e impede todo o resto quando recusa.

   As referências de regra são conferidas nesta ordem: algoritmo de contagem de prazo na identificação; distribuição e ajuste por oferta; cascata de remanejamento; prazo e procedimentos de recurso por fase; consolidação, prazo e procedimentos de recurso por etapa; cálculo, arredondamento, ordem de alocação, eliminação e desempate na classificação; Fator de Atenuação das Desigualdades de Acesso (FADA). Nas coleções vale a posição no documento. Cada ocorrência cujo código e versão não existam ou cujo hash divirja produz uma recusa no campo correspondente, mesmo quando outra ocorrência cita a mesma regra. Referências opcionais ausentes não produzem essa recusa; declarações recusadas conservam suas próprias causas. A conferência usa o catálogo vigente sem alterar o hash gravado.
4. O congelamento confere nesta ordem: o estado, o ato e o documento no mesmo instante, a configuração, a montagem, a transição e a gravação. As recusas das etapas da aplicação se acumulam às da configuração, e só deixa de rodar a etapa que lê um dado que outra recusou. A aprovação da proteção é regra sobre uma leitura que nunca falha, e não falha da leitura: a recusa dela sai primeiro, antes da configuração e da operação, e a recópia e a conferência da configuração rodam sempre. O corte é por exigência: a exigência que a aprovação recusa (tipo pendente, tipo excluído ou fato comprovado pendente) fica fora das pendências que leem a proteção, e as demais exigências seguem conferidas.
5. A recusa reúne todas as causas numa só resposta 422, em que o erro principal é a primeira causa e cada causa traz o campo do documento da configuração quando aponta o documento. A lista `errors[]` segue a regra da [ADR-0023](0023-wire-formato-erro-rfc-9457.md) (emenda de 17/11/2026): vai na resposta quando há mais de uma causa ou quando alguma causa aponta um campo, e uma causa única sem campo não a leva. O painel de conformidade tem um item por assunto de declaração e de conjunto (`cronograma_fases_declaradas`, `cronograma_fases_em_conjunto`, `etapas_declaradas`, `etapas_em_conjunto`), cada um derivado da mesma conferência que a configuração chama, de modo que o painel e a conferência concordam em tudo. O painel tem também um item por regra dos motivos de decisão escolhidos. Quando a causa aponta uma condição de exigência (`documentosExigidos.exigencias[e].condicoes[c][k]`), o ponteiro vale para o documento da configuração enviado pelo cliente, e não para o envelope congelado: `c` é a posição da alternativa na ordem declarada, e não o valor da cláusula, que pode ter lacunas, e `k` é a posição da condição dentro da alternativa. A causa da repetição por grupo aponta a regra que declara o grupo: `documentosExigidos.regrasDeComprovacao[r].grupoDoFormularioParaRepeticao` (`…itens[i]…` no item de um grupo), com `r` e `i` na posição do documento enviado.

## Consequências

### Positivas

- O diagnóstico, o painel e o congelamento mostram as mesmas causas, na mesma ordem e com o mesmo texto.
- Sai do agregado o código que repetia as regras de conformidade.

### Negativas

- Algumas primeiras causas mudam de ordem, e cada mudança tem teste que a registra.
- O painel ganha os itens de cada assunto novo, entre eles os três dos motivos de decisão escolhidos, e as mensagens de erro do congelamento ganham ponto final.

### Neutras

- O estado derivado sai da raiz, e o campo das causas passa a ponteiro JSON.

## Confirmação

Testes de unidade fixam a ordem dos assuntos, a paridade do painel com a conferência e o bloco de cada causa no documento. Testes de arquitetura garantem que a configuração apta a congelar não tem construtor público.

## Prós e contras das opções

### Manter as cadeias de primeira causa

- Bom, porque não altera o que já funciona.
- Ruim, porque painel e congelamento divergem e o diagnóstico mostra uma causa por vez.

### Conferir por acumulação

- Bom, porque a ordem, o texto e a regra de quando deixar de avaliar vivem num lugar só.
- Ruim, porque muda a primeira causa de alguns estados.

## Emenda 1 (2026-11-23) — prova presencial

Decisão do líder técnico (23/11/2026), com a uniplus-api#2767. O processo declara se tem prova presencial e, se tem, em que municípios a aplica (UNI-REQ-0407). O município é a cidade em que o candidato pode fazer a prova; o local exato, com endereço e sala, sai no ensalamento (UNI-REQ-0042, uniplus-api#2779) e não é conferido aqui. A declaração passa a ser conferida pela conferência única, com todas as causas.

1. **Ordem dos assuntos.** O item 3 passa a terminar assim: "… as condições que a canonicalização exige, os motivos de decisão escolhidos e a prova presencial." No assunto da prova presencial, a ordem é:
   1. o processo que ainda não declarou (`ProvaPresencial.PorDeclarar`);
   2. o processo com prova presencial sem município (`ProvaPresencial.SemMunicipio`);
   3. o processo sem prova presencial que declara município (`ProvaPresencial.MunicipiosSemProvaPresencial`);
   4. as recusas de cada município, pela posição declarada (a primeira posição é 0): a forma do código do IBGE, a coerência com a UF, o município repetido (`ProvaPresencial.MunicipioRepetido`) e o município que o Geo não conhece ou recusa, por exemplo o de outra UF (`ProvaPresencial.MunicipioNaoConferidoNoGeo`), com um erro por município, no campo `/provaPresencial/municipios/{i}/codigoIbge`;
   5. por último, a lista acima do limite, que é configuração da API, com o padrão de 100 municípios (`ProvaPresencial.MunicipiosAcimaDoLimite`).

   O processo por declarar não passa pelos demais itens do assunto.

   A gravação da declaração só grava e não lê o Geo. Ela segue a mesma ordem, sem os itens 1 e 2 e sem o Geo: o município declarado sem prova presencial; as recusas de cada município pela posição (forma do código do IBGE, coerência com a UF e município repetido); o limite por último. O processo por declarar (`ProvaPresencial.PorDeclarar`), a falta de município (`ProvaPresencial.SemMunicipio`), o município que o Geo não conhece ou recusa (`ProvaPresencial.MunicipioNaoConferidoNoGeo`) e o Geo indisponível são da conferência, na publicação, na retificação e no painel. O rascunho incompleto é salvo, e a resposta lista o que falta (UNI-REQ-0416).

2. **O Geo entra no valor único dos cadastros.** O item 2 passa a incluir os municípios de prova conferidos no Geo: a aplicação lê o Geo uma vez, no mesmo instante dos demais cadastros, e entrega à conferência, para cada município declarado, se o Geo o conhece e o nome que devolveu. O nome congelado na versão é esse; o nome informado pelo documento não o substitui.

3. **Geo indisponível não é causa da configuração.** Quando o Geo não responde, a publicação e a retificação respondem indisponibilidade (503), e nada é gravado (UNI-REQ-0407). Essa resposta fica fora da ordem dos assuntos, como a conferência do estado no item 3. No painel, com o Geo indisponível, o item da prova presencial fica pendente, e não aprovado.

4. **Painel de conformidade.** O painel ganha o item `prova_presencial`, derivado da mesma conferência que a configuração chama.

Consequência: as primeiras causas não mudam para quem já declarava tudo, porque o assunto novo vem depois dos existentes. A ordem nova tem teste que a registra, e a paridade do painel com a conferência cobre o item novo.

## Mais informações

- Emendada pela [ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md): saem a restauração, o rascunho de retificação aberto e o fechamento da sessão, e a retificação passa a ser conferida só por esta conferência.
- [ADR-0110](0110-retificacao-como-sessao-editorial.md), [ADR-0125](0125-dominio-fonte-unica-validacao-sem-fluentvalidation-duplicado.md), [ADR-0167](0167-servicos-de-aplicacao-com-dependencia-no-construtor-e-orquestrador-do-congelamento.md), [ADR-0173](0173-regras-da-configuracao-sobre-declaracoes-parciais.md).

## Emenda (2026-11-23) — cidade de prova nos formulários

A prova presencial é o último assunto da conferência, depois dos motivos de decisão. Após a conferência da declaração e dos municípios, a conferência exige a cidade de prova no formulário de inscrição quando há prova presencial e recusa o campo em qualquer formulário quando não há prova presencial. Enquanto a prova estiver por declarar, somente a falta da declaração é apontada. O painel usa a mesma regra no item `cidade_de_prova_nos_formularios`.

## Emenda (2026-11-25) — consequências do descumprimento

Pela [ADR-0179](0179-consequencia-do-descumprimento-declarada-na-parte-do-processo.md), a conferência ganha o assunto «consequências do descumprimento», imediatamente antes das condições que a canonicalização exige. Suas conferências acumulam as causas na mesma ordem única.

## Emenda (2026-11-26) — prova presencial ao salvar e ao importar o rascunho

**Contexto.** O UNI-REQ-0407 manda conferir no Geo, ao salvar e ao importar o rascunho, a existência dos municípios de prova, com o rascunho gravado e o problema apontado. A emenda 1 reservava o Geo à publicação, à retificação e ao painel.

**Decisão.** A gravação da declaração continua sem ler o Geo. O diagnóstico devolvido ao salvar e ao importar o rascunho roda a conferência da prova presencial, com o Geo lido uma vez, antes da trava do rascunho. Na criação, a leitura vem depois da permissão na unidade do documento; na substituição, depois da permissão sobre o processo, decidida antes de o corpo ser lido. A permissão na unidade nova, quando o documento troca a unidade, continua decidida sob a trava, depois da revisão: a substituição que ela recusa pode já ter consultado o Geo, no limite de municípios configurado, como a que a trava recusa por revisão. Com o Geo indisponível, o rascunho é salvo e o diagnóstico traz um único aviso de Geo indisponível, no caminho `/provaPresencial/municipios`, como pendência, sem aviso por município; essa escolha vale para o salvamento e para a importação, e o aviso reaproveita o código de Geo indisponível que a publicação já usa, sem código novo. A declaração recusada na leitura não é tratada como declaração por fazer: o diagnóstico traz só as causas da leitura, e nenhum município vai ao Geo. No documento do rascunho, a forma do código do IBGE (sete dígitos com o prefixo de uma UF) é do esquema da `v1` e recusa o salvamento e a importação inteiros (422), como as demais formas do documento (ADR-0172); a recusa de forma do item 4 da emenda 1 vale para a gravação da declaração pela parte da prova presencial. No documento, o diagnóstico traz como aviso só a coerência com a UF, o município repetido, o município que o Geo não confirma e o limite. A lista acima do limite configurado é recusada na leitura e também não vai ao Geo, o que mantém as consultas de uma requisição no limite configurado, 100 por padrão. Os avisos saem na ordem do diagnóstico do rascunho, a posição no documento, com o aviso da lista antes dos avisos de cada município; a ordem do assunto da emenda 1 continua a da publicação, da retificação e do painel.

**Consequências.**

- O diagnóstico ao salvar passa a ter os mesmos itens da prova presencial que a publicação recusa.
- A espera do Geo não fica presa à trava da linha do rascunho.
- A página do código de Geo indisponível passa a descrever também a configuração do processo.
- Quem configura o processo pode fazer o Geo ser consultado numa substituição recusada depois, até o limite de municípios por requisição, o mesmo custo de uma substituição aceita.

## Emenda (2026-11-28) — importação do resultado e primeira fase depois da importação

**Contexto.** A primeira fase depois da importação não fazia parte da configuração do processo, e a recusa do formulário obrigatório dessa fase nunca era devolvida, porque a conferência recebia a fase sempre nula.

**Decisão.** A declaração da importação do resultado, com os relatórios pelo leiaute e a primeira fase depois da importação, integra a configuração e o documento congelado. A conferência ganha o assunto «importação do resultado», depois da prova presencial: o processo com inscrição pelo sistema que a declara é recusado, o de resultado importado sem ela é recusado como por declarar, e, havendo declaração, são recusados o relatório ausente, o leiaute mal formado ou repetido e a primeira fase por declarar ou fora do cronograma. A gravação confere só o que já vale sobre o rascunho, e a publicação repete isso, porque o cronograma e a origem dos candidatos mudam entre gravar e congelar. O painel ganha os itens `importacao_do_resultado` e `formulario_pos_importacao_sem_obrigatorio`, este com condição própria na publicação, fora dos itens da inscrição e da isenção. A fase fora do cronograma corta só a recusa do formulário. A conferência do leiaute contra o catálogo entra quando existir o catálogo de leiautes de relatório; até lá, a declaração é conferida só pela forma.

**Consequências.**

- As primeiras causas não mudam para quem já declarava tudo.
- O hash do envelope muda, e o envelope `0.0.57` (número da época; hoje é `0.0.59`) é editado no lugar, sem leitor da forma antiga, porque não há produção.
- Sete códigos de erro novos, com prefixo `uniplus.selecao.importacao_resultado.`, ganham página no portal depois do merge da API.

## Emenda (2026-12-13) — referência a banca

A existência e o alcance da banca citada são diagnóstico no documento editável e no processo em rascunho, inclusive ao cadastrá-lo a partir da importação. Na publicação e na retificação, são conferidos em conjunto, na ordem de entrada. O formato 1 cita bancas por chave local.

A recusa de código de catálogo inexistente no cadastro segue a regra vigente. A retificação é um envio único, com a mesma conferência em conjunto e a mesma gravação da publicação, sem rascunho de retificação. O alcance da retificação segue a ADR-0175, Emenda 3; quando ela incluir bancas, usa o mesmo plano de identidades das bancas, sob a trava do processo e o `If-Match` vigentes, antes de congelar. A conferência lê a chave declarada e reutiliza `documento_da_configuracao.chave_inexistente` para existência e `publicacao_prevista.banca_fora_do_contexto` para alcance. Se uma declaração recusada puder conter a banca, a existência fica indeterminada; só as verificações dependentes param. O primeiro erro dá o código da resposta 422 e as causas independentes seguem em `errors[]`, conforme a ADR-0023. Qualquer recusa impede o congelamento.

## Emenda (2026-12-15) — ordem das causas dentro de «Alterações» na retificação

**Contexto.** A conferência da retificação passa a avaliar a inclusão, a retirada e a mudança de obrigatoriedade dos formulários, além da opção de envio em fase já concluída. A [ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md), Emenda 3, define o que a retificação aceita; esta emenda fixa a sequência única das causas.

**Decisão.** Dentro de «Alterações», as causas saem nesta ordem: (1) alterações fora do alcance; (2) alterações de formulário em fase concluída; (3) exigências de fase concluída e regras de comprovação; (4) motivos de decisão; (5) passagem de formulário obrigatório com envio a facultativo. A recusa de vínculo impeditivo de banca retirada vem depois das conferências de alterações de banca e produto e antes das exigências e regras de comprovação; no envio, segue a ordem de travas da [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md), Emenda 7. Em cada família, as causas dos itens enviados seguem a posição do pedido; as retiradas vêm depois desses itens, na ordem da versão base, e apontam para a lista correspondente. A falta de um dado suspende somente a conferência que depende dele. A exigência que aponta para formulário retirado e a falta de formulário obrigatório pertencem à conferência da configuração resultante, e não a «Alterações».

**Consequências.**

- A análise e o envio da retificação usam a mesma sequência; o envio reconfere sob a trava do processo e, no 422, a primeira causa define o código principal.
- A causa de fase concluída e a de obrigatório com envio podem coexistir para o mesmo formulário.
- A prova compara a lista completa de `(campo, código)` na análise e no envio.

## Emenda (2026-12-17) — conferência dos assinantes

**Contexto.** A publicação e a retificação precisam incluir a conferência dos assinantes na ordem única da configuração.

**Decisão do líder técnico (17/12/2026).** «Assinantes» é o último assunto de `Assuntos`, depois de `ImportacaoDoResultado`. Primeiro saem as causas de pessoa, em ordem de fase e posição. Depois saem, pela mesma ordem, as causas de autoridade ou uma única causa de ciclo por fase. A completude da unidade continua na conferência do cronograma. A aplicação lê o cadastro e a hierarquia diretamente das fontes, sem cache. Na primeira publicação, confere todas as listas declaradas. Na retificação, confere todas as posições das listas novas ou alteradas, inclusive quando muda apenas a ordem. A retirada da lista dispensa leitura do cadastro para aquela fase.

**Consequências.**

- O painel de conformidade ganha um item de «Assinantes», derivado da mesma conferência.
- Os testes fixam a sequência completa das causas entre fases e a paridade do painel com a conferência.

## Emenda (2026-12-18) — ordem das conferências da importação das notas do INEP, da retificação com troca de fase ou etapa e do ciclo da homologação das inscrições

**Contexto.** A escolha da banca do INEP deixa de depender da homologação das inscrições (ADR-0158, Emenda 20). A retificação passa a conferir a retirada de fase ou etapa que não começou, a inserção de fase futura e o novo vínculo de uma etapa com outra fase (ADR-0175, Emenda 15). A homologação das inscrições passa a exigir preliminar, regra de recurso e definitivo sempre que existe.

**Decisão.**

- **Importação das notas do INEP.** Na conferência da configuração resultante, a existência e a edição da etapa vêm antes da conferência de precedência entre a fase que importa e a fase que lê a evidência. A existência, a unicidade e o alcance da banca entram no assunto de bancas, na posição do item já existente sobre a definição da banca do INEP. A precedência fica indeterminada se o lugar de importação não puder ser resolvido.
- **Leitura das etapas na retificação.** As recusas da leitura das etapas novas e das etapas já existentes seguem juntas a ordem das etapas no documento enviado. Ao reenviar uma etapa já publicada, o documento deve informar `faseChave`, mesmo que a etapa continue na mesma fase. Se o campo for omitido, a leitura aponta a falta no campo `faseChave` da etapa, com a mesma causa usada na conferência de completude para uma etapa nova sem fase. A referência a uma fase inexistente é recusada no campo `faseChave` da etapa. Se a fase citada já foi recusada na leitura, vale a causa da própria fase e só deixam de ser feitas as conferências que dependem dela. Quando a etapa mantida e a etapa nova são enviadas sem `faseChave`, a recusa da mantida sai na leitura e vem antes da recusa da nova, que sai na completude, mesmo que a etapa nova apareça primeiro no documento.
- **«Alterações» na retificação.** Depois das recusas de alcance, vêm a situação do lugar retirado ou movido e as permissões de mudança do cronograma. O vínculo impeditivo mantém sua posição, depois das conferências de banca e de produto. A referência remanescente e a cobertura são conferidas na configuração resultante. Dentro de cada família, vale a posição do pedido e, para as retiradas, a ordem da versão base.
- **Completude da homologação das inscrições.** Depois da exigência da fase na importação externa, a conferência da homologação das inscrições devolve, nesta ordem, as causas de falta de condição, falta de preliminar, falta de regra de recurso e recurso ligado a outro resultado, cada uma pela posição da fase no documento. A validade da declaração e da publicação de referência mantém a ordem vigente. A falta de definitivo para preliminar declarado continua no fechamento geral do ciclo. Uma causa já emitida pela conferência da declaração não se repete na completude.

**Consequências.**

- Painel, análise, publicação e envio da retificação usam os mesmos predicados e a mesma ordem.
- Uma entrada recusada suspende somente a conferência que depende dela.
- As respostas 422 preservam ordem, campo e identificadores previstos na [ADR-0023](0023-wire-formato-erro-rfc-9457.md).
- A prova compara a sequência inteira de causas independentes.

## Emenda (2026-12-19) — causas da completude da homologação das inscrições

**Contexto.** A Emenda de 18/12 lista, para a completude da homologação das inscrições, as causas de falta de condição, falta de preliminar, falta de regra de recurso e recurso ligado a outro resultado. A condição declarada pelo edital do SISU ainda não existe na configuração; a regra de recurso e os resultados já existem.

**Decisão.** A completude devolve, nesta ordem e cada uma pela posição da fase no documento, as causas `homologacao_das_inscricoes.resultado_preliminar_ausente`, `homologacao_das_inscricoes.regra_de_recurso_ausente` e `homologacao_das_inscricoes.recurso_de_outro_resultado`. A causa de falta de condição só entra quando a condição do SISU existir na configuração; até lá, não é emitida e não há código para ela.

A completude vale para toda fase que homologa as inscrições, qualquer que seja a origem dos candidatos. Cada fase é conferida separadamente: uma fase completa não supre outra incompleta. O código `processo_seletivo.importacao_externa_sem_janela_de_recurso` deixa de existir, pois a completude o substitui. A falta de definitivo continua no fechamento geral do ciclo.

**Consequências.** A ordem das causas estabelecida pela Emenda de 18/12 continua valendo para as três causas existentes. A causa de falta de condição fica para quando a condição do SISU for criada.
