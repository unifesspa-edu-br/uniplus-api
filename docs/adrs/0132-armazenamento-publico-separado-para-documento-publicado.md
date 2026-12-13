---
status: "accepted"
date: "2026-09-13"
decision-makers:
  - "Tech Lead (CTIC)"
consulted:
  - "Backend (CTIC)"
  - "Infraestrutura (CTIC)"
  - "Encarregado de dados (DPO)"
informed:
  - "Equipe Uni+"
---

# ADR-0132: Documento tornado público vive em armazenamento separado, com leitura anônima e endereço imutável

## Contexto e enunciado do problema

O Uni+ guarda documentos num único bucket de object storage, compartilhado por todas as APIs. O acesso a qualquer objeto se dá exclusivamente por URL pré-assinada de curta duração, emitida pela aplicação a cada pedido.

Esse arranjo nasceu de um fluxo administrativo, em que quem lê já está autenticado e autorizado. O portal do candidato introduz um leitor diferente: **o cidadão anônimo**, que precisa baixar o edital de um processo seletivo publicado. E o edital é, por definição, documento tornado público — a [ADR-0105](0105-modulo-publicacoes-registro-central-dos-atos.md) registra isso ao decidir que a leitura do ato é anônima.

Servir esse documento por URL pré-assinada tem quatro consequências ruins, e nenhuma delas é teórica:

1. **Faz a superfície de leitura depender da interface S3.** A URL pré-assinada aponta para o endereço que a assinou, e essa interface é a mesma que serve **todos** os objetos — inclusive os documentos do candidato que o trabalho de inscrição vai depositar ali, com quarentena e dados pessoais.

   O desenho de envio de arquivo já pressupõe essa interface alcançável pelo cliente: os bytes vão direto do navegador para o armazenamento, por URL pré-assinada de escrita emitida pela aplicação. Hoje ela está atrás de endereço privado; o destino é ser alcançável por rede privada virtual em homologação e ter endereço público em produção.

   O que esta ADR recusa é que essa porta, **quando existir**, também passe a servir leitura anônima — em vez de a leitura pública ter caminho próprio desde o começo.
2. **Impede cache.** A assinatura entra na URL e muda a cada emissão, de modo que borda, proxy e navegador tratam cada pedido como um recurso distinto. Conteúdo público e imutável, que é o caso padrão de cache de borda, passa a ser o único que não cacheia.
3. **Cria amplificação.** Cada visita mina uma credencial nova, válida por minutos e repassável a terceiros, num endereço sem autenticação a montante.
4. **Protege o que não precisa de proteção**, e ao fazê-lo dá a impressão de que o documento é restrito, o que ele não é.

Há ainda um problema de disposição dos objetos que o arranjo atual esconde. As chaves do documento do edital são derivadas do identificador do processo e do documento, e o objeto **confirmado** convive, sob o mesmo prefixo, com o objeto ainda **pendente de confirmação**. Confirmar o upload é pré-requisito de publicar, não o ato de publicar: entre um e outro existe um edital completo, conferido e ainda não oficial. Qualquer regra de acesso aplicada a esse prefixo alcançaria os dois.

A questão a decidir é **onde vive o documento que se tornou público, e como ele é lido**.

## Drivers da decisão

- **Separar o que é público do que é pessoal** — o trabalho de inscrição trará documento de candidato para o mesmo armazenamento, sob proteção da LGPD.
- **Não acrescentar a leitura pública à superfície que serve todos os objetos.** O envio de arquivo vai direto do cliente para o armazenamento e, quando essa porta for aberta, ela servirá todos os objetos; a leitura pública não pode entrar por ali.
- **Tornar o documento público cacheável** na borda, que é onde conteúdo anônimo pertence.
- **Não publicar antes da publicação.** Nenhuma regra de acesso pode alcançar documento cujo ato ainda não existe.
- **Preservar a imutabilidade do que foi publicado** — o ato é prova, e o passado documental não se muta.

## Opções consideradas

- **A — Manter URL pré-assinada**, publicando a interface S3 e emitindo credencial a cada leitura.
- **B — Abrir leitura anônima por prefixo** dentro do bucket compartilhado.
- **C — Bucket dedicado a documento público**, com leitura anônima de objeto e o documento entrando nele no ato da publicação.

## Resultado da decisão

**Escolhida: "C — bucket dedicado a documento público"**, porque é a única que separa fisicamente o documento público do documento pessoal e a única que torna o endereço estável o bastante para ser cacheado.

### Dois armazenamentos, com regras opostas

