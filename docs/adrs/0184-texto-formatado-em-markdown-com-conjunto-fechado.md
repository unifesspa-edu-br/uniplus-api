---
status: "accepted"
date: "2026-12-03"
decision-makers:
  - "Tech Lead"
---

# ADR-0184: Texto formatado do Uni+ em Markdown com conjunto fechado, conferido ao gravar

## Contexto e enunciado do problema

O Termo de Confidencialidade e Responsabilidade, o Termo de Uso e o Aviso de Privacidade
precisam de títulos, listas, tabelas, links e destaques. O texto é institucional e público,
sem dado pessoal, gravado por quem tem a permissão de publicar termos e, nos termos, aceito
pelo resumo SHA-256 do texto gravado (ADR-0162). Duas pontas leem o mesmo texto: a API, que
decide o que é gravado, e a web, que mostra a pré-visualização e o texto ao leitor. Se as
duas aceitarem conjuntos diferentes, o autor vê uma coisa e grava outra, ou o leitor vê o
que a API não conferiu. HTML livre abre caminho para script e para link perigoso.

## Opções consideradas

- Markdown CommonMark com tabela e quatro destaques, conjunto fechado conferido nas duas pontas.
- Markdown estendido (contêiner `:::`, atributos `{...}`, cabeçalho YAML).
- Documento estruturado em JSON (ProseMirror ou Portable Text) com esquema.
- HTML com sanitizador.

## Resultado da decisão

Escolhida a primeira opção. A porta de conferência fica no Domain, sua implementação fica
na Application e o Markdig permanece fora do Domain.

### Formato gravado

Grava-se o texto-fonte em Markdown CommonMark 0.31.2 com tabela de barras verticais,
normalizado como na ADR-0162 (NFC, `\n`, sem espaço no fim das linhas e sem espaço nas pontas). Nenhum HTML é
gravado; o resumo do aceite é calculado sobre o texto-fonte. Como a normalização apaga o
espaço do fim da linha, a quebra de linha forçada aceita é a barra invertida no fim da linha.

### Conjunto aceito

| Elemento | Regra |
|---|---|
| Título | Níveis 1 a 4 (`#` a `####`, ou sublinhado com `=` e `-`). Na tela, o nível começa pelo que a página indicar (no termo, `#` vira `h3`). |
| Parágrafo | Com quebra forçada por barra invertida. |
| Lista | Com marcador ou numerada (`1.` ou `1)`), uma dentro da outra até o 4º nível. |
| Negrito e itálico | |
| Link | Destino `http:` ou `https:` com servidor, ou `mailto:`, sem espaços e sem diferença de maiúscula, inclusive `<https://...>` e `<nome@exemplo.br>`. Link de referência é aceito e seu destino é conferido no uso. Título é aceito, mas não é mostrado. |
| Tabela | Linha de cabeçalho e alinhamento por coluna; célula só com texto, negrito, itálico e link. |
| Destaque | `> [!INFORMACAO]`, `> [!ERRO]`, `> [!ATENCAO]`, `> [!SUCESSO]`, sem diferença de maiúscula, sozinho na primeira linha e só no nível de cima do texto; contém qualquer bloco aceito, menos outro destaque. O rótulo exibido (Informação, Erro, Atenção, Sucesso) vem da tabela do Uni+, não do texto. O bloco é `role="note"`, nunca região que se anuncia sozinha. |
| Endereço solto | Texto simples: não vira link e não é recusado. |

### Recusado

Cada ocorrência é uma recusa, com a linha e o motivo. Para um mesmo elemento com mais de
um motivo, vale esta ordem:

1. HTML escrito no texto (bloco ou trecho).
2. Imagem.
3. Código (entre crases, cercado por crases ou til, ou recuado em quatro espaços).
4. Texto riscado.
5. Título de nível 5 ou 6.
6. Link com destino não aceito, inclusive relativo, `#`, `javascript:` e `data:`.
7. Destaque desconhecido, inclusive marcador acentuado ou seguido de texto na primeira linha.
8. Destaque dentro de lista, citação ou outro destaque.
9. Citação comum.
10. Linha de separação.
11. Lista acima do 4º nível: só a lista do 5º nível gera essa recusa.
12. Aninhamento excessivo: “Marcações aninhadas demais; simplifique o texto.”
    O analisador do Markdig se recusa a analisar aninhamento extremo; isso é uma recusa, não erro do servidor.
    Quando o analisador para por aninhamento extremo, não existe árvore: a conferência devolve só essa recusa, na linha 1, e as demais recusas do texto não são avaliadas.

