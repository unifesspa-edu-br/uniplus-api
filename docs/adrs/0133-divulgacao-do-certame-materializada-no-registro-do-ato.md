---
status: "accepted"
date: "2026-09-17"
decision-makers:
  - "Tech Lead (CTIC)"
consulted:
  - "Backend (CTIC)"
informed:
  - "Equipe Uni+"
---

# ADR-0133: A divulgação do certame é materializada quando o ato normativo se registra

## Contexto e enunciado do problema

A [ADR-0131](0131-portal-como-bff-publico-de-dominio.md) fixou de onde o Portal tira o que mostra e fixou também **quando** um certame aparece: *"um processo aparece no portal quando tem versão de configuração vigente e o ato que a criou está registrado"*. Na seção de confirmações, ela acrescenta que processo inexistente, processo em rascunho e processo cuja publicação teve o registro do ato recusado recebem a mesma resposta de não encontrado.

Esse critério amarra a visibilidade a um fato que vive em **Publicações**, enquanto tudo que a leitura pública precisa para ordenar, filtrar e contar vive em **Seleção**. A fronteira entre os módulos corta uma invariante no meio, e isso tem duas consequências estruturais.

**A primeira é de acoplamento.** Resolver visibilidade a cada leitura obriga a consultar o outro módulo no caminho da requisição — numa superfície anônima, com pico previsível na abertura de inscrições. Pior, o recorte por situação e a contagem por situação são agregações sobre um conjunto que Seleção não consegue definir sozinha: ela não sabe quais dos seus certames são visíveis. O resultado é que a ordem e os números podem discordar do conteúdo servido.

**A segunda é de mérito.** O critério retira do ar um certame **que já era público** quando o ato de uma retificação não se confirma. A recusa de mérito é terminal, então a retirada é indefinida. Publicação é ato público, e torná-la invisível fere a transparência: é para isso que existe retificação de ato, e não supressão.

## Drivers da decisão

- **Transparência da publicação.** O que foi publicado com ato normativo não sai do ar porque um ato posterior falhou.
- **Não divulgar certame sem ato correspondente** — o driver original da ADR-0131, que permanece.
- **Sem acoplamento de disponibilidade entre módulos no caminho da requisição**, numa superfície anônima de alto valor.
- **Ordem, recorte, contagem e conteúdo coerentes entre si**, sem depender de disciplina de quem escreve a consulta.

## Opções consideradas

- **A. Manter o critério e resolver a visibilidade a cada leitura**, consultando Publicações sob demanda.
- **B. Espelhar em Seleção o desfecho do registro**, mantendo a projeção pública calculada a cada leitura.
- **C. Materializar a projeção pública no instante em que o ato se registra** — alternativa que a ADR-0131 já nomeia entre as suas opções, avaliada e não escolhida à época.

## Resultado da decisão

**Escolhida: "C — materializar a projeção pública quando o ato se registra".**

Publicações confirma o registro do ato ao domínio que publicou, com a mesma durabilidade com que recebeu a requisição. Seleção, ao receber a confirmação, materializa a projeção pública do certame a partir da versão de configuração correspondente.

### A existência do registro é a publicidade

Não há estado de "visível" a consultar. **Não existir e não ser público são a mesma coisa**, e é dessa identidade que decorre o resto:

- **Abertura sem ato confirmado**: não há projeção, e o certame não é divulgado. Ele nunca foi público, e divulgá-lo sem ato normativo é o que o critério existe para impedir — o driver original da ADR-0131 é preservado inteiro.
- **Retificação cujo ato não se confirma**: a projeção não avança, e o certame permanece no ar com o conteúdo anterior. Isso **emenda** o critério da ADR-0131, que mandava retirá-lo.

A emenda não encobre a retificação. Enquanto o ato dela não existe, **ela não tem publicidade nenhuma** — o que se serve é o último estado que tem ato normativo. A recusa de mérito permanece terminal e permanece sendo estado que alguém reconcilia; o público deixa de pagar por ela com a ausência do certame.

### A leitura pública deixa de depender de outro módulo

Ordem, recorte por situação, contagem e detalhe passam a resolver sobre a mesma projeção. A coerência entre eles deixa de ser regra a seguir e passa a ser propriedade da forma: não há duas fontes de onde discordar.

