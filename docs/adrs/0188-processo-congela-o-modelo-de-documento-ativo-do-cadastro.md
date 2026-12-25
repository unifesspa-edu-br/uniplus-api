---
status: "accepted"
date: "2026-12-07"
decision-makers:
  - "Tech Lead"
---

# ADR-0188: O processo congela o modelo de documento ativo do cadastro

## Contexto e enunciado do problema

Até agora, o modelo de documento era enviado em cada processo. Cada exigência citava esse envio, e a exportação da configuração levava o modelo junto. A [ADR-0132](0132-armazenamento-publico-separado-para-documento-publicado.md), emenda 3, criou na Configuração um cadastro de modelos de documento. Cada modelo pertence a um tipo de documento e tem um arquivo por formato: PDF, DOCX, XLSX, ODT ou ODS. Quando o modelo é ativado, esses arquivos são copiados ao acervo público.

O líder técnico decidiu em 05/12/2026 que o processo deixa de ter modelo próprio. A decisão precisa definir quatro pontos. O primeiro é como achar o modelo de uma exigência, já que ela guarda o tipo de documento pelo código e o código pode ser editado. O segundo é o que muda no esquema da configuração. O terceiro é a forma da cópia congelada. O quarto é o destino da estrutura do envio por processo, com a produção em uso.

## Opções consideradas

- Manter o envio de modelo em cada processo: a mesma declaração seria enviada em cada edital, e o cadastro ficaria sem uso.
- Ler o modelo ativo do cadastro no momento da consulta: o processo publicado mudaria quando alguém trocasse o modelo, o que fere a [ADR-0061](0061-referencia-cross-modulo-via-snapshot-copy.md).
- Recusar a publicação quando um tipo de documento exigido não tiver modelo ativo: muitos documentos não têm modelo, e a recusa travaria a publicação sem motivo.
- Congelar, ao publicar e ao retificar, uma cópia do modelo ativo de cada tipo de documento exigido.

## Resultado da decisão

O processo congela uma cópia do modelo ativo do cadastro na publicação e em cada retificação.

- **Momento e origem.** Ao publicar ou retificar, a Seleção busca os modelos ativos por um leitor que a Configuração oferece ([ADR-0056](0056-modulo-configuracao-e-read-side-via-reader.md)). A busca é feita uma vez, junto com a leitura do catálogo. A cópia vai para o documento congelado ([ADR-0061](0061-referencia-cross-modulo-via-snapshot-copy.md)). Depois do congelamento, nada mais é lido do cadastro.
- **Código e identificador do tipo.** A exigência continua congelando o código, o nome e a categoria do tipo de documento (UNI-REQ-0013). O modelo, porém, se liga ao tipo pelo identificador interno, que nunca muda. Por isso, o modelo da exigência é achado pelo identificador do tipo de origem que a exigência já guarda, e não pelo código. Se o código for editado antes da publicação, o modelo continua sendo achado. Se for editado depois, nada muda, porque o processo já tem a cópia. O UNI-REQ-0013 trata o código como a identificação do tipo; a conciliação entre as duas formas está em uniplus-developers#844.
- **Tipo sem modelo.** Quando o tipo de documento não tem modelo ativo, a exigência fica sem modelo e a publicação segue normalmente. A publicação não espera a cópia ao acervo nem recusa por causa dela: entram só os arquivos que já estão no acervo naquele momento. Um modelo ativo sem nenhum arquivo copiado conta como ausente.
- **Forma da cópia.** Cada exigência guarda o modelo vazio ou com três partes:
  - o identificador e o nome do modelo;
  - a lista de arquivos, de um a cinco, sem formato repetido, na ordem PDF, DOCX, XLSX, ODT, ODS;
  - em cada arquivo, o formato, o tamanho, o resumo SHA-256 e a chave no acervo público.

  O modelo entra no resumo do documento congelado. Uma exigência sem modelo gera os mesmos bytes de antes. A consulta da pessoa candidata devolve o modelo vazio ou um nome com uma lista de arquivos. Cada arquivo traz o formato, com código e rótulo, o tamanho e o endereço para baixar, montado a partir da chave congelada.

