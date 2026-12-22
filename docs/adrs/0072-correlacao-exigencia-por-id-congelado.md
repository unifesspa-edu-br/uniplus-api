---
status: "accepted"
date: "2026-05-31"
decision-makers:
  - "Tech Lead"
---

# ADR-0072: Correlação apresentação↔exigência pela identidade congelada (`exigencia_id`), não pelo tipo de documento

## Contexto e enunciado do problema

Ao avaliar o snapshot congelado ([ADR-0070](0070-validacao-runtime-avalia-snapshot-congelado.md)), a validação documental precisa casar cada documento apresentado pelo candidato com a exigência correspondente.

Casar por **tipo de documento** é ambíguo: um mesmo tipo (por exemplo, laudo médico) pode figurar em mais de uma exigência distinta no mesmo processo — atendimento especializado e reserva de vagas, por exemplo — com regras e bases legais diferentes. Além de ambíguo, casar por tipo tenderia a reler a configuração viva para desambiguar, reintroduzindo a dependência que a ADR-0070 eliminou.

A questão a decidir é: **por qual chave o documento apresentado se correlaciona com a exigência congelada**.

## Drivers da decisão

- **Múltiplas exigências do mesmo tipo.** É preciso suportar duas ou mais exigências do mesmo tipo de documento, com regras distintas, no mesmo processo.
- **Não reler o vivo.** A correlação não pode reabrir a leitura da configuração viva no runtime — preservar a imunidade da ADR-0070.
- **Auditabilidade.** A correlação precisa ser estável e reproduzível.

## Opções consideradas

- **A. Congelar a identidade estável da exigência (`exigencia_id`) no snapshot** e correlacionar por ela.
- **B. Correlacionar por tipo de documento** — ambíguo com exigências repetidas e propenso a reler o vivo.

## Resultado da decisão

**Escolhida:** "A — correlação por `exigencia_id` congelado", porque é estável, determinística e dispensa releitura da configuração viva.

O snapshot congela o identificador estável de cada exigência (`exigencia_id`). A apresentação do candidato referencia esse identificador, e a correlação apresentação↔exigência se dá **por `exigencia_id`**. A paridade entre o que foi congelado e o que foi apresentado é avaliada célula a célula por `exigencia_id`.

## Consequências

### Positivas

- Suporta múltiplas exigências do mesmo tipo de documento com regras distintas.
- Correlação estável e auditável sem reler a configuração viva, reforçando a imunidade da ADR-0070.

### Negativas

- Cada apresentação precisa honrar o `exigencia_id` congelado correspondente.

## Confirmação

- **Paridade por `exigencia_id`** entre o snapshot e os documentos apresentados.
- **Determinismo com tipos repetidos:** duas exigências do mesmo tipo resolvem de forma determinística, cada uma pelo fato vivo do candidato que a aciona.

## Mais informações

- Requisito de rastreabilidade: **UNI-REQ-0058**.
- [ADR-0070](0070-validacao-runtime-avalia-snapshot-congelado.md) — a validação avalia o snapshot congelado; a correlação por `exigencia_id` é o que torna esse cruzamento determinístico sem reler o vivo.
- Regra de negócio **RN08** — a identidade da exigência é congelada na publicação.

## Emenda (2026-12-22) — um envio atende mais de uma exigência

**Contexto.** O mesmo documento pode comprovar finalidades diferentes, com consequências diferentes. O histórico escolar, por exemplo, atende a entrega obrigatória, cuja falta elimina, e a comprovação de escola pública, cuja falta retira modalidades. Pedir o arquivo duas vezes não acrescenta prova. Juntar as duas exigências em uma faria quem só deixa de comprovar uma condição de modalidade sofrer a consequência da outra finalidade (UNI-REQ-0665, ADR-0179). O mesmo pode acontecer com qualquer outro tipo de documento.

**Decisão.** (Decisão do líder técnico de 22/12/2026.) Uma exigência pode declarar, pela chave, a exigência em que o arquivo é enviado. A declaração vale para qualquer tipo de documento e finalidade. A apresentação continua ligada ao identificador congelado, o da exigência de envio. A exigência que declara o vínculo não recebe envio próprio: usa a apresentação daquela, na mesma versão publicada. Cada uma mantém condições, base legal, prazo de emissão, validade, decisão e consequência. Formatos, tamanho e quantidade de arquivos são os da exigência de envio.

A exigência de envio:

- existe na mesma configuração;
- não é a própria exigência que a declara;
- não usa o arquivo de outra;
- é geral, está fora de grupo de quantidade mínima e não se repete;
- é do mesmo formulário e do mesmo tipo de documento da que a declara.

A exigência que declara o vínculo não se repete por grupo do formulário, por si ou pelo grupo que a contém, e não pede apresentações que a de envio não garanta, em quantidade ou em identificação (mês, ano ou ocorrência).

**Limites temporários.** Duas recusas valem só enquanto o envio não cobrir o caso:

- exigências de formulários diferentes, até o reaproveitamento de arquivos entre formulários ([api#2252](https://github.com/unifesspa-edu-br/uniplus-api/issues/2252)). Até lá, indica-se uma exigência do mesmo formulário ou cada uma recebe o próprio envio;
- exigência cobrada em fase que coleta inscrição, até o envio único na inscrição. Até lá, cada exigência da inscrição pede o próprio arquivo.

**Consequências.**

- A pessoa envia o arquivo uma vez, e a análise continua separada por finalidade.
- Retirar a exigência de envio exige retirar também o vínculo das que dependem dela.
- Na retificação, o vínculo entra com a exigência nova, de chave nova; não se acrescenta a exigência já publicada.
