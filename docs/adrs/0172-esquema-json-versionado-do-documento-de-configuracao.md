---
status: "accepted"
date: "2026-11-23"
decision-makers:
  - "Tech Lead"
consulted:
  - "CEPS (dono do processo)"
informed:
  - "Equipe Seleção"
  - "Equipe Configuração"
---

# ADR-0172: O documento de configuração do processo é descrito por um esquema JSON versionado

## Contexto e enunciado do problema

A configuração de um processo seletivo precisa sair de um processo e entrar em outro, e de uma versão do sistema para outra, por um contrato público, estável e validável fora da API: quem importa, quem exporta e quem escreve um rascunho à mão precisam saber o que é válido sem ler o código. O envelope no formato padrão da publicação ([ADR-0109](0109-envelope-canonico-v2-do-congelamento.md)) serve ao congelamento e à prova de integridade, e não a esse papel: ele carrega identificadores internos e a forma dele é decidida pela publicação.

A [ADR-0051](0051-apicurio-schema-registry-avro-wolverine.md) define o registro de esquemas, que também guarda esquema JSON 2020-12, e a [ADR-0066](0066-ofertacurso-modelo-tres-niveis-emec-por-campus.md) trata a oferta de curso como cadastro citado pelo processo. Falta decidir como o documento de configuração é descrito, referenciado e evoluído.

## Drivers da decisão

- O documento circula entre processos e versões; o que o descreve não pode depender de identificador do banco.
- Editar o texto de um item (rótulo, nome) não pode virar retirada e inclusão do item nas retificações.
- O contrato precisa poder crescer sem quebrar quem já exporta, e o que quebra tem de ser detectado por teste, não por revisão.
- Dado pessoal e dado sensível não entram no documento.

## Opções consideradas

- Esquema JSON 2020-12 versionado no repositório, dividido por assunto, com referências por código e por chave local.
- Reaproveitar o envelope no formato padrão como contrato de troca.
- Esquema único, em um só arquivo, sem versionamento por pasta.

## Resultado da decisão

**Escolhida:** "Esquema JSON 2020-12 versionado no repositório, dividido por assunto, com referências por código e por chave local", porque separa o contrato de troca do envelope de publicação e o torna verificável por teste.

- **Forma:** os esquemas ficam em `contracts/selecao/configuracao/vN/`, um arquivo por assunto, com `$id` absoluto e `$ref` relativo e só local. O arquivo `documento` é a raiz; as definições compartilhadas ficam em arquivos próprios. O esquema descreve a forma (tipo, formato, enumeração, tamanho, obrigatoriedade e restrições estruturais entre campos vizinhos); a regra de negócio é do domínio, e por isso um rascunho incompleto é um documento válido.
- **Identidade:** catálogos e unidades são citados pelo código estável, nunca por identificador do banco, e os campos de código de catálogo recusam a forma de identificador único (UUID). Fase, etapa, item de avaliação, nível de atendimento, banca e exigência têm chave local única no respectivo escopo, usada pelas referências; a parte identificada por códigos de catálogo mantém a identidade natural. A pessoa é citada pelo identificador da conta dela no Uni+, texto opaco, nunca por dado pessoal; o esquema não distingue um identificador de conta de outro texto, e a recusa do código que não é conta do cadastro é do domínio. O nome vem do cadastro na emissão.
- **Só leitura:** o descritivo que acompanha o código (nomes, siglas, rótulos dos valores de enum, identificadores) e o que é derivado ficam marcados `readOnly`; no documento congelado, o descritivo registra os valores da publicação; a importação os ignora, e o leitor do documento congelado ignora os descritivos de contexto: a referência é o código ou a chave, e o servidor recalcula o derivado.
- **Resolução:** a importação e o salvamento do rascunho resolvem cada código citado uma vez, contra o cadastro vivo, e dali decidem o identificador do snapshot. Código que não existe é apontado como diagnóstico ao salvar, na posição do documento, e recusado no cadastro do processo a partir do rascunho, na publicação e na retificação. Na retificação, código igual ao já congelado herda a cópia congelada.

*A Emenda 17 remete à ADR-0123 para a cópia do tipo de etapa.*

- **Evolução:** a compatibilidade é para trás dentro da versão: documento válido na `v1` continua válido. Entram na versão a propriedade opcional nova, o valor novo de enumeração e o limite relaxado. Numa versão congelada, criam a versão seguinte (outra pasta, outro `$id`, outro `versaoFormato`) remover ou renomear propriedade, tornar propriedade obrigatória, estreitar tipo, formato, limite ou enumeração e mudar o significado de um campo.
- **Congelamento:** a versão congela na publicação do primeiro processo seletivo em produção, e a cópia dos arquivos passa a `publicadas/vN/` na tag que acompanha essa publicação. Dali em diante um teste compara o esquema atual com cada cópia publicada e recusa a mudança incompatível que o comparador reconhece; o que ele não examina fica para a revisão.
- **Registro:** o esquema é registrado no registro de esquemas com regra de compatibilidade desligada, porque a versão atual do registro recusa a segunda versão de um esquema 2020-12 sob regra de compatibilidade; a garantia vive no teste acima.

> **Emenda (2026-11-17) — a ordem de uma lista é a posição do item.**
>
> A ordem de várias listas do documento era um número declarado ao lado da posição do item: duas fontes para a mesma informação, e recusas de ordem repetida que só existiam por causa disso. Quando a ordem de uma lista é a sequência dos itens, **ela é a posição do item na lista enviada, e o documento não traz número de ordem**. Quem lê atribui a ordem pela posição de origem, começando em 1, sem renumerar quando alguma parte é recusada; a recusa que depende da ordem aponta o item.
>
> Reordenar é mover o item, e a chave dele não muda. Deixam de existir as recusas de ordem repetida vindas do documento. Cada lista adota o critério na entrega que a lê; a das fases do cronograma já o adota.
>
> **Emenda (2026-11-17) — a publicação do esquema no contrato REST.**
>
> A OpenAPI do módulo publica o esquema como componentes, derivados na geração dos mesmos arquivos, sem cópia. A raiz é `DocumentoDaConfiguracao`; cada arquivo e cada definição alcançados viram um componente, com nome fixado por regra (prefixo, arquivo, definição). As referências relativas passam a apontar o componente, e `$id` e `$schema` saem. Os arquivos continuam sendo a fonte e o que a API usa para validar; os clientes geram tipos a partir da OpenAPI.
>
> **Confirmação:** teste de contrato em que cada componente do documento na OpenAPI publicada é o trecho correspondente dos arquivos, com as referências trocadas pela regra, sem componente sobrando ou faltando.
>
> **Consequências:** a OpenAPI do módulo cresce o tamanho do esquema. Os geradores de tipo ignoram as condicionais (`if`/`then`/`else`), então o tipo gerado é mais largo que o esquema, e a validação da forma é a da API. A versão seguinte do formato decide o nome dos componentes dela.
>
> **Emenda proposta (2026-11-17) — forma dos parâmetros.**
>
> A forma dos parâmetros vive somente no esquema do documento. O catálogo guarda apenas o que a versão da regra declara de si. Mudança na forma dos parâmetros exige versão do documento, não da regra.
>
> **Confirmação:** teste que compara os códigos das regras de eliminação e desempate no catálogo e no esquema do documento e verifica que a declaração de cada uma está vazia.
>
> **Emenda (2026-11-19) — os limites de tamanho do documento.**
>
> O limite de valores, objetos e listas (10.000) vale para o documento declarado, depois de retirados os campos só de leitura que a exportação acrescenta; assim, o documento que o rascunho guardou volta inteiro depois de exportado. O texto recebido tem um teto próprio e maior de valores (100.000), conferido enquanto o texto é percorrido e antes de a árvore ser montada, para que a leitura não consuma memória sem limite. Os dois limites recusam com o mesmo código `DocumentoDaConfiguracao.AcimaDoLimite` e a mesma resposta de conteúdo grande demais. O limite de bytes do documento declarado, que o texto recebido pode ultrapassar quando traz os descritivos da exportação, fica para decisão própria.
>
> **Emenda (2026-11-20) — o recurso no documento: efeito suspensivo, guarda da vaga e prazo da 2ª instância, dentro da `v1`.**
>
> O recurso da fase e o da etapa usam as mesmas propriedades no esquema. Em vez do efeito suspensivo com valor e unidade por instância, o recurso passa a declarar a escolha do efeito suspensivo na 1ª instância, a guarda da vaga e o prazo para recorrer em 2ª instância, como decide a [ADR-0177](0177-efeito-suspensivo-por-periodo-segunda-instancia-e-guarda-da-vaga.md). No esquema:
>
> - **Propriedades.** Saem as quatro propriedades do efeito suspensivo com valor e unidade por instância. Entram, todas opcionais no esquema, `efeitoSuspensivo` (três opções: `PARA_TODOS_OS_RECURSOS`, `SEM_EFEITO_SUSPENSIVO` e `UNIDADE_DECIDE_EM_CADA_RECURSO`, conforme a emenda de 26/11/2026 da ADR-0177), `guardaDaVaga` (guardar até o resultado definitivo ou não guardar), `prazoSegundaInstanciaValor` e `prazoSegundaInstanciaUnidade`. A 2ª instância sempre tem efeito suspensivo, e por isso não há propriedade para escolhê-lo. As opções são os códigos de contrato dos enums do domínio ([ADR-0176](0176-codigo-de-contrato-dos-enums-declarado-por-atributo-e-lido-por-catalogo-no-kernel.md)). Fase e etapa continuam recusando propriedade desconhecida: o documento que ainda traz uma propriedade retirada é recusado com o caminho dela.
> - **O que o esquema recusa e o que o domínio decide.** O esquema recusa código fora da enumeração, valor nulo em qualquer dessas propriedades e mais de quatro casas decimais nos prazos. Não exige efeito suspensivo nem prazo da 2ª instância, e não impõe valor mínimo ao prazo: a falta do efeito, a falta do prazo da 2ª instância quando o recurso admite instância superior, o prazo da 2ª instância sem instância superior, o prazo menor ou igual a zero e a guarda "não guarda" com instância superior são recusas do domínio, com código próprio. A guarda ausente vale "até o resultado definitivo".
> - **Dias corridos.** A unidade dos dois prazos, o de interposição e o da 2ª instância, passa a listar horas, dias corridos (`dias`) e dias úteis; acrescentar valor à enumeração é mudança compatível. O domínio continua sem aceitar dias corridos: o documento que os traz deixa de ser recusado como erro de formato e passa a ser recusado pelo domínio, com o código próprio de prazo em dias corridos. É a única mudança de comportamento do prazo de interposição no documento: a contagem do prazo não muda, e o valor zero ou negativo já chegava ao domínio. A lista de unidades que a pessoa escolhe continua sem dias corridos.
> - **Dentro da `v1`, sem versão nova.** A regra de evolução protege o documento válido numa versão congelada; retirar propriedade de versão congelada criaria a `v2`. A `v1` ainda não congelou: não existe a pasta `publicadas/` e nenhuma tag do repositório contém a `v1`. Pela regra de congelamento desta ADR, a mudança é feita na própria `v1`, como na emenda de 17/11 sobre a ordem das listas, e não há documento de versão congelada a preservar. A regra de prazo de recurso do catálogo mantém o código e a versão. O exemplo em `contracts/selecao/configuracao/exemplos/` acompanha o contrato novo. A partir da primeira tag que contiver a `v1`, vale a regra de evolução: acrescentar opção ao efeito suspensivo é compatível; retirar ou renomear propriedade, não.
>
> **Confirmação:** o teste de paridade confere as opções de `efeitoSuspensivo`, `guardaDaVaga` e das unidades de prazo com os valores dos enums do domínio; o teste de contrato confere que o exemplo publicado valida contra o esquema e que as propriedades retiradas são recusadas como desconhecidas.
>
> **Emenda (2026-11-20) — a fase não declara a fase que conclui o ciclo de recurso, dentro da `v1`.**
>
> Cada fase publica o próprio resultado definitivo, e o ciclo de recurso fecha dentro dela, como decide a [ADR-0177](0177-efeito-suspensivo-por-periodo-segunda-instancia-e-guarda-da-vaga.md). Sai da fase do cronograma a propriedade `faseConcluinteChave`, e a fase que ainda a traz é recusada como propriedade desconhecida, com o caminho. A mudança é feita na própria `v1` pelo mesmo motivo da emenda anterior: a `v1` ainda não congelou. A exigência de que a fase com resultado preliminar publique também o definitivo é do domínio, conferida na publicação; o esquema não a expressa.
>
> **Confirmação:** o teste de contrato deve conferir que o exemplo publicado valida sem a propriedade e que a fase que a traz é recusada.