*A Emenda 1 admite cópia privada do modelo para a banca; a regra da exigência comum permanece.*

- **Troca posterior.** Trocar ou inativar o modelo ativo não muda o processo publicado. O endereço já divulgado continua servindo o mesmo arquivo (ADR-0132, emenda 3, item 3.4). Cada retificação copia o modelo ativo do momento. As inscrições ligadas a uma versão anterior continuam com o modelo daquela versão.
- **Versão do documento congelado.** A versão `0.0.59` é editada no lugar, sem versão nova ([ADR-0109](0109-envelope-canonico-v2-do-congelamento.md)). A leitura aceita só a forma nova, porque não há processo publicado na produção. Um processo publicado só no ambiente de homologação não conta.

*A Emenda 1 preserva a leitura das versões publicadas para esta entrega.*

- **Esquema da configuração.** As propriedades `modeloId` e `modelo` saem de `exigencias.schema.json`. A `v1` é editada no lugar, porque ainda não congelou ([ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md)). Uma configuração já exportada que ainda tenha esses campos é recusada na importação como propriedade desconhecida, com o caminho do campo. Basta retirar os campos, porque o modelo não pertence mais ao processo.
- **Envio por processo.** O envio por processo deixa de existir: saem as rotas de envio, confirmação e acesso e os códigos de erro que só elas emitiam. Uma guarda anterior à migration recusa a implantação se houver linha em `selecao.modelos_de_documento` ou qualquer uma das quatro colunas de modelo de `documentos_exigidos` preenchida. A migration própria apaga essa tabela, as quatro colunas e a restrição de formato. Os arquivos no armazenamento são preservados.

## Consequências

- Um modelo é enviado uma vez, no cadastro, e serve a todos os processos publicados depois da ativação.
- Um modelo ativado logo antes da publicação pode entrar só com os formatos que já foram copiados, ou ficar ausente. A retificação seguinte copia o que estiver no acervo nesse momento.
- No ambiente de homologação, deixam de ser lidas as versões publicadas e os certames divulgados que guardam o modelo na forma antiga. A implantação precisa conferir isso antes.

*A Emenda 1 preserva a leitura das versões publicadas para esta entrega.*

- A guarda impede o apagamento da estrutura antiga quando houver dados de modelo nas tabelas anteriores.

## Mais informações

- [ADR-0056](0056-modulo-configuracao-e-read-side-via-reader.md), [ADR-0061](0061-referencia-cross-modulo-via-snapshot-copy.md), [ADR-0109](0109-envelope-canonico-v2-do-congelamento.md), [ADR-0132](0132-armazenamento-publico-separado-para-documento-publicado.md) (emenda 3), [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md) (migration nova que preserva o dado), [ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md) e [ADR-0176](0176-codigo-de-contrato-dos-enums-declarado-por-atributo-e-lido-por-catalogo-no-kernel.md) (formato com rótulo).
- Issue: uniplus-api#3439. Divergência com o UNI-REQ-0013: uniplus-developers#844.

## Emenda 1 (2026-12-12) — Modelo em branco do termo de confidencialidade congelado na banca

**Contexto.** Uma banca pode exigir termo de confidencialidade. Quem integra a banca precisa obter o modelo que vale para o edital. O termo preenchido e assinado é prova da designação e pode conter dados sensíveis.

**Decisão.** Em dezembro de 2026, a banca pode declarar `tipoDocumentoDoTermoCodigo`: guardam-se apenas o código e a identidade de origem do tipo em duas colunas, sem uso. A partir de fevereiro de 2027, a declaração passa a ter efeito e se aplica a regra a seguir. Ao publicar ou retificar, a Seleção resolve a referência do tipo, reconfere sua proteção e localiza pelo identificador do tipo o modelo ativo e o arquivo confirmado disponível no armazenamento privado. A versão congela a referência ao modelo em branco e ao conteúdo imutável do arquivo, com formato, tamanho e resumo de integridade. Quando a banca declara o termo, uma referência sem proteção adequada ou sem modelo ativo utilizável impede a publicação daquela configuração. Na ausência da declaração, a banca segue sem essa exigência.

