---
status: "accepted"
date: "2026-12-05"
decision-makers:
  - "Tech Lead"
---

# ADR-0185: Aceite do termo de consentimento como registro único

## Contexto e enunciado do problema

O termo de consentimento previa formas de aceite, mas a forma escolhida nunca foi aplicada
nem o endereço IP foi gravado. O resumo de uma versão incluía a forma junto do texto e da
base legal. A tabela de versões só aceita inclusão, conforme a ADR-0063, e o resumo é
copiado para o documento congelado do processo, conforme a ADR-0109.

## Opções consideradas

- Manter as formas e as colunas, embora não sejam usadas.
- Tratar o aceite como registro único e retirar os campos e as colunas.

## Resultado da decisão

O aceite é um registro único, sem escolha de forma. O resumo de uma nova versão é o
SHA-256, em hexadecimal minúsculo, de duas entradas, nesta ordem: texto e base legal,
normalizados em NFC. Cada entrada é codificada em UTF-8 e precedida pelo seu tamanho em
bytes, em quatro bytes big-endian.

O resumo já gravado nunca é recalculado. Ele foi calculado pela mesma fórmula com três
entradas: texto, base legal e o código da forma, nesta ordem. O código era `A_DEFINIR`,
`REGISTRO_SEM_ENDERECO_IP` ou `REGISTRO_COM_ENDERECO_IP`. As sequências de entrada dos
dois formatos nunca coincidem; como em qualquer resumo SHA-256, uma colisão não é
matematicamente impossível.

Os três campos saem do contrato na versão atual de cada recurso, sem novo tipo de mídia,
em exceção à ADR-0028: o único cliente é a web, implantada logo depois da API. Um campo
enviado por tela antiga é ignorado. As três colunas saem do banco em uma única implantação,
por migration somada, conforme a Emenda 2 da ADR-0170. A retirada ocorre na api#3418,
que absorve a api#3419, conforme [decisão do líder técnico](https://github.com/unifesspa-edu-br/uniplus-api/issues/3418#issuecomment-7440964668).

O documento congelado, envelope 0.0.59, é editado no lugar, sem mudar o número, conforme
a nota de 23/11/2026 da ADR-0109. Em 05/12/2026 não havia processo publicado em HML nem
em PRD, segundo [decisão do líder técnico](https://github.com/unifesspa-edu-br/uniplus-api/issues/3418#issuecomment-7441839138).

## Consequências

O resumo antigo só pode ser refeito com a fórmula antiga e o código da forma. Durante a
troca de versão, a API antiga pode apresentar erro por alguns instantes ao ler ou gravar
termo. Voltar à versão anterior exige restaurar o banco. O líder técnico aceitou os dois
riscos em 05/12/2026, pois não há processo publicado nem inscrição. [Fonte](https://github.com/unifesspa-edu-br/uniplus-api/issues/3418#issuecomment-7440964668).

## Trechos substituídos

Nas ADRs 0109, 0172 e 0174, as referências à forma de aceite do termo e às conferências ou
aos campos que dela dependem deixam de valer. Na ADR-0028, a exigência de novo tipo de
mídia para retirada de campo não se aplica à mudança descrita nesta decisão.
