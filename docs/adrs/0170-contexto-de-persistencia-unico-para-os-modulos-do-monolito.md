---
status: "accepted"
date: "2026-11-13"
decision-makers:
  - "Tech Lead (CTIC)"
consulted: []
informed:
  - "Equipe Uni+"
---

# ADR-0170: Os módulos internos do monólito compartilham um contexto de persistência

> **Substitui a [ADR-0108](0108-registro-do-ato-por-mensagem-duravel.md)** (registro do ato por mensagem durável).
> **Substitui a [ADR-0105](0105-modulo-publicacoes-registro-central-dos-atos.md)** e a
> **[ADR-0107](0107-exclusividade-de-atos-unica-por-objeto.md)** apenas nos pontos listados em "Trechos substituídos".
> O que elas decidem sobre o ato, a vaga e a trava "Publicações não conhece os domínios" continua valendo.

## Contexto e enunciado do problema

Os módulos internos do `uniplus-api-host` rodam no mesmo processo, no mesmo banco, com o mesmo usuário e a mesma instância do Wolverine ([ADR-0097](0097-topologia-de-deploy-em-tres-apis-monolito-modular.md), [ADR-0087](0087-banco-isolado-para-o-contexto-de-autorizacao.md)). Mesmo assim, cada módulo tem o seu `DbContext`. Esse isolamento não protege nada em tempo de execução, porque as credenciais são as mesmas.

Ele impede, porém, a transação entre módulos: o Wolverine não admite dois `DbContext` num handler ([ADR-0108](0108-registro-do-ato-por-mensagem-duravel.md)). Por isso, fatos que o negócio exige atômicos viraram mensagem, saga, reentrega e estado pendente: o registro do ato em Publicações com o estado "registro pendente", o dado do assinante viajando na mensagem, a divulgação nascendo do consumo de `AtoNormativoRegistrado` e comandos marcados `[NonTransactional]` que gravam fora da transação do outbox.

## Drivers da decisão

- **Atomicidade entre módulos** onde o negócio a exige.
- **Fronteira de módulo verificável**, sem depender do contexto como barreira.
- **Sem estado pendente nem mensagem** para o que é um fato só.
- **Uma só configuração de persistência** (conexão, migration, histórico, idempotência).

## Opções consideradas

- **A**: Manter um contexto por módulo e a mensagem durável (ADR-0108).
- **B**: Um contexto único para os módulos internos do host, com a fronteira garantida por teste de arquitetura e pelo catálogo do banco.
- **C**: Manter os contextos e compartilhar a conexão e a transação entre eles.

## Resultado da decisão

**Escolhida: "B — um contexto único".** A opção C não resolve, porque o Wolverine continua sem admitir dois contextos num handler e o envio aninhado abre outro escopo. A opção A mantém o problema que motivou esta ADR.

### Escopo

Os módulos internos do host compartilham um contexto. Ficam de fora o portal (`PortalDbContext`, implantação própria), a API GEO, o verificador de documentos e o registro de auditoria forense ([ADR-0086](0086-registro-de-auditoria-com-hmac-e-cofre.md)).

### Fronteira

A fronteira entre módulos é o **módulo** (projeto, namespace e esquema), e não o contexto. Ela é garantida por:

- teste de arquitetura: nenhum módulo depende de `Domain`, `Application`, `Infrastructure` ou `API` de outro, só do `Contracts`; só `{Modulo}.Infrastructure` e o projeto de composição dependem do contexto; as configurações EF ficam em `{Modulo}.Infrastructure.Persistence`; implementação de interface do `Contracts` que só lê não grava; handler de comando não chama `ICommandBus.Send` nem `IMessageBus.InvokeAsync`;
- catálogo do banco: sem chave estrangeira entre esquemas de módulos, e toda tabela está no esquema de um módulo ou da plataforma.

A referência entre módulos continua por valor ([ADR-0061](0061-referencia-cross-modulo-via-snapshot-copy.md)). Estar no mesmo contexto não autoriza chave estrangeira entre módulos.

### Composição

- Uma base abstrata no `Infrastructure.Core`, injetada pelos repositórios.
- Um contexto concreto num projeto de composição, que referencia as `Infrastructure` dos módulos e guarda a migration e a fábrica de design.
- O modelo é montado **sempre completo**, com a contribuição de cada módulo numa lista explícita: configurações EF, esquema dos tipos, funções, sequências, interceptadores e scripts. Não há composição parcial, nem em teste.
- Um `IUnitOfWork` único no lugar dos `I{Modulo}UnitOfWork`, com uma só opção de codegen. O descarte das alterações não salvas vale para o escopo inteiro.