O download do modelo usa a referência congelada e exige autorização no contexto da banca. A exportação de troca leva a declaração pelo código. A ativação, a inclusão de formato, a listagem e o acesso aos modelos protegidos ficam fora do caminho de divulgação da Emenda 3 da ADR-0132. A validade da cópia congelada independe de o modelo continuar ativo. A retificação confere e copia o modelo ativo naquele momento para a nova versão.

Na designação, a unidade registra a portaria e anexa o PDF preenchido e assinado no gov.br de cada integrante abrangido, interno ou externo. O Uni+ verifica o arquivo pelo fluxo da ADR-0146 e o guarda no registro protegido da designação, com referência de integridade e cifra individual. Não há verificação automática da assinatura gov.br neste momento. O conteúdo preenchido permanece no PDF. Arquivo pendente ou recusado na verificação impede a designação quando o termo é exigido.

**Consequências.** Um modelo em branco pertence à configuração congelada da banca. Cada PDF assinado é um documento de uma designação. A prova cobre os dois caminhos, inclusive ausência de cópia pública após ativação, reativação ou acréscimo de formato, leitura autorizada do modelo de uma versão anterior e recusa de designação com arquivo pendente.

**Referências e alcance.** Rege a cópia na [api#3710](https://github.com/unifesspa-edu-br/uniplus-api/issues/3710) e a guarda do termo assinado na [api#3698](https://github.com/unifesspa-edu-br/uniplus-api/issues/3698). UNI-REQ-0650 e ADRs-0061, 0132, 0146, 0153, 0172 e 0183. O leitor atual filtra pelo acervo público. A entrega precisa ampliar a capacidade do cadastro e do leitor antes de usar o modelo protegido na Seleção. [Leitor de modelos ativos](/home/jeferson/Projects/workspaces/uniplus/repositories/uniplus-api/src/configuracao/Unifesspa.UniPlus.Configuracao.Infrastructure/Readers/ModeloDeDocumentoAtivoReader.cs:9) · [Listagem pública](/home/jeferson/Projects/workspaces/uniplus/repositories/uniplus-api/src/configuracao/Unifesspa.UniPlus.Configuracao.Application/Queries/ModelosDeDocumento/ListarModelosPublicos.cs:24) · [Reconferência antes do congelamento](/home/jeferson/Projects/workspaces/uniplus/repositories/uniplus-api/src/selecao/Unifesspa.UniPlus.Selecao.Application/Commands/ProcessosSeletivos/RecopiaAoCongelar.cs:51)

## Emenda 2 (2026-12-24) — portaria cadastrada com as pessoas e os termos

**Contexto.** A mesma portaria fundamenta várias bancas, e a mesma pessoa pode integrar mais de uma. Anexar o termo em cada designação repetiria o arquivo.

**Decisão.** A unidade que cuida das bancas cadastra a portaria no processo, com número, data, análises a que se aplica e pessoas. Cada pessoa entra com conta no Uni+, e-mail institucional e o PDF do termo de confidencialidade assinado no gov.br. A unidade informa o telefone e o e-mail de contato, que não mudam a conta. As bancas e as substituições usam só pessoas de portaria cadastrada e com o arquivo verificado. O termo fica ligado à pessoa na portaria e serve a todas as bancas que a usam; outra portaria do mesmo processo o aproveita para o mesmo tipo de banca.

O termo é obrigatório desde 24/12/2026, em todos os processos, sem depender de declaração no edital. Nenhuma designação é confirmada sem ele. A cópia do modelo em branco no edital continua como na Emenda 1.

**Consequências.** Quem cadastra a pessoa confere a assinatura; o Uni+ verifica só o arquivo. Retirar a pessoa da portaria mantém o registro de quem já foi designado. Só se apaga quem nunca foi designado.
