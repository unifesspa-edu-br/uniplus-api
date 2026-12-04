---
status: "proposed"
date: "2026-11-11"
decision-makers:
  - "Tech Lead (CTIC)"
consulted:
  - "Encarregados de dados da Unifesspa"
informed:
  - "Equipe Uni+"
---

# ADR-0162: Separação das atribuições de governança entre gestor de acessos, Representante do controlador e gestor de proteção de dados

## Contexto e enunciado do problema

A [ADR-0152](0152-governanca-das-concessoes-de-acesso.md) pôs a segunda aprovação dos pedidos com dado pessoal, a revisão periódica e a consulta do registro de auditoria com o gestor de proteção de dados. A [ADR-0153](0153-projecao-por-protecao.md) deu ao mesmo papel a aprovação da proteção do catálogo (tipos de documento e fatos), e a [ADR-0157](0157-perfis-de-acesso-versionados-e-aprovados.md), a aprovação das versões protegidas de perfil, a decisão protegida da janela de migração e a liberação da reclassificação. O perfil de sistema que reúne essas permissões é um só.

As orientações dos Encarregados de dados da Unifesspa apontam o conflito desse desenho: o Encarregado, na LGPD (art. 41), orienta, recebe comunicações e acompanha o tratamento, e não deve ser quem decide o próprio tratamento que fiscaliza. Quem decide, em nome da instituição, é o controlador (art. 5º, VI), por quem o representa. Hoje o mesmo perfil decide e fiscaliza, e a mesma pessoa pode acumular as duas funções. A épica unifesspa-edu-br/uniplus-api#2373 pede a separação; esta ADR registra a decisão que as issues #2362 a #2368 implementam.

O problema é dividir as atribuições entre três papéis, de modo que quem fiscaliza enxergue tudo sem decidir nada, que a decisão sobre dado pessoal continue com uma segunda pessoa distinta do gestor, e que a separação valha em todos os caminhos: pedido, migração em lote, revisão periódica, catálogo e instalação.

## Drivers da decisão

- **Fiscalizar não é decidir.** O gestor de proteção de dados consulta, se manifesta e solicita providências, sem aprovar, recusar ou revogar (LGPD, art. 41, § 2º).
- **Decisão pelo controlador.** A segunda etapa, as versões protegidas, a janela e a proteção do catálogo são decididas por quem representa a instituição (LGPD, art. 5º, VI, e art. 23).
- **Incompatibilidade efetiva.** A separação não pode depender de a mesma pessoa não receber os dois perfis por descuido; o sistema recusa a acumulação em todo caminho de concessão.
- **Sem autoaprovação.** Ninguém decide a própria concessão nem a segunda etapa em que é beneficiário (UNI-REQ-0184).
- **Rastreabilidade da ciência.** Quem recebe acesso a dado protegido declara ciência das obrigações, em texto identificável, antes da decisão do gestor.
- **Pré-produção.** Sem produção, a mudança não carrega compatibilidade com nomes, dados ou contratos anteriores.

## Opções consideradas