## Emenda (2026-11-23) — chave, campos só de leitura e nomes da `v1`, dentro da `v1`

Todas as mudanças abaixo são feitas na própria `v1`, pelo mesmo motivo das emendas de 20/11: a `v1` ainda não congelou, não existe a pasta `publicadas/` e nenhuma etiqueta a contém. A partir da primeira etiqueta, vale a regra de evolução.

**1. Chave local.** As partes com chave são fase, etapa, item de avaliação, nível de atendimento, banca (da fase e da etapa, única no documento inteiro) e exigência de documento. Formulário, modelo, publicação prevista, procedimento de recurso e regra de comprovação ficam sem chave; a identificação do formulário segue a ADR-0171. O documento de troca não traz número de ordem: a ordem é a posição na lista (emenda de 17/11).

*A Emenda 17 acrescenta o item de conferência às partes com chave.*

Quem forma a chave:

- No documento importado, a chave vem no documento; o sistema não atribui chave a parte que chega sem ela.
- Nas gravações por dimensão (`PUT`), o servidor forma a chave uma vez, quando a parte é criada, e ela não muda mais: mudar o texto, a ordem ou os dados da parte não muda a chave. A parte já gravada é reconhecida pela identidade que o pedido traz: o tipo de fase na fase; o id na etapa, no item e na banca; a chave, opcional, no nível e na exigência. A parte reconhecida mantém a chave; as demais recebem a chave formada pelo servidor.
- No documento do rascunho (criação e substituição integral), a chave vem no documento, como na importação: a tela forma a chave da parte nova pela regra abaixo, uma vez, ao criar a parte, e a guarda; a API guarda a chave como veio e recusa a parte sem chave (422, no ponteiro da chave que falta).

Regra de formação, a mesma no servidor e na tela:

1. A chave é o prefixo da parte (`fase`, `etapa`, `item`, `nivel`, `banca`, `exigencia`), `_` e um texto.
2. O texto é o código do catálogo (tipo de fase, tipo de etapa, tipo de banca, tipo de documento); no item de avaliação e no nível de atendimento, é o rótulo.
3. O texto vai sem acento e em minúsculas; tudo o que não é letra de `a` a `z` ou dígito vira `_`, sem `_` repetido nem nas pontas.
4. Se o texto já é o prefixo ou começa por prefixo e `_`, o prefixo não se repete (`BANCA_HETEROIDENTIFICACAO` forma `banca_heteroidentificacao`); começar pelas mesmas letras sem o `_` não conta (`BANCARIA` forma `banca_bancaria`).
5. Se o texto fica vazio depois da limpeza, a chave é só o prefixo (`item`).
6. Se a chave já existe, recebe o menor sufixo livre `_2`, `_3`…. Conta-se o conjunto das partes do mesmo tipo e escopo (fases, etapas e exigências no processo; itens e níveis na etapa; bancas da fase e da etapa juntas no documento inteiro) e toda referência `*Chave` presente no documento, inclusive a que cita parte já excluída. Na gravação por dimensão, as chaves em uso são as das partes reconhecidas do mesmo escopo; nas bancas, são as das fases e das etapas de todo o documento. No formato 1, as referências a bancas usam chave local também na configuração editável; as demais referências por chave seguem o documento de troca.
7. Acima de 64 caracteres, corta na última palavra inteira que cabe em 64 caracteres, contando o sufixo.
8. O formato final é `^[a-z][a-z0-9]*(?:_[a-z0-9]+)*$`, com até 64 caracteres.

**2. Identificadores.** A exportação traz `id` só de leitura do processo, das fases, etapas, itens de avaliação, bancas e exigências. A importação os ignora e cria novos identificadores; as referências entre partes usam as chaves. O nível de atendimento não declara `id` no documento de troca.

**3. Campos só de leitura de contexto.** O documento da configuração e o documento congelado da versão publicada trazem, ao lado de cada referência, campos só de leitura que dão contexto a quem lê:

- de cada valor de enum, o rótulo (ADR-0176);
- da unidade, o nome e a sigla ao lado do código;
- o nome do tipo de fase, da categoria julgada, do tipo de etapa, do tipo de banca, do tipo de documento, do modelo de formulário de origem e do tipo de ato, ao lado do código;
- os identificadores (`id`) do processo e das partes indicadas no item 2.

Onde ficam:

- Na `v1`, cada campo só de leitura é uma propriedade solta, declarada ao lado do campo que descreve, com `readOnly`, no padrão de `unidadeResponsavelNome`; o rótulo do valor de enum é `{campo}Rotulo`.
- No documento congelado, os rótulos dos valores de enum ficam no subobjeto `contexto` do objeto que grava o valor (ADR-0176).

Regras comuns:

- No documento congelado, esses campos registram os valores que o processo guarda na publicação: entram nos bytes e no resumo criptográfico da versão, e a mudança posterior do cadastro ou do rótulo não muda a versão publicada (ADR-0061).
- A exportação da versão publicada deve converter o documento congelado para a `v1`, sem ler cadastro vivo, com os campos só de leitura da publicação. A exportação do rascunho traz esses campos dos cadastros vivos no momento da exportação. O documento congelado e a `v1` usam os mesmos nomes; um teste valida contra a `v1` os três envelopes de referência dos testes, depois de convertidos para o formato `v1`, e a exportação. O teste acompanha o mesmo conjunto de mudanças.

*A Emenda 17 remete à ADR-0123 para a cópia dos atributos do tipo de etapa.*

- A configuração usa o código ou a chave como referência. O leitor do documento congelado ignora o contexto de rótulos; os nomes copiados ao salvar (tipo de fase, categoria julgada, modelo de origem, tipo de ato) são lidos e conferidos. O leitor conserva os identificadores necessários à reconstituição; a importação ignora os campos só de leitura.
- A retificação compara pelo que se grava: diferença só em campo só de leitura não é mudança.

**Arquivos da exigência.** Em `documentosExigidos`, cada exigência pode declarar `arquivosPorApresentacao`, objeto com `minimo` e `maximo` inteiros, ambos presentes e com 1 ≤ `minimo` ≤ `maximo` ≤ teto do sistema. A propriedade é opcional no esquema `v1`; quando ausente no rascunho, o par é resolvido pelo tipo de documento. O documento JSON novo declara o par explicitamente nas exigências novas e nas que já o têm; a exigência publicada sem o par, mantida numa retificação, conserva a ausência. A regra de publicação e a preservação de exigências já publicadas seguem a [ADR-0061](0061-referencia-cross-modulo-via-snapshot-copy.md). `versaoFormato` permanece 1.

**4. Nomes da `v1`.** Os nomes abaixo são os definitivos, os mesmos do documento congelado:

| Arquivo e propriedade da `v1` | Nome anterior | Nome definitivo |
|---|---|---|
| `etapas.schema.json`, recurso da etapa | `ancora` | `eventoInicialDoPrazo` |
| `cronograma.schema.json` e `etapas.schema.json` | `produtos` | `publicacoesPrevistas` |
| `comuns.schema.json`, publicação que inicia o prazo do recurso | `atoAncoraCodigo` | `publicacaoDeReferenciaAtoCodigo` |
| `cronograma.schema.json`, fase | `faseCanonicaCodigo` | `tipoFaseCodigo` |
| `etapas.schema.json` | `regraConsolidacao` | `regraDeApuracaoDaAvaliacao` |
| `restricao-de-valor.schema.json`, limite de data | `ancora` | `referenciaDaData` |
| `restricao-de-valor.schema.json` | `fatos` | `codigosDosDados` |
| `cascata-de-remanejamento.schema.json` | `fallbackCodigo` | `destinoFinalCodigo` |
| `exigencias.schema.json` | `fatosComprovados` | `dadosComprovados` |
| `exigencias.schema.json` | `condicaoGatilho` | `condicoes` |
| `coleta.schema.json` e `item-do-formulario.schema.json` | `fatoCodigo` | `codigoDoDado` |
| `coleta.schema.json` | `regrasDerivacao` | `calculosDosDados` |
| `formulario.schema.json` | `etapas` | `paginas` |
| `formulario.schema.json` e `item-do-formulario.schema.json` | `etapaCodigo` | `paginaCodigo` |
| `item-do-formulario.schema.json` | `precondicao` | `exibicao` |
| `coleta.schema.json` | `referenciaTemporalDados` | `referenciaTemporalDosDados` |
| `documento.schema.json` | `bonusRegional` | `fada` |
| arquivo do esquema | `bonus-regional.schema.json` | `fada.schema.json` |
| `fada.schema.json` | `fatoElegibilidadeCodigo` | `codigoDoDadoDeElegibilidade` |
| `fada.schema.json` | `baseLegalBonusRegionalCodigo` | `baseLegalCodigo` |
| `predicado.schema.json` | `fato` | `codigoDoDado` |