O armazenamento **privado permanece, e permanece como está**: nenhum acesso anônimo, leitura só por URL pré-assinada emitida pela aplicação. É onde continuam os documentos em elaboração e, sobretudo, os documentos do candidato que o trabalho de inscrição trará — comprovantes de renda, laudos, autodeclarações. Esse acervo é de dado pessoal, parte dele sensível, e a instituição responde por ele perante a LGPD.

Nada nesta ADR afrouxa aquele regime. Criar um lugar público **não** é abrir o que já existe: é tirar de lá o que nunca precisou estar sob aquela proteção, para que a proteção fique confinada ao que de fato a exige.

O armazenamento **público** é um bucket dedicado, com permissão anônima de **leitura de objeto e apenas isso** — sem listagem, sem escrita, sem remoção. Nada é gravado nele senão pelo caminho descrito abaixo.

A opção B foi recusada por um motivo operacional que vale registrar: a separação passaria a depender de acerto de padrão de chave a cada alteração de política, para sempre, num armazenamento que guardará dado pessoal. Um bucket dedicado transforma essa vigilância permanente numa decisão feita uma vez. E há um agravante que nenhum padrão de chave resolve: sob o arranjo atual, o objeto **confirmado** e o **pendente** convivem, e confirmar não é publicar.

Vale registrar que a separação não é invenção desta ADR. A [ADR-0009](0009-minio-como-object-storage.md) já prescrevia, como prática obrigatória, *"buckets separados por módulo e tipo de documento com políticas de retenção configuráveis"*. O bucket único que existe hoje é **desvio** dessa decisão, não linha de base — esta ADR retoma o que já estava prescrito e diz qual é o primeiro corte.

O princípio não é novo no projeto. A [ADR-0081](0081-lgpd-by-design-dto-por-permissao.md) já o adotou para respostas de API — *"o que não é projetado não pode vazar: o controle vive no formato da resposta, não num passo opcional de saída"*. Aqui ele vale para objetos: o que não está no acervo público não pode ser lido anonimamente, e a separação é física, não uma regra que alguém precisa lembrar de aplicar.

### O único caminho de escrita no acervo público é a publicação de um ato

Nada além de documento de ato normativo publicado entra no armazenamento público, e nada entra por outra porta que não seja esse movimento. Documento de candidato **não tem caminho** até lá — não por proibição escrita, mas porque nenhum código o leva.

Essa cláusula existe porque **publicar é irreversível na prática**: um endereço divulgado pode ter sido acessado, copiado e citado, e não há como desfazer isso com garantia. Logo o controle tem de estar na entrada, e ser verificável por teste, não por revisão de código.

### O objeto público nasce na publicação, não na confirmação

A publicação **inicia** o fluxo que leva o documento ao acervo, mas a cópia em si só ocorre **depois de o ato ser registrado com sucesso** — e nunca na confirmação do upload. São três instantes distintos, e confundi-los é o que faria o documento ficar acessível antes do ato que o oficializa: confirmar o upload é pré-requisito de publicar, publicar requisita o registro, e é o registro bem-sucedido que libera a cópia. O movimento é descrito logo abaixo.

O movimento é assíncrono e durável, pelo mesmo mecanismo com que o registro do ato normativo já é feito depois do commit da publicação ([ADR-0108](0108-registro-do-ato-por-mensagem-duravel.md)): a publicação grava a sua própria transação e emite a mensagem; a cópia ocorre depois, com retentativa e fila morta. Copiar dentro da transação exigiria desfazer efeito externo em caso de falha, o que o armazenamento não oferece.

**A cópia e o registro do ato não são trabalhos independentes.** Duas mensagens pós-commit não têm ordem garantida — o próprio tratamento do registro em Publicações documenta que requisições sucessivas chegam fora de ordem e resolve isso insistindo. Se a cópia concluísse antes do registro, ou se o registro fosse parar na fila morta, o contrato passaria a divulgar o documento de um ato que ainda não existe, contrariando a cláusula acima. **A cópia é encadeada ao registro bem-sucedido do ato** — não basta conferir os dois estados antes de divulgar o endereço.

A diferença importa porque o acervo concede leitura anônima de objeto: ocultar o endereço no contrato não torna o arquivo inacessível a quem conheça ou derive a chave. Se a cópia terminasse antes do registro, o documento estaria publicamente legível sem que o ato existisse — e a cláusula de que nada entra no acervo antes do ato seria verdadeira apenas quanto à divulgação, não quanto ao acesso. Enquanto o registro não se confirma, o documento permanece onde já está: no armazenamento privado.

A consequência é um período — curto, medido em segundos — em que o processo está publicado e o documento público ainda não está disponível. Ele é **o mesmo período** que já existe para o registro do ato, e recebe o mesmo tratamento: o contrato público só oferece o endereço do documento depois que a cópia concluiu, e a ausência é exibida como pendência de processamento, nunca como erro nem como "edital inexistente".

