---
status: "proposed"
date: "2026-11-10"
decision-makers:
  - "Tech Lead (CTIC)"
consulted: []
informed:
  - "Equipe Uni+"
---

# ADR-0159: Ação interna da fase decidida na unidade responsável pela fase

## Contexto e enunciado do problema

A unidade responsável pelo processo seletivo cadastra, publica e retifica os dados gerais e o cronograma. A unidade responsável por cada fase (`FaseCronograma.UnidadeResponsavel`) conduz as ações internas da fase, mesmo quando não é a dona do processo: publica os documentos dela, designa as bancas dela, julga os recursos dela e conduz chamada, habilitação e matrícula. A etapa segue a unidade da fase que a contém (UNI-REQ-0329 a UNI-REQ-0343).

Hoje toda decisão de acesso da Seleção monta o resource com a unidade dona. A unidade da fase é uma cópia congelada no cronograma e nenhum ponto de acesso a lê. Como a decisão de acesso exige concessão na mesma unidade do resource, sem herança ([ADR-0079](0079-hierarquia-institucional-sem-heranca-de-permissao.md)), quem conduz uma fase de outra unidade precisaria de concessão na unidade dona, o que contraria a regra de negócio.

## Drivers da decisão

- Manter a decisão de acesso como está: uma concessão comparada com uma unidade.
- Decidir pela unidade que o edital publicou, e não pela do rascunho de uma retificação em curso.
- Não haver fase que se resolve "quase": a ação de fase ou decide na unidade da fase, ou recebe a resposta de quem não encontra.

## Opções consideradas

- Manter a decisão na unidade dona e exigir concessão da unidade da fase na dona.
- Herdar a permissão pela hierarquia ou por escopo de auditoria.
- Decidir a ação interna na unidade da fase, lida da versão publicada vigente.

## Resultado da decisão

**Escolhida:** "decidir a ação interna na unidade da fase, lida da versão publicada vigente", porque preserva a decisão de acesso e a ADR-0079 e põe a decisão onde a regra de negócio a coloca.

- A Seleção monta o resource da ação da fase com a unidade da fase no lugar da dona, sempre com o `ProcessoId`, para que o impedimento por inscrição valha. A etapa decide pela unidade da fase que a contém. A ação que por natureza não tem fase decide na dona.
- A unidade da fase e a fase de uma etapa são lidas do envelope da versão publicada vigente, nunca das entidades vivas durante a sessão de retificação. A troca de unidade de uma fase que não começou passa a valer quando a retificação fecha.
- A ação de fase cuja fase não se resolve (inexistente, de outro processo ou sem unidade na versão vigente) recebe o 404 do resource inexistente, sem recorrer à dona, sem consultar o ponto de decisão e sem registro. A negativa por falta de permissão na unidade da fase e o impedimento por inscrição são registrados; a consulta de capacidade não registra; a falha ao publicar a negativa responde 503 ([ADR-0153](0153-projecao-por-protecao.md)).
- A publicação e a retificação recusam a etapa que não declara a fase; o rascunho a aceita. A retificação que troca a unidade de uma fase iniciada é recusada. <!-- Cláusula alterada pela Emenda 1 (2026-11-20), no fim deste documento: o início da fase passa a ter condições. -->Fase iniciada é a que tem o período publicado iniciado ou, sem período, a que já tem ato ou registro; a encerrada conta como iniciada (UNI-REQ-0332 e UNI-REQ-0333).
- A permissão `selecao:documentos-da-fase:publicar` entra no catálogo ([ADR-0151](0151-catalogo-de-permissoes-em-codigo-por-modulo.md)) e é concedida pelo fluxo da [ADR-0152](0152-governanca-das-concessoes-de-acesso.md).

## Consequências

### Positivas

- A unidade que conduz a fase atua com concessão na própria unidade, sem herança e sem escopo de auditoria.
- A decisão de acesso não muda; o Ingresso e os demais trabalhos reutilizam a mesma peça.

### Negativas

- Cada operação de fase precisa ser migrada para a peça, uma a uma, em issues próprias.
- Etapas sem fase declarada deixam de ser publicáveis.

## Confirmação

Testes diretos da peça de decisão e dos leitores da versão vigente, e teste de integração da sessão de retificação aberta, do fechamento e da troca de unidade de fase iniciada.

## Prós e contras das opções

### Decidir na dona

- Ruim, porque exige concessão na unidade dona para quem conduz a fase de outra unidade.

### Herdar pela hierarquia ou por auditoria

- Ruim, porque reintroduz a herança que a ADR-0079 rejeitou.

### Decidir na unidade da fase

- Bom, porque a decisão acompanha a regra de negócio sem alterar a decisão de acesso.
- Ruim, porque cada operação precisa declarar se é de fase.

## Mais informações

- Emendada pela [ADR-0177](0177-efeito-suspensivo-por-periodo-segunda-instancia-e-guarda-da-vaga.md): a fase iniciada é a que começou pela condição de início.
- Complementa a [ADR-0079](0079-hierarquia-institucional-sem-heranca-de-permissao.md), a [ADR-0104](0104-versao-configuracao-como-agregado-proprio.md), a [ADR-0113](0113-fase-x-etapa-eixo-temporal-e-eixo-de-pontuacao.md) e a [ADR-0153](0153-projecao-por-protecao.md).

