---
status: "accepted"
date: "2026-12-29"
decision-makers:
  - "Tech Lead (CTIC)"
---

# ADR-0200: Federação sem chave para o Google Workspace

## Contexto e enunciado do problema

A API precisa agir em nome da conta organizadora das salas de videoconferência
no Google Workspace. O acesso parte de um pod Kubernetes e exige delegação à
conta do ambiente. Na solicitação de assinatura ao IAM Credentials, a URI
contém o endereço da conta de serviço.

## Drivers da decisão

- Evitar a distribuição e a rotação de chaves de longa duração na API.
- Restringir a identidade e a saída de rede por ambiente.
- Correlacionar falhas sem expor endereços, asserções ou tokens.

## Opções consideradas

- Federação da identidade do pod e assinatura remota pelo IAM Credentials.
- Chave de conta de serviço armazenada e rotacionada no ambiente da API.

## Resultado da decisão

A API usa Workload Identity Federation com o token projetado do pod. Troca o
token no STS, solicita ao IAM Credentials a assinatura da asserção e troca a
asserção por um token delegado à conta organizadora. O vínculo IAM e os escopos
do Workspace são próprios do ambiente. O proxy dedicado controla os destinos
Google. O chart monta o token apenas no contêiner da API e separa a identidade
da usada pelas migrations.

A seção `GoogleWorkspace` fornece habilitação, arquivo do token, audiência,
conta de serviço, conta organizadora e endereço do proxy. A integração vem
desligada. Configuração incompleta impede o acesso, preservando a inicialização
da API. O arquivo projetado é relido a cada nova troca. O token delegado fica
em memória por conjunto de escopos até pouco antes do vencimento.

O LT aprovou uma exceção à [ADR-0018](0018-opentelemetry-para-instrumentacao-do-backend.md)
no cliente HTTP `google-acesso`, exclusivo das trocas de credenciais. Esse
cliente omite a auto-instrumentação e os registros HTTP e desabilita os
redirecionamentos e a propagação externa de contexto. Os spans internos
mantêm a correlação com a operação do Uni+ e carregam a etapa, o resultado,
o código HTTP numérico quando disponível e a indicação de cancelamento.
A fonte segue o interruptor central de observabilidade.

> **Emenda (2026-12-31):** os clientes HTTP da agenda (Calendar) e das salas
> (Meet) mantêm a auto-instrumentação da [ADR-0018](0018-opentelemetry-para-instrumentacao-do-backend.md),
> porque só o endereço da chamada, e não a chamada em si, precisa de proteção.
> Eles não geram registros HTTP automáticos, não seguem redirecionamento e não
> propagam contexto para fora. Antes de qualquer exportação, o rastro perde o
> caminho, a consulta, os identificadores de evento e de sala e a descrição do
> resultado; conserva a correlação, o método, o domínio, o resultado e o código
> HTTP. O .NET acrescenta à falha de comunicação um evento com o tipo, a mensagem
> e a pilha da exceção, que não trazem o caminho da chamada; ele permanece. Corpo,
> link e credencial não entram em nenhum sinal. A proteção
> alcança apenas esses clientes, e um teste com dados sintéticos a confere no OTLP
> serializado. A supressão da auto-instrumentação continua exclusiva de
> `google-acesso`.

## Consequências

- A chave de assinatura permanece no Google e os tokens são de curta duração.
- A operação depende da configuração do provedor federado, da delegação e da
  saída pelo proxy.
- O diagnóstico das trocas usa os spans internos e os registros sanitizados.
  A exceção vale apenas para `google-acesso`. Calendar e Meet têm autorização
  própria e a proteção dos sinais descrita na emenda de 2026-12-31.
- O acesso delegado exige revisão dos vínculos e escopos de cada ambiente.

## Confirmação

O LT aceitou as provas de acesso federado a partir do pod no HML, entrada na
sala restrita e gravação com arquivo no Drive, conforme o registro na issue.
Os testes locais cobrem a configuração do cliente, o interruptor de
observabilidade e a correlação de sucesso, erro HTTP, falha de transporte e
cancelamento. A prova de exportação deve examinar o OTLP serializado com dados
sintéticos e confirmar que os sinais preservam a correlação sem expor os
segredos de teste. A verificação do binário implantado segue o fluxo de
homologação.

## Mais informações

- A aprovação arquitetural, as evidências de homologação e o contrato do chart
  estão registrados na [API #3780](https://github.com/unifesspa-edu-br/uniplus-api/issues/3780)
  e na [Infra #921](https://github.com/unifesspa-edu-br/uniplus-infra/pull/921).
- O ciclo dos eventos e dos convites depende dos contratos de agenda
  [#3714](https://github.com/unifesspa-edu-br/uniplus-api/issues/3714)
  e Gmail [#3766](https://github.com/unifesspa-edu-br/uniplus-api/issues/3766).
  As definições de produto sobre pedido de entrada e alcance da coleta de
  Gmail seguem em aberto.