**Essa resposta não é guardada em cache, em nenhuma camada.** A distinção importa e é fácil de perder: a chave de cache do contrato público compõe a versão da projeção com o hash da configuração ([ADR-0131](0131-portal-como-bff-publico-de-dominio.md)), e **nenhum dos dois muda quando a cópia conclui**. Guardar a resposta pendente faria o portal continuar anunciando "documento em processamento" depois de o documento já estar disponível, até a validade longa expirar. A regra é a mesma que já vale para a linha do tempo ainda não registrada, e pelo mesmo motivo: estado transitório não entra em cache de conteúdo endereçado por conteúdo que não o representa.

### O endereço é derivado do conteúdo

A chave do objeto público é composta por identidade da publicação e **hash do documento** — na forma `editais/<ano>/<identificador da unidade>/<tipo do ato>/<identificador do processo>/<identificador do ato>/<hash>.pdf`. Todos os segmentos vêm de dado já congelado.

Incluir a identidade da publicação, e não apenas o hash, é o que **preserva a procedência**: dois certames que publiquem exatamente o mesmo arquivo produzem objetos distintos, cada um com os seus metadados de origem. Fosse a chave apenas o hash, a segunda publicação sobrescreveria a procedência da primeira, e a reconciliação do acervo sem consultar o banco deixaria de valer.

**O identificador do ato é o último desempate, e ele é necessário.** Os segmentos que descrevem o certame — ano, unidade, tipo e processo — não bastam, porque uma **retificação do mesmo processo pode reutilizar um documento já confirmado**, inclusive o documento do ato anterior: a conferência feita na retificação é de pertencimento e de estado, não de uso prévio. Nesse caso, todos os demais segmentos e o próprio hash coincidem, e nasce um ato distinto. Sem a identidade do ato na chave, a segunda cópia colidiria com a primeira e teria de sobrescrever a procedência ou omitir o ato novo — precisamente o que a separação por identidade existe para impedir.

Disso decorrem três propriedades:

- **Imutabilidade real.** O mesmo endereço nunca serve conteúdo diferente, o que autoriza cache perpétuo na borda e no navegador.
- **Retificação sem sobrescrita.** Um edital retificado ganha endereço próprio, e o anterior permanece acessível — como convém a um acervo em que o ato retificado continua existindo. Quando o conteúdo muda, é o hash que separa os dois; quando a retificação **reutiliza o documento do ato anterior**, o que separa é o identificador do ato. Vale registrar a distinção para que a implementação e os testes não tratem o hash como desempate suficiente da retificação: nesse caso ele é idêntico.
- **Ausência de dado pessoal.** Nenhum segmento da chave identifica uma pessoa, e nenhum carrega identificador natural — o que mantém o endereço em conformidade com a proibição de dado pessoal em caminho de URL ([ADR-0019](0019-proibir-pii-em-path-segments-de-url.md)). Os segmentos que identificam o certame, a unidade, o ato e o processo são deliberadamente parte do caminho, e são o que dá legibilidade e procedência ao acervo.

O endereço completo entra no contrato público de leitura do certame ([ADR-0131](0131-portal-como-bff-publico-de-dominio.md)) como um campo. **Não há endpoint de redirecionamento**, nem emissão de credencial, nem chamada de aplicação no caminho do download.

### O objeto carrega os próprios cabeçalhos

Como não há aplicação no caminho da leitura, **tudo que a resposta precisa dizer tem de estar gravado no objeto**: o tipo do conteúdo, a política de cache e o nome com que o arquivo se apresenta a quem o baixa. Sem esse último, um endereço derivado de hash entrega ao cidadão um arquivo cujo nome é o próprio hash.

Isso é possível porque o objeto público **é escrito pela aplicação**, na cópia da publicação — e não pelo cliente. A distinção importa: o envio original vem do navegador por URL pré-assinada, e o que esse envio consegue carimbar no objeto não é confiável (a biblioteca de acesso ao armazenamento, em todas as versões publicadas, não propaga os cabeçalhos declarados na assinatura de escrita). O acervo público não herda essa limitação, porque quem escreve nele é o servidor.

Junto dos cabeçalhos de apresentação, o objeto público carrega metadados de procedência — o ato que o publicou, o processo a que se refere e o hash do conteúdo —, que tornam o acervo reconciliável sem consultar o banco.

### O armazenamento público é servido pela borda

O acervo público é publicado por **nome próprio** no encaminhador de borda, com política de cache e de taxa — um caminho que existe só para ele. **É esse nome que o contrato público divulga**, e é por ele que o cidadão chega.

