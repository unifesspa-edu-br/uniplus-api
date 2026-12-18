---
status: "accepted"
date: "2026-08-03"
decision-makers:
  - "Tech Lead (CTIC)"
consulted:
  - "P.O. CEPS"
informed:
  - "Equipe Uni+"
---

# ADR-0120: Fonte normativa da matriz de remanejamento de cotas e seu alcance institucional

## Contexto e enunciado do problema

A Story #575 modela a cascata de remanejamento das oito modalidades federais da Lei 12.711/2012
(red. Lei 14.723/2023): quando uma cota reservada não é preenchida, a vaga é redirecionada por uma
sequência **ordenada e semântica** de modalidades de destino, até terminar em ampla concorrência.

A lei fixa a lógica de agrupamento (perfis reservados → escola pública → ampla concorrência, art. 3º,
§1º) mas não a ordem célula a célula entre as oito modalidades dentro de cada grupo. Sem essa ordem
fixada por norma, o `declaracao_da_regra` da regra `REMANEJAMENTO_ORDEM_LEI_12711` (regras_do_catalogo, Story #772)
não tem fonte a citar — e o campo `BaseLegal` do seed é, por convenção do projeto (§ Padrões
obrigatórios), preenchimento obrigatório antes de qualquer regra normativa entrar em produção.

A DoR da #575 exigia essa conferência antes de codar o seed. Esta ADR registra o resultado.

## Fonte normativa confirmada

**Portaria MEC nº 704, de 17 de outubro de 2025** (Diário Oficial da União, publicada em 20/10/2025,
Edição 200, Seção 1, p. 36-37). O **Art. 2º** desta portaria insere o **art. 20-A** na **Portaria
Normativa MEC nº 21/2012 (Sisu)** — não na Portaria Normativa MEC nº 18, de 11 de outubro de 2012 (a
mesma norma já citada como base legal de `DISTRIBUICAO_LEI_12711` no seed do rol de regras), que a
mesma Portaria 704/2025 também altera, pelo **Art. 1º**, em dispositivos distintos.

O art. 20-A determina, para vaga reservada da Lei 12.711/2012 sem candidato inscrito: primeiro aos
autodeclarados pretos/pardos/indígenas/quilombolas ou pessoas com deficiência, depois aos egressos de
escola pública, **"de acordo com a ordem disposta no Anexo a esta Portaria"**, por fim à ampla
concorrência.

O Anexo — "Ordem para destinação das vagas remanescentes na chamada regular e na lista de espera do
Sisu" — traz a matriz 8×7 completa, com os mesmos códigos já em uso no seed `DISTRIBUICAO_LEI_12711`
(`LB_PPI`, `LB_Q`, `LB_PCD`, `LB_EP`, `LI_PPI`, `LI_Q`, `LI_PCD`, `LI_EP`), em caixa alta, sem
divergência de grafia a conciliar:

| Vaga remanescente | 1º | 2º | 3º | 4º | 5º | 6º | 7º |
|---|---|---|---|---|---|---|---|
| `LB_PPI` | `LB_Q` | `LB_PCD` | `LB_EP` | `LI_PPI` | `LI_Q` | `LI_PCD` | `LI_EP` |
| `LB_Q` | `LB_PPI` | `LB_PCD` | `LB_EP` | `LI_PPI` | `LI_Q` | `LI_PCD` | `LI_EP` |
| `LB_PCD` | `LB_PPI` | `LB_Q` | `LB_EP` | `LI_PPI` | `LI_Q` | `LI_PCD` | `LI_EP` |
| `LB_EP` | `LB_PPI` | `LB_Q` | `LB_PCD` | `LI_PPI` | `LI_Q` | `LI_PCD` | `LI_EP` |
| `LI_PPI` | `LB_PPI` | `LB_Q` | `LB_PCD` | `LB_EP` | `LI_Q` | `LI_PCD` | `LI_EP` |
| `LI_Q` | `LB_PPI` | `LB_Q` | `LB_PCD` | `LB_EP` | `LI_PPI` | `LI_PCD` | `LI_EP` |
| `LI_PCD` | `LB_PPI` | `LB_Q` | `LB_PCD` | `LB_EP` | `LI_PPI` | `LI_Q` | `LI_EP` |
| `LI_EP` | `LB_PPI` | `LB_Q` | `LB_PCD` | `LB_EP` | `LI_PPI` | `LI_Q` | `LI_PCD` |

O fallback terminal é a ampla concorrência (`AC`) em toda linha — confirmado tanto pelo art. 20-A,
inciso I ("sendo, por fim, destinadas aos estudantes em ampla concorrência"), quanto pelo item 2 do
Anexo ("as vagas restantes serão disponibilizadas aos estudantes da ampla concorrência").

Conferida linha a linha, célula a célula, contra o `declaracao_da_regra` que a #575 semeia em
`REMANEJAMENTO_ORDEM_LEI_12711 v1` — a matriz é idêntica.

## Opções consideradas

O Anexo da Portaria 704/2025, no seu texto literal, regula o remanejamento na chamada regular e na
lista de espera **do Sisu**. A Unifesspa, ao ofertar vagas fora do Sisu sob o mesmo regime de reserva
da Lei 12.711/2012 (`DISTRIBUICAO_LEI_12711`), não está automaticamente obrigada a seguir esse Anexo
por processos seletivos próprios — a matriz precisa de uma decisão de alcance, não só de fonte.

- **A. Restringir a matriz ao Sisu** e deixar processos federais fora do Sisu sem `declaracao_da_regra`
  citável, até que surja norma institucional própria. **Rejeitada:** bloquearia `RN-CASCATA-5` para
  todo processo de regime federal fora do Sisu (ex.: Educação do Campo) sem necessidade — é a mesma
  lei (12.711/2012) e a mesma lógica de agrupamento (art. 3º, §1º) que a matriz do Anexo apenas
  explicita célula a célula; não há motivo jurídico para tratar o regime federal fora do Sisu como
  uma cascata diferente.
- **B. Adotar a matriz do Anexo por prática institucional própria, para toda oferta que usa
  `DISTRIBUICAO_LEI_12711`, dentro ou fora do Sisu — a escolha desta ADR.** Mesma razão pela qual a
  Portaria Normativa MEC 18/2012 já é adotada como base do cálculo de distribuição de vagas
  reservadas em processos fora do Sisu (`DISTRIBUICAO_LEI_12711`, Story #772): a norma nasce no
  contexto do Sisu, mas a Unifesspa já a usa como referência para o regime federal em geral, por não
  haver prática institucional divergente.

## Resultado da decisão

**Escolhida: opção B.** Não há registro de outra ordem já praticada pela Unifesspa em edital fora do
Sisu que divirja desta. Não havendo norma institucional própria conflitante, a matriz do Anexo é a
fonte para toda oferta que usa `DISTRIBUICAO_LEI_12711`, dentro ou fora do Sisu — decisão de negócio
explícita, não presumida. Se a Unifesspa vier a adotar ordem própria divergente para processos fora
do Sisu, é decisão de negócio nova, registrada como nova versão da regra — não uma correção desta ADR.

## Consequências

- `REMANEJAMENTO_ORDEM_LEI_12711 v1` (regras_do_catalogo) semeia esta matriz no `declaracao_da_regra`, com
  `BaseLegal` citando a Portaria MEC 704/2025 (DOU 20/10/2025, Seção 1, p. 36-37) e a Lei
  12.711/2012 — base legal cita a norma, não a decisão de arquitetura que a documenta.
- `RN-CASCATA-5` (Story #575) compara o payload aplicado — fallback + todos os destinos — célula a
  célula contra este `declaracao_da_regra`; divergência é recusada, mesmo com a forma da sequência válida.
- Uma eventual mudança na lei ou no Anexo da Portaria gera **nova versão** da regra (`v2`), nunca
  reescrita da `v1` já congelada em `VersaoConfiguracao` publicada (RN08, append-only).

## Referências

- Portaria MEC nº 704, de 17 de outubro de 2025 (DOU 20/10/2025, Seção 1, p. 36-37) — art. 2º, art.
  20-A e Anexo.
- Portaria Normativa MEC nº 21/2012 (Sisu — redação dada pela Portaria MEC 704/2025, art. 2º).
- Portaria Normativa MEC nº 18, de 11 de outubro de 2012 (redação dada pela Portaria MEC 704/2025,
  art. 1º, em dispositivos distintos do art. 20-A).
- Lei 12.711/2012, art. 3º, §1º (red. Lei 14.723/2023).
- Story #575 (cascata de remanejamento) e Story #772 (regras_do_catalogo, `REMANEJAMENTO_ORDEM_LEI_12711`).

## Emenda 1 (2026-09-03) — "regime federal" alcança toda regra de `EhRamoFederal`

Esta ADR e o gate de conformidade que a implementa (`ProcessoSeletivo.OfertaForaDoRegimeFederal`)
nomeavam o alcance da matriz por igualdade com o código `DISTRIBUICAO_LEI_12711`. O catálogo
passou a ter uma segunda regra do mesmo ramo — `DISTRIBUICAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA`, a mesma
fórmula do art. 10 com uma décima modalidade (`AC_PCD`) no rol admitido — e o alcance decidido
nesta ADR não muda: a matriz do Anexo continua sendo a fonte para toda oferta que aplica a
fórmula do art. 10, dentro ou fora do Sisu, porque a fórmula e a lógica de agrupamento (art. 3º,
§1º) são as mesmas nas duas regras — a variação só amplia o rol de modalidades reconhecidas, não
o cálculo nem o remanejamento das oito modalidades federais.

O que muda é só a nomeação: onde este documento e `OfertaForaDoRegimeFederal` liam
"`DISTRIBUICAO_LEI_12711`", leem agora "toda regra para a qual
`RegraDistribuicaoVagasCodigo.EhRamoFederal` é verdadeiro" — a mesma partição que decide o ramo
de cálculo em `ConfiguracaoDistribuicaoVagas.Criar` (ADR-0115, Emenda 1). Uma terceira regra
federal, se vier a existir, entra automaticamente no alcance desta ADR sem exigir emenda nova,
contanto que compartilhe a mesma fórmula e a mesma matriz de remanejamento.

## Errata de citação (2026-09-08) — art. 20-A é do art. 2º, na Portaria Normativa MEC nº 21/2012

A seção "Fonte normativa confirmada" atribuía o art. 20-A ao art. 1º da Portaria MEC nº 704/2025 e à
Portaria Normativa MEC nº 18/2012. Conferência contra o texto oficial do DOU (apurada na issue #1130)
mostrou a atribuição trocada: o art. 1º altera a Portaria Normativa MEC nº 18/2012, o art. 2º altera
a Portaria Normativa MEC nº 21/2012 (Sisu), e é no bloco do art. 2º que o art. 20-A é inserido — logo
na Portaria Normativa MEC nº 21/2012, não na nº 18/2012.

Esta é uma correção de citação, não uma revisão da decisão: a matriz do Anexo, a opção B (§ "Resultado
da decisão") e o `declaracao_da_regra` de `REMANEJAMENTO_ORDEM_LEI_12711 v1` continuam os mesmos — só a norma que
insere o art. 20-A estava mal atribuída. O texto de "Fonte normativa confirmada", "Consequências" e
"Referências" foi corrigido no lugar para refletir a atribuição certa.

Esta errata também retira `ADR-0120` da `BaseLegal` do seed: ADR é decisão de arquitetura interna, não
base legal — a regra era a única das 25 do catálogo a citar uma ADR nesse campo. A migration
correspondente atualiza `base_legal` e `hash` de `REMANEJAMENTO_ORDEM_LEI_12711 v1` (issue #1454).

## Emenda 2 (2026-12-18) — a matriz das cotas passa a ser carregada pelos quadros de remanejamento

**Contexto.** Esta ADR adota a matriz do Anexo da Portaria MEC 704/2025 como fonte do remanejamento das cotas de toda oferta que aplica `DISTRIBUICAO_LEI_12711`. A [ADR-0196](0196-o-calculo-da-classificacao-e-feito-por-processo-inteiro-e-fica-registrado-sem-mudar.md) decide que o processo declara um quadro de remanejamento por conjunto de modalidades, com uma linha para cada modalidade, e que o cálculo lê só esse quadro.

**Decisão.** A matriz das cotas passa a ser carregada pelos quadros de remanejamento, um por conjunto de modalidades. A regra atual (`REMANEJAMENTO_ORDEM_LEI_12711 v1`) fica para as versões que a congelaram. A fonte normativa não muda; muda o lugar em que a matriz é declarada e lida.

**Consequências.** As versões publicadas continuam regidas pela regra que congelaram, e a comparação com a matriz do Anexo (seção Consequências) e a Emenda 1 desta ADR passam a valer só para essas versões. O quadro novo cobre também as modalidades da Unifesspa, o que a matriz do Anexo não faz. A ordem de ocupação das modalidades vem da regra do catálogo citada pelo processo ([ADR-0196](0196-o-calculo-da-classificacao-e-feito-por-processo-inteiro-e-fica-registrado-sem-mudar.md)); para as modalidades da lei, essa regra segue a Portaria Normativa MEC 18/2012, art. 14, na redação da Portaria MEC 1.127/2024.
