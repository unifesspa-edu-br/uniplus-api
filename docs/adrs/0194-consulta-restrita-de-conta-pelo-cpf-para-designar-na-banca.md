---
status: "accepted"
date: "2026-12-17"
decision-makers:
  - "Líder técnico"
consulted:
  - "Proteção de dados"
informed:
  - "Equipe Seleção"
  - "Equipe Web"
  - "Equipe de infraestrutura"
---

# ADR-0194: Consulta restrita da conta pelo CPF para designar na banca

## Contexto e enunciado do problema

Quem designa um integrante de banca precisa ter certeza de que a pessoa escolhida é a mesma que tem conta no Uni+. Decisão do líder técnico de 17/12/2026: a pessoa é procurada pelo CPF completo, a forma de identidade padrão. Hoje a designação recebe o emissor, o identificador da conta e o nome digitados por quem designa, e a API não tem consulta para encontrar uma conta ([api#3867](https://github.com/unifesspa-edu-br/uniplus-api/issues/3867), parte da [api#3698](https://github.com/unifesspa-edu-br/uniplus-api/issues/3698)).

O Uni+ não guarda o CPF de todas as contas. O CPF chega à API só como atributo do token (ADR-0020); a Seleção guarda um índice cego do CPF apenas de quem se inscreveu, e a Configuração, apenas de quem a gestão cadastrou como assinante, cada módulo com a própria chave (ADR-0121). Quem será designado é, em geral, servidor que nunca se inscreveu nem foi cadastrado. A fonte da relação entre CPF e conta é o Keycloak, que guarda o atributo `cpf` do usuário.

## Drivers da decisão

- CPF completo e exato; nenhuma busca parcial, por nome ou lista (UNI-REQ-0676).
- CPF fora de URL, log, métrica, rastreamento, mensagem de erro e cache de resposta (ADR-0019, ADR-0052).
- Não criar depósito de CPF de todos os usuários nem correlacionar tabelas de módulos diferentes (ADR-0121).
- O Uni+ decide quem pode consultar; o Keycloak só confirma a correspondência (ADR-0078).
- A restrição da ADR-0193 sobre onde o identificador da conta circula vale para o cadastro de assinantes; aqui ele é devolvido a quem tem a permissão de designar, que o usa na designação (emenda da ADR-0193).

## Opções consideradas

1. **Busca administrativa padrão do Keycloak.** O CPF vai na URL da chamada, e a busca por atributo não garante valor exato. Rejeitada.
2. **Tabela local de contas por CPF, preenchida no acesso.** Nasce vazia, não acha quem nunca entrou, cria depósito de CPF e permite casar o índice com o da inscrição. Rejeitada.
3. **Operação própria no Keycloak, só leitura, com o CPF no corpo de um POST.** Escolhida.

## Resultado da decisão

A API chama uma operação restrita do Keycloak institucional, por um cliente de serviço com credencial própria no Vault, por TLS e rede restrita, e que só pode executar essa operação.

1. A operação recebe o CPF de 11 dígitos no corpo e devolve só o identificador da conta (igual ao `sub` que o Uni+ aceita) e o nome para exibição. Só conta habilitada com vínculo de CPF verificável é devolvida.
2. Conta ausente, desativada ou ambígua (duas contas habilitadas para o mesmo CPF) recebe a mesma resposta de «sem conta»; falha ou federação indisponível é falha controlada (503), nunca «sem conta».
3. **Evidência do vínculo.** O vínculo é verificável quando o usuário habilitado tem o atributo `cpf` com os 11 dígitos exatos (ADR-0020), seja ele trazido do gov.br ou do LDAP; o provedor compara depois de normalizar zeros à esquerda perdidos (CPF de 7 a 10 dígitos) e nunca confia em outro atributo. Se a origem não permite verificar (federação indisponível, dado insuficiente), a resposta é falha controlada (503), nunca «sem conta». A homologação cobre: conta do gov.br, conta do LDAP, CPF com zero à esquerda, conta desativada, duas contas para o mesmo CPF, federação indisponível e CPF sem conta.
4. A operação não cria, importa, vincula nem corrige conta. A comparação do CPF reaproveita a normalização do provedor onde ela só lê. Antes de integrar, a verificação no ambiente de homologação precisa provar essas garantias.
5. A operação fica no repositório `uniplus-keycloak-providers`; a imagem é promovida pela equipe de infraestrutura antes da API.
6. A API só chama a operação depois da permissão, da banca, do CPF válido e do limite (ADR-0195); registro de chamada de saída e rastreamento ficam desligados para esse cliente, e qualquer falha vira exceção própria sem o CPF.
7. O CPF devolvido na resposta é o que quem consulta informou, nunca lido de cadastro.

Quem só existe no LDAP ou só no gov.br, e nunca teve conta disponível no Keycloak, não é encontrado até o fluxo normal de identidade criar a conta. A consulta não antecipa esse fluxo.

## Consequências

- A consulta depende da disponibilidade do Keycloak; sem ele, responde 503.
- O Uni+ não passa a guardar CPF novo. Nenhuma tabela nova de contas.
- Quem não tem conta ainda é orientado a acessar o Uni+ (a mensagem é regra de negócio já decidida na issue).
- A consulta não certifica aptidão para integrar a banca; impedimento, vigência e termo seguem na designação.
- Teste negativo de exposição: o CPF não aparece em log, rastreamento, mensagem de exceção nem métrica, na API e no provedor.

## Prós e contras das opções

- Busca administrativa padrão: boa por já existir; ruim porque o CPF vai na URL e a busca por atributo não garante valor exato.
- Tabela local de contas: boa por não depender do Keycloak em cada consulta; ruim porque nasce vazia, cria depósito de CPF e permite casar o índice com o da inscrição.
- Operação própria no Keycloak: boa por achar quem nunca abriu o Uni+ e já tem conta, sem guardar CPF novo; ruim por depender da disponibilidade do Keycloak e de uma extensão mantida em outro repositório.

## Mais informações

Complementa a ADR-0016 (a API deixa de ser só servidor de recursos), a ADR-0020 e a ADR-0193. O limite de consultas está na ADR-0195; a projeção do CPF completo, na emenda de 17/12/2026 da ADR-0153.

## Emenda 1 (2026-12-24) — e-mail da conta e consulta no cadastro da portaria

A operação devolve também o e-mail da conta, para a API conferir se é institucional. A decisão original vedava gravar, mostrar ou registrar o endereço. A emenda 2 permite a gravação para os convites da banca. A consulta passa a ser feita no cadastro da pessoa na portaria, e não mais na banca.

## Emenda 2 (2026-12-29) — convites da banca por videoconferência

Por decisão do líder técnico, a Seleção pode guardar o e-mail institucional que o Keycloak devolve na consulta por CPF da portaria ([#3698](https://github.com/unifesspa-edu-br/uniplus-api/issues/3698)) para criar, atualizar e retirar convites das salas da banca ([#3780](https://github.com/unifesspa-edu-br/uniplus-api/issues/3780)). A consulta para exibição, por si só, não altera o cadastro.

- Ao confirmar a inclusão ou atualizar o vínculo, validar o domínio institucional e associar o endereço cifrado ao processo, emissor e identificador da conta. O contato informado pela unidade permanece separado e não substitui o endereço institucional.
- Para integrantes já cadastrados, uma nova consulta autorizada por CPF pode preencher ou atualizar o endereço se o emissor e a conta coincidirem. Sem endereço válido, manter o convite pendente. A gestão dos convites não requer guardar o CPF. A emissão da declaração de participação segue a [ADR-0191](0191-uniplus-emite-e-valida-declaracoes-de-participacao-em-banca.md), que prevê o uso do CPF no documento quando exigido pelo modelo.
- Usar o endereço apenas na gestão dos convites pelo Google Calendar. Ao mudar o endereço ou a composição em exercício, reconciliar os convites das sessões futuras e retirar os acessos anteriores. Eliminar o endereço quando não houver mais convites a gerir ou retirar no processo e o vínculo não exigir novos convites.
- A API mantém o endereço fora das respostas de consulta e cadastro, dos registros de auditoria, dos logs, dos rastros, das métricas e das mensagens de erro. As regras de autorização e os limites de consulta da ADR-0195 continuam vigentes.