A permissão anônima de leitura vale para o objeto, mas **o acervo não é servido pela porta de dados do armazenamento**. Sem essa restrição, o desenho se anula sozinho: com a porta de dados pública em produção e a chave do objeto visível no endereço divulgado, qualquer um poderia buscar o arquivo direto, contornando o cache e o controle de taxa que esta decisão atribui à borda — e o pico de abertura de inscrições bateria no armazenamento, que é justamente o que se quis evitar. A leitura do acervo chega pela borda; a porta de dados continua servindo o que sempre serviu, incluindo o envio direto por endereço assinado.

A porta de dados do armazenamento segue caminho próprio e já tem destino definido: em homologação, alcançável por rede privada virtual; em produção, com endereço público. **É por isso que a separação decidida aqui importa mais, e não menos.** Quando essa porta for pública, o que protege o documento do candidato não terá nenhum componente de rede — será o bucket privado exigir assinatura em toda leitura. Um bucket que serve leitura anônima não pode ser o mesmo que guarda dado pessoal, e a distância entre as duas coisas precisa ser física.

## Consequências

### Positivas

- Documento pessoal e documento público deixam de coabitar. A permissão que libera um não alcança o outro.
- A leitura pública ganha caminho próprio, com política de cache e de taxa, em vez de ser acrescentada à superfície que serve todos os objetos.
- O edital passa a ser cacheável perpetuamente, inclusive por proxy e navegador — e o portal para de gerar credencial por visita.
- O caminho do download deixa de passar pela aplicação: nenhuma requisição de cidadão baixando edital consome processo de API.
- O acervo ganha endereços estáveis e citáveis, que podem ser referenciados por terceiros sem intermediação.

### Negativas

- O documento existe em duas cópias, uma privada e uma pública. É custo de armazenamento em troca de separação de domínio de acesso, e o documento em questão é pequeno.
- Surge um período entre publicar e o documento estar disponível publicamente. Curto, com o mesmo tratamento do período já existente do registro do ato, mas real.
- Um objeto público, uma vez copiado, é de remoção delicada: alguém pode tê-lo citado. Remoção passa a ser ato deliberado, não efeito colateral de operação administrativa.
- Exige duas capacidades que a abstração de armazenamento não tem. Ela oferece hoje envio, leitura, leitura limitada, remoção, leitura de metadados e emissão de URL temporária — de leitura e **de escrita**, esta última justamente a que sustenta o envio direto do cliente. Faltam a **cópia entre buckets no servidor** (copiar por leitura e reenvio carregaria o documento inteiro para a memória do processo, e é recusado) e a **gravação de metadados e cabeçalhos** no objeto de destino.

### Neutras

- Não há dado a migrar: o sistema não está em produção, e os objetos existentes são de ensaio.
- Documento público nunca é removido por expiração. O ciclo de vida do armazenamento público é de acervo, não de cache.
- **Os dois armazenamentos têm ciclos de vida opostos, e a regra de um não se aplica ao outro.** O público é permanente, porque o ato é prova e o passado documental não se muta. O privado tem prazo: guarda dado pessoal, está sujeito a retenção por finalidade e precisa comportar eliminação a pedido do titular. Aplicar ao privado a irreversibilidade decidida aqui criaria um problema de conformidade, não resolveria um.

## Prós e contras das opções

### A — Manter URL pré-assinada

- **Bom**: nada a construir; um único armazenamento a operar.
- **Ruim**: obriga a publicar a interface que serve todos os objetos, inclusive os pessoais; impede cache; cria amplificação de credencial; põe a aplicação no caminho de cada download.

### B — Leitura anônima por prefixo no bucket compartilhado

- **Bom**: sem bucket novo; sem cópia.
- **Ruim**: a separação passa a depender de acerto de prefixo a cada alteração de política, num bucket que guardará dado pessoal; e o prefixo atual alcançaria o documento ainda não publicado, porque objeto pendente e objeto confirmado coabitam.

### C — Bucket dedicado, objeto entrando na publicação (escolhida)

- **Bom**: separação física; leitura pública com caminho próprio, cache e taxa; endereço imutável; nenhuma credencial emitida por visita; cabeçalhos de apresentação gravados por quem escreve o objeto — o servidor.
- **Ruim**: duplica o objeto; exige cópia entre buckets na abstração de armazenamento; introduz período entre publicar e disponibilizar.

## Confirmação

