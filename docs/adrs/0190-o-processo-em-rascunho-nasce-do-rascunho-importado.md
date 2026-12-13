---
status: "accepted"
date: "2026-12-10"
decision-makers:
  - "Tech Lead (CTIC)"
---

# ADR-0190: O processo em rascunho nasce do rascunho importado

## Contexto e enunciado do problema

O documento importado precisa dar origem a um processo editável antes da publicação, preservando os documentos associados ao rascunho.

## Opções consideradas

Identidade e destino do rascunho:

- A. Criar o processo com o identificador do rascunho e remover o rascunho na mesma transação.
- B. Criar o processo com um identificador novo. Documentos e anexos continuariam ligados ao identificador antigo, com risco de ficarem sem dono.
- C. Manter o rascunho marcado como já usado. Haveria duas fontes para o mesmo processo, e a consulta da unidade dona espera no máximo uma linha.

Conferência no cadastro:

- D. Recusar o que a leitura do documento recusa, a identificação mínima e as regras de declaração e de conjunto, sem cobrar completude.
- E. Recusar só o que o diagnóstico do salvamento aponta. Partes recusadas na leitura seriam perdidas em silêncio.
- F. Fazer toda a conferência da publicação. O processo só poderia ser cadastrado completo, o que impede editá-lo no assistente.

## Resultado da decisão

**Escolhidas: A e D.** A preserva a identidade dos documentos e evita duas fontes para o mesmo processo; D não perde parte do documento em silêncio e não exige o processo completo para cadastrar.

O cadastro cria o processo em rascunho com o identificador do rascunho e remove o rascunho na mesma transação. Documentos, anexos e arquivos continuam ligados ao mesmo identificador. Não há evento de publicação.

O cadastro usa a mesma leitura do documento da publicação. Recusa a identificação mínima ausente, as partes recusadas na leitura e as declarações e regras de conjunto da [ADR-0173](0173-regras-da-configuracao-sobre-declaracoes-parciais.md); não cobra completude para publicação, não lê precedência entre fases do cadastro e não confere no Geo os municípios de prova. A resolução da localidade na leitura permanece. O cadastro recusa motivo desativado no catálogo; como na gravação por parte, tipo de decisão não declarado pelo lugar e cobertura ficam para a publicação.

Após o cadastro, operações sobre o rascunho respondem `ja_cadastrado`. A publicação posterior segue o fluxo do processo da [ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md). O processo em rascunho fica sem exclusão até decisão própria. Esta decisão emenda o § 7 da [ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md).

## Consequências

O processo pode ser editado antes da publicação sem trocar a identidade dos documentos. A completude continua sendo exigida na publicação; a ausência de exclusão do processo exige decisão posterior.

## Confirmação

Testes de unidade conferem o cadastro, suas recusas e a preservação dos motivos; testes de integração conferem os documentos associados e a equivalência com a publicação direta.

## Emenda (2026-12-13) — referência a banca

A existência e o alcance da banca citada são diagnóstico no documento editável e no processo em rascunho, inclusive ao cadastrá-lo a partir da importação. Na publicação e na retificação, são conferidos em conjunto, na ordem de entrada. O formato 1 cita bancas por chave local.

A recusa de código de catálogo inexistente no cadastro segue a regra vigente. A retificação é um envio único, com a mesma conferência em conjunto e a mesma gravação da publicação, sem rascunho de retificação. O alcance da retificação segue a ADR-0175, Emenda 3; quando ela incluir bancas, usa o mesmo plano de identidades das bancas, sob a trava do processo e o `If-Match` vigentes, antes de congelar. No cadastro a partir da importação, a chave declarada pendente é conservada e sua existência e alcance ficam no diagnóstico, sem impedir a criação do processo em rascunho. As demais recusas de cadastro continuam vigentes.