### Persistência

- Uma connection string, uma tabela de idempotência e **uma única migration**, gerada de novo quando o modelo muda, enquanto não houver uso real: ao rebasear, descarta-se a própria e gera-se outra. Isso substitui a estratégia de migration por Story da [ADR-0054](0054-naming-convention-e-strategy-migrations.md) pelo período sem uso real; a regra se inverte quando houver uso real.
- As tabelas da plataforma (idempotência e histórico de migrations) ficam no esquema `plataforma`.
- O que o EF não representa (extensões, funções, gatilhos, exclusões, índices de expressão e sementes) vive em **scripts SQL versionados e idempotentes** de cada módulo, embutidos no assembly: os `Pre` rodam antes da migration e os demais depois, seguidos da etapa posterior de cada módulo, sob uma trava consultiva do banco ([ADR-0127](0127-migrations-aplicadas-por-job-de-deploy.md), emenda 1). O veículo das sementes passa a ser registrado ([ADR-0062](0062-seed-de-catalogos-via-newman-e-endpoints-admin.md), emenda 1), e a guarda do `regras_do_catalogo` sem gatilho é conferida no catálogo do banco ([ADR-0112](0112-fronteira-append-only-do-catalogo-de-regras.md), emenda 2). Os objetos compartilhados (`btree_gist`, `normalizar_para_comparacao`) existem uma vez só e rodam primeiro. Script de um módulo não referencia o esquema de outro.
- Não há separação de privilégio por esquema: a pendência de usuário próprio do banco para o esquema `autorizacao` ([ADR-0087](0087-banco-isolado-para-o-contexto-de-autorizacao.md)) deixa de existir.
- `dotnet ef migrations has-pending-model-changes` roda no CI.

### Consistência entre módulos

Um fato que o negócio exige atômico entre módulos é gravado **na mesma transação**, por uma **porta de escrita** no `Contracts` do módulo dono, chamada diretamente por quem grava. Mensagem fica para efeito em sistema externo ou posterior.

- A porta **não confirma**: a gravação é de quem a chamou. Ao devolver uma recusa de negócio depois de ter mutado, quem chama **descarta as alterações não salvas** antes de devolver, porque `Result.Failure` não desfaz.
- O leitor do `Contracts` lê na transação do chamador, sem rastrear e sem gravar.

### Ordem de travas

Quando uma transação grava em mais de um módulo, ela adquire as travas nesta ordem: **recurso compartilhado** (catálogos e configuração), depois **processo**, depois **ato**. Outra ordem é defeito. A ordem é fixada em teste.

### Publicações

O módulo continua, com as tabelas no esquema `publicacoes`, a rota `/api/publicacoes` e a leitura do portal. Ele continua sem conhecer os domínios: sem coluna, chave estrangeira ou enumerado de processo seletivo, chamada ou configuração de certame.

- A mensagem de registro do ato é trocada por uma porta de escrita em `Publicacoes.Contracts`, chamada na transação de quem publica. Saem a mensagem, o handler, o estado "registro pendente", a reentrega do registro e o dado pessoal na mensagem.
- **A divulgação do certame é gravada na mesma transação** da versão e do ato, com o instante oficial definido pelo sistema ([ADR-0133](0133-divulgacao-do-certame-materializada-no-registro-do-ato.md), emenda 2; [ADR-0105](0105-modulo-publicacoes-registro-central-dos-atos.md), emenda 1).
- **A cópia ao acervo continua posterior** ([ADR-0132](0132-armazenamento-publico-separado-para-documento-publicado.md)). A divulgação nasce sem o endereço do edital, e um efeito durável o registra quando a cópia termina, com reentrega.
- O conflito de identificador legível e a exclusividade de atos ocupada viram **recusa síncrona e nomeada** (409), sem nada gravado.
- O ato guarda por valor a versão do objeto de que trata, o par opaco `{id, hash}` (colunas `versao_do_objeto_id` e `versao_do_objeto_hash`), sem saber de que domínio ou configuração ela vem.

### Trechos substituídos