- **Separação verificável:** o bucket público não contém objeto algum sob prefixo de documento de candidato, e a permissão anônima cobre leitura de objeto e nada além.
- **Caminho único de escrita:** o único trecho de código que grava no acervo público é o da publicação do ato; nenhum outro ponto do sistema tem o bucket público como destino de escrita.
- **Nada antes do ato:** não há objeto no acervo público enquanto o ato não estiver registrado com sucesso. O ensaio cobre os três estados que antecedem isso — processo com documento confirmado e ainda não publicado, processo publicado com registro do ato pendente, e processo publicado cujo registro foi recusado e foi para a fila morta. Uma implementação que enfileire a cópia logo após a publicação, sem encadeá-la ao registro, passa no primeiro caso e falha nos outros dois.
- **Cabeçalhos no objeto:** o arquivo é entregue com tipo de conteúdo, validade de cache e nome de apresentação legível — não com o resumo criptográfico como nome.
- **Endereço imutável:** o mesmo endereço serve sempre o mesmo conteúdo; um edital retificado produz endereço distinto e não invalida o anterior.
- **Sem leitura anônima fora do acervo:** a interface que serve o armazenamento privado não devolve objeto a chamador anônimo, e o acervo público não permite listagem.
- **Leitura do acervo só pela borda:** o mesmo objeto é legível pelo nome que a borda publica e **recusado** quando buscado anonimamente pela porta de dados do armazenamento. Os dois ensaios andam em par: sem o segundo, uma instalação satisfaz todos os demais e ainda aceita a leitura direta, contornando o cache e o controle de taxa que esta decisão atribui à borda.
- **Ato que não cria versão:** nenhum anexo nem documento de ato avulso chega ao acervo antes de o ato estar registrado, e todos os documentos do ato chegam depois do registro ou ficam pendentes e reprocessáveis, como os demais.
- **Pendência não se eterniza:** uma cópia que esgote as retentativas é sinalizada e reprocessável; um ato vigente não fica indefinidamente sem documento acessível.

## Mais informações

- [ADR-0009](0009-minio-como-object-storage.md) — escolheu o object storage sem tratar de domínio de acesso; esta ADR o particiona.
- [ADR-0105](0105-modulo-publicacoes-registro-central-dos-atos.md) — o ato publicado é documento tornado público; é dela que decorre o motivo de existir armazenamento público.
- [ADR-0131](0131-portal-como-bff-publico-de-dominio.md) — o contrato público que passa a carregar o endereço do documento, dispensando endpoint de redirecionamento.
- [ADR-0108](0108-registro-do-ato-por-mensagem-duravel.md) — o mecanismo durável pós-commit que a cópia reaproveita, e o período que ela herda.
- [ADR-0019](0019-proibir-pii-em-path-segments-de-url.md) — a chave derivada de conteúdo satisfaz a proibição sem exceção.
- [ADR-0081](0081-lgpd-by-design-dto-por-permissao.md) — o princípio de que o controle vive no formato, e não num filtro de saída; esta ADR o aplica a objetos em vez de respostas.
- [ADR-0121](0121-criptografia-de-dados-sensiveis-em-repouso.md) — cifragem de dado sensível em repouso decidida para persistência relacional; o tratamento equivalente para documento de candidato no armazenamento privado é trabalho próprio, e esta ADR não o antecipa nem o dispensa.
- [ADR-0093](0093-rate-limiting-na-borda-para-reference-data-publico.md) — a borda que passa a servir também o acervo público.

## Emenda 1 (2026-10-17) — anexos, ato avulso do processo e chave de cada arquivo no acervo

