---
status: "accepted"
date: "2026-04-28"
decision-makers:
  - "Tech Lead (CTIC)"
---

# ADR-0006: C# 14 / .NET 10 como linguagem e runtime do backend

## Contexto e enunciado do problema

O `uniplus-api` precisa de uma stack que comporte Clean Architecture, CQRS, processamento da classificação de grupos de candidatos e integrações com Keycloak, PostgreSQL, Kafka e S3. A equipe está se capacitando em .NET, alinhada com o ecossistema institucional da Unifesspa.

O sistema deve absorver picos de inscrição (5000+ candidatos simultâneos), gerar PDFs e planilhas, processar importação de notas em CSV/Excel e executar a classificação dos candidatos com fórmulas configuráveis e desempates encadeados.

## Drivers da decisão

- Suporte LTS de longo prazo (3+ anos) compatível com horizonte de produto.
- Tipagem forte com null safety para reduzir erros em runtime.
- Ecossistema enterprise maduro para todas as integrações previstas.
- Custo zero de licenciamento.
- Capacidade de produzir containers AOT enxutos para Kubernetes.

## Opções consideradas

- C# 14 / .NET 10 + EF Core 10 (Npgsql)
- Java 21 / Spring Boot 3
- Go (com gorm/sqlx)
- Node.js / NestJS
- Python / Django

## Resultado da decisão

**Escolhida:** C# 14 / .NET 10 como linguagem e runtime do backend, com EF Core 10 + provider Npgsql como ORM.

Bibliotecas complementares de mercado:

| Biblioteca | Propósito |
|------------|-----------|
| Wolverine | CQRS in-process e outbox (ver ADR-0003, ADR-0004) |
| FluentValidation | validação de comandos e queries |
| Serilog | logging estruturado com PII masking (ver ADR-0011) |
| Stateless | máquinas de estado de inscrição, edital e recurso |
| QuestPDF | geração de PDFs (resultados, comprovantes) |
| ClosedXML, CsvHelper | importação e exportação de planilhas e CSV |
| MailKit | envio de emails de notificação |
| MinIO .NET SDK | object storage (ver ADR-0009) |
| Asp.Versioning | versionamento de API REST |

`MediatR` é proibido na codebase — a escolha de framework de mediação é Wolverine (ADR-0003), conferida na revisão conforme a ADR-0012.

## Consequências

### Positivas

- Tipagem forte com null safety reduz classes inteiras de bugs.
- Performance excelente para APIs (Kestrel) — benchmarks consistentemente entre os melhores web frameworks.
- Ecossistema enterprise — todas as integrações previstas têm libs maduras.
- LTS do .NET 10 cobre horizonte de 3 anos.
- AOT compilation possível para containers menores no Kubernetes.
- Integração nativa com OpenTelemetry (ver ADR-0018).

### Negativas

- Pool de desenvolvedores .NET na região Norte é menor — mitigado por capacitação interna.
- Runtime base maior que Go para containers simples — mitigado por AOT e multi-stage Docker builds.
- EF Core pode ser lento para queries muito complexas — mitigado com Dapper para hot paths quando necessário.

### Neutras

- Verbosidade similar a Java — não é vantagem nem desvantagem em projetos longos.

## Confirmação

- Pipeline de CI exige build verde com `--configuration Release` e zero warnings tratados como erros.
- `Directory.Packages.props` centraliza versões — bumps de major exigem PR dedicado com suíte completa de testes.

## Mais informações

- ADR-0002 define a organização de camadas que esta stack viabiliza.
- ADR-0003, ADR-0004, ADR-0005 detalham o backbone CQRS.
- ADR-0007 define PostgreSQL como banco primário.
- **Origem:** revisão da ADR interna Uni+ ADR-005 (não publicada).

## Emenda (2026-12-26) — geração de PDF pelo Gotenberg

**Contexto.** Esta ADR previa o QuestPDF para a «geração de PDFs (resultados, comprovantes)». A biblioteca não chegou a ser usada no código. O resultado da classificação é publicado em tabelas longas, geradas a partir do cálculo, e o PDF precisa ser acessível (WCAG 2.1 AA e e-MAG 3.1). O Gotenberg converte uma página HTML em PDF e funciona como serviço interno. A instalação do serviço é tratada na [infra#849](https://github.com/unifesspa-edu-br/uniplus-infra/issues/849).

**Decisão.** O Gotenberg substitui o QuestPDF como gerador de PDF do Uni+. A linha do QuestPDF na tabela de bibliotecas deixa de valer.

- A API monta a página e pede a conversão. O serviço não decide o conteúdo, não guarda o documento depois da conversão e não consulta dado do Uni+.
- Só a API acessa o serviço. Ele não tem saída de rede, não executa JavaScript e não busca endereço externo.
- O conteúdo do documento não vai para registro técnico, métrica nem mensagem de erro.
- A falha de conversão termina com motivo próprio e nunca produz documento incompleto.
- O número de linhas de cada arquivo é um limite definido por medição.
- A versão do serviço é fixa. Trocá-la exige repetir as provas de acessibilidade, de falha e de capacidade.

**Provas existentes.** Feitas com a versão 9.16.0-chromium, em máquina de teste e com dados fictícios:

- o PDF com rodapé numerado atende ao padrão de acessibilidade PDF/UA-1, conferido com o veraPDF 1.30.1;
- serviço fora do ar, tempo esgotado e documento grande demais terminam com motivo próprio, e a conversão seguinte funciona;
- o Anexo I com 2.000 linhas e o Anexo II com até 5.000 linhas convertem com folga.

**Consequências.** O Uni+ passa a depender de mais um serviço, que precisa ser instalado, atualizado e acompanhado. Se ele parar, a geração de PDF falha e pode ser pedida de novo; a API continua funcionando. O conferidor automático não substitui a pessoa com leitor de tela.