- **ADR-0105:** a emenda 1 que descreve o registro no Publicações como auditoria posterior, efeito da divulgação, feito depois dela. O registro é feito na transação da divulgação. O Publicações guarda o instante que recebe e nunca o define.
- **ADR-0107:** a pré-validação da vaga por leitura antes de publicar. A própria inserção recusa, e a recusa é 409 nomeado. A estrutura da vaga, os triggers e a monotonicidade continuam.

## Consequências

### Positivas

- Os comandos voltam à transação do outbox, e a gravação em dois módulos é atômica.
- Saem a mensagem, a saga de efeitos, o estado pendente, a montagem de idempotência e de migration por contexto e o `[NonTransactional]` imposto pelo segundo contexto.
- Uma conexão por escopo, em vez de até três.

### Negativas

- A fronteira passa a depender só das travas de arquitetura e do catálogo.
- Transações mais largas exigem a ordem de travas.
- Um snapshot de migration só concentra os conflitos entre branches. Ao rebasear, a migration própria é descartada e gerada de novo, e o `has-pending-model-changes` pega a regeneração esquecida.
- O modelo completo é construído no primeiro uso, e as fixtures de teste aplicam o modelo inteiro. O tempo de subida e do `MigrateAsync` é medido.

## Confirmação

- **Teste de integração de atomicidade** entre dois módulos, com mutação real nos dois: exceção, recusa e sucesso. A exceção e a recusa não deixam resíduo nem envelope no outbox. O sucesso grava as duas mudanças e o envelope no mesmo commit.
- **Teste de ordem de travas** entre módulos.
- **ArchUnitNET**, cada regra de fronteira com um caso negativo.
- **Catálogo do banco**, com o roster completo dos módulos (inclusive `autorizacao` e `discentes`).
- **Migrations:** `has-pending-model-changes` limpo e comparação do catálogo com a migration por módulo anterior, com só as diferenças esperadas: idempotência e histórico unificados, funções deduplicadas.
- **Código gerado pelo Wolverine** comparado antes e depois.
- **Tempo de subida** medido antes e depois.

## Mais informações

- [ADR-0004](0004-outbox-transacional-via-wolverine.md) — outbox transacional
- [ADR-0042](0042-application-nao-depende-diretamente-de-dbcontext.md) — a aplicação não depende do contexto
- [ADR-0097](0097-topologia-de-deploy-em-tres-apis-monolito-modular.md) — topologia do monólito

## Emenda 1 (2026-11-14) — gravação única e conflito traduzido pelo dono da regra

Quando um comando chama uma porta de escrita, a gravação é uma só, no fim, e nenhuma escrita direta (`ExecuteUpdate`, `ExecuteDelete`, SQL cru) a antecede: o descarte das alterações não desfaz o que foi escrito por fora do rastreador. Toda recusa por unicidade aflora nessa gravação. Quem chama traduz a violação pela própria porta, que é dona dos nomes das suas restrições, descarta as alterações não salvas e devolve a recusa nomeada, sem nada gravado e sem evento.

A recusa `AtoNormativo.AtoJaRetificado`, que a ADR-0107 cita como `RaizJaRetificada`, vale para qualquer ato da cadeia que já tenha retificador, e não só para a raiz: a cadeia é linear, e a nova retificação emenda a cabeça. Na ADR-0107, a tabela da exclusividade se chama `publicacoes.exclusividades_de_atos`.

O efeito posterior que escreve na linha de um processo, como a cópia ao acervo, trava o processo antes de tocar a linha, na ordem desta ADR, e faz o trabalho externo fora da trava.

**Consequências.** A recusa sem resíduo vale por construção. A tradução do conflito vive num lugar só. O efeito posterior não disputa a linha com quem publica.

## Emenda 2 (2026-11-23) — migrations somadas à Inicial a partir do fim de 25/11

Decisão do líder técnico (23/11/2026). Vale a partir do fim de 25/11/2026, depois da subida do cadastro do processo à produção.

A regra da seção "Persistência" de gerar de novo a migration única quando o modelo muda vale até o fim de 25/11/2026. A partir do fim de 25/11:

- A migration `Inicial` fica como está e não é gerada de novo. Toda mudança de modelo entra numa migration nova, que se soma à `Inicial`, com o nome do que ela muda.
- Ao rebasear, descarta-se e gera-se de novo só a migration própria ainda não integrada à `main`, nunca uma que já esteja nela.
- A migration nova preserva o dado existente: renomear coluna é renomear, não apagar e criar; o dado de produção não é descartado.
- A base local pronta (`docker/base-local`) é gerada de novo no último commit do PR que traz a migration.
- `dotnet ef migrations has-pending-model-changes` continua no CI.

A partir do fim de 25/11, a estrutura das tabelas do processo e as chaves do documento da versão publicada só mudam por migration nova e com o veredito do arquiteto.

## Emenda 3 (2026-11-29) — a migration única vale até a primeira implantação em produção, em 02/12/2026

Decisões do líder técnico de 25/11/2026, 28/11/2026 e 29/11/2026.

A Emenda 2 partia de uma premissa: haveria cadastro de processo em produção a partir do fim de 25/11/2026, com dado a preservar. Essa premissa caiu. Em 25/11, o líder técnico decidiu que o banco de produção será reconstruído do zero com a estrutura final da `main`, sem migrar o banco que existe hoje e sem preservar nenhum dado dele. Em 28/11, registrou que o ambiente de produção atual foi só um ensaio, sem dado real. Em 29/11, marcou a primeira implantação em produção para 02/12/2026 e a publicação do primeiro edital para 04/12/2026.

Por isso, as regras da Emenda 2 passam a valer depois da primeira implantação em produção, em 02/12/2026, e não mais depois do fim de 25/11/2026. Até essa implantação:

- Vale a regra da seção "Persistência": há uma migration só, a `Inicial`. Quando o modelo muda, ela é apagada e gerada de novo, junto com o snapshot. Ao rebasear, também se apaga e se gera de novo a `Inicial`, sobre o modelo que já está na `main`.
- Não se escreve migration somada à `Inicial`, nem se trata a renomeação de coluna como renomeação: não há dado a preservar.
- A base local pronta (`docker/base-local`) é gerada de novo no último commit do PR que muda o modelo.
- `dotnet ef migrations has-pending-model-changes` continua rodando no CI.

Depois da primeira implantação em produção, a Emenda 2 vale sem mudança: a `Inicial` fica fixa, cada mudança de modelo entra numa migration nova, somada à `Inicial`, a migration nova preserva o dado existente, e a estrutura das tabelas do processo e as chaves do documento da versão publicada só mudam por migration nova, com o veredito do arquiteto.

### Trechos substituídos

- **Emenda 2, primeiro parágrafo:** a regra passa a valer depois da primeira implantação em produção, em 02/12/2026, e não depois do fim de 25/11/2026, "depois da subida do cadastro do processo à produção".
- **Emenda 2, segundo parágrafo:** a migration única gerada de novo quando o modelo muda vale até a primeira implantação em produção, em 02/12/2026, e não até o fim de 25/11/2026.
- **Emenda 2, último parágrafo:** a exigência de migration nova e do veredito do arquiteto para mudar a estrutura das tabelas do processo e as chaves do documento da versão publicada começa na primeira implantação em produção, em 02/12/2026, e não no fim de 25/11.
- Os itens da lista da Emenda 2 não mudam de conteúdo. Muda só a data em que passam a valer.

**Consequências.** Até 02/12/2026, a estrutura do banco pode ser corrigida sem migrations somadas, e o banco de produção nasce de uma `Inicial` só, com a estrutura final. Depois da implantação, toda mudança de modelo tem uma migration própria que preserva o dado, como decidido na Emenda 2.

## Emenda 4 (2026-12-02) — ajuste de dado semeado por migration somada

Decisão do líder técnico (02/12/2026).

Depois da primeira implantação em produção, os dados semeados pelo modelo (dados do candidato, opções e demais catálogos de sistema) também mudam por migration somada à `Inicial` (Emenda 2). O EF gera a inserção, a alteração e a remoção desses dados pelo identificador da semente. Num ambiente em que a administração já cadastrou, ou alguém criou à mão, uma linha com o mesmo código e outro identificador, a inserção gerada falha pela unicidade do código, e a alteração gerada não encontra a linha. O código é a identidade do dado (ADR-0136); o identificador não é.