A decisão original cobre um documento por ato, copiado ao acervo quando o ato cria uma versão do edital. A publicação de documentos do processo pelo administrador (épico #1952) estende isso a anexos e a atos que não criam versão.

**Trecho substituído.** A extensão `.pdf` da chave (seção "O endereço é derivado do conteúdo") passa a seguir o tipo de mídia, conforme 1.4. O restante segue como decidido: o bucket dedicado, o encadeamento da cópia ao registro do ato e a imutabilidade do endereço.

### 1.1 — Anexos do edital fazem parte da configuração congelada

O edital de abertura e o de retificação podem ter anexos. Eles são congelados com a configuração, como os modelos de documento, e o hash da configuração cobre a integridade deles. Os anexos entram no envelope no formato padrão; a forma segue o regime de versão do envelope da [ADR-0109](0109-envelope-canonico-v2-do-congelamento.md). Na retificação, a nova versão traz os anexos da anterior e permite trocá-los; a versão anterior conserva os seus. O anexo herdado sem mudança mantém o seu id; o anexo trocado ou renomeado ganha id novo, e o nome de exibição vai gravado no objeto, como já ocorre com o modelo de documento.

### 1.2 — Ato avulso do processo com documento

Aviso, errata e demais atos que não criam versão de configuração podem ter documento principal e anexos.

- A Seleção é dona da publicação ([ADR-0108](0108-registro-do-ato-por-mensagem-duravel.md)). Na mesma transação do outbox, grava o registro do ato do processo com os documentos. Esse registro é a fonte da divulgação, porque `AtoNormativoRegistrado` não leva o processo nem os arquivos.
- O ato em Publicações passa a guardar a lista de anexos (nome, tipo de mídia e hash). Sem hash de configuração, é o hash de cada anexo que garante a integridade.

### 1.3 — A divulgação alcança o ato que não cria versão

A divulgação ([ADR-0133](0133-divulgacao-do-certame-materializada-no-registro-do-ato.md)) copia o principal e os anexos ao acervo e registra os documentos do ato na projeção pública. A regra da cópia encadeada ao registro bem-sucedido do ato vale igualmente para esse caso.

### 1.4 — Chave de cada arquivo no acervo

A chave é parte do endereço público e não muda depois de publicada, por isso é decidida aqui.

- **Documento principal de qualquer ato do processo:** a forma já decidida, `editais/<ano>/<unidade>/<tipo>/<identificador>/<atoId>/<hash>.<ext>`. O prefixo `editais/` nomeia o acervo do certame, não o tipo do ato. No ato avulso, ano e tipo vêm do ato; unidade e identificador do processo vêm da versão vigente divulgada (a última cujo ato foi confirmado) e ficam gravados no registro do ato do processo no momento da publicação.
- **Anexo, do edital ou do ato avulso:** `selecao/processos-seletivos/<id>/atos/<atoId>/anexos/<anexoId>/<hash>.<ext>`.
- A extensão segue o tipo de mídia (`.pdf`, `.docx`, `.odt`).

### 1.5 — Fora da emenda

Controle de assinatura digital. A cópia preserva o arquivo byte a byte, o que mantém válida a assinatura feita fora do sistema; o Uni+ não assina nem verifica.

## Emenda 2 (2026-11-12) — documento preparado é privado, e a leitura pública só existe depois da divulgação efetivada

A separação em dois armazenamentos, o endereço derivado do conteúdo, os cabeçalhos no objeto e a leitura do acervo só pela borda seguem como decididos. Mudam o momento em que o documento entra no acervo público e o que se lê antes dele.

**Trechos substituídos.** Em "O objeto público nasce na publicação, não na confirmação", a cópia deixa de ser encadeada ao registro bem-sucedido do ato. Como a publicação vale na divulgação e o registro no `Publicacoes` é auditoria posterior ([ADR-0105](0105-modulo-publicacoes-registro-central-dos-atos.md), emenda 1), a condição para o documento entrar no acervo público passa a ser a **divulgação efetivada** ([ADR-0133](0133-divulgacao-do-certame-materializada-no-registro-do-ato.md), emenda 2). A cópia é efeito posterior da divulgação, com estado por efeito, reprocessamento e alerta ([ADR-0108](0108-registro-do-ato-por-mensagem-duravel.md), emenda 2). A confirmação "nada antes do ato" lê-se, daqui em diante, como "nada antes da divulgação efetivada".

- **Documento preparado em armazenamento privado.** O documento do ato, antes de divulgado, fica no armazenamento privado, sem acesso anônimo, e a consulta nesse período é só administrativa, por quem tem permissão.
- **Leitura pública só depois da divulgação efetivada.** O download direto pelo acervo, o `Publicacoes` e o cache só servem o documento depois dela. Antes, o contrato público não oferece endereço algum.
- **Acesso anônimo negado ao preparado e ao recusado.** O documento preparado e o do ato recusado por versão defasada (ADR-0133, emenda 2) nunca estão no acervo público, e o acesso anônimo a eles é negado.
- **Documento das decisões do recurso.** O documento que reúne as decisões de um período de recurso ([ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md)) é **arquivado** no armazenamento privado, à parte dos documentos do candidato, e nunca vai ao acervo público nem é enviado ao candidato. *Veja a Emenda 8 da ADR-0158.*

Nenhum outro trecho desta ADR muda.

## Emenda 3 (2026-12-05) — modelo de documento ativado como segunda origem de escrita no acervo

Decisão do líder técnico (05/12/2026). Os modelos de documento da Configuração, como declarações e requerimentos prometidos pelo edital, precisam ser acessíveis ao cidadão anônimo pelo portal. Cada modelo pode ter mais de um arquivo, um por formato: PDF, DOCX, XLSX, ODT ou ODS.

**Trechos substituídos.** Em "O único caminho de escrita no acervo público é a publicação de um ato" e na confirmação "caminho único de escrita", passam a existir dois movimentos autorizados: a publicação de um ato e a cópia de cada arquivo confirmado de um modelo de documento ativo da Configuração. A cópia do ato continua sujeita à divulgação efetivada, conforme a emenda 2.

*A partir de fevereiro de 2027, a Emenda 1 da ADR-0188 restringe a cópia de modelos aos destinados à divulgação.*

### 3.1 — Entrada pelo armazenamento privado

O envio direto ao acervo público continua proibido. Cada arquivo do modelo entra no armazenamento privado em três passos: pedir o envio, enviar pelo endereço assinado e confirmar, com conferência no servidor. Só um arquivo confirmado pode ser copiado ao acervo público depois da ativação do modelo. Documento do candidato continua sem caminho até o acervo público.

### 3.2 — Nada antes da ativação

Antes da primeira ativação do modelo com o arquivo confirmado, esse arquivo não é servido e não tem objeto no acervo público. Modelo em cadastro ou inativo e arquivo pendente de confirmação não são oferecidos na lista pública. A inativação posterior preserva os objetos já copiados, conforme 3.4. Uma ativação desfeita, cuja transação não grava, não deixa objeto.

A cópia ocorre depois da gravação da ativação, por efeito durável, com nova tentativa e fila de falhas, como já ocorre com a cópia do ato, que continua posterior à gravação ([ADR-0133](0133-divulgacao-do-certame-materializada-no-registro-do-ato.md), emenda 3, e [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md)). Há um efeito para cada arquivo confirmado. A confirmação de um arquivo acrescentado a modelo que já está ativo também gera esse efeito. Ao executar, o efeito só copia se o modelo ainda estiver ativo e o arquivo ainda confirmado: arquivo retirado ou modelo inativado antes da cópia não ganha objeto novo, sem apagar o que já tenha sido copiado, e um modelo reativado volta a ter copiados os arquivos que ainda não tinham objeto. Se a retirada ou a inativação acontecer entre essa conferência e a gravação no acervo, a cópia pode terminar: o objeto é o mesmo que a cópia normal do arquivo confirmado produziria, a lista pública não oferece o seu endereço, e ele passa a seguir a regra de 3.4, de não ser apagado. A condição para copiar é a ativação gravada; não existe registro de ato em Publicações para o modelo. O encadeamento ao registro do ato descrito no corpo trata apenas de ato e foi substituído pela emenda 2, que exige a divulgação efetivada.

*A partir de fevereiro de 2027, a Emenda 1 da ADR-0188 exclui os modelos protegidos deste caminho.*

Cada formato aparece na lista pública assim que sua cópia termina; o link nunca aponta para arquivo inexistente. O modelo sem nenhuma cópia concluída não aparece. Enquanto houver cópia pendente de algum formato, a resposta não é guardada em cache, em nenhuma camada, para que o portal não continue sem o formato depois de ele estar disponível; é a mesma regra que o corpo desta ADR aplica ao estado transitório da cópia do ato.

*A partir de fevereiro de 2027, a Emenda 1 da ADR-0188 restringe esta listagem aos modelos destinados à divulgação.*

### 3.3 — Chave e cabeçalhos de cada arquivo

A chave é `configuracao/modelos-documento/{modeloId}/arquivos/{arquivoId}/{hash}.{ext}`. O prefixo é próprio e não colide com `editais/` nem `selecao/`. Os identificadores do modelo e do arquivo preservam a procedência, como para os atos; o resumo do arquivo, calculado pelo servidor, dá a imutabilidade, e a extensão segue o tipo de mídia. Nenhum segmento identifica pessoa ([ADR-0019](0019-proibir-pii-em-path-segments-de-url.md)). O mesmo endereço serve sempre o mesmo conteúdo.

Na cópia, a aplicação grava no objeto o tipo de conteúdo, a validade de cache e um nome de apresentação legível, além dos metadados de procedência: modelo, arquivo e resumo. A leitura pública continua somente pela borda, como decidido no corpo desta ADR.

### 3.4 — Inativar ou retirar não apaga

Inativar o modelo o retira da lista pública, mas não remove seus objetos do acervo. Retirar um arquivo do modelo também não remove o objeto; trocar um formato é retirar um arquivo e acrescentar outro. A lista pública deixa de oferecer o endereço retirado, mas o endereço já divulgado continua servindo o mesmo arquivo, o que importa porque os processos publicados guardam esses endereços. A remoção de um objeto do acervo continua sendo ato deliberado.

### 3.5 — Confirmação da emenda 3

- **Duas origens de escrita:** o teste de arquitetura admite exatamente dois serviços com permissão de escrita no acervo público: o da publicação de ato e o da cópia de arquivo confirmado de modelo ativo. Qualquer outro é recusado, inclusive um caminho para documento do candidato.
- **Ativação e cópia:** ensaios verificam que não há objeto antes da primeira ativação, com arquivo pendente ou com ativação desfeita; verificam também um efeito por arquivo confirmado, novas tentativas e encaminhamento à fila de falhas.
- **Lista pública:** cada formato aparece assim que sua cópia termina, e os endereços oferecidos servem os arquivos correspondentes. O modelo sem nenhuma cópia concluída não aparece, e a resposta enquanto houver cópia pendente de algum formato não é guardada em cache em nenhuma camada.
- **Entrada e chave:** ensaios conferem que o arquivo só chega ao acervo depois de confirmado no armazenamento privado, que o envio direto ao acervo é recusado, que a chave tem exatamente a forma da seção 3.3 e que nenhum objeto de modelo é gravado sob `editais/` ou `selecao/`.
- **Arquivo acrescentado, retirado e reativação:** ensaios conferem a cópia do arquivo acrescentado a modelo ativo, a ausência de objeto novo quando a retirada ou a inativação ocorre antes da conferência que precede a cópia, a conclusão da cópia quando ela ocorre entre a conferência e a gravação (sem que a lista pública ofereça o endereço), a preservação de objeto já existente, e a cópia, ao reativar, só dos arquivos que ainda não tinham objeto.
- **Chave e leitura:** os ensaios conferem a procedência, o resumo, a extensão e os cabeçalhos; o mesmo endereço serve o mesmo conteúdo. O arquivo é legível pela borda e sua leitura anônima é recusada pela porta de dados do armazenamento.
- **Inativação e retirada:** os ensaios conferem que a lista deixa de oferecer o modelo inativo ou o arquivo retirado, mas os objetos permanecem acessíveis pelos endereços já divulgados.

*A partir de fevereiro de 2027, a Emenda 1 da ADR-0188 restringe estas confirmações aos modelos destinados à divulgação.*

- **Metadados de autoria:** a verificação do tratamento desses dados pertence à issue uniplus-api#3438.

### 3.6 — Fora do alcance

Documento do candidato continua sem caminho até o acervo público. Arquivos DOCX, XLSX, ODT, ODS e PDF podem guardar o nome de quem os criou. Se esses dados serão retirados antes da cópia é decisão técnica da issue uniplus-api#3438; esta emenda não a decide, nem estende ao modelo a regra da emenda 1 de copiar o ato byte a byte, nem a dispensa: isso fica com aquela issue.

### Mais informações da emenda 3

- [ADR-0132](0132-armazenamento-publico-separado-para-documento-publicado.md) — separação dos armazenamentos, endereço imutável e leitura pela borda, estendidos aos modelos por esta emenda.
- [ADR-0146](0146-cifra-e-verificacao-dos-arquivos-do-candidato-no-armazenamento.md) — trata do arquivo do candidato. O arquivo de modelo é fornecido pela instituição para uso público, não é arquivo enviado pelo candidato.
- [ADR-0105](0105-modulo-publicacoes-registro-central-dos-atos.md) — trata dos atos em Publicações; o modelo não cria ato nesse módulo.
- [ADR-0108](0108-registro-do-ato-por-mensagem-duravel.md) — substituída pela ADR-0170; só é citada porque a emenda 2 desta ADR a invoca para o tratamento da cópia como efeito posterior, hoje descrito pela ADR-0133 (emenda 3) e pela ADR-0170.
- [ADR-0019](0019-proibir-pii-em-path-segments-de-url.md) — proíbe dado pessoal nos segmentos do endereço.
- [ADR-0131](0131-portal-como-bff-publico-de-dominio.md) — trata do contrato público e do cuidado com respostas transitórias em cache.
- [ADR-0022](0022-contrato-rest-canonico-umbrella.md), [ADR-0023](0023-wire-formato-erro-rfc-9457.md) e [ADR-0030](0030-openapi-3-1-contract-first-microsoft-aspnetcore-openapi.md) — tratam das regras gerais do contrato, do formato de erros e da descrição OpenAPI.
- [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md) e [ADR-0133](0133-divulgacao-do-certame-materializada-no-registro-do-ato.md) — o ato e a divulgação são gravados na mesma transação, e só a cópia ao acervo continua posterior, com reentrega; a cópia do modelo segue esse mesmo tratamento.

**Divergências.** O corpo da ADR-0132 exige encadear a cópia ao registro do ato, mas sua emenda 2 substitui essa condição pela divulgação efetivada. A ADR-0108 descreve o registro do ato por mensagem; a ADR-0170 substitui essa decisão e determina o registro na transação da divulgação. Para modelos, esta emenda exige ativação gravada e não exige ato. Não foram encontradas outras divergências nas ADRs consultadas.

Nenhum outro trecho desta ADR muda.