O custo de interpretar a configuração congelada passa a ser pago uma vez por publicação, em vez de uma vez por leitura.

### O que a projeção congela

Além do que a configuração congelada carrega, a projeção congela o **título** do certame. Ele é atributo do processo, não da configuração, e antes não havia instante em que fixá-lo. A materialização cria esse instante: uma edição posterior do título só alcança o público quando o ato da retificação correspondente se confirma, como todo o resto do conteúdo.

### Derivado, nunca fonte

A projeção é reconstruível: tudo nela sai da versão de configuração congelada, que permanece a fonte de verdade. Perdê-la custa reprojetar, nunca dado.

## Consequências

### Positivas

- O certame publicado não sai do ar por falha em ato posterior.
- A leitura pública deixa de depender da disponibilidade de outro módulo.
- Ordem, contadores e conteúdo passam a ser coerentes por construção.
- A forma da projeção é fechada: um bloco novo na configuração congelada não alcança o público por descuido.

### Negativas

- **Há um intervalo em que o certame está publicado e ainda não é público** — entre a publicação e a confirmação do registro. É o mesmo intervalo que o critério anterior já produzia; o que muda é que ele deixa de reaparecer a cada retificação.
- **Estado derivado a manter.** Mudar a forma da projeção exige reprojetar o que já está divulgado, e versionar o formato.
- A recusa de mérito continua exigindo reconciliação humana, e agora o sintoma é mais silencioso: o certame fica no conteúdo antigo em vez de sumir. Exige alarme sobre o que morre na fila.

### Neutras

- O contrato público não muda de forma por causa desta decisão.

## Confirmação

As três propriedades que a decisão promete são verificáveis em integração, contra a infraestrutura real:

- a publicação retorna e o certame ainda não é público; ele passa a ser quando o registro do ato se confirma;
- a retificação avança a divulgação quando o ato dela se registra;
- **a retificação cujo ato é recusado por mérito não avança a divulgação, e o certame permanece no ar com o conteúdo anterior.**

O terceiro é o que separa esta decisão da anterior.

## Emenda à ADR-0131

O critério de visibilidade daquela decisão passa a ler-se: **um processo aparece no portal quando existe divulgação materializada para ele**, o que ocorre quando o ato que criou alguma das suas versões se registrou.

A cláusula da seção de confirmações que manda o processo cuja publicação teve o registro recusado receber a mesma resposta de inexistente **vale para a abertura e deixa de valer para a retificação**: na abertura não há divulgação a servir; na retificação há, e ela permanece.

Permanece intacto o que aquela decisão fixou sobre o Portal ser um BFF por experiência, sobre o contrato de Seleção ser um Open Host Service com tipos declarados, sobre o critério de visibilidade viver no contrato e não no Portal, e sobre revalidação obrigatória nas respostas públicas.

## Referências

- [ADR-0131](0131-portal-como-bff-publico-de-dominio.md) — o Portal consome um contrato público de Seleção
- [ADR-0108](0108-registro-do-ato-por-mensagem-duravel.md) — o registro do ato viaja no outbox
- [ADR-0105](0105-modulo-publicacoes-registro-central-dos-atos.md) — Publicações é o registro central dos atos
- [ADR-0004](0004-outbox-transacional-via-wolverine.md) — outbox transacional

## Emenda 1 (2026-10-17) — a projeção também deriva do registro do ato do processo

A projeção pública passa a derivar também do registro do ato do processo na Seleção, para o ato que não cria versão de configuração ([ADR-0132](0132-armazenamento-publico-separado-para-documento-publicado.md), emenda 1). Essa fonte é da Seleção e a projeção continua reconstruível a partir dela. O ato avulso só acrescenta documentos à linha do tempo: título e conteúdo da configuração da projeção continuam avançando só com o ato que cria versão. Nenhum outro trecho desta ADR muda.

## Emenda 2 (2026-11-12) — a divulgação é fato durável da transação final

A projeção pública continua derivada, reconstruível e sem acoplar a leitura a outro módulo. Muda o fato de que ela depende: deixa de ser o registro do ato e passa a ser a **divulgação**.