- **Localização pelo código.** Na migration somada que muda um dado semeado, os comandos que o EF gera para esse dado são trocados por SQL escrito na própria migration, que localiza a linha pelo código, nunca pelo identificador. O snapshot do modelo fica como o EF o gera, e o `has-pending-model-changes` continua limpo.
- **Inserção protegida.** O dado novo entra com `INSERT … SELECT … WHERE NOT EXISTS` pelo código. Se já existe linha com o código, a migration confere os eixos dela (ADR-0136: domínio, origem, cardinalidade, escopo, fonte dos valores, formato do texto, ponto de resolução, vínculo e classificação de proteção de dados com a finalidade e a hipótese legal de tratamento). Com os mesmos eixos, a linha é mantida e marcada como semeada pelo sistema. Com eixo diferente, a migration falha sem gravar e diz o código em conflito.
- **Sem sobrescrever o que a administração edita.** A migration não altera o nome, a descrição, as opções acrescentadas nem a aprovação da proteção de dados de linha que já existia. Ela só grava o que a ADR-0136 fixa como do sistema.
- **Nada se apaga.** Um dado ou uma opção de sistema que deixa de ser usado não é removido: a migration o desativa pelo código (`ativo = false`), e a semente o mantém desativado. Os vínculos existentes ficam, e o código não se reutiliza (ADR-0111, ADR-0136).
- **Exemplo.** A pergunta sobre a validade da CIN mudou: entra o dado `CIN_TEM_DATA_DE_VALIDADE`, inserido pelo código, e adotado onde o ambiente já tem a linha com os mesmos eixos; o dado `CIN_VALIDADE_INDETERMINADA` é desativado, não apagado.
- **Prova.** A migration somada tem teste de integração contra o banco com a `Inicial` aplicada em três situações: sem a linha; com a linha de mesmos eixos e outro identificador (é adotada, e o nome editado permanece); com a linha de eixo diferente (falha sem gravar). A base local pronta é gerada de novo no último commit do PR.

### Trechos substituídos

- **ADR-0136, "Colisão de código":** a linha de mesmo código e mesmos eixos não é colisão. A migration a adota como dado de sistema. A falha sem gravar continua para a linha de eixo diferente.

**Consequências.** A mudança de dado semeado sobe a ambientes que já têm cadastro sem apagar nada e sem depender do identificador. A migration somada que mexe em dado semeado é escrita à mão nessa parte e tem prova própria.

## Emenda 5 (2026-12-13) — identidade comum das bancas

**Contexto.** A operação pode apontar para uma banca de fase ou de etapa. Seu UUID permanente já integra a configuração publicada e deve continuar identificando a mesma banca.

**Decisão.** A Seleção registra cada banca em `bancas`, com UUID como chave primária, processo obrigatório e chave local única em todo o processo. O lugar da banca (`lugar`, `LugarDaBanca`) é `FASE` ou `ETAPA`. A identidade da banca integra o agregado `ProcessoSeletivo`: é o agregado que a cria, mantém ou retira, reconciliando-a com a declaração da fase ou da etapa na mesma gravação, e o banco confere a correspondência ao confirmar a transação. Essa decisão não fica a cargo de interceptor de gravação. `bancas_requeridas` e `bancas_da_etapa` preservam seus identificadores e vínculos com seus donos. Cada filha tem lugar fixo e chave estrangeira composta por UUID, processo e lugar para a tabela-mãe. Um gatilho de restrição adiado nas três tabelas garante ao fim da transação exatamente uma filha do tipo e processo corretos para cada identidade, com a mesma chave local. Mantêm-se os índices por dono e as restrições adiadas de posição.

Designações, substituições, sessões, publicações por banca e vínculos de bancas publicadoras referenciam `bancas` por chave estrangeira. A indicação singular de banca responsável também usa essa identidade. A existência do vínculo não concede acesso: a autorização confere a designação vigente, e a autoridade e a competência são resolvidas na versão aplicável.

**Consequências.** Uma migration nova e o script de implantação acrescentam a estrutura e copiam os UUIDs, processos e chaves locais existentes das duas tabelas de declaração. Colisão de UUID ou de chave local no mesmo processo interrompe a implantação, sem trocar identidades publicadas. A cópia é conferida como correspondência um a um; uma reaplicação só aceita correspondências idênticas. Os escritores de bancas permanecem suspensos durante a mudança até a nova API assumir. A exportação histórica continua lendo as versões gravadas, preservando seus bytes, resumos e identificadores.

### Complemento (2026-12-13) — referência a banca