O documento congelado e a resposta da versão vigente usam os mesmos nomes, inclusive os nomes "dado" (por exemplo, `dadosDosFormularios`, `calculosDosDados`, `dadosCalculados` e `codigoDoDado`); nenhum nome fora do padrão fica em nenhum dos três. FADA é o Fator de Atenuação das Desigualdades de Acesso; no documento congelado, o bloco é `fada`, e `baseLegalBonusRegionalId` passa a `baseLegalId`, ao lado de `baseLegalCodigo`. Os títulos e as descrições de `fada.schema.json` usam o nome por extenso, sem "bônus". O `nome` do processo fica na raiz do documento congelado e é `identificacao.nome` na `v1` (ADR-0109, emenda 7). O `tipoFaseOrigemId` é do documento congelado (identificador da cópia do tipo de fase); a `v1` cita o tipo de fase pelo código (`tipoFaseCodigo`) e não leva o identificador. Esses nomes são os adotados na `v1`. A descrição do campo de referência da fase em `coleta.schema.json` também sai do verbo "ancora" ("fase do cronograma que serve de referência").

**5. Prazo de emissão da exigência.** Em `exigencias.schema.json`, `idadeMaximaEmissao` (na exigência e em `$defs`) sai e entram `prazoDeEmissao` e `validade`, com a forma definida para o prazo de emissão: escolha (`semPrazo` ou `comPrazo`), valor, unidade, referência (com `faseChave` para início ou fim de fase) e efeito fora do prazo. O documento que ainda traz `idadeMaximaEmissao` é recusado como propriedade desconhecida, com o caminho.

**6. Motivos de decisão e prova presencial.** A `v1` declara as duas partes; elas devem ter os mesmos nomes do documento congelado (ADR-0109):

| Arquivo e propriedade da `v1` | Nome anterior | Nome definitivo |
|---|---|---|
| `documento.schema.json` | `motivos` | `motivosDeDecisao` |
| `motivo.schema.json` | `tipoCodigo` | `tipoDeDecisaoCodigo` |

Os demais nomes ficam como estão (`faseChave`, `etapaChave`, `codigo`, `descricao`, `subclassificacao`, `sentido`, `justificativaDaInclusao`, `versaoDoEditalDeEntrada`, `temProvaPresencial`, `municipios`, `codigoIbge` e `uf`).

Campos só de leitura novos, pela regra do item 3:

- no município de prova, `nome`, o nome do município no Geo;
- no motivo, `sentidoRotulo`.

Os caminhos dos erros dos motivos acompanham o nome novo (`motivosDeDecisao[i]`). O limite de municípios continua fora do esquema: é configuração da API, com o padrão de 100 municípios (UNI-REQ-0407). A importação do resultado fica como está nesta emenda; a mudança dela está retida para decisão posterior.

**7. Código de cadastro inexistente no rascunho.** No documento do rascunho, ao salvar e ao importar, o código de cadastro que não existe (tipo de etapa, tipo de banca, tipo de documento e os demais catálogos citados) não recusa o salvamento: é apontado como diagnóstico, na posição do documento, e o rascunho é salvo (200). A recusa (422) vem no cadastro do processo a partir do rascunho, na publicação e na retificação. A forma do documento continua recusando o salvamento inteiro (422), como a uniplus-api#2523 descreve. O cadastro do processo a partir do rascunho segue a [ADR-0190](0190-o-processo-em-rascunho-nasce-do-rascunho-importado.md).

**Confirmação:** o teste de contrato deve conferir que o exemplo publicado valida com os nomes definitivos e com `prazoDeEmissao` e `validade`; que a chave formada segue a regra (com a mesma tabela de exemplos nos testes do servidor e da tela) e o padrão (aceita `etapa_prova_objetiva_2`; recusa `prova-objetiva`, `Etapa`, `1etapa`, `etapa__x`, `etapa_` e 65 caracteres); e que os campos só de leitura vêm no documento congelado e na exportação, têm os descritivos ignorados pelo leitor e os campos só de leitura ignorados pela importação, e a retificação que difere só neles não é mudança. O teste deve validar contra a `v1` os três envelopes de referência convertidos e a exportação da versão publicada, no mesmo conjunto de mudanças.

## Consequências

### Positivas

- Quem importa, exporta ou escreve o documento valida contra um contrato público, sem a API.
- Mudança incompatível é detectada por teste antes de chegar à publicação.
- O documento não carrega dado pessoal. Os identificadores só de leitura do processo e das partes que os declaram vêm na exportação e são ignorados na importação.

### Negativas

- Todo catálogo citado precisa de código único entre os itens vivos e de leitura por código; o que ainda não tem passa a ser entrega prévia.
- O esquema conta caracteres Unicode e o domínio conta unidades UTF-16: em casos extremos o esquema aceita o que o domínio recusa, e a recusa final é do domínio.

### Neutras

- O envelope no formato padrão de publicação continua como está; esquema e envelope têm funções distintas e nomes que devem coincidir nos conceitos que compartilham.

*A Emenda 17 admite a evolução independente da forma congelada.*

## Confirmação

- Teste de contrato: os exemplos publicados validam contra o esquema, o rascunho incompleto é aceito, e tipo errado, propriedade desconhecida e identificador interno no lugar do código são recusados com o caminho.
- Teste de compatibilidade: o esquema atual contra cada cópia presente em `publicadas/`, com pares sintéticos para cada regra do comparador. A presença das cópias na tag que acompanha a publicação do primeiro processo seletivo em produção é conferida na revisão dessa tag.
- Testes de paridade: cada enumeração do esquema tem os valores do vocabulário do domínio, e os limites de tamanho e limites numéricos (máximo e múltiplo) listados batem com os que o codec aplica (iguais onde vêm de coluna do domínio, nunca maiores onde o esquema é mais estreito).

## Prós e contras das opções

### Esquema por assunto, versionado, com referência por código e chave local

- Bom, porque separa o contrato de troca do envelope, evita identificador interno e se verifica por teste.
- Ruim, porque exige código estável e leitura por código em cada catálogo citado.

### Reaproveitar o envelope no formato padrão

- Bom, porque não cria um segundo formato.
- Ruim, porque o envelope carrega identificador interno e muda conforme a publicação; vincular a importação a ele travaria os dois.

### Esquema único sem versionamento por pasta

- Bom, porque é um arquivo só.
- Ruim, porque passaria de mil linhas, e uma mudança incompatível não teria onde nascer sem quebrar quem já exporta.

## Mais informações

- [ADR-0051](0051-apicurio-schema-registry-avro-wolverine.md), [ADR-0066](0066-ofertacurso-modelo-tres-niveis-emec-por-campus.md) e [ADR-0109](0109-envelope-canonico-v2-do-congelamento.md).
- Identidade e proteção de dados: [ADR-0078](0078-modelo-de-autorizacao-pbac-abac.md), [ADR-0121](0121-criptografia-de-dados-sensiveis-em-repouso.md) e [ADR-0153](0153-projecao-por-protecao.md).

