---
status: "accepted"
date: "2026-11-29"
decision-makers:
  - "Tech Lead"
---

# ADR-0180: O código dos handlers do Wolverine é gerado na montagem da imagem

## Contexto e enunciado do problema

O Wolverine ([ADR-0003](0003-wolverine-como-backbone-cqrs.md)) monta, para cada handler, um código de ligação entre a mensagem e o método `Handle`. No modo padrão (`Dynamic`), esse código é compilado no primeiro uso do handler, e cada compilação carrega um assembly que não sai mais da memória do processo.

Em HML, a memória do host cresceu junto com o número de assemblies carregados, chegou a 4990 MiB em 19 minutos de uso e o pod foi derrubado no limite de 6 GiB em 26, 27 e 28/11/2026. O crescimento acompanha o número de handlers usados pela primeira vez, e não o número de requisições.

## Opções consideradas

- Manter o modo `Dynamic` em todos os ambientes, com o código compilado no primeiro uso de cada handler.
- Gerar o código antes e gravá-lo no repositório, com comparação na verificação de PR e conferência na partida.
- Gerar o código na montagem da imagem Docker, sem gravá-lo no repositório, e usar o modo `Static` fora de `Development`.

## Resultado da decisão

Opção escolhida: gerar o código na montagem da imagem Docker.

