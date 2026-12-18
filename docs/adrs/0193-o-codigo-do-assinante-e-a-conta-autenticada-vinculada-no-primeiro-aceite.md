---
status: "accepted"
date: "2026-12-16"
decision-makers:
  - "Líder técnico"
consulted:
  - "Proteção de dados"
informed:
  - "Equipe Seleção"
  - "Equipe Configuração"
  - "Equipe Portal"
---

# ADR-0193: O código do assinante é a conta autenticada, vinculada à pessoa cadastrada no primeiro aceite

## Contexto e enunciado do problema

A fase de um processo seletivo declara quem assina os documentos dela, em ordem (UNI-REQ-0238). O documento de configuração cita cada pessoa por um código, nunca por CPF, e-mail, telefone ou nome ([api#2378](https://github.com/unifesspa-edu-br/uniplus-api/issues/2378)). A Seleção já confere a lista por esse código, tratado como texto opaco (`PessoaDoCadastroDeAssinantes`), mas o código não tinha origem definida: não existe cadastro de assinantes no código ([api#2496](https://github.com/unifesspa-edu-br/uniplus-api/issues/2496)). A gestão cadastra a pessoa antes de ela confirmar o papel (UNI-REQ-0236 e UNI-REQ-0263, [api#3790](https://github.com/unifesspa-edu-br/uniplus-api/issues/3790)), e a Seleção precisa de identidade estável para publicar a lista e de saber quem pode assinar no instante da emissão.

O esquema `cronograma.schema.json` já aceita a lista de assinantes como texto, mas a fase ainda não a grava: a coluna `assinantes` da fase é criada por esta decisão. Falta decidir de onde vem o código, onde fica o cadastro, quem o gere, como o vínculo com a conta nasce e o que se grava na versão publicada.

## Drivers da decisão

- O código não pode ser CPF, e-mail, telefone, nome nem outro dado da pessoa, e não pode mudar quando o cadastro muda. O identificador da conta é dado pessoal pseudonimizado, não sensível, sem cifra individual (ADR-0121).
- A seleção decide pela versão congelada; a única exceção é a emissão do documento, que confere a autoridade vigente no instante em que ocorre (parágrafo «Emissão»).
- O cadastro existe independentemente de um processo seletivo (dono: Configuração, leitura entre módulos por Reader, ADR-0056).
- Autorização por permissão efetiva e unidade, sem herança pela hierarquia (ADR-0078, ADR-0079); resposta projetada por proteção (ADR-0081, ADR-0153).
- CPF e contatos são dado pessoal com cifra individual (ADR-0121). Conta, nome, CPF, e-mail e telefone não saem em recusa, log, métrica, trace nem mensagem; o identificador da conta circula só onde esta decisão o prevê: a lista da fase, a versão congelada, o leitor entre módulos e o registro da emissão.
- O pedido de e-mail segue a ADR-0192.

## Opções consideradas

- **A.** Código é o identificador (`sub`) da conta autenticada, vinculado à pessoa cadastrada no primeiro aceite confirmado pelo CPF da conta.
- **B.** CPF, e-mail, nome ou identificador da linha do cadastro como código.
- **C.** Assinantes em tabela paralela por fase ou por item previsto.
- **D.** Cache para decidir autoridade, ou consulta ao cadastro para publicar uma emissão já pronta.
- **E.** Aceitar texto de exemplo como código, converter todo código em UUID ou confiar em papel do token.

## Resultado da decisão

**Escolhida:** "A", porque o identificador da conta já é estável, opaco e emitido pelo provedor de identidade, e o aceite confirma que a pessoa cadastrada é a dona da conta.

**Decisão do líder técnico (16/12/2026): um único emissor de contas por ambiente.** O ambiente tem um único emissor de contas: o login é único, porque o Keycloak junta o gov.br e o LDAP na mesma conta, e o código do assinante é sempre o mesmo. Por isso não há vínculo por vários emissores no mesmo ambiente.

**Código e vínculo.** O código do assinante é o `sub` da conta autenticada. O cadastro nasce ativo, com aceite pendente e sem conta vinculada, mesmo que a pessoa já tenha conta. No primeiro aceite, a conta autenticada confirma o CPF e fica vinculada ao cadastro. O ambiente tem um único emissor de contas: o login é único, porque o Keycloak junta o gov.br e o LDAP na mesma conta, e o código do assinante é sempre o mesmo. O emissor é a autoridade de identidade configurada no ambiente, e o par emissor e `sub` continua sendo a chave de unicidade do vínculo. O vínculo permanece na transferência e na reativação. Se a mesma pessoa aparecer com outra conta, a confirmação falha de forma genérica; corrigir o vínculo exige política própria, fora desta decisão.

**Cadastro.** Pertence a Configuração, na tabela `configuracao.cadastros_de_assinantes`: nome digitado pela gestão (um só), CPF cifrado com índice cego para localizar e impedir duplicidade sem decifrar, e-mail e telefone cifrados, uma unidade, situação (ativa ou inativa), revisão do aceite e dados do último aceite (instante e identidade). Há um cadastro por CPF, inclusive inativo. O índice cego usa chave própria de Configuração, sem compartilhar com outro módulo (ADR-0121); as chaves são identificadas por nome, e a versão de cada uma é fixada e validada na inicialização. A colisão de CPF devolve 409 genérico. Concorrência otimista nas escritas (ADR-0119): a corrida da gravação é decidida pelo `xmin`, e a precondição do cliente é a revisão do cadastro (parágrafo «Precondição das escritas»). A referência de unidade é por valor (ADR-0170). E-mail e telefone são obrigatórios: o telefone cifrado não aceita nulo, a validação é do domínio e, no `PATCH`, omitir o campo conserva o valor e informar `null` é recusado. Não há campo de nome social: o nome é um só, digitado por quem gere o cadastro. Só pode ser removida (exclusão lógica) a pessoa que nunca aceitou o papel; quem já aceitou apenas é desativada.

**Permissão.** `configuracao:assinantes:manter`, concedida por unidade, sem herança pela hierarquia (ADR-0079). Uma única permissão cobre o cadastro, a leitura de contato e a do CPF mascarado. A decisão usa a unidade da rota antes de consultar o cadastro, e a consulta e a escrita filtram por identificador e unidade: quem tem concessão só em outra unidade (superior, lateral ou instituição) recebe a mesma recusa de um registro inexistente. Na transferência, a autorização vale na unidade de origem e o destino precisa ser uma unidade ativa. Constar do cadastro ou aceitar o papel nunca concede acesso.

**Aceite.** A pessoa autenticada abre o convite por uma referência aleatória e confirma. A consulta é um `POST /consulta` autenticado, com `{referencia}` no corpo, sem escrita e com `Cache-Control: no-store`. A referência fica no fragmento do link e nunca entra em registro de requisição, erro nem traço. A consulta exige a referência e o CPF da conta na mesma busca, e confere o vínculo existente, antes de mostrar nome, unidade ou revisão. Transferência e reativação abrem uma nova revisão pendente e conservam a identidade e o instante do último aceite. Desativar retira a possibilidade de confirmar e de ser escolhido; mudar nome, e-mail ou telefone conserva o aceite. CPF diferente, convite desconhecido, pessoa inativa e aceite não pendente recebem resposta indistinguível. Se a pessoa correta continua ativa e pendente mas a unidade mudou, a confirmação recebe 412 e a tela recarrega o convite com a unidade atual. A revisão também detecta a troca de unidade seguida do retorno à anterior. O cadastro, a transferência de pessoa ativa e a reativação enviam aviso por e-mail com a unidade e o link do convite, pelo pedido durável da ADR-0192; enquanto o aceite estiver pendente, a gestão pode reenviar o aviso, e o pedido ainda não iniciado que ficou obsoleto é invalidado.

**Leitura entre módulos.** `IAssinanteReader`, em `Configuracao.Contracts` (ADR-0056), sem cache, devolve código, nome, unidade, situação e aceite vigente; nunca CPF nem contato. Como a autoridade vale no instante da decisão, a hierarquia de unidades também é lida diretamente da fonte nesses momentos. A pessoa assina pela própria unidade e pelas unidades subordinadas em caminho ativo, e esse caminho é lido direto da Organização Institucional, sem cache. A oferta de pessoas para a lista traz só quem está ativa, com aceite vigente e autoridade pela unidade da fase. Emissão sem assinantes é recusada. O documento de etapa usa a lista e a unidade da fase que a etapa declara.

**Lista da fase.** `cronograma.fases[].assinantes` é uma lista de códigos em ordem. É congelada com a versão e entra no resumo de integridade (hash); trocar a ordem muda o hash da versão nova. O nome não entra na versão; a emissão o lê do cadastro (parágrafo seguinte). Renomear alguém no cadastro não altera a configuração. A fase sem lista omite a chave, e a forma congelada está na Emenda 19 da ADR-0109 (`0.0.63`).

**Emissão.** Na emissão de documento de fase, a versão publicada que rege o item fornece a lista, suas posições e a unidade da fase. Depois da autorização, a emissão lê diretamente das fontes, sem cache, a situação, o aceite vigente e a unidade de cada pessoa, a hierarquia institucional necessária à conferência e o nome usado por quem assina. O resultado fica gravado na emissão, e a publicação do arquivo já emitido usa esse registro. A emissão percorre a lista congelada em sua ordem original. Para cada pessoa apta, grava posição, código e nome usado no documento. Para cada pessoa sem aptidão, grava posição e causa categórica, sem nome nem código da conta: a pessoa continua na lista e é pulada. **Decisão do líder técnico (16/12/2026):** a emissão pula quem não pode assinar no instante dela e só é recusada se ninguém puder; o documento emitido mostra só quem assinou, na ordem declarada, e nada diz sobre quem foi pulado; o histórico da emissão registra a posição pulada. O documento e a conferência do arquivo assinado usam somente quem efetivamente assina, na ordem registrada na emissão. A conferência de assinantes recusa a emissão, com `EmissaoSemAssinantes`, quando a lista está vazia ou ninguém está apto. Transferência, desativação e mudança de nome posteriores afetam só a emissão seguinte.

**Precondição das escritas.** O `If-Match` é local da Configuração e traz uma única revisão forte no formato `"n"`; o comando recebe a versão esperada como número inteiro. A ausência da precondição responde 428, o formato fora do contrato responde 400 e a revisão divergente responde 412, sempre depois de conferir a unidade ou a titularidade. A precondição malformada usa o código próprio `uniplus.configuracao.cadastro_de_assinantes.precondicao_malformada`, com emissor e página próprios em `uniplus-developers/docs/erros/`.

**Rascunho e proteção de dados.** Um identificador opaco não se distingue, pela forma, de um CPF ou de um nome digitado por engano. Por isso, no rascunho, a referência de conta desconhecida é recusada pela posição ao gravar, sem guardar nem repetir o texto (exceção à regra de diagnóstico da ADR-0172, item 7, registrada em emenda a ela). Problemas de negócio de referências já verificadas (repetida, inativa, sem aceite, sem autoridade) continuam como diagnóstico no rascunho e viram 422 nas operações que recusam a configuração. Nenhuma recusa, log ou mensagem traz a conta, o nome, o CPF, o e-mail ou o telefone: aponta a posição, nunca esses dados.

**Recusas da lista.** As conferências seguem a ordem das famílias: pessoa (repetição, desconhecido, inativo, sem aceite); depois autoridade pela unidade da fase; depois completude e emissão (UNI-REQ-0429, ADR-0167). A ordem das causas é família, depois fase, depois posição da pessoa na lista. A precedência «repetida, desconhecida, inativa, sem aceite» vale dentro de uma única posição: cada posição recebe no máximo uma causa de pessoa, e a repetição aponta a ocorrência posterior da mesma conta. A resposta é 422 em Problem Details (ADR-0023), com o primeiro código no topo; a extensão `identificadores`, quando aplicada, identifica a fase. O caminho `/cronograma/fases/{i}/assinantes/{j}` vale só para as recusas posicionais (repetida, desconhecida, inativa, sem aceite, sem autoridade pela unidade da fase). Lista vazia na emissão não tem posição: é erro da fase e da emissão, sem caminho de item, identificando a fase. Ciclo na hierarquia é causa da fase, não de uma pessoa: usa o caminho `/cronograma/fases/{i}` e não identifica pessoa.

A ADR-0167 continua valendo: a ordem das recusas do congelamento permanece. Na emissão, a falta de aptidão de uma pessoa vira resultado da posição dela. A conferência da emissão segue esta tabela:

| Ordem | Conferência | Depende de | O que interrompe |
|---|---|---|---|
| 0 | Permissão efetiva de emitir | Identidade autenticada e unidade da fase | Encerra antes de ler lista ou cadastro |
| 1 | Lista vazia | Lista da versão que rege o item | Recusa a emissão e dispensa a consulta ao cadastro |
| 2 | Existência, atividade e aceite | Código da posição e cadastro atual | A primeira causa aplicável encerra só a conferência daquela pessoa |
| 3 | Autoridade | Pessoa que passou na etapa anterior, unidade congelada da fase e hierarquia atual | Falta de autoridade deixa a pessoa fora do documento. Ciclo impede validar o caminho afetado e gera diagnóstico da fase, sem recusa autônoma da emissão |
| 4 | Nenhuma pessoa apta | Resultado de todas as posições | Recusa a emissão. Havendo pessoa apta, grava o resultado de cada posição |

**Unicidade da lista.** Hoje a repetição é barrada por `uniqueItems` no esquema editável (`contracts/selecao/configuracao/v1/cronograma.schema.json`). A unicidade passa para a regra de domínio (`RegrasDosAssinantes`), para que a recusa «repetida» seja posicional, alcance a conferência da lista no fluxo normal e seja a primeira conferência da família Pessoa na ordem acima.

**Decisão do líder técnico (15/12/2026): códigos distintos para «inativo» e «sem aceite».** Quem configura o processo vê códigos separados, o que revela o estado a quem já tem acesso de configuração e conhece o código. Unir os dois mudaria o contrato de erros (códigos, descrições e páginas em `uniplus-developers/docs/erros/`). A escolha fica num único ponto: a conferência da lista em `RegrasDosAssinantes`.

**Troca de assinante depois da publicação.** A retificação da lista, inclusive a retirada, segue a ADR-0175, Emendas 8 e 13. Transferência e desativação no cadastro preservam o código e a posição na lista congelada. Uma retificação aprovada grava a nova ordem na nova versão. A decisão da retificação sobre a lista é coordenada, sob a trava do processo, com o registro da emissão, para que emissão e retificação concorrentes não aprovem autoridades diferentes para o mesmo item.

**Projeção administrativa.** A gestão vê nome, unidade, situação, estado do aceite, CPF mascarado e contatos, com leitura registrada (ADR-0153, emenda desta decisão).

## Consequências

### Positivas

- O código do documento é só o identificador pseudonimizado da conta, sem CPF, contato nem nome, e não muda com o cadastro.
- A emissão decide pela autoridade vigente; as versões publicadas conservam identidade, conteúdo e validade.
- O cadastro tem dono e leitor únicos; nenhuma tabela paralela por fase.

### Negativas

- Transferência e reativação exigem novo aceite; alterações do cadastro podem impedir nova emissão.
- Quem configura só consegue citar quem já tem conta e aceitou o papel.
- Os códigos distintos de «inativo» e de «sem aceite» revelam o estado a quem configura o processo e conhece o código; o líder técnico aceitou esse alcance.
- A forma congelada preserva o identificador sem a normalização de texto do perfil atual, exceção que precisa de teste próprio.

### Neutras

- A pessoa com outra conta fica sem vínculo até haver política de correção.

## Confirmação

- Teste de integração de aceite: recusas indistinguíveis, 412 por unidade mudada, concorrência entre remoção, transferência e confirmação.
- Teste negativo de exposição: o leitor entre módulos e a consulta de oferta não devolvem CPF nem contato; a gestão sem permissão não recebe projeção.
- Teste da sequência completa das recusas da lista, com posição e sem dado pessoal no texto, em log, em métrica e na resposta.
- Teste do rascunho: texto desconhecido não é gravado nem devolvido.
- Prova de que os dois editais publicados na `0.0.59` mantêm bytes, SHA-256, ETag e exportação.
- Teste de arquitetura: Seleção lê o cadastro só pelo leitor de `Configuracao.Contracts`.

## Prós e contras das opções

### A — Conta autenticada vinculada no primeiro aceite

- Bom, porque o código é opaco, estável e já existe; o vínculo é provado pelo CPF da conta.
- Ruim, porque exige conta e aceite antes de a pessoa ser escolhida.

### B — Dado pessoal ou identificador da linha como código

- Ruim, porque coloca dado pessoal no documento (contraria a api#2496) ou liga o documento a um registro que a gestão pode recriar.

### C — Tabela paralela por fase ou item

- Ruim, porque duplica o modelo que já comporta a lista da fase.

### D — Cache ou consulta ao cadastro para publicar emissão pronta

- Ruim, porque o cache pode usar autoridade vencida e a consulta ao cadastro mudaria um ato já emitido.

### E — Marcadores, UUID forçado ou papel do token

- Ruim, porque fere o contrato da conta ou a decisão de acesso (a permissão não vem do token).

## Mais informações

- Issues: [api#2496](https://github.com/unifesspa-edu-br/uniplus-api/issues/2496), [api#3790](https://github.com/unifesspa-edu-br/uniplus-api/issues/3790), [api#2378](https://github.com/unifesspa-edu-br/uniplus-api/issues/2378).
- UNI-REQ-0236, 0237, 0238, 0239, 0263; UNI-REQ-0429 (ordem das recusas); UNI-REQ-0576 (máscara do CPF).
- ADRs: [0056](0056-modulo-configuracao-e-read-side-via-reader.md), [0078](0078-modelo-de-autorizacao-pbac-abac.md), [0079](0079-hierarquia-institucional-sem-heranca-de-permissao.md), [0081](0081-lgpd-by-design-dto-por-permissao.md), ADR-0109 (Emendas 16 e 19), [0121](0121-criptografia-de-dados-sensiveis-em-repouso.md), [0153](0153-projecao-por-protecao.md), [0172](0172-esquema-json-versionado-do-documento-de-configuracao.md), [0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md), [0192](0192-o-pedido-duravel-de-email-contem-so-referencia-e-finalidade.md).
- Emendas desta decisão: ADR-0109 (Emenda 16, complemento de 15/12/2026, substituído quanto aos assinantes pela Emenda 19 de 16/12/2026), ADR-0175 (Emenda 13 de 16/12/2026), ADR-0172 (emenda de 15/12/2026) e ADR-0153 (emenda de 15/12/2026).

## Emenda (2026-12-17) — consulta da conta pelo CPF para designar na banca

A restrição sobre onde o identificador da conta circula vale para o cadastro de assinantes. A consulta da conta pelo CPF para designar integrante de banca (ADR-0194) também o devolve, só a quem tem a permissão de designar na unidade responsável pela fase, junto com o nome para exibição e o CPF informado.

## Emenda (2026-12-18) — servidor de identidade sem resposta na leitura dos assinantes

A leitura do cadastro de assinantes (`IAssinanteReader`) pede ao servidor de identidade o emissor das contas antes de consultar o banco. Quando o servidor de identidade não responde, a leitura não decide nada sobre a pessoa: a operação que pediu a conferência (criar ou substituir o rascunho, analisar a retificação, publicar, painel de conformidade, lista de assinantes elegíveis) responde 503 com o código `uniplus.auth.servidor_de_identidade.indisponivel`, nada é gravado e o envio pode ser repetido. A falha do servidor de identidade nunca vira «assinante não cadastrado» nem lista vazia, no mesmo sentido do item 2 da ADR-0194. A «autenticação não configurada» é defeito de implantação e continua erro interno. Issue: [api#3876](https://github.com/unifesspa-edu-br/uniplus-api/issues/3876).