### Conferência na API

- A conferência lê a árvore do Markdig (`UsePipeTables`, `UseAlertBlocks`,
  `UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)` e `UsePreciseSourceLocation`; sem
  `DisableHtml`, para enxergar o HTML e recusá-lo; sem `UseAutoLinks`; sem
  `UseGenericAttributes`). A API não gera HTML a partir do texto.
- Ordem: a permissão vem antes de qualquer leitura; depois vêm a normalização e o tamanho; texto
  recusado por tamanho ou por caractere de controle não passa pela conferência do formato. As
  recusas do formato se somam às dos outros campos (ADR-0125) e, entre si, seguem a ordem de
  linha, ordem do percurso e ordem dos motivos acima. Na mesma linha, o percurso visita quem
  contém antes do contido, da esquerda para a direita, e sempre visita os elementos contidos.
  A coluna não é medida. Texto com qualquer recusa não é gravado.
- Cada recusa é um item de `errors[]` (ADR-0023) com o `field` do campo de texto, um código
  `uniplus.autorizacao.termo.texto_invalido` e mensagem com a linha e o motivo, sem repetir
  o trecho enviado. A linha vai em `posicaoNoArquivo`, membro já existente cuja utilização
  é estendida pela emenda da ADR-0023; a coluna é omitida.
- Linha: número, a partir de 1, da linha do texto normalizado em que o elemento começa.

### Web

- markdown-it 15 (preset `commonmark`, tabela, `linkify: false`) com `@mdit/plugin-alert` 2.2
  (os quatro marcadores, `deep: false`). Tachado e HTML são lidos só para reconhecer e avisar.
- Saída em blocos tipados desenhados por template Angular. Proibidos `innerHTML`,
  `bypassSecurityTrust*` e o HTML gerado pela biblioteca.
- O que não é aceito aparece como texto simples, com aviso de linha e motivo (mesmos motivos
  da API). A web aplica a mesma normalização antes de mostrar e de contar linhas.
- Editor próprio em `libs/shared-ui`: `textarea` nativo, barra só com os elementos aceitos e
  pré-visualização, com histórico próprio de desfazer e refazer. Os destaques usam os tokens
  do Uni+ DS, sem paleta própria.

### Mesmo conjunto nas duas pontas

- `contracts/casos-do-texto-formatado.json`, escrito à mão como `descricoes-de-erros.json`:
  cada caso tem nome, texto normalizado e lista ordenada de recusas, com linha e mensagem do
  motivo; uma lista vazia indica texto aceito.
- API: teste de unidade passa cada caso pela conferência e compara a lista.
- Web: cópia em `libs/shared-data/openapi/`, pelo mesmo procedimento das cópias do contrato
  (ADR-0033 da web); o teste da biblioteca `texto-formatado` compara os avisos com a lista.
- Casos mínimos: cada elemento aceito no limite; cada motivo; marcador em minúscula e com acento;
  `JaVaScRiPt:`; destino com espaço; relativo e `#`; `<https://...>` e
  `<e-mail>`; endereço solto; `~~`; recuo de quatro espaços; `<b>`; `&amp;`; lista no 4º e no 5º
  nível; destaque dentro de lista; quebra por barra invertida.
- Versões fixas. Atualizar markdown-it, `@mdit/plugin-alert` ou Markdig só passa com os casos
  verdes nos dois lados. Mudar o conjunto muda esta ADR, o UNI-REQ-0593, os casos e as duas
  pontas; a web só é mesclada depois da API.

## Consequências

- Positivas: uma especificação aberta, duas implementações com casos comuns, texto pequeno
  e legível na comparação entre versões, editor sobre campo nativo,
  sem caminho para HTML cru.
- Negativas: incisos (`I –`) e alíneas (`a)`) não são listas; cada um é parágrafo separado por
  linha em branco, e o texto colado sem essas linhas vira um parágrafo só. As bibliotecas
  dependem de poucos mantenedores. Visualizador externo mostra destaque como citação. O
  Markdig passa do projeto de teste para produção.
- A descrição pública dos erros (ADR-0178) continua com o subconjunto dela (código, links do
  portal); são textos de públicos diferentes e não se misturam.

## Confirmação

Os casos comuns verdes nas duas pontas; teste ArchUnitNET garantindo que, na produção, só o
namespace da conferência do texto formatado depende de Markdig; regra de lint da web proibindo `innerHTML` e `bypassSecurityTrust*`
na biblioteca; axe-core na pré-visualização e na página do termo.
