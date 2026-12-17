---
status: "proposed"
date: "2026-12-17"
decision-makers:
  - "Líder técnico"
consulted:
  - "Proteção de dados"
informed:
  - "Equipe Seleção"
  - "Equipe Web"
---

# ADR-0195: Limite de consultas de conta por pessoa

## Contexto e enunciado do problema

A consulta da conta pelo CPF (ADR-0194) pode ser usada para descobrir quem tem conta testando CPFs. A ADR-0093 limita só os endpoints públicos anônimos, por IP, na borda; não há limite por pessoa autenticada nem código de erro de contrato para ele ([api#3867](https://github.com/unifesspa-edu-br/uniplus-api/issues/3867)).

## Drivers da decisão

- O limite vale por conta de quem consulta, em todas as bancas e em todas as réplicas da API.
- Sob concorrência, a última consulta permitida não pode ser consumida por duas requisições.
- O contador não pode virar tabela de auditoria na base da aplicação (ADR-0153).
- Indisponibilidade ou falha de confirmação do contador não pode liberar consultas: a consulta é recusada.

## Opções consideradas

1. **Redis compartilhado.** Operação atômica, mas a chave pode ser removida sob pressão de memória (a referência de infraestrutura usa `allkeys-lru`) e reinicia a contagem sem erro.
2. **Contar na tabela de auditoria com trava de aviso.** Usa histórico de acesso para decidir; contraria a ADR-0153. Rejeitada.
3. **Contador próprio no PostgreSQL.** Escolhida.

## Resultado da decisão

Uma linha por resumo pseudonimizado de (emissor, conta) de quem consulta, com quantidade e vencimento, na tabela `selecao.limites_de_consulta_de_conta`.

1. Uma operação atômica reserva a tentativa antes de qualquer chamada ao Keycloak, sem trava de aviso e sem transação aberta durante chamada de rede. O instante vem do PostgreSQL.
2. Excesso: 429 com `Retry-After` e código próprio. Reserva não confirmada: 503, sem buscar a conta. Falha posterior do Keycloak não devolve a unidade consumida.
3. Só pedido autorizado, para banca confirmada e com CPF válido chega ao contador.
4. Quantidade e período são configuração do ambiente, validada na subida. Valor inicial: 60 consultas por hora por pessoa; não é regra de edital. O período é fixo: começa na primeira reserva da pessoa depois do vencimento anterior e termina após a duração configurada; ao vencer, a contagem recomeça do zero. `Retry-After` é o tempo que falta para o vencimento. Mudança da configuração vale a partir do próximo período.
5. Linhas vencidas são removidas por rotina segura sob concorrência.

## Consequências

- O limite independe do resultado da busca (encontrou ou não).
- A indisponibilidade do contador impede a consulta.
- A tabela guarda só o estado necessário para limitar; não guarda CPF, índice de CPF nem a conta procurada.
- A ADR-0093 continua valendo para os endpoints públicos anônimos.
- Restauração do banco a partir de cópia pode devolver contagens antigas; é risco aceito, limitado ao período e coberto pelo backup que antecede cada migration.
- Prova: corrida da última consulta permitida, falha do contador e limites de tempo na virada do período.

## Prós e contras das opções

- Redis: bom pela operação atômica; ruim porque a chave pode ser removida sob pressão de memória e a contagem recomeça sem erro.
- Tabela de auditoria com trava de aviso: boa por reaproveitar o registro; ruim por contrariar a ADR-0153 e por usar histórico de acesso para decidir.
- Contador no PostgreSQL: bom por ser comum a todas as réplicas e sobreviver a reinício; ruim por exigir tabela, migration e rotina de limpeza.

## Mais informações

Complementa a [ADR-0093](0093-rate-limiting-na-borda-para-reference-data-publico.md), que continua valendo para os endpoints públicos anônimos, e a [ADR-0194](0194-consulta-restrita-de-conta-pelo-cpf-para-designar-na-banca.md).