**Trechos substituídos.** A frase "a existência do registro é a publicidade" e o critério da emenda à ADR-0131 leem-se assim: **o certame é público quando existe divulgação gravada para ele**. Registrar o ato no `Publicacoes` é auditoria posterior ([ADR-0105](0105-modulo-publicacoes-registro-central-dos-atos.md), emenda 1) e não condiciona nem retira a divulgação.

- **Dado durável.** A divulgação é gravada uma só vez na transação final, com o instante oficial definido pelo sistema. Se a transação falha, não há divulgação.
- **Comparação pelo fato.** A comparação entre a versão vigente e a divulgada usa esse fato, nunca o estado da saga de efeitos ([ADR-0108](0108-registro-do-ato-por-mensagem-duravel.md), emenda 2) nem o registro no `Publicacoes`.
- **Reconstruir não cria data.** Reconstruir a projeção reaproveita o instante gravado e nunca cria outra data oficial.
- **Recusado por versão defasada.** A divulgação é recusada quando a versão preparada já não é a vigente ([ADR-0104](0104-versao-configuracao-como-agregado-proprio.md)). O ato recusado por versão defasada é **estado terminal**: libera o item para novo preparo, não é visto pelo candidato e seu documento permanece privado ([ADR-0132](0132-armazenamento-publico-separado-para-documento-publicado.md), emenda 2).

Nenhum outro trecho desta ADR muda.

## Emenda 3 (2026-11-13) — só a cópia ao acervo continua posterior

A divulgação é gravada na mesma transação da versão e do ato, e o registro do ato no `Publicacoes` é feito nessa transação ([ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md)). Da "saga de efeitos" sobra apenas a cópia ao acervo ([ADR-0132](0132-armazenamento-publico-separado-para-documento-publicado.md)), que registra o endereço do edital por efeito durável com reentrega. Nenhum outro trecho desta ADR muda.

## Emenda 4 (2026-12-01) — a versão que o certame divulga é a versão atual do processo

A versão de configuração, o ato que a cria e a divulgação do certame são gravados juntos, na mesma transação ([ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md)). Ato recusado não grava versão nem divulgação. Por isso não existe versão sem divulgação, e a versão que o certame divulga é a **versão atual do processo**, a de maior número. "Vigente" continua significando a versão que vale num instante ([ADR-0104](0104-versao-configuracao-como-agregado-proprio.md)). A divulgação continua sendo a projeção pública e a fonte do nome, das facetas e dos endereços do certame.

**Trechos substituídos.** Leem-se assim:

- **Resultado da decisão**, segundo parágrafo: "Ao gravar a versão de configuração e o ato que a cria, a Seleção materializa na mesma transação a projeção pública do certame a partir dessa versão."
- **Abertura sem ato confirmado**: "Abertura cujo ato é recusado: nada é gravado, e o certame não é divulgado."
- **Retificação cujo ato não se confirma**: "Retificação cujo ato é recusado: nada dela é gravado, e o certame permanece no ar com o conteúdo da versão atual."
- **Parágrafo seguinte a essas duas situações**: "A retificação só se torna pública quando o ato dela é gravado; até lá, o que se serve é a versão atual, que tem ato. A recusa do ato volta a quem publicou, na resposta do próprio pedido."
- **O que a projeção congela**: a edição posterior do título só alcança o público quando o ato da retificação correspondente é gravado.
- **Consequências negativas**, primeiro e terceiro itens: "Não há intervalo em que o certame está publicado e ainda não é público: publicar e divulgar são a mesma gravação." e "A recusa do ato volta a quem publicou, na resposta do pedido, e o certame fica no conteúdo anterior."
- **Confirmação**, primeiro item: "a publicação aceita deixa o certame público na mesma resposta; a publicação recusada não grava versão, ato nem divulgação;".
- **Emenda 2, item "Comparação pelo fato"**: "O que o certame divulga é lido da divulgação gravada, e a versão que ela divulga é a versão atual do processo."
- **Emenda 2, item "Recusado por versão defasada"**: "Duas publicações concorrentes do mesmo processo não são gravadas as duas: a segunda é recusada, nada dela é gravado ([ADR-0102](0102-invariantes-coerencia-processo-guard-rails-422.md)) e o documento dela permanece privado ([ADR-0132](0132-armazenamento-publico-separado-para-documento-publicado.md), emenda 2)."
