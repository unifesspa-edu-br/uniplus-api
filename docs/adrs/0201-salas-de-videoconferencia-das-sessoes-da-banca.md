---
status: "proposed"
date: "2026-12-31"
decision-makers:
  - "Tech Lead (CTIC)"
---

# ADR-0201: Salas de videoconferência das sessões da banca

## Contexto e enunciado do problema

A entrevista por videoconferência precisa de uma sala restrita e gravada.
A banca também precisa de uma sala separada para discutir a avaliação sem
a pessoa candidata. A criação e a manutenção das salas dependem do Google
e podem não terminar na mesma tentativa.

## Drivers da decisão

- Restringir o acesso e proteger os endereços e links.
- Não manter uma transação aberta enquanto o Google responde.
- Permitir que a banca trabalhe mesmo quando a integração estiver indisponível.

## Opções consideradas

- Criar e manter duas salas pelo Uni+, com link informado à mão em caso
  de indisponibilidade.
- Usar uma única sala para entrevista e discussão.
- Deixar a criação e a manutenção das duas salas inteiramente à unidade.

## Resultado da decisão

O Uni+ cria, pela conta organizadora, duas salas para cada sessão por vídeo:
uma para a entrevista e outra para a discussão. A entrevista reúne a banca e
a pessoa candidata; a discussão reúne somente a banca. As salas são restritas
a convidados. A gravação automática da entrevista fica sempre ligada.
A unidade responsável escolhe, nos parâmetros da análise, se a discussão é
gravada; sem escolha, ela é gravada. A mudança vale para discussões ainda
não iniciadas e guarda autoria e instante.

Cada sala tem seu próprio evento e seu andamento na sessão. O evento nasce
sem convidados. A restrição e a gravação são configuradas em chamadas
separadas e conferidas antes dos convites. O identificador estável do evento
permite recuperá-lo quando a resposta de criação se perde. Remarcar atualiza
os eventos e mantém os links; cancelar a sessão cancela os eventos. Um evento
já inexistente conta como cancelado.

O trabalho com o Google é pedido em fila e ocorre fora da transação de banco.
Uma reserva por tempo limitado e uma revisão da sessão impedem que um resultado
antigo substitua a decisão mais recente; o progresso que ainda corresponde ao
evento pode ser aproveitado. Cada sala é retomada conforme seu andamento.
Não há leitura marcada para depois do vencimento da reserva.

São convidados os integrantes em exercício no início da entrevista, pelo
e-mail institucional guardado com a portaria, e a pessoa candidata pelo Gmail
confirmado para a convocação da sessão. A falta de endereço de uma pessoa não
impede o convite das demais. Quando falta o e-mail de integrante da banca, a
situação dos convites informa. A pessoa candidata sem Gmail confirmado é
convidada quando confirmar. Os convidados não veem uns aos outros, e o aviso
do convite é o do Google. Mudança na composição ou em endereço refaz os
convites das sessões ainda não iniciadas; uma troca durante a sessão não
refaz os convites dela.

A falha passageira no envio dos convites continua sendo tentada. Com recusa
definitiva do Google, ou quando o evento foi apagado, a situação é «não
enviados». Quem conduz a sessão pode tentar de novo: isso retoma a sala não
criada e refaz os convites que não saíram ou saíram incompletos, sem mexer na
sala em ordem. Com a integração
desligada ou quando uma sala não pôde ser criada, a presidência ou a
vice-presidência pode informar à mão o link daquela sala. Os dois links devem
ser diferentes.

Os links são guardados cifrados. A banca autorizada acessa os dois; a pessoa
candidata acessa somente o da própria entrevista, e a unidade consulta a
situação das salas. A autorização por permissão efetiva e contexto é
conferida antes da leitura protegida. Endereços e links não entram em filas,
registros técnicos, auditoria, rastros, métricas ou erros. O e-mail institucional
não sai nas respostas da API; o Gmail da pessoa candidata aparece somente a quem
marca as sessões, na agenda, com registro de acesso (ADR-0153).

## Consequências

- A discussão fica separada da entrevista e sua gravação é escolha da unidade.
- A operação depende do Google e pode ficar pendente ou exigir novo pedido
  ou link informado à mão.
- O Uni+ mantém o andamento de cada sala e precisa tratar repetição, mudança
  de horário, concorrência e resposta atrasada.
- Quando o próprio Google recusa a videoconferência de um evento já criado,
  tentar de novo não a refaz: a saída é informar o link à mão.
- O modo restrito não resolve, por si só, a decisão sobre pedidos de entrada
  de pessoas não convidadas.

## Confirmação

Testes devem conferir a configuração antes dos convites, a separação dos
convidados, a retomada de cada sala, a recuperação do evento, a remarcação,
o cancelamento, a revisão concorrente e a proteção dos dados. A homologação
confere o acesso restrito e a gravação efetiva com a conta organizadora.

## Mais informações

- [API #3780](https://github.com/unifesspa-edu-br/uniplus-api/issues/3780).
- [ADR-0194](0194-consulta-restrita-de-conta-pelo-cpf-para-designar-na-banca.md):
  guarda e uso do e-mail institucional.
- [ADR-0200](0200-federacao-sem-chave-para-o-google-workspace.md):
  acesso federado ao Google e proteção da observabilidade.
- UNI-REQ-0662, 0667, 0669 e 0671. Presença na sala e guarda da gravação
  são tratadas, respectivamente, nos UNI-REQ-0670 e 0672.