Retirada em 06/12/2026 (uniplus-api#3439): a exigência não cita modelo de documento; modeloId e modelo saíram de exigencias.schema.json.

## Emenda (2026-11-25) — consequências do descumprimento

Pela [ADR-0179](0179-consequencia-do-descumprimento-declarada-na-parte-do-processo.md), o esquema declara `consequenciaDoDescumprimento` na exigência e `consequenciaDoDescumprimento` no grupo de comprovação, `consequenciaDaAusencia` na banca, `consequenciaDaFaltaDeEnvio` no formulário e `abrePrazoParaReenvio` na exigência e no grupo. Até a primeira publicação em produção, o esquema é editado no lugar, sem versão nova.

## Emenda (2026-11-26) — o cadastro de reserva por chamada na `v1`

A `v1` ganha a propriedade `cadastroDeReserva` em `documento.schema.json`, na própria `v1`, pelo mesmo motivo das emendas anteriores: a `v1` ainda não congelou. A propriedade é uma lista de itens definidos em `cadastro-de-reserva.schema.json`, com o mesmo nome do bloco do documento congelado (ADR-0109, emenda 10).

- `numeroDaChamada`, como `pessoasDaReservaPorVaga`, não é exigido pelo esquema: a chamada sem número é recusada pelo domínio. `pessoasDaReservaPorVaga` informa quantas pessoas da reserva a chamada convoca por vaga. `participacaoDaReserva` é a opção do edital para a reserva da chamada (`ANTECIPA_A_HABILITACAO` ou `ASSUME_NA_MESMA_CHAMADA`, UNI-REQ-0505), com `participacaoDaReservaRotulo` só de leitura na exportação.
- O esquema declara só o teto de 2.147.483.647, o limite do inteiro gravado. A presença e o mínimo do número, a repetição de chamada e a exigência da opção quando há pessoas da reserva, que a quantidade zero recusa, são regra de negócio: a API os recusa com os erros de domínio, todos de uma vez, no caminho do item (`cadastroDeReserva[i].numeroDaChamada`, `cadastroDeReserva[i].pessoasDaReservaPorVaga`, `cadastroDeReserva[i].participacaoDaReserva`).
- A propriedade ausente equivale à lista vazia: o processo sem cadastro de reserva.
- Rascunho: ao salvar e importar, as recusas do cadastro de reserva e da manifestação não impedem o salvamento; aparecem como diagnóstico no ponteiro do item, pelas mesmas regras de domínio da gravação por dimensão; a recusa (422) vem na publicação/retificação. A exportação do rascunho traz `participacaoDaReservaRotulo` com o rótulo atual.

**Confirmação:** o teste de contrato valida o exemplo publicado e os três envelopes de referência convertidos contra a `v1`, que agora inclui o cadastro de reserva.

## Emenda (2026-11-26) — a manifestação de interesse na `v1`

A `v1` ganha a propriedade `manifestacaoDeInteresse` em `documento.schema.json`, na própria `v1`, pelo mesmo motivo das emendas anteriores: a `v1` ainda não congelou. A propriedade é um texto, definido em `manifestacao-de-interesse.schema.json`, com o mesmo nome do bloco do documento congelado (ADR-0109, emenda 10).

- O valor é `UMA_VEZ` ou `CONFIRMA_A_CADA_CHAMADA` (UNI-REQ-0503). Os dois preveem a manifestação e a exigem; o segundo exige ainda a confirmação a cada chamada. Não há propriedade separada para "prevista", "exigida" ou "confirmação a cada chamada", nem para o prazo da manifestação, que é da publicação de cada chamada.
- A propriedade ausente é a manifestação não prevista. Não existe valor para "não prevista", e a ausência não impede a publicação.
- O código fora da lista é recusado pelo esquema na forma e, pelo domínio, com o erro `uniplus.selecao.manifestacao_de_interesse.codigo_desconhecido`, no caminho `manifestacaoDeInteresse` e sem repetir o valor.
- Rascunho: ao salvar e importar, a recusa da manifestação não impede o salvamento; aparece como diagnóstico no ponteiro `/manifestacaoDeInteresse`, pela mesma regra de domínio da gravação por dimensão; a recusa (422) vem na publicação/retificação.

**Confirmação:** o teste de contrato valida o exemplo publicado e os três envelopes de referência convertidos contra a `v1`, que agora inclui a manifestação de interesse, e o teste de paridade confere que a lista do esquema é a do catálogo do domínio.

## Emenda (2026-11-28) — páginas, termos, opções e regras de cálculo seguem a posição na lista, dentro da `v1`

**Contexto.** Em um formulário, os itens e os grupos compartilham a mesma sequência de `ordem`, e a posição em duas listas separadas não expressa um grupo entre dois itens. As demais listas do formulário e da coleta não têm essa intercalação.

**Decisão.** Páginas, termos, opções e regras de cálculo seguem a posição na lista, como já diz a emenda de 2026-11-17. Itens e grupos mantêm `ordem`, única no formulário.

**Consequência.** O esquema perde o campo `ordem` da página, do termo e da regra de cálculo; a opção já não o tinha. O documento que ainda o traz nesses lugares é recusado como propriedade desconhecida. Como a `v1` ainda não congelou, o esquema e o envelope `0.0.57` (número da época; hoje é `0.0.59`) são editados no lugar (ADR-0109), sem versão nova.

## Emenda (2026-11-29) — a fase e a etapa não declaram parecer individual, dentro da `v1`

Sai da fase do cronograma e da etapa a propriedade `emiteParecerIndividual`, como decide a emenda 6 da [ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md). A fase ou a etapa que ainda a traz é recusada como propriedade desconhecida, com o caminho. A mudança é feita na própria `v1` pelo mesmo motivo das emendas de 2026-11-20: a `v1` ainda não foi fechada (não existe a pasta `publicadas/`, e nenhuma tag do repositório contém a `v1`). O exemplo em `contracts/selecao/configuracao/exemplos/` acompanha o contrato novo.

**Confirmação:** o teste de contrato confere que o exemplo publicado valida contra o esquema e que o documento com `emiteParecerIndividual` na fase e na etapa é recusado como propriedade desconhecida, com o caminho.

## Emenda (2026-11-30) — opções e quantidades do dado, dentro da `v1`

Sai `opcoes` do item em `item-do-formulario.schema.json`. Entra `coleta.opcoesDosDados`: cada item tem `dadoCodigo`, `opcoes`, `quantidadeMinimaDeEscolhas` e `quantidadeMaximaDeEscolhas`. As quantidades são inteiros ou nulos. Cada opção tem `codigo` e `rotulo`, sem `ordem`; a posição na lista determina a ordem, como na emenda de 2026-11-28 e na [ADR-0136](0136-catalogo-de-fatos-do-candidato-administravel.md).

Embora esta ADR preveja uma `v2` para a retirada de propriedade, a mudança é feita na própria `v1`, como na [ADR-0179](0179-consequencia-do-descumprimento-declarada-na-parte-do-processo.md), até a primeira publicação em produção. A `v1` ainda não foi fechada: a pasta `publicadas/` não existe e nenhuma tag a contém. O item do formulário que ainda traz `opcoes` é recusado como propriedade desconhecida, com o caminho.

Ao salvar e importar o rascunho, as recusas de negócio não impedem o salvamento e aparecem como diagnóstico. Na publicação e na retificação, impedem a operação com resposta 422. O erro de domínio aponta o caminho no documento, por exemplo `/coleta/opcoesDosDados/0/opcoes/1/codigo`, conforme as [ADR-0173](0173-regras-da-configuracao-sobre-declaracoes-parciais.md) e [ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md).

**Confirmação:** o teste de contrato valida o exemplo publicado e recusa o item que ainda traz `opcoes`.

## Emenda (2026-12-03) — curso da lista de espera

O bloco `opcoesDeCurso` passa a admitir `indicaCursoDaListaDeEspera`, booleano opcional. A ausência equivale a `false`. O documento congelado registra a declaração junto ao número de opções para que a inscrição siga a versão publicada.

## Emenda (2026-12-06) — limites mais estreitos de números e textos, dentro da `v1`

A `v1` passa a declarar o máximo de cada número e o tamanho de cada texto que o banco grava. Assim, o valor que a coluna não comporta é recusado como forma do documento, e não mais pelo domínio ao gravar. A mudança é feita na própria `v1`, sem trocar `versaoFormato`. O marco "até a primeira publicação em produção" das emendas anteriores é a publicação do primeiro processo seletivo em produção, que ainda não aconteceu. Os novos limites ficam registrados na própria `v1`.

- **Números com casas decimais.** Os números da etapa, do item de avaliação e dos prazos de recurso declaram máximo de 99.999.999.999.999,9999 e múltiplo de 0,0001 (até quatro casas decimais), iguais à coluna do banco.
- **Inteiros.** Todo inteiro declara máximo: 2.147.483.647, ou o da coluna, quando for menor.
- **Textos.** O código do tipo de fase passa a ter até 60 caracteres (eram 80) e o formato do modelo de documento até 4 (eram 30), iguais à coluna.
- **Cidade da oferta de curso.** O nome passa de 250 para 150 caracteres, igual ao cadastro de cidades, pelo limite declarado no Kernel.
- **Tipo de documento da exigência.** O código passa de 60 para 50 caracteres, igual ao cadastro de tipos de documento.
- **Pesos e nota de corte do ENEM.** O peso por área tem múltiplo de 0,01 e máximo 99,99, e a nota de corte tem múltiplo de 0,001 e máximo 1000, iguais aos limites do cadastro; a nota é só de leitura no documento e continua escrita com quatro casas, sem mudar o hash.
- **Classificação de proteção.** O código tem até 20 caracteres, conforme uma constante do Kernel lida pelo cadastro, pela Autorização, pela Configuração e pela Seleção.
- **Cópias de cadastros.** A coluna da cópia nunca é menor que a do cadastro, para comportar todo valor aceito pelo dono.
- **Documentos já existentes.** Nenhum documento que poderia ser publicado passa a ser recusado, porque o valor acima dos novos limites já era recusado pelo domínio ou pela coluna. O rascunho já gravado com valor acima do novo limite continua abrindo e sendo exportado. Quando é salvo de novo, o documento inteiro é recusado (422), e a resposta aponta o caminho do campo.
- **Mensagem e causa.** Para máximo, múltiplo e tamanho, a mensagem do esquema diz o limite lido do próprio esquema, em texto fixo, sem repetir o valor digitado e sem contar casas decimais. A causa do valor acima do máximo deixa de ser `uniplus.validacao.formato`, emitida pelo domínio, e passa a ser `uniplus.selecao.documento_da_configuracao.valor_invalido`, sob o código principal `uniplus.selecao.documento_da_configuracao.forma_invalida`.

**Confirmação:** o teste de paridade confere que cada máximo, múltiplo e tamanho do esquema é igual à constante do domínio e à coluna do banco. O teste de contrato confere que todo número com casas decimais declara máximo e múltiplo, que todo inteiro declara máximo, e que o valor acima do máximo é recusado com a causa nova, no caminho do campo.

## Emenda (2026-12-06) — dados que o recurso pode comprovar e tipo do documento adicional, dentro da `v1`

Pela emenda 7 da [ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md), a definição comum do recurso, usada pela fase e pela etapa em `comuns.schema.json`, ganha duas propriedades opcionais:

- `procedimentoDeRecurso.dadosQueORecursoPodeComprovar`: lista de códigos de dado, no mesmo formato do `dadosComprovados` da exigência, sem repetição. Ausente, vale a lista vazia.
- No recurso, `tipoDoDocumentoAdicionalCodigo`: o código do tipo de documento do documento adicional, com `tipoDoDocumentoAdicionalRotulo` só de leitura na exportação.

As duas são acréscimos opcionais: o documento que não as traz continua válido, e a `v1` não muda de versão. O documento congelado leva os mesmos nomes ([ADR-0109](0109-envelope-canonico-v2-do-congelamento.md)), e, do tipo do documento adicional, leva também os limites e a classificação copiados ao congelar.

Ao salvar e importar o rascunho, as recusas de negócio aparecem como diagnóstico no ponteiro do item, por exemplo `/.../procedimentosDeRecurso/0/dadosQueORecursoPodeComprovar/1`. Na publicação e na retificação, impedem a operação com resposta 422, todas de uma vez ([ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md)), sem trazer outro conteúdo além do código do dado.

**Confirmação:** o teste de contrato valida o exemplo publicado com as duas propriedades e recusa código de dado repetido na lista.

## Emenda 17 (2026-12-12) — Declarações opcionais das bancas e da pré-análise no formato 1

**Contexto.** O edital precisa declarar como as bancas são compostas e atuam, como começa o prazo de recurso e quais partes do processo participam da pré-análise. Os documentos publicados antes dessas declarações precisam continuar válidos e exportáveis.

**Decisão.** O esquema JSON `v1` aceita os acréscimos abaixo. Todos são opcionais no esquema. O domínio confere a declaração apresentada e, na publicação e na retificação, cobra sua presença quando o funcionamento escolhido exige o dado. As referências usam códigos de cadastro ou chaves locais. As propriedades de banca ficam em `bancasRequeridas[]` na fase e em `bancas[]` na etapa; as demais ficam nas partes indicadas abaixo.

| Campo | Declaração | Quando ausente |
|---|---|---|
| `regraDeDeliberacao.faixaDeIntegrantes` | Objeto com `minimo` e `maximo` inclusivos para titulares, em ato individual sem votação. A faixa substitui `integrantes`. O domínio confere exclusividade, limites e o mínimo já calculado. Os suplentes são declarados em `suplentes`. | Vale o número exato de titulares declarado em `integrantes`. |
| `regraDeDeliberacao.temVicePresidente` | Booleano. `true` permite à unidade designar, na operação, no máximo um vice-presidente, obrigatoriamente entre os titulares; vice suplente é recusado. | A composição segue sem vice. `false` tem o mesmo efeito. |
| `publicacoesPrevistas[].bancaResponsavelChave` | Chave da banca que tem autoridade para publicar o item aplicável. A configuração confere a referência e a autoridade declarada. A operação confere a designação da presidência: a presidência publica quando não há substituição vigente, e o vice publica somente com substituição registrada e vigente. | A autoridade segue o caminho vigente da unidade. |
| `publicacoesPrevistas[].bancasQuePublicamChaves` | Lista das bancas que publicam o resultado por banca no mesmo item previsto; exclui a indicação singular nesse item. | Não há associação de várias bancas ao item. |
| `modalidadesDaConvocacao` | Lista de códigos explícitos das modalidades da convocação atendidas pela banca. A publicação e a retificação conferem cobertura do público sujeito à análise e recusam interseção parcial entre competências do mesmo tipo. Competências iguais admitem bancas paralelas. | A ausência não determina a competência; publicação e retificação exigem a declaração, ressalvadas as ausências históricas protegidas. |
| `limiteDeCadastrosPorAvaliador` | Inteiro positivo que limita os cadastros simultaneamente em análise ou pré-análise, conforme a banca. A publicação e a retificação exigem o valor quando o funcionamento declarado depende dele. | O comportamento anterior se aplica aos fluxos que dispensam essa declaração. |
| `encaminhamentosEntreBancas` | É uma lista opcional da fase ou da etapa. Cada entrada identifica, em `bancasChaves`, todas as bancas paralelas de uma competência e declara `formaDeEncaminhamento` como `AUTOMATICA` ou `MANUAL`. A publicação e a retificação conferem o pertencimento das chaves, o conjunto completo de bancas, a unicidade da declaração por competência e a presença da forma quando o fluxo exigir. | Aplica-se a regra cabível na versão fixada. |
| `formaDeAtribuicaoAosAvaliadores` | Cada banca com trabalho individual pode declarar `formaDeAtribuicaoAosAvaliadores` como `AUTOMATICA`, `MANUAL` ou `ESCOLHA_DO_AVALIADOR`. A publicação e a retificação exigem `limiteDeCadastrosPorAvaliador` quando a operação declarada depende dele. A versão congela as declarações feitas. A exportação histórica conserva as ausências. Nos `PUT` integrais, o cliente devolve as declarações, limites e referências que pretende conservar. | Conserva a operação prevista na versão publicada. |
| `tipoDocumentoDoTermoCodigo` | Código do tipo de documento do termo de confidencialidade. Em dezembro de 2026, é aceito e guardado com a identidade de origem do tipo em duas colunas, sem efeito. A partir de fevereiro de 2027, a publicação e a retificação conferem a referência e a proteção e congelam o modelo ativo e o arquivo disponível conforme a ADR-0188. | O edital deixa a banca sem essa exigência. |
| `formaDaSessao` | `formaDaSessao.forma` como `PRESENCIAL`, com `formaDaSessao.local`, ou `VIDEOCONFERENCIA`, com `formaDaSessao.enderecoInstitucional` HTTPS. Só a informação institucional integra a configuração. Horário, participantes e convite restrito pertencem à sessão agendada. | A banca fica sem sessão por esse mecanismo. |
| `itensDeConferencia` | Lista da banca com `chave`, `texto` e, opcionalmente, `modalidadesDaConvocacao` por item. A chave é estável e única dentro da banca. Sem filtro no item, ele vale para todas as convocações atendidas pela banca. | Segue a avaliação anterior, sem a lista nova. |
| `regraRecurso.formaDeAberturaDoRecurso` na fase ou `recursos[].formaDeAberturaDoRecurso` na etapa | Escolha entre `RESULTADO_PRELIMINAR_CONSOLIDADO`, com um prazo por chamada, e `RESULTADO_POR_BANCA`, com prazo próprio por publicação. Conferem-se a correspondência entre preliminar, recurso e definitivo e a escolha exigida para o fluxo novo. A identidade da publicação por chamada, banca e ciclo segue a emenda da ADR-0158. | A versão anteriormente publicada mantém sua forma de abertura. |
| `regraDeDivisaoDeVotos` | Escolha do processo para o resultado definitivo quando a avaliação e o recurso da heteroidentificação ficam divididos. A única regra admitida por ora é `RESULTADO_FAVORAVEL_A_PESSOA_CANDIDATA`, nos termos do edital. Os resultados de cada votação permanecem registrados. | O fluxo anterior segue sem aplicar a regra nova por presunção. |
| `declaracaoDeParticipacao.liberacao` | Em dezembro de 2026, liberação somente por `declaracaoDeParticipacao.liberacao.data`. A alternativa `declaracaoDeParticipacao.liberacao.marco`, com valor `RESULTADO_DEFINITIVO_PUBLICADO`, fica para fevereiro de 2027, com alcance a confirmar pelo PO. A função na banca e a portaria são copiadas da designação na emissão. | A emissão fica indisponível para a banca. |
| `admiteConferencia` | Sinalizador do tipo de etapa, editável no cadastro e somente leitura na configuração exportada. | O tipo não admite o caráter de conferência. |
| `faseProdutoraChave` e `etapaProdutoraChave` | Na etapa de conferência, uma única referência identifica a fase ou etapa que produz os dados. Se a produtora for etapa, o formulário também informa `etapaProdutoraChave`, mantendo `faseChave`. A exigência continua apontando para o formulário pelo `formularioCodigo`. | Os vínculos anteriores dos formulários são suficientes para o fluxo sem pré-análise. |
| `etapaDePreAnaliseChave` | Na fase ou etapa de análise, identifica a etapa de conferência que serve àquela análise. As referências pertencem ao mesmo processo e são conferidas em conjunto. | A pré-análise fica desativada para aquela análise. |

*Nota histórica: a emenda «Uma lista por banca e condições dos itens», ao fim desta ADR, substitui o filtro por modalidade do item e a persistência da lista e das modalidades descritos acima e nos parágrafos seguintes.*

A tabela `selecao.encaminhamentos_entre_bancas` e o campo `encaminhamentosEntreBancas` entram depois do corte de 15/12/2026, na próxima mudança de banco que já precisar acontecer, sem parada só para isso. Até lá, a convocação vai direto à única banca da competência. `formaDeAtribuicaoAosAvaliadores` entra no corte, com o limite (uniplus-api#3712).

**Persistência das relações.** A chave local da banca é única no processo inteiro, garantida por `bancas` conforme a [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md). Modalidades da banca e do item de conferência, itens de conferência e bancas publicadoras são gravados em tabelas filhas, com chaves e unicidade relacionais, sem `jsonb` ou `text[]` nessas estruturas novas. Cada item previsto tem uma tabela de publicadoras com `banca_id` comum, que admite a banca própria e a herdada da fase. A edição e a publicação conciliam as relações na mesma transação. O formato de troca não muda; o documento publicado e o rascunho seguem as ADRs 0100 e 0190.

Nas modalidades, o par dono e código é chave primária, a identidade de origem é obrigatória e única por dono, e há índice para consultar citações. Os itens de conferência têm identidade própria, chave local única por banca e posição única por banca conferida ao fim da transação. Um indicador nas bancas e nos itens distingue o filtro omitido do filtro declarado vazio. Nos vínculos de publicadoras, o par de item previsto e banca é chave primária, com índice inverso; a remoção do item remove seus vínculos.

**Consequências.** O documento de troca continua com `versaoFormato: 1`. O esquema e a OpenAPI gerada incluem os novos campos, e os `PUT` de substituição integral exigem devolver as declarações, chaves e referências que se pretende conservar. Omissão retira a declaração do rascunho. As exportações históricas conservam ausentes os campos novos e preservam o comportamento, inclusive a composição exata das bancas existentes. Uma nova forma do conteúdo congelado tem leitura própria ao lado das formas já publicadas, conforme a ADR-0175. A projeção histórica conserva os bytes gravados, o resumo de integridade, os identificadores e a versão.

**Referências e alcance.** Configuração nas issues [#3697](https://github.com/unifesspa-edu-br/uniplus-api/issues/3697), [#3710](https://github.com/unifesspa-edu-br/uniplus-api/issues/3710), [#3699](https://github.com/unifesspa-edu-br/uniplus-api/issues/3699), [#3712](https://github.com/unifesspa-edu-br/uniplus-api/issues/3712), [#3701](https://github.com/unifesspa-edu-br/uniplus-api/issues/3701), [#3702](https://github.com/unifesspa-edu-br/uniplus-api/issues/3702), [#3703](https://github.com/unifesspa-edu-br/uniplus-api/issues/3703) e [#3704](https://github.com/unifesspa-edu-br/uniplus-api/issues/3704). ADRs-0123, 0158, 0171, 0173, 0174, 0175 e 0188. [Esquema de bancas](/home/jeferson/Projects/workspaces/uniplus/repositories/uniplus-api/contracts/selecao/configuracao/v1/bancas.schema.json:71) · [Definição comum da publicação prevista](/home/jeferson/Projects/workspaces/uniplus/repositories/uniplus-api/contracts/selecao/configuracao/v1/comuns.schema.json:61)

### Complemento (2026-12-13)

**Contexto.** O limite pertence à declaração da banca e precisa ser reproduzível pela versão que governa a operação.

**Decisão.** O formato 1 admite `limiteDeCadastrosPorAvaliador` nas declarações de banca de fase e etapa. O valor é inteiro positivo. A gravação confere o valor declarado e a publicação ou retificação confere sua presença quando o funcionamento configurado exigir limite. A nova versão congela o valor declarado. Quando ausente e dispensável, aplica-se o comportamento anterior. Em um `PUT` integral, omitir o campo retira a declaração no rascunho.

**Consequências.** A persistência da declaração usa coluna inteira anulável com `CHECK > 0` nas declarações filhas da opção S. Os documentos já publicados conservam a ausência do campo, os bytes, a versão, o resumo de integridade e os identificadores. Esta redação substitui a orientação do parecer pleno de manter o limite declarado fora do documento congelado.

A coluna da tabela de bancas é `lugar` (`LugarDaBanca`); as chaves de banca referenciam `selecao.bancas`.

### Complemento (2026-12-13) — referência a banca

A existência e o alcance da banca citada são diagnóstico no documento editável e no processo em rascunho, inclusive ao cadastrá-lo a partir da importação. Na publicação e na retificação, são conferidos em conjunto, na ordem de entrada. O formato 1 cita bancas por chave local.

A recusa de código de catálogo inexistente no cadastro segue a regra vigente. A retificação é um envio único, com a mesma conferência em conjunto e a mesma gravação da publicação, sem rascunho de retificação. O alcance da retificação segue a ADR-0175, Emenda 3; quando ela incluir bancas, usa o mesmo plano de identidades das bancas, sob a trava do processo e o `If-Match` vigentes, antes de congelar. As citações usam `bancaResponsavelChave` e `bancasQuePublicamChaves`, conservando a chave declarada e a posição de cada ocorrência pendente. Os UUIDs somente de leitura das declarações de banca são ignorados na importação; as chaves resolvidas apontam para `selecao.bancas`. Nos PUTs integrais, devem ser devolvidos os IDs das bancas mantidas e as chaves ou listas a conservar; omissão retira a declaração e `[]` declara lista vazia.

Nas tabelas de vínculos de publicadoras, a chave declarada é conservada mesmo sem resolução, e a FK para a banca é anulável enquanto pendente. Esta regra ajusta a descrição anterior do par de item e banca como chave primária.

## Emenda (2026-12-13) — identidade dos itens de lista pela propriedade declarada no esquema

**Contexto.** O documento identifica cada formulário pelo `codigo` já exigido no esquema. A comparação de listas precisa reconhecer os formulários mantidos, incluídos e retirados por essa identidade e conferir sua ordem na retificação.

**Decisão.** Uma lista cuja identidade não é a propriedade `chave` pode declarar `x-propriedadeIdentificadora` no esquema da lista. O valor nomeia uma propriedade textual obrigatória do item, resolvida no esquema referenciado, inclusive por `$ref`. A leitura do esquema recusa a anotação quando a propriedade está ausente, não é textual ou não é obrigatória. Em `/formularios`, a anotação declara `codigo`.

A comparação usa a identidade para reconhecer inclusão, retirada e manutenção; a posição serve para conferir a ordem e apontar recusas. Listas com `chave` e listas sem identidade declarada seguem a comparação existente. A anotação não é campo do documento, não muda a unicidade do domínio e não altera os documentos aceitos pela `v1`.

**Consequência.** A evolução, a exportação e a importação do documento não mudam. O leitor do esquema em `Infrastructure/DocumentoDaConfiguracao/FormaLidaDoEsquema.cs` passa a resolver a anotação.

## Emenda (2026-12-13) — Uma lista por banca e condições dos itens

**Contexto.** Toda banca tem identidade comum no processo, e pessoas da mesma modalidade podem ter documentos diferentes a comprovar.

**Decisão.** Cada banca, de fase ou de etapa, tem uma lista de conferência ligada a `selecao.bancas`, identidade comum definida na [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md). O item declara `chave`, `texto` e `condicoes` opcional, no formato `condicoesAlternativas` das exigências: todas as comparações de uma alternativa devem valer e basta uma alternativa verdadeira. Sem `condicoes`, vale para toda a competência da banca; `condicoes: []` não vale para ninguém; alternativa vazia é recusada. `modalidadesDaConvocacao` sai do item e permanece na banca, onde define sua competência.

A aplicação usa o mesmo avaliador das exigências, `PredicadoDnf`, sobre os dados aceitos e efetivados que a banca pode usar quando atua. A configuração aceita somente dados disponíveis e alcançáveis quando a banca atua, considerando a fase mais tardia do catálogo, da produção e das dependências do dado e, na mesma fase, a precedência do produtor; na pré-análise, considera a conferência do envio da produtora vinculada. Condição falsa ou indeterminada retira o item da lista e impede a marcação; «Não se aplica» é uma resposta de quem avalia um item aplicável. A marcação identifica a banca, a chave do item e a versão publicada que rege a avaliação, além de referenciar a evidência imutável efetivamente usada. A projeção protege a própria aplicação do critério: para quem não tem acesso, omite o item inteiro.

A gravação usa tabelas relacionais em `selecao`, sem JSON, array, associação polimórfica ou novo gatilho:

- `itens_de_conferencia_da_banca`: `id` UUID como chave primária, `banca_id` obrigatório com chave estrangeira para `bancas(id)` e exclusão em cascata, `chave_local`, `texto`, `posicao` e `condicoes_declaradas` obrigatórios. A posição é positiva; chave e posição são únicas por banca, e a unicidade da posição é conferida ao fim da transação. `condicoes_declaradas` distingue a omissão de `[]`.
- `condicoes_do_item_da_banca`: uma comparação por linha, com chave estrangeira obrigatória para o item, alternativa, posição, código do dado e operador; alternativa e posição são positivas, com unicidade do conjunto item, alternativa e posição. As restrições conferem a coerência entre operador e valor; para comparação escalar, exatamente uma coluna de texto, inteiro ou booleano é preenchida.
- `valores_da_condicao_do_item`: uma linha de texto por posição do operando de `ALGUM_DE` ou `NENHUM_DE`, com chave estrangeira para a condição e posição positiva e única por condição. A própria condição identifica a lista mesmo sem valores; uma chave estrangeira composta com o operador pode restringir os filhos aos operadores de lista.
- `modalidades_da_banca`: `banca_id` obrigatório com chave estrangeira para `bancas(id)` e exclusão em cascata; chave primária `(banca_id, modalidade_codigo)`. `modalidade_origem_id` é obrigatório, diferente do UUID vazio, único por banca e indexado para consulta de citações. Guarda o código e a identidade de origem, sem chave estrangeira entre módulos.

As colunas de forma de atribuição, faixa, vice, limite, sessão e liberação continuam em `bancas_requeridas` e `bancas_da_etapa`, pois cada banca tem uma única declaração. As duas declarações preservam a fase ou etapa responsável, a ordem nesse lugar e as regras próprias de cada uma. Os vínculos de publicadoras mantêm a chave declarada e a posição, com `banca_id` anulável enquanto pendente, e garantem a unicidade do par resolvido `(publicacao_prevista_id, banca_id)`.

**Consequências.** Fase e etapa continuam declarando suas bancas com `versaoFormato: 1`: a forma anterior do item, com filtro por modalidade, nunca chegou à versão principal do código nem foi publicada, então a troca por `condicoes` é um acréscimo opcional sobre o formato vigente. A versão publicada preserva o sentido de cada marcação, novas conferências usam a evidência vigente e cada pessoa recebe apenas a projeção autorizada. Esta emenda substitui, para a lista e as modalidades, a orientação anterior de duas tabelas de itens e quatro de modalidades, separadas por fase e por etapa, assim como as descrições anteriores desta ADR incompatíveis com ela. A reorganização preserva as versões já gravadas; a forma coordenada `0.0.60` segue a [ADR-0109](0109-envelope-canonico-v2-do-congelamento.md).

## Emenda (2026-12-14) — Cadastro de listas de conferência, copiado para a banca

**Contexto.** A lista de conferência da banca era declarada só no processo. A mesma lista serve a muitos editais, como a conferência da documentação de cotas por faixa de renda. O líder técnico decidiu em 14/12/2026: «concordo, a lista fica no edital com tela de cadastro, segue o conceito de cadastro de configuracoes e uso por copia».

**Decisão.** A lista continua no edital. Ela pode vir de um cadastro institucional de listas de conferência, no módulo Configuração, com tela própria. O cadastro segue o conceito do modelo de formulário: cadastro na Configuração (UNI-REQ-0144) e cópia para o processo pela [ADR-0061](0061-referencia-cross-modulo-via-snapshot-copy.md) e pela [ADR-0171](0171-formularios-do-processo-ligados-as-fases.md).

- **Cadastro.** Cada lista do cadastro tem código único, nome, descrição opcional e situação ativa ou inativa. Os itens têm a mesma forma do item da banca: `chave`, `texto`, posição e `condicoes` opcionais, no formato e com a semântica da emenda anterior.
- **Conferências do cadastro.** O cadastro confere o código único da lista, a forma dos itens e a unicidade das chaves. Pelo validador comum, confere também a existência dos dados, a compatibilidade dos operadores e os valores que o catálogo já define. Os valores que dependem da oferta, a origem dos dados e a disponibilidade deles quando a banca atua são conferidos na configuração do processo, pela emenda anterior, porque dependem da fase de cada processo. Na publicação e na retificação, a recópia ao congelar inclui os dados citados nos itens e confere de novo as definições, as opções, a proteção e as dependências. As causas independentes se acumulam e saem por família e posição de entrada. A falta de uma informação impede só as conferências que dependem dela.
- **Cópia.** Quem configura a banca, no rascunho ou na retificação, escolhe uma lista ativa do cadastro. A tela lê a lista inteira, de uma mesma revisão gravada, pela leitura administrativa do cadastro. Os itens da banca são substituídos de uma vez, na ordem do cadastro, com as chaves, os textos e as condições. A cópia entra pelo fluxo de gravação vigente do rascunho, ou no documento integral da retificação, como uma lista digitada no edital, sem operação nova na Seleção. No `PUT` integral, o cliente devolve todos os itens que quer conservar; omitir `itensDeConferencia` retira a declaração do rascunho. Itens mantidos pela mesma chave conservam a identidade na banca. Se uma condição impedir a cópia inteira, a gravação é recusada e a lista anterior permanece; nenhum item é descartado para completar a cópia. Depois disso, os itens são da banca e quem configura pode editá-los livremente.
- **Sem vínculo vivo nem origem.** A banca guarda apenas os itens, em `itensDeConferencia`, no formato 1. O identificador, o código e o nome da lista de origem ficam só no cadastro: a banca não guarda chave estrangeira nem a origem. Nisso a lista difere do modelo de formulário, que registra a origem. A ADR-0061 deixa essa escolha livre, e a origem da lista não decide nada. Mudar ou desativar a lista no cadastro não altera banca nenhuma que já a copiou.
- **Desativação.** Excluir uma lista do cadastro significa desativá-la. A lista conserva o código e fica indisponível para cópias novas até ser reativada. Como no modelo de formulário, a desativação não consulta processos e não há recusa por citação (emenda de 04/12/2026 da ADR-0061).
- **Gravação.** Tabelas relacionais no esquema `configuracao`: `listas_de_conferencia`, `itens_da_lista_de_conferencia`, `condicoes_do_item_da_lista` e `valores_da_condicao_da_lista`. Os itens pertencem à lista, as comparações ao item e os valores de lista à comparação, com as chaves estrangeiras no próprio esquema `configuracao`. As colunas são tipadas, e `condicoes_declaradas` distingue a omissão de `[]`. A lista e as partes dela são gravadas na mesma transação, e o controle de concorrência da lista cobre também a mudança feita só nos itens ou nas condições. O modelo de formulário guarda o conteúdo em JSON; a lista não, porque segue o desenho relacional dos itens da banca da emenda anterior, e coluna JSON só entra com consulta ao líder técnico.
- **Permissões.** A Configuração declara `configuracao:listas-de-conferencia:consultar`, para a leitura administrativa e a escolha de lista ativa, e `configuracao:listas-de-conferencia:manter`, para criar, alterar, desativar e reativar ([ADR-0151](0151-catalogo-de-permissoes-em-codigo-por-modulo.md)). Escolher uma lista para a banca exige a consulta ao cadastro e `selecao:processos:configurar` no contexto autorizado do processo. As duas permissões são conferidas antes de ler o conteúdo protegido. A aplicação do modelo de formulário confere só a permissão do processo; a lista confere as duas por decisão explícita. Importar, salvar ou retificar um documento que já traz os itens segue as permissões da operação sobre o edital, e publicar a retificação exige também `selecao:processos:publicar`.
- **Publicação e retificação.** O documento de configuração e a versão publicada guardam só a cópia, sem campo novo. A cópia é congelada em cada versão publicada e só muda por retificação. Trocar a lista de uma banca mantida segue o alcance da alteração de banca de fase futura da [ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md), Emenda 7. Chamadas e marcações anteriores continuam regidas pela versão que as identificou.

**Consequências.** O formato `versaoFormato: 1` da banca não muda, e a composição da banca em andamento não muda. Um documento importado continua trazendo a lista completa e não depende do cadastro do ambiente que o recebe. Uma lista revisada no cadastro só chega a um processo se alguém a copiar de novo no rascunho ou numa retificação. O cadastro e a tela entram em issues próprias da API e da web. A emenda anterior continua valendo para a lista da banca e para a forma dos itens.

## Emenda (2026-12-15) — impedimento declarado na banca de recurso e envio com o cadastro em análise

**Contexto.** Duas decisões do líder técnico de 15/12/2026 acrescentam declarações ao documento de configuração: a banca que julga recurso de primeira instância pode impedir quem avaliou a pessoa candidata de julgar o recurso dela (ADR-0158, Emenda 10), e o formulário pode bloquear o envio comum enquanto o cadastro estiver em análise (ADR-0171, Emenda 10).

**Decisão.**

- **Banca.** A banca de fase ou de etapa aceita `impedeQuemAvaliouDeJulgarORecurso`, booleano opcional, gravado na própria banca em `bancas_requeridas` e `bancas_da_etapa` por migration nova, somada às existentes. Ausente, o autor não declarou e a banca não exige o impedimento. `true` e `false` são declarações do autor, que a exportação devolve. Só `true` impede quem avaliou de julgar o recurso de primeira instância.
- **Formulário.** O formulário aceita `permiteEnviarComOCadastroEmAnalise`, booleano opcional. Ausente, vale «Sim».
- **Formato.** As duas chaves são opcionais no formato 1 e não mudam `versaoFormato`. A exportação devolve a declaração explícita e preserva a omissão. No `PUT` integral, omitir a chave retira a declaração do rascunho. A retificação usa o documento integral, e a tela de retificação mostra a alteração antes do envio.

- **Critério de atribuição do recurso.** A banca que julga a primeira instância aceita `criterioDeAtribuicaoDoRecurso`, opcional, com os valores `PREFERIR_QUEM_AVALIOU`, `SOMENTE_OUTRO_AVALIADOR`, `SEM_PREFERENCIA` e `EXIGIR_MESMA_COMPOSICAO` ([ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md), Emenda 12). Ausente, aplica a forma de atribuição sem preferência. Fica gravado na distribuição dos cadastros da banca, em coluna anulável com restrição de valores, por migration nova.

**Consequências.** O documento congelado recebe as três chaves na forma coordenada `0.0.60` (ADR-0109, Emenda 16). As telas de bancas da fase e da etapa e a tela do formulário oferecem as opções com rótulo e recusas acessíveis (WCAG 2.1 AA e e-MAG 3.1).

## Emenda (2026-12-15) — justificativa do motivo de decisão mantido na retificação

**Contexto.** A emenda de 2026-11-23 (item 3) trata como só de leitura o que acompanha a referência e o que é derivado, e diz que diferença só nesses campos não é mudança na retificação. A `justificativaDaInclusao` do motivo de decisão não consta dessa lista, e a retificação a tratava como mudança: o motivo mantido com justificativa diferente era recusado como alteração ainda não aceita. A ADR-0175, Emenda 3, define que a justificativa é administrativa, vale na inclusão e fica gravada na versão em que o motivo entrou.

**Decisão.** No documento da retificação, a `justificativaDaInclusao` é entrada apenas na inclusão do motivo. Para o motivo mantido, o texto enviado, inclusive omitido ou diferente, não conta como mudança e não altera a justificativa gravada na inclusão, que a exportação devolve como está. A conferência da justificativa (obrigatória, sem caractere nulo, até 1.000 caracteres) vale só para o motivo incluído.

**Consequências.** Não muda o formato 1 nem a `versaoFormato`. A retificação deixa de recusar o motivo mantido por diferença de justificativa; a recusa dos motivos incluídos sem justificativa continua (ADR-0174, item 3).

## Emenda (2026-12-15) — referência de conta de assinante no rascunho

**Contexto.** O item 7 admite salvar o rascunho com código de cadastro inexistente, apontado como diagnóstico. Em `assinantes` (ADR-0193), o código é o identificador opaco de uma conta, que pela forma não se distingue de um CPF, e-mail ou nome digitado por engano. Guardá-lo ou repeti-lo no diagnóstico gravaria ou devolveria dado pessoal.

**Decisão.** Para `assinantes`, a referência de conta desconhecida é recusada pela posição ao gravar o rascunho (422), sem guardar nem repetir o texto, e o rascunho não é salvo com ela. Os problemas de negócio de referências já verificadas (repetida, inativa, sem aceite, sem autoridade) seguem como diagnóstico, e um rascunho incompleto continua salvo. A mensagem informa a posição humana da pessoa na lista, nunca a conta, o nome, o CPF ou o contato; a extensão `identificadores` identifica a fase. O item 7 vale para os demais códigos de cadastro.

**Consequências.** O teste de rascunho prova que o texto enviado numa posição desconhecida não aparece na resposta, na base, em log nem em métrica.

## Emenda (2026-12-15) — Vazio é ausência no documento de configuração

**Contexto.** A análise da retificação apontava diferenças que não existem quando o mesmo dado vem escrito de outra forma: nulo ou lista vazia contra campo ausente, o mesmo instante com outra precisão, o mesmo número com outra grafia. Quatro pontos do documento davam à lista vazia um sentido próprio, contra a regra do líder técnico de 15/12/2026: nunca se usa vazio como valor possível; se está vazio, aquela configuração não existe.

**Decisão.**

1. No documento de configuração, valor nulo, lista vazia e objeto vazio equivalem a campo ausente. Para comparar, a retificação leva os dois lados (versão publicada e documento enviado) à mesma forma por uma só normalização, `NormalizacaoDoDocumento`, guiada pelo esquema: retira a propriedade nula, de lista vazia ou de objeto que ficou vazio, escreve o instante e o número na forma única e não altera o documento enviado. Dois textos que representam o mesmo instante são iguais, e um microssegundo de diferença continua sendo diferença; o mesmo número é o mesmo número. Elementos de lista nunca são retirados.
2. A exportação omite nulo e lista vazia. O perfil de integridade do envelope, os bytes congelados das versões já publicadas, o resumo e o ETag não mudam.
3. A lista vazia deixa de ter sentido próprio e passa a ser recusada, na importação, na tela e na retificação, com o lugar apontado, nestes pontos: `condicoes` do item de conferência da banca; as alternativas de condições em todo lugar em que são usadas (exibição de página e de campo, obrigatoriedade e impedimento condicionais, regras de cálculo e condições da exigência de documento); e o valor dos operadores de lista (`ALGUM_DE` e `NENHUM_DE`), que continua obrigatório. Quem quer «sem condição» omite o campo; a falta da condição continua aceita e quer dizer «vale sempre», inclusive na regra de cálculo da ampla concorrência.
4. Esta emenda substitui: na emenda de 2026-12-13, «`condicoes: []` não vale para ninguém» e a distinção entre omissão e `[]` em `condicoes_declaradas`. Nos itens de conferência novos, «declarado» equivale a «não vazio»; a coluna e o indicador existentes permanecem só para ler o que já foi gravado ou congelado, sem migration. As `modalidadesDaConvocacao` da banca (omitida = todas; `[]` = nenhuma) não mudam nesta emenda: tratam-se em decisão própria, e até lá a comparação da retificação não distingue a omissão de `[]` nesse campo.
5. O atendimento especializado do processo sem nenhum item ofertado (condição, recurso ou tipo de deficiência) é «não configurado», na conferência da tela e na leitura do documento: a publicação e a retificação exigem ao menos um item, e o rascunho continua salvando sem ele. Nenhum bloco do documento é exceção à regra.
6. A lista de conferência cadastrada na Configuração recusa `condicoes` com lista vazia, no cadastro e na atualização, com o lugar apontado; omitir `condicoes` continua valendo para todos. É o mesmo ponto de leitura que serve ao item de conferência do documento, sem segunda conferência.
7. A exigência de documento de aplicabilidade condicional sem nenhuma condição de aplicação nunca valeria para ninguém e é recusada, com o lugar apontado, na importação, na retificação (exigência incluída ou reenviada) e no cadastro pela tela, com o código `DocumentoExigido.CondicionalSemCondicao`. A exigência geral sem condição continua aceita. Na retificação, trocar a aplicabilidade de exigência já mantida segue recusado pela comparação, como qualquer mudança de campo de exigência mantida. O que já está gravado continua sendo lido sem conferência nova.
8. A lista de anexos do pedido de retificação não é parte do documento de configuração e não muda: a lista vazia deixa a nova versão sem anexos, e o pedido sem a lista mantém os anexos vigentes.

**Consequências.** A leitura do que já está congelado continua tolerante a `[]`; a recusa vale na entrada de dados e na conferência feita ao congelar. A exportação omite `[]` também nas modalidades da banca; nenhum processo publicado declara lista vazia nesse campo. O mesmo vale para os dois usos antigos de lista vazia que a regra do líder técnico retira: `condicoes: []` de item de conferência (antes «não vale para ninguém») e operando vazio de `ALGUM_DE` e `NENHUM_DE`; a exportação os omite, e nenhum processo publicado os declara. O operando é obrigatório: para corrigir um documento com operando vazio, informe ao menos um valor ou retire a condição. Um documento que traga lista vazia nesses pontos passa a ser recusado até ser corrigido (omitir o campo, ou, no operando de `ALGUM_DE` e `NENHUM_DE`, informar valores). O esquema JSON não ganha `minItems`: a recusa fica no domínio, por posição, para acumular as causas (ADR-0125). Em `assinantes`, o congelado não muda (ADR-0109, ADR-0193).

## Emenda (2026-12-15) — público da etapa e modalidades da banca

**Contexto.** A cobertura das bancas precisa respeitar o público declarado para cada etapa. A omissão das modalidades da banca deixa de significar atendimento a todas (UNI-REQ-0651, UNI-REQ-0470 e UNI-REQ-0398).

**Decisão.** Cada etapa declara `condicaoDoPublico` pelo mecanismo de condições existente: as alternativas são ligadas por «ou» e as condições de cada alternativa por «e». A condição usa somente dados escalares de catálogo disponíveis quando a etapa atua. Antes da convocação, usa a modalidade da inscrição (`MODALIDADE`); depois, a modalidade da convocação. Uma etapa automática que vale para todos declara explicitamente todas as opções de modalidade oferecidas. Cada banca, inclusive a recursal, declara em `modalidadesDaConvocacao` ao menos uma modalidade que atende; a omissão não significa todas.

Nas gravações novas, a condição e a lista são obrigatórias: ausência e lista vazia são recusadas com diagnóstico no campo, inclusive no cadastro do processo a partir do documento e nas gravações estruturadas de etapas e fases. Publicação e retificação também recusam essas ausências e listas vazias, ressalvada a proteção de fases iniciadas ou concluídas da Emenda 11 da [ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md). Salvar o documento como rascunho aceita as declarações incompletas e informa o diagnóstico por campo. Uma condição impossível é recusada na publicação e na retificação.

Para uma etapa anterior à inscrição cuja condição cita a modalidade, a fase de inscrição pode ser marcada como no mesmo momento da anterior; isso não dispensa a declaração da condição.

A conferência das modalidades alcançadas pela condição e das bancas segue a Emenda 14 da [ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md). Quem não satisfaz a condição não passa pela etapa.

**Consequências.** A condição opcional no esquema cabe na `v1`: o formato de intercâmbio é preservado e muda a conferência das gravações novas. O esquema continua aceitando a omissão e listas externas vazias para rascunhos e exportações históricas. Uma versão já congelada sem declaração é lida como «declaração ausente», sem presumir atendimento a todos; sua exportação omite a propriedade ausente e seus bytes e SHA-256 são preservados. A forma congelada nova segue a Emenda 18 da [ADR-0109](0109-envelope-canonico-v2-do-congelamento.md).

## Emenda (2026-12-16) — conferências do resultado por banca e do motivo da análise documental

**Contexto.** A emenda de 2026-12-14 declarou a forma de abertura do recurso com `RESULTADO_POR_BANCA`, e a Emenda 18 da ADR-0158 define quando a publicação e a retificação a recusam.

**Decisão.** Nenhum campo novo. O documento declara a forma em `regraRecurso.formaDeAberturaDoRecurso`, na fase, ou em `recursos[].formaDeAberturaDoRecurso`, na etapa. Com `RESULTADO_POR_BANCA`, o item previsto do preliminar indica ao menos uma banca em `publicacoesPrevistas[].bancasQuePublicamChaves`, e o do definitivo repete o mesmo conjunto ou omite a lista. Quando a banca avalia a análise documental e pode indeferir, `motivosDeDecisao` traz ao menos um motivo desfavorável do tipo `ANALISE_DOCUMENTAL` escolhido para a fase ou a etapa. As recusas apontam o caminho da posição no documento e dizem o que falta.

**Consequências.** Não muda o formato 1, a `versaoFormato` nem o registro da configuração publicada. A exportação histórica mantém as ausências.

**Referências.** ADR-0158, Emenda 18. [api#3703](https://github.com/unifesspa-edu-br/uniplus-api/issues/3703)

## Emenda (2026-12-18) — o atendimento especializado só é obrigatório com prova presencial

**Contexto.** O item 5 da emenda de 2026-12-15 exigia ao menos um item de atendimento especializado na publicação e na retificação, sem exceção. O processo sem prova (por exemplo, o que classifica pela nota do ENEM) não oferece atendimento (UNI-REQ-0012), e a exigência impedia retificar os processos já publicados sem item.

**Decisão.** (Decisão do líder técnico de 18/12/2026.) A publicação e a retificação exigem ao menos um item ofertado (condição, recurso ou tipo de deficiência) apenas quando o processo declara prova presencial. Com `provaPresencial.temProvaPresencial` falso, o bloco `atendimento` pode ficar sem item, na publicação nova e na retificação. Com a prova ainda por declarar, só a falta dessa declaração é apontada (ADR-0174, Emenda 1). O rascunho continua salvando sem item. Esta emenda substitui, no item 5 da emenda de 2026-12-15, a frase «a publicação e a retificação exigem ao menos um item» e «nenhum bloco do documento é exceção à regra»; o resto do item continua valendo: o atendimento sem item segue «não configurado» na conferência da tela e na leitura do documento.

**Consequências.** Nenhum código de erro novo, nenhuma migration e nenhuma mudança no contrato REST. O registro da configuração publicada grava o bloco de atendimento vazio quando o processo não tem item, e a leitura e a exportação reproduzem o mesmo bloco. A conferência `atendimento_especializado_ausente` passa a depender da declaração da prova presencial; a retificação que passa a declarar prova presencial já exige o item.

**Referências.** [api#3889](https://github.com/unifesspa-edu-br/uniplus-api/issues/3889); [api#3818](https://github.com/unifesspa-edu-br/uniplus-api/issues/3818).

## Emenda (2026-12-18) — o documento declara a importação das notas do INEP, a fase que contém a etapa e o bloco de preenchimento das vagas

**Contexto.** Os documentos de configuração precisam declarar o tipo novo de fase «Importação das notas do INEP» e referenciar a fase que contém a etapa de nota ([ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md), Emenda 20). A [ADR-0196](0196-o-calculo-da-classificacao-e-feito-por-processo-inteiro-e-fica-registrado-sem-mudar.md) cria o bloco único de preenchimento das vagas e limita a precisão da nota.

**Decisão.** O formato vigente usa `tipoFaseCodigo`, `faseChave`, `bancasRequeridas` e `motivosDeDecisao` para declarar o tipo novo, a fase que contém a etapa, as bancas exigidas e os motivos. A retificação altera os valores e os vínculos autorizados (ADR-0175, Emenda 15) e preserva a identidade da etapa. O bloco novo `preenchimentoDasVagas` declara a ordem de ocupação, o quadro de remanejamento e o momento do remanejamento, cada um citando uma regra do catálogo, e a lista de modalidades quando o conjunto é fechado. A precisão da nota admite no máximo 4 casas.

**Consequências.** Os documentos de configuração dos editais ganham revisão nova com essas declarações; esta ADR não fixa o número da revisão. O esquema do formato só muda quando houver mudança de contrato, como a prevista para `preenchimentoDasVagas`, e a chave nova entra na próxima forma da versão publicada (ADR-0109, Emenda 20).

## Emenda (2026-12-22) — a exigência de envio no documento de configuração

**Contexto.** A [ADR-0072](0072-correlacao-exigencia-por-id-congelado.md), emenda de 2026-12-22, permite que uma exigência use o arquivo enviado em outra.

**Decisão.** `exigenciaDeEnvioChave` é propriedade opcional da exigência no esquema `v1`; ausente, a exigência recebe o próprio envio. No `PUT` que substitui os documentos exigidos, omitir a propriedade retira o vínculo. Ao formar a chave de uma exigência nova, o servidor não usa chave que o pedido cita como exigência de envio.

**Consequências.** Documentos `v1` sem a propriedade continuam válidos. Quem grava os documentos exigidos pela tela devolve a propriedade que leu, para não retirar o vínculo. A forma publicada que guarda o vínculo está na [ADR-0109](0109-envelope-canonico-v2-do-congelamento.md), Emenda 22.

## Emenda (2026-12-24) — a unidade das bancas no documento de configuração

**Decisão.** A etapa aceita `unidadeDasBancasCodigo`, opcional, com o código de uma unidade do cadastro. Nome e sigla acompanham o código só para leitura e não contam como mudança na comparação. O campo cabe na `v1`: o documento sem ele continua válido e com o mesmo sentido. Omitir o campo retira a declaração. O código inexistente gera aviso no rascunho e recusa na publicação e na retificação. O acesso às bancas é definido pela ADR-0159.

## Emenda (2026-12-24) — o modo de distribuição das pessoas entre as bancas sai do documento de configuração

**Contexto.** A Emenda 17 previa declarar no edital a forma de encaminhamento entre as bancas de uma mesma competência, em `encaminhamentosEntreBancas`. O modo de distribuição das pessoas organiza o trabalho das bancas e pode mudar depois da publicação, o que exigiria retificar o edital a cada mudança.

**Decisão.** Esta emenda decide que o modo de distribuição das pessoas é definido na operação das bancas, fora da publicação do edital. `encaminhamentosEntreBancas` não entra no documento de configuração nem na versão publicada. A unidade responsável pela fase define o modo de cada análise, automático ou manual, com os códigos `AUTOMATICA` e `MANUAL` em `formaDeEncaminhamento`. A análise é identificada pela primeira banca declarada entre as que têm o mesmo lugar (fase ou etapa), o mesmo tipo, as mesmas categorias de documento e as mesmas modalidades. Cada mudança é um registro que não se altera, em `selecao.formas_de_encaminhamento`. Quem define, o que vale sem definição e a quem a mudança se aplica estão na emenda de 2026-12-24 da [ADR-0187](0187-cada-convocacao-tem-a-propria-habilitacao.md).

Esta emenda substitui, na Emenda 17, a linha de `encaminhamentosEntreBancas` na tabela de declarações e a previsão da tabela `selecao.encaminhamentos_entre_bancas`. `formaDeAtribuicaoAosAvaliadores`, que trata da divisão dos cadastros dentro da banca, não muda.

**Consequências.** Mudar o modo não exige retificação. A tabela `selecao.encaminhamentos_entre_bancas` não será criada. Não mudam o formato 1, a `versaoFormato` nem o registro da configuração publicada.

**Referências.** [api#4277](https://github.com/unifesspa-edu-br/uniplus-api/issues/4277); UNI-REQ-0651.

## Emenda (2026-12-24) — banca cadastrada pela unidade e quantidade de bancas

**Decisão.** A banca cadastrada não tem declaração no documento; a publicação deixa de recusar o tipo de banca com menos de duas bancas.

**Referências.** [ADR-0199](0199-a-unidade-cadastra-as-bancas-de-cada-analise.md).

## Emenda (2026-12-24) — a lista de conferência é escolhida pela unidade, por análise

**Contexto.** A lista de conferência orienta o trabalho de quem avalia. Declarada no edital, qualquer ajuste de texto exige retificação.

**Decisão.**

1. A unidade que cuida das bancas escolhe, no cadastro institucional, a lista de cada análise do processo. Todas as bancas da análise usam a mesma lista, inclusive as cadastradas pela unidade.
2. A escolha guarda uma cópia dos itens, a lista de origem, a autoria e o instante, e não se altera. Trocar a lista cria outra escolha. Mudar ou desativar a lista no cadastro não altera as escolhas feitas.
3. O parecer, a conclusão da pré-análise e o voto guardam qual escolha foi lida. A consulta deles mostra o texto dos itens dessa escolha.
4. Quando a lista é trocada com o trabalho em andamento, quem leu a anterior precisa ler a nova antes de concluir. A resposta já marcada só se mantém no item com a mesma chave e o mesmo texto.
5. Com lista, todos os itens exigem resposta. Sem lista, o parecer e o voto são aceitos, e a consulta informa que a análise está sem lista.
6. Lista que tenha item com condição não pode ser escolhida por enquanto.
7. `itensDeConferencia` continua opcional no documento de configuração. Vale a lista escolhida pela unidade; sem escolha, a declarada no edital; sem nenhuma, a análise fica sem lista.

**Consequências.** A lista muda sem retificação e deixa de fazer parte da configuração pública do processo. Esta emenda substitui a de 14/12/2026 onde ela diz que a lista continua no edital e só muda por retificação.

## Emenda (2026-12-26) — quem recebe o recurso, redesignação e edital dos itens

**Decisão.** O documento de configuração aceita cinco declarações opcionais:

- na banca que avalia, `bancaQueJulgaORecurso`, com `PROPRIA_BANCA` ou `OUTRA_BANCA_DA_ANALISE`, só quando a análise não tem banca dedicada ao recurso;
- na banca, `criterioDeAtribuicaoDoRecurso`, com `QUEM_AVALIOU`, `SOMENTE_OUTRO_AVALIADOR` ou `SEM_PREFERENCIA`. Substitui a lista de valores da emenda de 2026-12-15, que trazia `PREFERIR_QUEM_AVALIOU`; `EXIGIR_MESMA_COMPOSICAO` só passa a ser aceito com a api#3801;
- na banca, `presidenciaPodeRedesignarAnalise` e `presidenciaPodeRedesignarRecurso`, sim ou não. Ausente quer dizer não declarado, e nunca «não»;
- no processo, `identificacao.tipoDeAtoDeReferenciaDaAnalise`, com o código de um tipo de ato do catálogo, até 128 caracteres. Vale para as bancas das chamadas e os recursos delas; a classificação usa a versão do edital do cálculo. O tipo precisa existir e estar vigente e, se congela a configuração, ser o mesmo do ato de abertura ou, na retificação, o da versão 1. As duas conferências só valem para declaração nova ou alterada. Não precisa haver publicação do tipo.

O significado dos campos da banca está na [ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md), Emenda 26. Omitir um campo no documento integral retira a declaração.

**Referências.** UNI-REQ-0644, 0646 e 0647. [api#4075](https://github.com/unifesspa-edu-br/uniplus-api/issues/4075) e [api#3849](https://github.com/unifesspa-edu-br/uniplus-api/issues/3849).
