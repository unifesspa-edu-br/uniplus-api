---
status: "deprecated"
date: "2026-11-30"
decision-makers:
  - "Tech Lead"
consulted: []
informed: []
---

# ADR-0182: O CPF sai mascarado também ao titular, e a máscara devolvida mantém o CPF gravado

> **Descontinuada** em 30/11/2026 por decisão do líder técnico: o dono da inscrição volta a receber completos os CPFs que ele mesmo informou na inscrição (uniplus-api#3273). O próprio CPF ele já revela a partir do login.

## Contexto e enunciado do problema

A ADR-0153 mascara dados nas consultas administrativas e deixa o titular fora dessa projeção. A inscrição hoje devolve ao candidato o CPF completo do titular e dos membros. Sem uma regra para a máscara, o cliente precisaria reenviar o CPF em claro para mantê-lo. A consulta de avaliação da ADR-0143 precisa do mesmo comportamento.

## Drivers da decisão

- Proteger o CPF nas respostas da inscrição e no comprovante.
- Permitir que o candidato mantenha o valor sem reenviá-lo em claro.
- Preservar a ordem das recusas do domínio.

## Opções consideradas

- Mascarar o CPF e reconhecer a máscara do valor gravado.
- Exigir o CPF completo a cada gravação.

## Resultado da decisão

**Escolhida:** mascarar o CPF e reconhecer a máscara do valor gravado.

Todo dado de formato CPF congelado na versão sai como `***.999.999-**`, também ao titular. No rascunho, no envio e na consulta de avaliação, a máscara igual à do CPF válido gravado no mesmo campo e ocorrência é trocada pelo valor gravado antes das conferências. Outro valor segue a validação normal. A máscara nunca é gravada; a troca não recusa, não muda a ordem das recusas da ADR-0125 e não cria código de erro.

## Consequências

### Positivas

- O CPF completo não sai nas respostas da inscrição nem no comprovante.
- O cliente pode devolver a máscara lida ou o CPF completo.

### Negativas

- Em grupo repetível, o cliente devolve a ocorrência inteira para manter seus campos.

### Neutras

- O formato congelado identifica CPF, sem depender de código fixo.
- Estender a regra a outros identificadores exige decisão própria.

## Confirmação

Testes de domínio, aplicação e integração verificam a projeção e a conservação do CPF.

## Prós e contras das opções

### Mascarar e reconhecer a máscara

- Bom, porque evita expor o CPF completo e permite conservar o valor.
- Ruim, porque exige associar a máscara ao campo e à ocorrência gravados.

### Exigir o CPF completo

- Bom, porque dispensa o reconhecimento da máscara.
- Ruim, porque obriga o candidato a reenviar o CPF em claro.

## Mais informações

- [ADR-0125 — domínio como fonte das validações](0125-dominio-fonte-unica-validacao-sem-fluentvalidation-duplicado.md)
- [ADR-0143 — avaliação sob demanda](0143-avaliacao-sob-demanda-dos-fatos-do-candidato.md)
- [ADR-0153 — projeção por proteção](0153-projecao-por-protecao.md)
