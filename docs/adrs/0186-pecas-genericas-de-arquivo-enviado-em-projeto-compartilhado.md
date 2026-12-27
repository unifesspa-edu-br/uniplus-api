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

> **Emendada em 2026-12-07** (emenda no fim deste documento) quanto à conferência, à leitura limitada e à confirmação.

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

## Emenda (2026-12-07) — conferência, leitura e confirmação do arquivo

Com a retirada do envio de modelo por processo, seu último usuário, saíram a conferência da estrutura dos pacotes, a recusa de macro por regra própria e as peças compartilhadas de leitura limitada, reivindicação e confirmação. A interface de repositório compartilhada permanece para a limpeza. Os prazos e a limpeza de pendentes vencidos continuam em `Application.Abstractions`; a confirmação do envio é tratada pelos módulos.

O Verificador confere o tamanho e a assinatura do formato, usa o antivírus e calcula o resumo. Para PDF, usa a assinatura compartilhada e verifica se é exigida senha para abrir. Ele não confere a estrutura dos pacotes nem recusa macro por regra própria. A aplicação de envio não confere a assinatura do PDF.

## Emenda 2 (2026-12-26) — planilha ODS gerada pelo sistema

Esta ADR determina que «XLSX e ODS não entram no enum da Seleção». O ODS passa a entrar, só para as listas de resultado que o próprio sistema gera ([api#3932](https://github.com/unifesspa-edu-br/uniplus-api/issues/3932)). O envio de arquivo por pessoa não muda: a Seleção continua sem aceitar ODS enviado. O XLSX continua fora.

A restrição do banco e o contrato da Seleção mudam para incluir o valor novo. No acervo público, o arquivo usa a extensão `.ods`, que se soma às previstas na Emenda 1 da ADR-0132, item 1.4.