## Emenda 1 (2026-11-20) — a fase iniciada é a que começou pela condição de início

A [ADR-0177](0177-efeito-suspensivo-por-periodo-segunda-instancia-e-guarda-da-vaga.md) diz que a fase só começa no primeiro fato que pode iniciá-la, a data ou o primeiro ato, quando as condições aplicáveis valem: a fase anterior está concluída, com todos os seus definitivos próprios (ou, se não publica definitivo, com o período encerrado, inclusive prorrogado ou segurado), condição dispensada só nas fases de períodos sobrepostos, e nenhuma suspensão por efeito suspensivo a bloqueia. Fase iniciada passa a ser a que começou assim: o período cuja data chegou sem que a condição valha, ou o ato que a condição não admite, não a inicia. A fase não iniciada nessa situação ainda aceita a troca de unidade pela retificação; a encerrada continua contando como iniciada. O resto desta ADR permanece. A conferência de suspensão ativa entra com a api#1120, conforme a emenda de 18/12/2026 da ADR-0177.

## Emenda 2 (2026-12-17) — tentativa autenticada da consulta de conta para designar

A consulta da conta pelo CPF para designar na banca (ADR-0194) é decidida na unidade responsável pela fase, lida da versão publicada vigente, e a banca é conferida na fase ou na etapa informada. Quem tem a permissão na unidade consulta para qualquer banca dessa unidade; banca de outra unidade recebe o mesmo 404 uniforme de quem não tem a permissão. Quando a fase, a etapa ou a banca não se resolve, a tentativa autenticada dessa operação recebe registro de acesso mesmo assim, com o contexto solicitado guardado à parte e o identificador do recurso ausente (ADR-0153, emenda de 17/12/2026). Nas demais operações da composição da banca, identificador de banca vazio é tratado como banca que não se resolve: 404 uniforme, sem consultar o ponto de decisão e sem registro de acesso. As demais regras dessas operações continuam as vigentes.

## Emenda 3 (2026-12-24) — a etapa pode declarar a unidade que cuida das bancas dela

**Contexto.** A etapa segue a unidade da fase que a contém. Há análises de uma mesma fase cujas bancas são conduzidas por unidades diferentes.

**Decisão.** A etapa pode declarar, na configuração do processo, a unidade que cuida das bancas dela. Sem a declaração, vale a unidade da fase.

- **O que segue a unidade declarada.** As ações sobre as bancas da etapa e as que os integrantes praticam por elas, inclusive as de recurso, entre elas: cadastrar, designar, substituir e retirar integrantes, consultar a conta para designar, escolher a forma de distribuir as pessoas candidatas, indicar e ver a banca de cada pessoa, atribuir as análises, marcar sessões, abrir os cadastros e os arquivos deles, revelar dado pela banca, avaliar e julgar. Na etapa cuja banca importa as notas do INEP, também consultar as inscrições para a importação, importar e resolver os conflitos. Quem integra a banca precisa da designação e da permissão nessa unidade.
- **O que continua com a unidade da fase.** Publicar e prorrogar a chamada, publicar os resultados e os demais documentos da fase, e tudo o que se refere à análise feita na própria fase, sem etapa.
- **Sem herança.** A permissão na unidade da fase não alcança as bancas da etapa que declara outra unidade, nem o contrário.
- **De onde se lê.** Da versão publicada vigente, num só ponto do código, separado do que decide a publicação.
- **Troca.** A retificação inclui, troca ou retira a unidade enquanto a fase da etapa não começou (Emenda 1). O que já foi gravado continua valendo, com a autoria, e o acesso muda quando a versão nova passa a valer.
- **Aplicação.** A regra vale para compor as bancas, consultar a conta para designar e para os atos decididos no contexto da banca. As demais operações sobre as bancas passam a segui-la em mudança própria; até lá, valem na unidade da fase.

**Consequências.** Onde esta ADR e as ADRs 0153 e 0187 falam da unidade responsável pela fase para ação sobre as bancas de uma etapa (as ações descritas na Decisão), vale a unidade declarada na etapa, quando houver. A lista das análises da fase traz a cada pessoa só as que a permissão dela alcança. O aviso de falta de banca vai à unidade que cuida das bancas e, na proposta da chamada, à unidade da fase.

## Emenda 4 (2026-12-24) — a unidade da fase cuida dos arquivos dos atos da fase

1. Quem pode publicar os documentos da fase, na unidade responsável por ela, também envia, confirma, lista, abre e remove os arquivos dos atos dessa fase. A unidade é a da versão publicada vigente.
2. Isso vale só para os arquivos enviados para a fase. Não inclui os da unidade dona do processo nem os de outra fase. O arquivo enviado para uma fase não serve ao ato de outra nem a ato fora das fases.
3. Usar, no ato da fase, um arquivo enviado pela unidade dona exige também a permissão de publicar o processo na unidade dona.
4. A unidade dona, com a permissão de publicar o processo, cuida só dos arquivos do próprio processo, como os da retificação do edital, e dos arquivos das fases pelas quais é responsável. Ela não lista, não abre, não confirma nem remove os arquivos da fase de outra unidade.
5. O arquivo que já saiu em ato publicado não é removido por ninguém.