Toda citação a banca na configuração editável conserva a chave declarada e grava, quando resolvida, o UUID com FK para `selecao.bancas`. A retirada limpa o UUID das citações editáveis na mesma transação e preserva a chave. Referências operacionais impedem a retirada, conforme as Emendas 6 e 7.

Os registros operacionais que dependem da banca têm FK obrigatória para `selecao.bancas` e impedem sua retirada. O agregado resolve as chaves sobre a configuração resultante, inclusive a parte não substituída, sob a trava do processo e na mesma transação da alteração. Ao retirar uma identidade, limpa antes as FKs editáveis; ao inserir uma banca, grava depois os novos vínculos.

### Complemento (2026-12-13) — tabela única das bancas do processo

- **`selecao.bancas`:** uma linha por banca do processo, de fase ou de etapa. Colunas: `id` (uuid, chave primária; é o UUID permanente que a banca já tinha), `processo_seletivo_id`, `chave_local` e `lugar` (`FASE` ou `ETAPA`).
- **Unicidade:** o par `processo_seletivo_id` e `chave_local` é único no processo inteiro, entre fase e etapa (ADR-0172). A chave alternativa `id`, `processo_seletivo_id` e `lugar` é o alvo das chaves estrangeiras das declarações.
- **Declarações:** `bancas_requeridas` (fase) e `bancas_da_etapa` (etapa) continuam com o mesmo `id` e os mesmos donos. Cada uma ganha `lugar`, coluna gerada e armazenada com valor fixo (`FASE` ou `ETAPA`). Saem os índices únicos antigos de processo e chave local de cada uma.
- **Restrições adiadas:** as chaves estrangeiras compostas das duas declarações para `bancas` são `NO ACTION DEFERRABLE INITIALLY DEFERRED`. O gatilho de restrição adiado `trg_bancas_uma_declaracao` confere, ao confirmar a transação, que cada banca tem exatamente uma declaração. O gatilho é necessário porque essa regra relaciona a identidade às declarações nas duas tabelas e não cabe numa restrição declarada. As chaves e o gatilho ficam só no script pós-migration `Persistence/Scripts/010_identidade_unica_das_bancas.sql`, que pode ser reaplicado e recusa, sem gravar nada, colisão de UUID ou de chave local entre fase e etapa. Eles não ficam na migration nem no mapeamento do EF.
- **Exclusão do processo:** a chave estrangeira de `bancas` para o processo prevê exclusão em cascata, como as demais coleções do processo, porque a identidade da banca pertence ao processo. O arquiteto sênior confirmou a cascata em 13/12/2026 e corrigiu a exclusão restritiva indicada no parecer da tabela única: a chave restritiva da versão publicada já impede a exclusão física de processo publicado, as chaves da operação impedirão a retirada de banca referenciada, e hoje nenhuma rota exclui o processo cadastrado.
- **Sem mudança no publicado:** a migration só acrescenta tabela e colunas. As versões publicadas continuam iguais em bytes, SHA-256 e ETag, sem `schemaVersion` nova. A tabela está descrita no guia do banco de dados, seção 11.

## Emenda 6 (2026-12-15) — retirada de banca registrada na própria identidade

Decisão do líder técnico (14/12/2026).

**Contexto.** A retificação de fase ou etapa que ainda não começou pode retirar uma banca que nenhum vínculo operacional impede. Excluir a linha de `selecao.bancas` não serve: a designação revogada e as versões já publicadas ainda apontam para ela, e o banco exige uma declaração para cada identidade.

**Decisão.** A banca retirada não é apagada. `selecao.bancas` ganha a coluna `retirada_na_versao`, que guarda o número da versão do edital em que a banca saiu e fica vazia enquanto a banca está em uso. Na mesma transação da retificação, a declaração da banca (`bancas_requeridas` ou `bancas_da_etapa`) é removida e a coluna é preenchida. A identidade retirada fica sem declaração, não aparece para configuração nem para operação, e não pode ser retirada de novo. Continuam preservados o UUID, a chave local, as chaves estrangeiras históricas e as versões já publicadas.