Fora de `Development`, o Wolverine roda em `TypeLoadMode.Static`: carrega o código de ligação já compilado no assembly do executável e não compila nada durante o uso. Nos testes de integração roda em `TypeLoadMode.Auto`, sobre o código gerado pelo `codegen write` no mesmo build, sem gravá-lo no repositório. No modo dinâmico a suíte chegava a 26,7 GB de memória e caía; com o código gerado, o pico foi de 4,27 GB (api#3250). No desenvolvimento local continua `Dynamic`.

O código é gerado na montagem da imagem Docker, pelo comando do próprio Wolverine (`codegen write`), no estágio de compilação dos Dockerfiles do Host e da Portal, antes da publicação. O comando usa `ASPNETCORE_ENVIRONMENT=Production` e a configuração fictícia de `.config/codegen.env`, porque o código depende dos serviços registrados e o registro muda conforme a configuração. O código gerado não é gravado no repositório. Não há conferência na partida: um handler sem código gerado falha ao ser chamado.

O código é gerado com todas as integrações ligadas, por exemplo o SIGAA. Num ambiente que sobe sem uma delas, a falha fica na execução da mensagem dessa integração, como acontecia quando o handler era compilado no primeiro uso.

### Motivos

- Evita manter à mão, no repositório, cerca de 44 mil linhas geradas, e as exceções de análise e de métricas que elas exigiriam.
- Evita comparar o código gerado na verificação de PR. O gerador do Wolverine 5.41 (JasperFx 1.31) troca de lugar linhas independentes entre máquinas, e a comparação falha sem que o programa mude.
- A mesma imagem publicada no GitHub vai para HML e para produção: uma falha de execução aparece primeiro no HML.
- O sistema já tem testes do código do Uni+. A biblioteca de infraestrutura não é testada pelo projeto: confiamos na comunidade dela, por custo-benefício.

## Consequências

### Positivas

- O uso de um handler pela primeira vez deixa de compilar e carregar um assembly novo; a memória do host não cresce mais por essa causa.
- Não há passo manual nem arquivo gerado para revisar ou commitar.
- A montagem da imagem falha se a geração falhar ou terminar sem gravar o código dos handlers do Host. Como a verificação de vulnerabilidades monta as imagens em todo PR que muda código, a falha aparece no próprio PR.

### Negativas

- A montagem da imagem fica mais demorada: compila o executável duas vezes e roda a geração.
- A mudança do código gerado não aparece no diff do PR.

### Riscos aceitos

- Os testes de integração exercitam o código gerado com a composição de produção, a mesma da linha 28. Esse código monta com `new` o que consegue montar, e esses objetos não respeitam a troca de serviço feita no teste. Por isso, todo serviço que uma fábrica de teste troca chega ao handler pelo contêiner: ou é de instância única, com o substituto no mesmo tempo de vida, ou está em `AlwaysUseServiceLocationFor`. A fábrica base dos testes recusa a troca que não cumpre essa regra; o teste não acrescenta handler a mensagem que a produção já trata; a entrega se observa pelo rastreamento do Wolverine.
- A ordem das linhas geradas pode variar entre montagens. Só mudam de lugar linhas independentes entre si, e o programa faz a mesma coisa.
- Não há conferência na partida. Se uma geração parcial terminar sem erro, um handler sem código gerado falhará ao ser chamado. As defesas são os passos dos Dockerfiles: interromper a montagem se a geração falhar e conferir se o Host gerou ao menos um arquivo.
- Um defeito que só se manifesta em `Static` aparece no HML, antes da produção.

## Emenda 1 (2026-12-14) — a guarda de service location gera o código de novo

Substituída pela Emenda 2: a guarda volta ao modo padrão.

Os testes de integração rodam em `TypeLoadMode.Auto`, e nesse modo o Wolverine carrega o código já gerado e compilado na montagem do executável. Como a política de service location (ADR-0098) só é conferida quando o código é gerado, a guarda `ServiceLocationGuardTests` não via um tipo não público sem opt-in: a suíte passava, e a API que gera o código na execução (desenvolvimento) devolvia erro 500 no envio da inscrição (uniplus-api#3763).

Decisão: só a fábrica da guarda de service location (`ServiceLocationGuardApiFactory`) roda em `TypeLoadMode.Dynamic`, para gerar o código de cada chain de comando e consulta e conferir a política. As demais suítes seguem em `Auto`, e o limite de memória que motivou esta ADR continua valendo para elas. A guarda gera o código uma única vez, na coleção dedicada que não roda em paralelo.

## Emenda 2 (2026-12-14) — a montagem confere a política de service location

O `codegen write` apenas gera e grava o texto. A verificação da política
(`AssertServiceLocationsAreAllowed`) só roda quando o código é gerado em execução.
Por isso, a montagem passou com um handler que exigia service location sem opt-in
(uniplus-api#3763). A Emenda 1 resolveu o problema apenas para os testes, gerando
novamente em `Dynamic`.

A montagem das duas imagens roda `conferir-service-location` depois do `codegen write`.
O comando gera o código de cada arquivo sem compilar e chama a verificação da própria
biblioteca, com os opt-ins já declarados nos `*CodegenRegistration`. A guarda de teste
usa a mesma mecânica e volta a `TypeLoadMode.Auto`, substituindo a decisão da Emenda 1;
o limite de memória vale novamente para todas as suítes.

A montagem passa a fazer uma geração adicional: `conferir-service-location` leva 5,31 s e 371 MB, contra 5,35 s e 371 MB do `codegen write`,
na mesma máquina e configuração. A falha aparece no job de montagem do PR
(Trivy). Chains de eventos também passam a ser conferidas, além das de comando e consulta.

## Emenda 3 (2026-12-20) — o Build confere a política de service location

A conferência só rodava na montagem das imagens. No PR, essa montagem está na verificação
`Trivy image`, que é opcional (a varredura de arquivos é obrigatória). O passo do job de
integração que roda `ServiceLocationGuardTests` está desativado.

O job `build` executa `conferir-service-location` para o Host e o Portal depois da
compilação Release, com `.config/codegen.env` e sem compilar de novo.

A recusa aparece na verificação obrigatória Build. O custo medido nas execuções do PR foi de
7 segundos (6 do Host e 1 do Portal), em um job Build de 379 a 386 segundos
([execução 1](https://github.com/unifesspa-edu-br/uniplus-api/actions/runs/50581223594),
[execução 2](https://github.com/unifesspa-edu-br/uniplus-api/actions/runs/50582695431)).
A conferência continua na montagem das imagens.