- **A**: Manter o perfil único e separar as funções por norma interna, sem mudança no sistema.
- **B**: Transferir ao gestor de proteção de dados só a parte consultiva, deixando a decisão com o gestor de acessos (fim da segunda etapa).
- **C**: Três papéis no sistema: o gestor de acessos opera, o Representante do controlador decide a parte de proteção de dados e o gestor de proteção de dados consulta, se manifesta e solicita, com a acumulação de Representante e gestor de proteção de dados impedida. **Trecho substituído** pela emenda da incompatibilidade dos três papéis (#3362), ao fim desta ADR: os três papéis são incompatíveis dois a dois.

## Resultado da decisão

**Escolhida:** "C — três papéis, com a decisão no Representante do controlador e a fiscalização no gestor de proteção de dados", porque preserva a segunda aprovação por pessoa distinta do gestor, tira o gestor de proteção de dados da posição de decidir o que fiscaliza e torna a separação verificável pelo sistema, e não só por norma.

### Papéis

Os papéis são nomeados no masculino genérico, pela função, nunca pelo gênero de quem os ocupa.

| Papel | Perfil de sistema | Atribuição |
|---|---|---|
| **Gestor de acessos** | perfil 1 (inalterado) | Mantém os perfis, aprova a adequação funcional, revoga, publica o termo de responsabilidade e decide, na revisão periódica, os itens de quem é Representante. |
| **Representante do controlador** | perfil 2, que mantém o ID e deixa de se chamar proteção de dados | Decide a segunda etapa dos pedidos protegidos, as versões protegidas de perfil, a etapa protegida da janela de migração, a liberação da reclassificação e a proteção do catálogo; conduz a revisão periódica; revoga. |
| **Gestor de proteção de dados** | perfil 3, novo e imutável | Consulta pedidos, concessões, revisões, versões, janela e catálogo; registra manifestação técnica na proteção do catálogo; solicita providência de retirada ou revisão de concessão. Não aprova, não recusa e não revoga. |

O tipo de governança passa a ter três valores explícitos: gestor de acessos (código `GESTOR_DE_ACESSOS`), Representante do controlador (código `REPRESENTANTE_DO_CONTROLADOR`, no lugar do tipo de proteção de dados) e gestor de proteção de dados (código `GESTOR_DE_PROTECAO_DE_DADOS`, ID `019a0000-0000-7000-8000-000000000003`). O gestor de proteção de dados exerce no sistema a função do encarregado de dados da LGPD (art. 41).

**Composição.** O gestor mantém as permissões atuais e recebe `autorizacao:termos:publicar`. O Representante reúne `autorizacao:concessoes:administrar`, `autorizacao:pedidos:aprovar-protecao-de-dados`, `autorizacao:perfis:aprovar-protecao-de-dados`, `autorizacao:revisoes:conduzir`, `autorizacao:permissoes:consultar-catalogo` e `configuracao:protecao-do-catalogo:aprovar`. O gestor de proteção de dados reúne `autorizacao:permissoes:consultar-catalogo`, `autorizacao:pedidos:consultar`, `autorizacao:concessoes:consultar`, `autorizacao:revisoes:consultar`, `autorizacao:perfis:consultar-versoes`, `autorizacao:providencias:solicitar`, `configuracao:protecao-do-catalogo:consultar` e `configuracao:protecao-do-catalogo:manifestar`. As permissões novas e `configuracao:protecao-do-catalogo:aprovar` são reservadas à governança: perfil comum não as recebe. A base legal das permissões pessoais de governança passa a ser o art. 7º, II, combinado com o art. 23 da LGPD (issues #2363 e #2364). `configuracao:protecao-do-catalogo:aprovar` passa de `Interno` a `Pessoal`, porque o histórico das decisões e os atos que ela abre devolvem o nome de quem agiu e a justificativa; assim, a mesma leitura é registrada para o Representante e para o gestor de proteção de dados (issue #2364).

**Nomes preservados.** A segunda etapa continua identificada pelo que confere, e não por quem a decide: a família `*:aprovar-protecao-de-dados`, a etapa `PROTECAO_DE_DADOS`, a situação `AGUARDANDO_PROTECAO_DE_DADOS`, a permissão `autorizacao:revisoes:rever-protecao-de-dados` e a rota `fila-da-protecao-de-dados` não mudam. O significado dos códigos permanece, e sua grafia segue a emenda 4 da ADR-0176. Mudam só os textos de apresentação, e o papel que os exerce passa a ser o Representante.

### Regras

- **Segunda etapa.** Pedido de perfil com permissão Pessoal, Identificador ou Sensível passa pelo gestor e, depois, por um Representante. Pedido sem essa etapa termina no gestor. Os três perfis de governança são protegidos e seguem a regra (UNI-REQ-0184; issue #2363).
- **Dispensas.** A dispensa `designacao_de_protecao_de_dados` passa a servir só à designação do primeiro Representante, quando nenhuma outra pessoa tem concessão vigente desse perfil; havendo Representante vigente, a designação de outro passa pela segunda etapa decidida por um Representante diferente do solicitante. A verificação "não há Representante vigente" e a gravação da concessão que dela resulta acontecem sob uma trava transacional única do papel de Representante, tomada antes da trava da pessoa por todo caminho que concede, aprova a segunda etapa ou revoga concessão de Representante, e também pela instalação; a migração em lote pela janela não toma essa trava, porque nunca concede nem revoga o perfil do Representante; assim, duas designações simultâneas de pessoas distintas não aplicam ambas a dispensa: a segunda, ao obter a trava, encontra o primeiro Representante vigente e segue para a segunda etapa. A dispensa `beneficiario_ja_tem_protecao_de_dados` deixa de existir: o pedido protegido de quem é Representante passa pela segunda etapa decidida por outro Representante. A remoção vale em todos os caminhos que aplicam a regra: criação e decisão de pedido e migração em lote pela janela, inclusive a concessão retida.
- **Titular e substituto.** O sistema não tem ato de substituição. É pré-requisito operacional manter no mínimo dois Representantes com concessão vigente, titular e substituto, para que cada um decida o pedido protegido do outro; o primeiro entra pela dispensa de designação e o segundo é decidido por ele. **Regra substituída** pela emenda da continuidade do Representante (#2412), ao fim desta ADR, por decisão do líder técnico em 13/11/2026: o que a decisão garante passa a ser a continuidade de uma designação vigente, pela recusa da revogação que deixaria zero Representantes; manter duas designações vigentes, titular e substituto, deixa de ser pré-requisito e passa a ser recomendação operacional, para que cada um decida o pedido protegido do outro. O texto original fica como registro histórico.
- **Prazo.** As concessões de Representante e de gestor de proteção de dados admitem prazo opcional; a de gestor continua sem prazo. Concessão vencida não conta como vigente para nenhuma regra desta ADR. Substituída, quanto ao Representante, que deixa de admitir prazo, pela emenda da continuidade do Representante (#2412), ao fim desta ADR.
- **Incompatibilidade.** Uma pessoa não tem, ao mesmo tempo, concessões vigentes de Representante e de gestor de proteção de dados, em qualquer ordem. Gestor e Representante podem ser a mesma pessoa. **Substituído** pela emenda da incompatibilidade dos três papéis (#3362): gestor, Representante e gestor de proteção de dados são incompatíveis dois a dois; a instalação continua sem conferência, pelo motivo dado na emenda. Continua valendo que as duas etapas de um mesmo pedido são de pessoas diferentes. A incompatibilidade é conferida, sem trava, na criação do pedido quando o beneficiário é o próprio solicitante e no aceite do beneficiário quando o pedido foi feito para outra pessoa, porque só então a identidade dele é conhecida; e, sob trava transacional por emissor e `contaId` da pessoa, na aprovação que concede, que é a conferência definitiva. A instalação toma a mesma trava das pessoas que instala, para manter a ordem das travas, mas nunca recusa por conflito: ela só concede o perfil de gestor, compatível com os dois papéis; a migração em lote pela janela fica de fora, porque perfil de governança não tem versão e a janela nunca cria nem revoga concessão desses perfis. Concessão vencida não impede nova designação (issue #2364).
- **Termo de responsabilidade.** O gestor publica versões imutáveis do termo, com texto, resumo SHA-256, ato que o aprova e autor. A vigência é a versão publicada mais recente (UNI-REQ-0377); não há revogação de versão: a correção é publicar outra. O texto tem entre 200 e 20 000 caracteres e é gravado já normalizado, de modo que o que se grava é o que se exibe e o que se resume: forma Unicode NFC, quebras de linha convertidas em `\n`, sem espaço em branco no fim das linhas nem no início e no fim do texto, e sem caracteres de controle além de `\n` e `\t`. O resumo é o SHA-256, em hexadecimal minúsculo, dos bytes UTF-8 sem BOM desse texto; o ato é metadado da versão e fica fora do resumo, porque o resumo prova o texto apresentado. A publicação informa a versão vigente que o publicador viu e é recusada com conflito se outra foi publicada antes; o mesmo texto da vigente não se republica. O autor fica gravado para auditoria e não é exposto nas consultas de versões, de modo que elas não tratam dado pessoal e `autorizacao:termos:publicar` continua `Interno`; o ato institucional identifica a autoridade que aprovou a versão. A criação de pedido protegido fixa a versão vigente, que não muda mais, e é recusada sem termo publicado. Só o beneficiário aceita, autenticado; o aceite registra instante, pedido, pessoa, versão e resumo, fica fora do soft delete como evidência append-only ([ADR-0063](0063-entidades-forensics-isentas-de-soft-delete.md)) e aparece no histórico do pedido e no da concessão que dele nasce (UNI-REQ-0378). O cliente informa a versão que apresentou; o servidor a compara, na mesma transação da criação ou do aceite, com a vigente ou a fixada e responde conflito quando divergem. Na criação, a versão apresentada é opcional fora do caso em que o envio é o próprio aceite: quando vem, é conferida, porque o solicitante vê o termo que o beneficiário vai aceitar, mas não registra aceite de quem não é o beneficiário. A resposta de conflito por divergência não fica guardada sob a chave de idempotência: pela [ADR-0027](0027-idempotency-key-store-postgresql.md), a chave só guarda o sucesso e a recusa devolvida depois de gravar, e o conflito não grava nada. Por isso, repetir com a mesma chave executa de novo e dá o mesmo conflito enquanto a vigente não mudar. A reapresentação, com a versão nova, é outro pedido de gravação e usa chave nova. Versão fixada continua aplicável após nova publicação, e nova publicação não derruba concessão existente (issue #2365).
- **Intenção de anexar documento.** No pedido de perfil protegido, quem pede declara na criação se anexará documento, e só o pedido que o declarou recebe anexo; no perfil de governança a declaração é sempre verdadeira, porque o documento de designação é obrigatório, e o servidor a deriva. Assim o documento não chega depois do aceite, e o aceite nunca precede a verificação. O pedido de perfil não protegido continua aceitando anexo até a primeira decisão, sem declaração prévia. A verificação recusada encerra aquele anexo e mantém o pedido aguardando documento, até que outro seja enviado e verificado; nesse intervalo não há aceite nem decisão (issue #2365).
- **Ordem dos estados do pedido protegido.** A ordem é documento verificado, depois aceite, depois gestor. No pedido para si mesmo sem documento, o envio é o aceite: a criação registra o aceite da versão fixada e o pedido segue para o gestor. No pedido para si mesmo com documento, o pedido passa a `aguardando_beneficiario` depois da verificação e só então vai ao gestor. No pedido para outra pessoa, o aceite do termo é o aceite do pedido pelo beneficiário, com a identidade conferida como hoje. O aceite em pedido aguardando documento é recusado, e a aprovação de pedido com versão fixada e sem aceite é recusada mesmo que o estado gravado a permitisse. O pedido não protegido segue o fluxo sem termo (issue #2365).
- **Validação da criação em dois passos.** A criação valida primeiro os campos do pedido, acumulando todos os erros numa única resposta, e só depois confere o termo. A conferência do termo depende da versão vigente, que é lida sob a trava compartilhada da vigência. Ler essa versão antes de saber se o pedido é válido seguraria a trava para um pedido que vai ser recusado de qualquer forma. Por isso o pedido com campo inválido e versão do termo inválida recebe só os erros de campo; a versão do termo é conferida no envio seguinte, já com os campos corrigidos (issue #2365).
- **Perfil que passa a protegido depois da criação.** A troca de vigência do perfil que acrescenta permissão pessoal já devolve o pedido. Quando a reclassificação do catálogo torna protegido o perfil de um pedido criado sem termo fixado, a aprovação do gestor confere de novo a exigência e devolve o pedido, com desfecho próprio de termo exigido, pelo mesmo mecanismo de devolução; nenhuma concessão protegida nasce sem aceite do termo (issue #2365).
- **Termo na instalação.** A instalação concede o perfil de gestor sem pedido e, portanto, sem aceite. Como o termo só é publicado por gestor e a instalação só acontece sem gestor, ela antecede qualquer publicação: os gestores instalados ficam registrados, na instalação e no histórico da instalação e de suas concessões, com a exceção "instalados antes de existir termo publicado". Se, por estado anômalo, já houver versão vigente, a instalação não é recusada nem exige aceite: registra a exceção de termo vigente sem aceite, com a versão lida, e segue. Esta ADR não exige que os gestores instalados aceitem depois o primeiro termo publicado; se a instituição o exigir, isso nasce como requisito e issue próprios (issue #2365).
- **Manifestação na proteção do catálogo.** Quem tem `configuracao:protecao-do-catalogo:manifestar` registra, em item com aprovação solicitada, parecer recomenda aprovação, recomenda ajuste ou recomenda não uso, com texto obrigatório nos dois últimos. O Representante aprova, recomenda ajuste ou devolve o item ao administrador; a devolução sempre exige justificativa. A manifestação vale por ciclo de aprovação, é substituível pela mesma pessoa sem apagar a anterior e não bloqueia a decisão. O Representante que aprova ou recomenda ajuste diante de manifestação desfavorável vigente justifica, e a justificativa fica no ato da decisão. A escrita disputa o mesmo controle de concorrência da decisão do item (issue #2366).
- **Providência.** Quem tem `autorizacao:providencias:solicitar` pede, com fundamento, a retirada ou a revisão de uma concessão. Gestores e Representantes respondem com motivação ou atendem pela revogação vinculada, que usa o fluxo de revogação existente, com o mínimo de dois gestores. Os estados gravados são `aberta`, `respondida` e `atendida`; `prejudicada` é derivada na leitura quando a concessão deixou de estar ativa por outro caminho (issue #2367).
- **Leituras do gestor de proteção de dados.** As consultas usam as mesmas projeções de quem administra, sem ampliar a visibilidade além da do gestor, e passam pelo ponto de decisão com registro de acesso. Consulta que devolve nome, texto livre ou anexo é no mínimo `Pessoal`, como na [ADR-0153](0153-projecao-por-protecao.md), e a falha no registro recusa a leitura (issue #2364). As listagens de pedidos, concessões e revisões governadas por permissão gravam um registro por item exibido, como a listagem de inscrições da ADR-0153, para qualquer pessoa que liste, porque a mesma consulta não tem duas políticas de registro. A lista dos próprios pedidos (`fila=meus`) é aberta a qualquer pessoa autenticada por titularidade, sem permissão do catálogo de permissões. Quem tem `autorizacao:pedidos:consultar`, como o gestor de proteção de dados, tem a leitura dos próprios pedidos governada por essa permissão: a lista grava um registro por pedido exibido, e o detalhe, o histórico e o anexo do pedido em que ele é parte gravam o registro da leitura, com a recusa por indisponibilidade quando o registro falha (issue #2406). A pessoa sem essa permissão tem a leitura dos próprios pedidos registrada com a origem titularidade, que só existe no registro e não autoriza nada ([ADR-0166](0166-registro-da-leitura-das-partes-do-pedido-por-titularidade.md)). As filas de decisão continuam exigindo a permissão da etapa: a consulta não as abre. `autorizacao:perfis:consultar-versoes` cobre os perfis, as versões e seus documentos, a janela de migração do perfil, o bloqueio do perfil, o detalhe da reclassificação e as divergências da governança; não cobre as filas de versões, de janelas e de reclassificações.
- **Avisos.** O pedido resolve os destinatários da segunda etapa pelos titulares vigentes do perfil de Representante; as etapas protegidas da versão, da janela de migração e da reclassificação os resolvem pelos titulares vigentes de `autorizacao:perfis:aprovar-protecao-de-dados`, permissão reservada que só esse perfil reúne. O gestor de proteção de dados não recebe aviso de decisão; recebe o da manifestação (issue #2366) e os da providência que solicitou (issue #2367). Concessão vencida ou revogada não gera destinatário. Os códigos de finalidade não mudam; mudam os textos, que nomeiam o Representante do controlador. Manifestação e providência avisam seus próprios destinatários, sem texto livre nem dado pessoal (issue #2368).

### Revisão de acesso e segunda etapa do pedido

São atos distintos, e nenhum substitui o outro:

- A **segunda etapa do pedido** é prospectiva: decide, uma vez, se uma concessão protegida passa a valer. É do Representante e acontece antes de a concessão existir na decisão de acesso.
- A **revisão periódica de acesso** é retrospectiva: confirma ou revoga, item a item, concessões protegidas já vigentes. O Representante a conduz e decide os itens; os itens de quem é Representante são decididos pelos gestores. A revisão continua organizada por beneficiário.
- A **solicitação de revisão** feita pelo gestor de proteção de dados por providência não é a revisão periódica: é um pedido dirigido a gestores e Representantes sobre uma concessão, que tramita pelos estados da providência.

**Instante de referência.** A condição de Representante do beneficiário de um item é avaliada no **instante da decisão do item**, e não na abertura da revisão. Na abertura, o item é criado sem fixar quem decide. Ao decidir, o sistema lê se o beneficiário tem concessão vigente de Representante naquele instante: se tem, só um gestor decide; se não tem, só um Representante decide. A designação concedida, revogada ou vencida durante a revisão aberta muda o decisor a partir dali, e a decisão grava o tipo de governança com que foi tomada.

**Concorrência.** Todo caminho trava os recursos numa ordem única, e nenhum trava um recurso anterior depois de um posterior: (1) a revisão, quando a operação é sobre um item; (2) o perfil, cuja linha, no perfil de Representante, é a trava do papel; (2a) o registro de vigência do termo de responsabilidade; (3) o pedido; (4) a pessoa, por emissor e `contaId` (a trava da incompatibilidade), e, havendo várias, em ordem de emissor e `contaId`; (5) a linha da concessão, ou a inserção dela; (6) a trava dos gestores, que só a contagem do mínimo de dois gestores toma. A decisão do item segue revisão, papel, pessoa do beneficiário e concessão. A aprovação que concede segue papel (no pedido de Representante), perfil, pedido e pessoa do beneficiário, lida com o pedido já travado porque só então ela é definitiva. A revogação segue papel (na concessão de Representante), pessoa (na concessão de governança), concessão e, se a concessão conta como gestor, a trava dos gestores. A instalação segue perfil de gestor, vigência do termo, pessoas dos gestores e trava dos gestores, o que inverte a ordem anterior, em que a trava dos gestores vinha antes do perfil. Todo caminho que concede ou revoga concessão de governança toma a trava da pessoa antes da linha da concessão, de modo que a condição lida na decisão não muda até o fim da transação. A vigência do termo é tomada com trava exclusiva só pela publicação, que não toma mais nada e, por isso, não forma ciclo; com trava compartilhada pela criação de pedido protegido, depois do perfil e antes da inserção do pedido, e pela instalação, depois do perfil de gestor e antes das pessoas; a criação de pedido não protegido não a lê, e o aceite, a decisão, o cancelamento, a revogação e a revisão não a tomam, porque comparam com a versão fixada, que é imutável. Duas publicações simultâneas que viram a mesma vigente resultam numa única versão nova: a segunda espera a trava, encontra a vigente trocada e recebe conflito. O aceite repetido ou concorrente com o cancelamento segue o controle otimista do pedido. O vencimento não precisa de trava: é conferido contra o instante da decisão. Duas decisões do mesmo item seguem o controle otimista da [ADR-0119](0119-padrao-concorrencia-otimista-handlers-wolverine.md): a primeira grava, a segunda recebe conflito e, ao reler, encontra o item decidido.

### Limitações registradas

- **Auditoria.** Os registros de acesso já são publicados no tópico Kafka, e a falha de publicação recusa a leitura ([ADR-0153](0153-projecao-por-protecao.md)). Retenção, controle de acesso e consulta desses registros ficam para incremento de prioridade baixa: até lá, o gestor de proteção de dados não consulta no Uni+ quem acessou um dado, e a resposta depende de extração operacional. A proteção do registro de auditoria contra escrita direta no banco continua fora desta decisão, como na ADR-0157.
- **Assinatura do aceite.** O aceite do termo é ato eletrônico autenticado pelo login institucional, com a versão e o resumo do texto apresentado: equivale à assinatura eletrônica simples, e não à avançada nem à qualificada (Lei nº 14.063/2020, art. 4º). O resumo prova qual texto foi apresentado, não que foi lido. A força da autenticação é a do provedor de identidade, ainda sem multifator lido do token ([ADR-0152](0152-governanca-das-concessoes-de-acesso.md)). Se a Procuradoria exigir assinatura avançada, ela exige desenho próprio antes da produção.

### Migração

Não há produção. A base de HML é recriada nesta mudança, sem migração preservadora, sem revogação de concessões legadas, sem tratamento de pedidos antigos e sem camada de compatibilidade de nomes, contratos ou códigos. As migrations já aplicadas ficam como estão.

### Incrementos

1. Junto, em HML: papéis e composição (#2363), perfil do gestor de proteção de dados e incompatibilidade (#2364) e termo com a tela de aceite (#2365). A #2363 trata dos valores do gestor e do Representante no tipo de governança; a #2364 acrescenta o valor do gestor de proteção de dados e o perfil 3, com sua semente e composição. A conferência da reclassificação integrada (#2362) precede a migração.
2. Em seguida: manifestação na proteção do catálogo (#2366), providências (#2367) e avisos (#2368).
3. Posteriores: manifestação do gestor de proteção de dados sobre versões de perfil protegido e consulta aos registros de acesso.

### Emendas

**À ADR-0152**, seções "Resultado da decisão" (papéis, fluxo, regras, instalação), "Consequências", "Confirmação" e "Mais informações":

- A aprovação da adequação à proteção de dados, a revisão periódica e a revogação pela segunda etapa passam do gestor de proteção de dados ao Representante do controlador; o gestor de proteção de dados consulta, se manifesta e solicita.
- A regra "o pedido em que o gestor de proteção de dados é beneficiário passa só pelo gestor" é revogada: o pedido protegido de um Representante passa por outro Representante. A designação do primeiro Representante usa a dispensa de designação.
- A regra "pedido que o gestor de proteção de dados faz para outra pessoa espera a substituição formal" passa a valer para o Representante: o pedido que ele faz é decidido por outro Representante.
- A revisão periódica dos acessos do Representante fica com os gestores, com o decisor avaliado no instante da decisão do item.
- Revogam a qualquer momento o gestor e o Representante; o gestor de proteção de dados não revoga.
- O beneficiário de pedido protegido aceita o termo antes da decisão do gestor.

**À ADR-0153**, seções "Aprovação da proteção de dados como pré-condição" e "Acesso auditado":

- A aprovação da classificação, da finalidade e da hipótese legal de tipos de documento e fatos é do Representante; o gestor de proteção de dados registra manifestação técnica, que não bloqueia a decisão e, se desfavorável, exige justificativa gravada no ato de aprovação ou de ajuste. O rebaixamento de classificação de coluna fixa registrado no PR segue a mesma divisão.
- A consulta da proteção de dados ao armazenamento consultável dos registros de acesso é a do gestor de proteção de dados, e fica no incremento de prioridade baixa.

**À ADR-0157**, seções "Aprovação de versão", "Janela de migração", "Bloqueio do perfil", "Emendas à ADR-0152" e o parágrafo dos perfis de governança:

- Onde se lê proteção de dados como aprovador (versão protegida, etapa protegida da janela, retomada de perfil protegido, liberação e revisão da reclassificação), lê-se Representante do controlador.
- A dispensa `beneficiario_ja_tem_protecao_de_dados` deixa de continuar valendo, também na migração em lote.
- Os perfis de governança passam a ser três e deixam de reunir só permissões da autorização: admitem permissões de outros módulos desde que reservadas à governança, e recusam as não reservadas. Perfil comum recusa permissão reservada. O perfil do gestor de proteção de dados também não se edita, desativa, reativa, versiona, migra pela janela nem reclassifica.

## Consequências

### Positivas

- Quem fiscaliza não decide o que fiscaliza, e a segunda aprovação continua com pessoa distinta do gestor.
- A acumulação de Representante e gestor de proteção de dados é impossível por construção, inclusive sob concorrência. **Ampliada** pela emenda da incompatibilidade dos três papéis (#3362): a acumulação de dois quaisquer dos três papéis é impossível por construção, inclusive sob concorrência.
- O gestor de proteção de dados ganha consulta ampla, manifestação e providência, todas registradas, sem poder de decisão.
- A ciência do beneficiário fica registrada com o texto exato apresentado.

### Negativas

- Enquanto houver um só Representante, o pedido protegido dele fica sem quem decida a segunda etapa; por isso manter titular e substituto é recomendação operacional. O risco de ficar sem nenhum Representante é tratado pela emenda da continuidade do Representante (#2412).
- O pedido protegido ganha uma etapa (aceite) antes do gestor.
- Toda concessão e revogação de governança disputa a trava da pessoa, e a de Representante também a trava do papel, e a decisão do item da revisão passa a ler a condição do beneficiário a cada vez.
- Até o incremento de auditoria, o gestor de proteção de dados não responde pelo sistema quem acessou um dado.

### Neutras

- Os nomes técnicos da segunda etapa continuam dizendo "proteção de dados", pelo que a etapa confere.

## Confirmação

- Testes de composição dos três perfis, de aceite de permissão reservada de outro módulo em governança e de recusa da não reservada, e de recusa de permissão reservada em perfil comum.
- Testes de incompatibilidade nas duas ordens, na criação, no aceite e na aprovação, com transações concorrentes reais, com concessão ausente e vencida, e na instalação na ordem gestores, Representante, gestor de proteção de dados, sem recusa na instalação. **Ampliada** pela emenda da incompatibilidade dos três papéis (#3362): essa ordem agora exige pessoas distintas para os três papéis.
- Teste de registro por item nas listagens, inclusive na lista dos próprios pedidos de quem tem a consulta dos pedidos, e de recusa das filas de decisão a quem só consulta.
- Testes da segunda etapa sem a dispensa removida: pedido, decisão, lote, concessão retida e janela aberta.
- Testes da revisão com concessão, revogação e vencimento da designação de Representante durante a revisão aberta; o vencimento usa a designação com prazo gravada como no estado anterior à emenda da continuidade do Representante (#2412).
- Testes do termo nos três casos de aceite, de publicação concorrente com a criação do pedido (com transações reais: criação antes da publicação fixa a versão anterior; depois dela, responde conflito) e de resumo igual ao texto apresentado.
- Testes do termo com transações reais: a publicação espera a criação que leu a vigente sob trava compartilhada; a criação que chega durante a publicação espera e responde conflito sem gravar pedido; os mesmos testes executados contra uma leitura do termo sem a trava compartilhada falham, o que prova que é a trava, e não o agendamento, que garante o resultado; duas publicações com a mesma vigente esperada geram uma só versão; a resposta de conflito guardada na chave de idempotência não vira sucesso ao repetir; e o pedido com a versão anterior é aceito e aprovado depois de nova publicação, sem derrubar concessão existente.
- Testes da intenção de anexar: anexo recusado em pedido protegido que não o declarou, aceito em pedido não protegido até a primeira decisão, e verificação recusada que mantém o pedido aguardando documento.
- Teste de devolução, na aprovação, do pedido cujo perfil passou a protegido depois da criação, e testes da exceção do termo na instalação.
- Teste de duas designações simultâneas de Representante, de pessoas distintas, sem Representante vigente: só uma aplica a dispensa de designação, e a outra vai para a segunda etapa.
- Teste de perfil 3 isolado: consulta sem decidir, revogar ou aprovar, e recusa da leitura quando o registro não é entregue.

## Prós e contras das opções

### A — Perfil único com separação por norma

- Bom, porque não muda o sistema.
- Ruim, porque o sistema continua permitindo que quem fiscaliza decida, e nada impede a acumulação.

### B — Fim da segunda etapa, gestor de proteção de dados só consultivo

- Bom, porque simplifica o fluxo.
- Ruim, porque o gestor passaria a decidir sozinho o acesso a dado pessoal, perdendo a segunda pessoa que a ADR-0152 exige.

### C — Três papéis com incompatibilidade

- Bom, porque separa decisão e fiscalização e mantém a dupla aprovação.
- Ruim, porque exige um perfil novo, o termo, a trava por pessoa e atos institucionais antes da produção.

## Mais informações

- **Emenda** a [ADR-0152](0152-governanca-das-concessoes-de-acesso.md), a [ADR-0153](0153-projecao-por-protecao.md) e a [ADR-0157](0157-perfis-de-acesso-versionados-e-aprovados.md), nas seções indicadas acima.
- [ADR-0119](0119-padrao-concorrencia-otimista-handlers-wolverine.md): conflito de concorrência otimista na decisão do item e na providência.
- [ADR-0151](0151-catalogo-de-permissoes-em-codigo-por-modulo.md): as permissões novas entram no catálogo em código.
- Épica unifesspa-edu-br/uniplus-api#2373; issues #2361 a #2368. Coordenação com #2317 e #2339.
- UNI-REQ-0184 (governança das concessões), cuja atualização para os novos papéis é tratada em unifesspa-edu-br/uniplus-developers#456.
- A entrada em produção depende dos atos institucionais (indicação do Representante do controlador, texto do termo de responsabilidade e o ato que o aprova, validação jurídica do nível de assinatura do aceite), acompanhados em unifesspa-edu-br/uniplus-developers#457. Eles não bloqueiam a implementação nem a HML.

## Emenda: manifestação técnica na proteção do catálogo de tipos de documento e de fatos do candidato (#2366)

A regra "Manifestação na proteção do catálogo", sobre os tipos de documento e os fatos do candidato, é detalhada pela [ADR-0163](0163-manifestacao-tecnica-por-ciclo-na-protecao-do-catalogo.md), sem mudança no que esta ADR decide. A manifestação é evento só acrescentado por ciclo de aprovação. Ela é gravada junto do estado do circuito na linha do item, sob o mesmo controle de concorrência da decisão, e a justificativa exigida diante de manifestação desfavorável vigente fica registrada no ato da decisão, inclusive na aprovação.

## Extensão: tramitação da providência sobre concessão (#2367)

A atribuição do gestor de proteção de dados de solicitar providências sobre concessões, e a de quem administra concessões de respondê-las ou atendê-las pela revogação vinculada, são detalhadas pela [ADR-0164](0164-tramitacao-da-providencia-sobre-concessao.md), sem mudança no que esta ADR decide.

## Emenda: continuidade do Representante do controlador (#2412)

Decisão do líder técnico em 13/11/2026, registrada no UNI-REQ-0394 e nas emendas dos UNI-REQ-0184, UNI-REQ-0200, UNI-REQ-0370 e UNI-REQ-0376. Sem Representante vigente param a segunda etapa dos pedidos protegidos, as versões protegidas de perfil, a janela de migração e a proteção do catálogo de tipos de documento e de fatos do candidato. A emenda substitui as regras "Titular e substituto" e "Prazo" no que tratam do Representante; o restante desta ADR não muda. A decisão protege a continuidade de uma designação vigente; duas designações vigentes, titular e substituto, são recomendação operacional, e não mais pré-requisito.

- **Último Representante.** A partir da primeira designação, é recusada a revogação que deixaria zero pessoas com concessão vigente de Representante, com o erro `uniplus.autorizacao.concessao.ultimo_representante` (422). A regra vale nos três caminhos que revogam concessão: a revogação direta, o atendimento da providência e a revogação do item da revisão de acessos, que passam pela mesma regra comum da revogação, ao lado do mínimo de dois gestores. A contagem é literal: conta toda pessoa, além do beneficiário, com concessão vigente de Representante, inclusive a anterior a esta emenda que ainda tem prazo não vencido. A recusa descarta o que a revogação mudou em memória e não grava nada: nem a revogação, nem o desfecho da providência, nem a decisão do item; pela [ADR-0027](0027-idempotency-key-store-postgresql.md), a chave de idempotência não guarda a recusa.
- **Troca.** Não há ato de substituição nem designação com início futuro, que fica para a épica #2411. Para trocar o Representante, designa-se primeiro a pessoa nova, cuja segunda etapa o Representante atual decide, e só depois se revoga a designação anterior.
- **Sem prazo.** A designação de Representante não admite prazo, como a de gestor: a sugestão na criação do pedido e o prazo na aprovação do gestor são recusados com `uniplus.autorizacao.pedido.validade_invalida`, e a concessão com prazo é recusada com `uniplus.autorizacao.concessao.validade_invalida`, como defesa. A concessão nunca termina sozinha, só pela revogação, que confere a regra acima. O gestor de proteção de dados continua com prazo opcional.
- **Dispensa da primeira designação.** Continua como está: sem Representante vigente, a designação usa a dispensa. Antes da primeira designação não há o que proteger.
- **Concorrência.** A conferência roda sob a trava do papel de Representante que os três caminhos já tomam antes da pessoa e da concessão; nenhuma trava nova entra, e a ordem da seção "Concorrência" fica intacta. A regra comum da revogação não retoma a trava do papel: é pré-condição de quem a chama, porque retomá-la ali inverteria a ordem para um caminho que a tivesse esquecido. Duas revogações simultâneas dos dois últimos Representantes se serializam por essa trava, e a segunda lê a primeira já gravada e é recusada.

**Limitações.**

- O pedido de Representante que já tinha o prazo do gestor, gravado antes desta emenda, é recusado com `uniplus.autorizacao.pedido.validade_invalida` (422) na aprovação da segunda etapa, antes de virar concessão, sem gravar nada; a saída é a recusa pelo Representante na etapa de proteção de dados. Não há desfecho próprio de devolução para esse caso.
- "Vigente" é a concessão no Uni+: a pessoa desligada da instituição no provedor de identidade conta como Representante vigente até que a designação dela seja revogada.
- A concessão de Representante anterior a esta emenda que tem prazo conta como vigente enquanto não vence. Se ela for a última e vencer, a instituição fica sem Representante, porque o vencimento não passa por nenhum ponto que possa recusá-lo; a recuperação é a dispensa da primeira designação. Esse conjunto só diminui, porque nenhuma designação nova nasce com prazo.

**Confirmação.** Testes de domínio da regra e do prazo; testes unitários dos três caminhos, inclusive a recusa sem gravação; testes no host com transações reais sobrepostas em PostgreSQL, em que duas revogações simultâneas dos dois últimos Representantes deixam exatamente um vigente e a perdedora recebe `ultimo_representante`, também entre a revogação direta e o atendimento da providência; a mutação sem a conferência faz esses testes falharem. O estado anterior à emenda, com prazo, é gravado direto na base por apoio de teste, sem relaxar o domínio.

## Emenda (2026-11-24) — vocabulário da proteção do catálogo

Códigos: situação `DEVOLVIDA`; decisões e atos `APROVACAO`, `AJUSTE_RECOMENDADO` e `DEVOLUCAO`; pareceres `RECOMENDA_APROVACAO`, `RECOMENDA_AJUSTE` e `RECOMENDA_NAO_USO`; perfil `GESTOR_DE_PROTECAO_DE_DADOS`.

## Emenda (2026-12-03): incompatibilidade entre os três papéis de governança (#3362, #3378)

Pela Portaria nº 1915/2026, art. 8º, § 2º, e pela Portaria nº 1870/2026, art. 3º. Substitui, na opção C e na regra "Incompatibilidade", o trecho que permitia ao gestor de acessos acumular com o Representante do controlador; o restante desta ADR não muda.

- **Regra.** Uma pessoa não tem, ao mesmo tempo, concessões vigentes de dois dos papéis de gestor de acessos, Representante do controlador e gestor de proteção de dados, em qualquer ordem. Concessão vencida ou revogada não conta.
- **Onde se confere.** Nos mesmos pontos da regra "Incompatibilidade": sem trava, na criação do pedido para si mesmo e no aceite do beneficiário; sob a trava da pessoa, na aprovação que concede, inclusive a do perfil de gestor. A recusa é a mesma, `uniplus.autorizacao.pedido.papeis_incompativeis` (409).
- **Instalação.** Sem conferência própria: ela só confirma sem gestor ativo, e sem gestor ativo não há outra designação de governança vigente, porque toda designação passa pela aprovação de um gestor, a concessão de gestor não vence e a revogação mantém o mínimo de dois gestores. O gestor instalado que depois for designado para outro papel é recusado na designação. A trava das pessoas na instalação continua, pela ordem da seção "Concorrência", que não muda.
- **Consequência.** A governança passa a exigir ao menos quatro pessoas distintas: dois gestores, um Representante e um gestor de proteção de dados.

**Confirmação.** Testes de domínio dos seis pares; testes no host da recusa nas seis ordens, na criação e no aceite, com concessão revogada e vencida; designações cruzadas simultâneas de gestor e Representante, das quais só uma conclui.

## Emenda (2026-12-04) — aceite do termo no uso

A [ADR-0183](0183-aceite-do-termo-de-confidencialidade-conferido-no-uso.md) acrescenta a conferência do aceite no uso. Em “Termo de responsabilidade”, o aceite também pode ser registrado sem pedido, pela própria pessoa, com as concessões cobertas; o aceite feito no pedido vale no uso. A pendência impede as ações da concessão protegida ou de governança, mas não muda sua vigência para a contagem de gestores, a proteção do último Representante do controlador, os avisos e a revisão.

A regra “Termo na instalação” deixa de valer. A instalação não recebe texto nem ato, não registra exceção e não lê a vigência do termo. Sem versão publicada, ninguém fica pendente; antes da publicação, somente os dois gestores instalados podem ter perfil protegido, cobertos pela assinatura no processo de designação enquanto o aceite no sistema não existir. Depois da instalação, um gestor de acessos publica a versão 1 e os dois gestores a aceitam no sistema.

Em “Concorrência”, a instalação deixa de tomar a trava da vigência do termo e segue a ordem: perfil de gestor, pessoas dos gestores e trava dos gestores. As demais regras de travas permanecem. Em “Confirmação”, saem os testes da exceção do termo na instalação; permanece o teste de devolução do pedido cujo perfil passou a protegido depois da criação.