- A restrição adiada que confere a correspondência entre identidade e declaração (`trg_bancas_uma_declaracao`) passa a exigir exatamente uma declaração só para as identidades com `retirada_na_versao` vazia, e nenhuma para as retiradas. Como no Complemento de 13/12, o gatilho continua só no script pós-migration `010_identidade_unica_das_bancas.sql`, reaplicável: a migration nova acrescenta apenas a coluna, e o ajuste do gatilho entra nesse script. A conciliação da gravação aplica a mesma regra.
- A retirada só é aceita sem vínculo operacional impeditivo. Esta emenda precisa o Complemento de 13/12 ("referência a banca"): impedem a retirada a designação vigente e qualquer ato já praticado pela banca, mesmo que a designação tenha sido revogada depois. Designação ainda em montagem (rascunho, sem data de designação) também impede, porque tem chave estrangeira obrigatória para a identidade e não se descarta dentro da retificação. Designação revogada sem ato praticado, que só deixa registro histórico, não impede. As referências editáveis são limpas antes, como aquele complemento já determina.
- A chave local de uma banca retirada continua ocupada no processo: ela não é reutilizada por outra banca. Por isso, a escolha do menor sufixo livre da ADR-0172 (regra 6) passa a contar também as chaves das bancas retiradas entre as chaves em uso, mesmo que nenhuma referência do documento as cite.

**Consequências.** A versão anterior do edital conserva a banca, e a nova deixa de oferecê-la. Uma migration nova acrescenta a coluna, e o script pós-migration reaplicável ajusta o gatilho, preservando os dados existentes (Emenda 2), com prova em PostgreSQL das três situações: banca em uso, banca retirada sem declaração e tentativa de retirar banca com vínculo.

## Emenda 7 (2026-12-17) — travas da retificação e da composição das bancas

**Contexto.** A retirada e a composição simultâneas precisam decidir sobre a mesma banca. A inclusão de portaria confere por chave estrangeira a existência do processo.

**Decisão.** A retificação toma `FOR NO KEY UPDATE` no processo, relê a versão vigente, apura as bancas a retirar e toma `FOR UPDATE` nas suas identidades, em ordem crescente de identificador, antes de fixar o instante da operação e conferir os vínculos. A composição e a agenda limitadas à banca tomam `FOR SHARE` na linha da própria banca, conferindo processo e lugar, e dispensam a trava de coordenação do processo; seguem-se as gravações dependentes. Ao inserir portaria nova, a chave estrangeira confere o processo com `FOR KEY SHARE` implícito, compatível com `FOR NO KEY UPDATE`. Uma operação que precise do processo e de trava de banca incompatível com a composição toma primeiro o processo em modo compatível com essa conferência de chave, depois as bancas na mesma ordem.

**Consequências.** A retirada conserva a identidade, marca a versão de saída e remove a declaração na mesma transação. A conferência adiada da correspondência entre identidade e declaração continua valendo. O gatilho do script `016` recusa a inserção de designação em banca retirada com `ERRCODE 23514`. A análise da retificação e a consulta da composição usam leituras comuns, sem trava de linha. Inscrição e retificação continuam coordenadas pela linha do processo.

## Emenda 8 (2026-12-17) — trava da banca nas operações sobre designações e substituições

**Contexto.** Duas substituições simultâneas na mesma banca, sob `FOR SHARE`, inseriam em `substituicoes_na_banca` ao mesmo tempo e esperavam uma à outra nas restrições de exclusão por período, o que o banco encerrava com impasse (`40P01`).

**Decisão.** Esta emenda restringe o `FOR SHARE` da Emenda 7 à composição em montagem. Registrar substituição (inclusive com suplente da portaria), antecipar o fim da substituição, revogar designação e confirmar a composição tomam `FOR NO KEY UPDATE` na linha da banca, conferindo processo e lugar, já na primeira leitura da banca: nenhuma operação sobe de `FOR SHARE` para `FOR NO KEY UPDATE`. Incluir e retirar integrante em composição em montagem seguem com `FOR SHARE`, pois suas linhas ficam fora do índice parcial de exclusão. A retificação não muda (Emenda 7). A trava exclusiva dessas operações convive com a conferência de chave estrangeira das linhas filhas (`FOR KEY SHARE`). A segunda substituição relê a composição depois da primeira e recebe a recusa de domínio de período sobreposto; a restrição do banco permanece como defesa. A revogação lê o relógio depois de tomar a trava e carregar a composição.

**Consequências.** Impasse (`40P01`) não é convertido em conflito: a causa é removida. A espera esgotada pela trava devolve 503, declarado no contrato das operações afetadas. Sem migration.

