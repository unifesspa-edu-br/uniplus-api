---
status: "accepted"
date: "2026-12-05"
decision-makers:
  - "Tech Lead"
consulted: []
informed: []
---

# ADR-0186: Peças genéricas de arquivo enviado vivem em projeto compartilhado

## Contexto e enunciado do problema

A Configuração receberá modelos de documento pelo mesmo envio em três passos usado pela Seleção: registro pendente, envio direto ao armazenamento privado e confirmação com resumo calculado no servidor. A Configuração precisa das mesmas regras sem depender da Seleção.

O Kernel é reservado a tipos primitivos, conforme as ADRs [0001](0001-monolito-modular-como-estilo-arquitetural.md) e [0055](0055-organizacao-institucional-bounded-context.md). As regras de arquivo enviado precisam de outro lugar compartilhado.

## Drivers da decisão

- Usar as mesmas regras de envio e conferência nos módulos, sem dependência entre eles.
- Preservar o comportamento e o contrato da Seleção, inclusive os formatos aceitos.
- Manter o Kernel restrito a tipos primitivos.

## Opções consideradas

- A. Mover as regras para o Kernel.
- B. Copiar as regras para a Configuração.
- C. Fazer a Configuração depender da Seleção.
- D. Criar um projeto compartilhado próprio.
- E. Compartilhar o enum de formatos da Seleção, acrescentando XLSX e ODS.

## Resultado da decisão

**Escolhida:** D. O projeto `Unifesspa.UniPlus.ArquivosEnviados` fica em `src/shared/`, depende apenas do Kernel e não realiza entrada nem saída. Ele reúne:

- os formatos PDF, DOCX, ODT, XLSX e ODS, com seus tipos de mídia e extensões;
- a conferência do conteúdo: assinatura do PDF e estrutura dos pacotes, com recusa de macro;
- a regra para o nome do arquivo, o contrato do arquivo enviado e as interfaces de repositório para limpeza e reivindicação da confirmação.

O fluxo de aplicação, incluindo leitura limitada, confirmação, prazos e limpeza dos envios pendentes vencidos, fica em `Application.Abstractions`. O acesso ao armazenamento privado fica em `Infrastructure.Core`. O Verificador usa a mesma conferência da assinatura de PDF.

Os enums de formato e situação gravados por cada módulo continuam no próprio módulo, com conversão para o conjunto compartilhado quando necessário. XLSX e ODS não entram no enum da Seleção, pois isso mudaria a restrição do banco e o contrato desse módulo.

## Consequências

### Positivas

- Configuração e Seleção compartilham as regras sem depender uma da outra.
- A conferência do PDF é a mesma no envio e no Verificador.
- O Kernel continua restrito a tipos primitivos.

### Negativas

- Mudanças nas regras compartilhadas exigem cuidado com todos os módulos que as usam.
- Cada módulo precisa converter seus valores de formato para o conjunto compartilhado.

### Neutras

- A Seleção mantém seus formatos aceitos, seus valores gravados e seu contrato.
- O armazenamento e o fluxo de aplicação ficam em projetos separados das regras sem entrada e saída.

## Confirmação

- Um teste de arquitetura com ArchUnitNET verifica que o projeto de arquivos enviados referencia apenas o Kernel e bibliotecas do .NET, sem dependência de módulos ou de outros projetos compartilhados.
- A suíte da Seleção passa sem mudança de expectativa.

## Prós e contras das opções

### A. Kernel

- Bom, porque já é compartilhado.
- Ruim, porque essas regras excedem os tipos primitivos reservados ao Kernel.

### B. Copiar para a Configuração

- Bom, porque cada módulo manteria sua própria cópia.
- Ruim, porque as conferências poderiam divergir.

### C. Configuração depender da Seleção

- Bom, porque manteria uma só implementação.
- Ruim, porque criaria dependência entre módulos.

### D. Projeto compartilhado próprio

- Bom, porque reúne as regras comuns sem criar dependência entre módulos ou ampliar o Kernel.
- Ruim, porque acrescenta um projeto e exige cuidado ao alterar regras usadas por vários módulos.

### E. Enum da Seleção com XLSX e ODS

- Bom, porque usaria um único enum de formato.
- Ruim, porque acrescentar esses valores mudaria a restrição do banco e o contrato da Seleção.

## Emenda 1 (2026-12-05) — conferência de conteúdo executável única para todos os módulos

A decisão permanece: as regras de arquivo enviado ficam no projeto `Unifesspa.UniPlus.ArquivosEnviados`, que depende apenas do Kernel e das bibliotecas do .NET. A Configuração passa a receber modelos de documento em PDF, DOCX, XLSX, ODT e ODS e precisa recusar qualquer conteúdo que execute programa, não só macro. A conferência é uma só e vale para todos os módulos que usam o projeto, inclusive a Seleção: pacotes DOCX e XLSX, além do projeto de macro e do tipo com macro, recusam controles ActiveX, planilhas de macro e de diálogo e objetos OLE embutidos ou pacotes com macro dentro do pacote (dados de gráfico guardados como planilha embutida continuam aceitos); pacotes ODT e ODS, além de `Basic/` e `Scripts/`, recusam ouvintes de evento e scripts declarados no conteúdo ou nos estilos e objetos OLE declarados no manifesto; PDF recusa programas, execução de aplicativo, arquivos embutidos, conteúdo multimídia ativo, formulários XFA e envio ou importação de dados, lendo os nomes do arquivo inteiro (inclusive atualizações incrementais) e descomprimindo fluxos de objetos dentro de um limite; fluxo de objetos que não pode ser lido (cifra, filtro não aceito ou limite excedido) é recusado pelo mesmo motivo; abertura numa página e links para outros arquivos continuam aceitos. O resultado passa a se chamar "contém conteúdo executável". A Seleção mantém códigos de erro e contrato; a mensagem passa a citar macro e programa embutido; passa a recusar os novos casos, e o motivo "preservar o comportamento da Seleção" vale só para formatos aceitos, valores gravados e contrato. Fica fora o campo de troca dinâmica de dados (DDE) no texto de um DOCX. Testes do projeto compartilhado para cada caso recusado e para os aceitos: abertura numa página, link para outro arquivo, gráfico embutido e documento salvo pelo LibreOffice.

Limite conhecido: em PDF cujo tamanho de fluxo é indireto, o leitor delimita o fluxo pelo primeiro `endstream`, e um arquivo preparado para enganá-lo pode escapar da conferência; ela protege contra o conteúdo produzido por editores de documento, o envio de modelos exige permissão de administração e o arquivo ainda é conferido por tipo, tamanho e conteúdo.