**Referências.** [api#3853](https://github.com/unifesspa-edu-br/uniplus-api/issues/3853).

## Emenda 9 (2026-12-18) — conversão de dado gravado em migration

**Contexto.** Decisão do líder técnico (18/12/2026). Dezessete migrations somadas já usam `migrationBuilder.Sql` escrito à mão, muitas para converter dado já gravado. A regra escrita não descrevia essa prática.

**Decisão.** A migration que converte dado já gravado pode usar `migrationBuilder.Sql` escrito à mão, desde que:

- Mude só o que a conversão pede, sem apagar nem reescrever outras partes da linha.
- Possa rodar duas vezes sem repetir o efeito: a segunda execução não muda nada.

Esta emenda complementa as Emendas 2 e 3 quanto à preservação do dado e a Emenda 4 quanto ao uso de SQL escrito à mão. A exceção do dado semeado da Emenda 4 não muda. O que o EF não representa, como extensões, funções, gatilhos e índices de expressão, continua em script SQL do módulo (`Persistence/Scripts/`). A migration continua só de um sentido e preserva o dado gravado.

## Emenda 10 (2026-12-19) — saída da fase e da etapa que não começaram

**Contexto.** A retificação do processo publicado precisa retirar do cronograma e das etapas a fase e a etapa que ainda não começaram e recusar a retirada daquelas que já começaram. No PSR e na Medicina 2027, é preciso retirar a homologação das inscrições e incluir a fase de importação das notas do INEP. A Emenda 6 preservou a identidade da banca com a marcação da versão de saída, pois designações, atos e versões apontam para ela por chave estrangeira. A fase e a etapa que não começaram não têm período, ato nem registro apontando para elas.

**Decisão.** A retificação remove efetivamente as linhas da fase e da etapa que não começaram, assim como as linhas dependentes cuja exclusão decorre da retirada. Não há exclusão lógica nem migration. O histórico permanece no registro congelado da versão anterior, que só recebe acréscimos e continua mostrando a fase e a etapa.

Os documentos exigidos ligados ao lugar retirado devem sair no mesmo envio. O formulário obrigatório da fase também sai quando o documento o retira, assim como o formulário facultativo ligado à fase. Se uma referência permanecer, a recusa é de domínio: `documento_exigido.fase_nao_pertence_ao_processo`, `documento_exigido.etapa_nao_pertence_ao_processo` ou `formulario_processo.fase_fora_do_cronograma`, sem depender de violação de chave estrangeira do banco.

A retirada de fase ou etapa iniciada, de etapa com item emitido ou de banca que já praticou ato é recusada sem gravar nada. Contam como ato a decisão da homologação, a publicação, o envio ou a nota do INEP, inclusive quando ligados somente pela etapa. As recusas são `fase_cronograma.fase_iniciada_nao_sai_do_cronograma`, `fase_cronograma.etapa_iniciada_nao_sai_do_cronograma` e `retificacao.banca_com_ato_praticado_nao_sai`.

Ao mudar a fase de uma etapa que não começou, mantém-se a mesma linha e o mesmo `Id`, alterando apenas a fase. A fase nova entra na posição indicada pelo documento e as ordens são renumeradas. A restrição única imediata `ux_fases_cronograma_processo_ordem` continua como está.

**Consequências.** Não há migration. Quem relê a versão anterior vê a fase e a etapa retiradas; as tabelas atuais deixam de mostrá-las. A reinclusão da mesma chave cria uma nova linha, com outro `Id`.

A leitura do andamento e a remoção ocorrem na mesma transação, sob a trava do processo da Emenda 7. A importação das notas e a geração do envio ao INEP também tomam trava exclusiva do processo antes de concluir a operação, impedindo que concorram com essa retificação.

**Referências.** [api#3761](https://github.com/unifesspa-edu-br/uniplus-api/issues/3761), [api#3709](https://github.com/unifesspa-edu-br/uniplus-api/issues/3709), [api#3959](https://github.com/unifesspa-edu-br/uniplus-api/issues/3959).

## Emenda 11 (2026-12-24) — banca de origem na identidade da banca

**Decisão.** A identidade da banca pode ter banca de origem; nesse caso, não tem declaração.

**Referências.** [ADR-0199](0199-a-unidade-cadastra-as-bancas-de-cada-analise.md).
