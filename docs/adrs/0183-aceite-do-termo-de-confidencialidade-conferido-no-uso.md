---
status: "accepted"
date: "2026-12-04"
decision-makers:
  - "Tech Lead (CTIC)"
consulted: []
informed:
  - "Equipe Uni+"
---

# ADR-0183: Aceite do Termo de Confidencialidade e Responsabilidade conferido no uso

## Contexto e enunciado do problema

A Portaria nº 1915/2026 exige o aceite do Termo de Confidencialidade e Responsabilidade antes do exercício das ações de perfil protegido ou de governança (art. 14). Uma pessoa pode ter outras atividades no Uni+, inclusive inscrição como candidato, e o acesso aos próprios dados não depende de pedido (art. 3º, § 2º).

O aceite feito no pedido não cobre, por si só, todas as situações de uso, como a dos gestores instalados sem pedido. É preciso conferir o aceite também ao decidir cada acesso, sem confundir a restrição de uso com a validade da concessão.

## Drivers da decisão

- Exigir o aceite antes das ações do perfil, preservando os demais acessos.
- Identificar o texto aceito e os perfis cobertos.
- Aplicar a mesma decisão em todas as portas de entrada.

## Opções consideradas

- **A:** Conferir o aceite apenas no pedido de concessão.
- **B:** Conferir o aceite no uso de cada concessão protegida ou de governança.
- **C:** Bloquear todo o acesso ao sistema enquanto houver aceite pendente.

## Resultado da decisão

**Escolhida: B**, pois condiciona o exercício do perfil ao aceite e preserva as demais atividades da pessoa, desde que cumpridas as demais exigências de acesso, como o aceite do Termo de Uso quando houver versão publicada. Escolher “Continuar sem as ações do perfil protegido” apenas adia o aceite: a pendência continua e nada é gravado, nem aceite nem recusa.

Depois da publicação do termo, cada concessão de perfil protegido ou de governança só autoriza suas ações se a pessoa aceitou a versão exigida ou uma posterior. A definição da versão exigida está na Emenda 1. Os aceites feitos no pedido e no uso ficam no mesmo registro, consultado para apurar a pendência; assim, o aceite feito no pedido também vale no uso. Uma concessão de perfil comum com a mesma permissão e escopo pode autorizar a ação. A pendência não extingue nem suspende a concessão: ela continua vigente para a contagem de gestores, a proteção do último Representante do controlador, os avisos e a revisão.

Sem versão publicada, ninguém fica pendente. Antes da publicação, somente os dois gestores da instalação podem ter perfil protegido; a assinatura no processo de designação cobre esse período, conforme o art. 13, § 3º, da Portaria, que admite essa assinatura enquanto o aceite no sistema não existir. Como primeiro ato depois da instalação, um gestor de acessos publica a versão 1 pela rota existente, com a permissão de publicar termos. O texto é o literal do Anexo I da Portaria nº 1915/2026, e o ato é “Portaria nº 1915/2026 da Reitoria da Unifesspa, Anexo I” (art. 16). Em seguida, os dois gestores aceitam o termo no sistema. A versão 1 não é carregada automaticamente. A instalação não recebe texto nem ato, não registra exceção e não lê nem trava a vigência do termo.

O aceite no uso é feito pela própria pessoa autenticada e registra pessoa, instante, versão, código de verificação SHA-256 do texto e concessões cobertas, identificando os perfis conforme a cláusula quinta, parágrafo único, do termo. O aceite não depende de pedido e não gera evento; o histórico de cada concessão coberta registra o aceite. Não se registra novo aceite quando não há pendência: a resposta é 409 `uniplus.autorizacao.termo.sem_aceite_pendente`. Se a versão deixou de ser a vigente entre a apresentação e o aceite, a resposta é 409 `uniplus.autorizacao.termo.vigente_alterado`. Repetir o envio com a mesma chave devolve o mesmo resultado, sem registrar outro aceite.

A decisão de acesso descarta a concessão que aguarda aceite. Sem outra concessão que autorize, o motivo segue a ordem: aceite pendente, concessão expirada, ausência de concessão. O aceite pendente resulta em 403 `uniplus.auth.aceite_do_termo_de_confidencialidade_pendente` em todas as portas de entrada, inclusive onde a recusa comum seria 404. A resposta usa texto público fixo, conforme a ADR-0178, sem nome, documento, e-mail nem nome de perfil de ninguém. A lista de pendências traz somente a situação da própria pessoa autenticada. O motivo só é aplicado quando o escopo da concessão alcança o recurso. Em projeções, o campo protegido é omitido. Ao combinar decisões de várias permissões, a ordem é permitido, identidade incompleta, impedido, aceite pendente e negado. O desfecho tem nome específico do Termo de Confidencialidade e Responsabilidade porque o Termo de Uso, da entrega seguinte e fora desta ADR, terá recusa própria. Quando houver versão publicada e não aceita do Termo de Uso, sua restrição valerá para toda pessoa e virá antes da restrição do Termo de Confidencialidade e Responsabilidade.

A regra que define se um perfil é protegido vive apenas no domínio; a consulta ao banco informa se a pessoa tem aceite válido. O estado é lido junto das concessões na mesma instrução, sem cache entre requisições.

O banco recebe uma migration nova somada à `Inicial`, conforme a [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md), Emenda 3. Os nomes das tabelas são mantidos. A tabela `termos_na_instalacao` permanece no banco, mas o código deixa de usá-la; seu descarte depende de decisão separada do líder técnico.

## Consequências

### Positivas

- O aceite é conferido antes de cada ação protegida, sem impedir a inscrição ou outros usos, desde que cumpridas as demais exigências de acesso, como o aceite do Termo de Uso quando houver versão publicada.
- O registro identifica o texto e as concessões cobertas, inclusive quando o aceite ocorre sem pedido.
- A instalação não depende de uma versão publicada nem registra uma exceção ao termo.

### Negativas

- Cada decisão de acesso consulta o estado do aceite; a publicação da versão 1 exige uma ação do gestor.
- Uma versão exigida já publicada torna pendentes os gestores que ainda não aceitaram essa versão ou uma posterior; a implantação precisa disponibilizar o aceite no sistema junto da conferência.

## Confirmação

Verificar o registro comum e a apuração da pendência, o adiamento sem gravação, a versão alterada e a repetição do envio, a ausência de versão publicada, o perfil comum com a mesma permissão, a precedência do Termo de Uso, a ordem dos motivos e a recusa em cada porta de entrada. Verificar também a publicação e o aceite dos gestores após a instalação, a manutenção das contagens e o registro das concessões cobertas.

## Mais informações

- [ADR-0078](0078-modelo-de-autorizacao-pbac-abac.md) — decisão de acesso.
- [ADR-0162](0162-separacao-das-atribuicoes-de-governanca.md) — governança, termo e instalação.

## Emenda 1 (2026-12-04) — declaração de novo aceite na publicação

**Contexto.** Uma nova versão do termo pode exigir que quem já tem acesso aceite novamente, mas nem toda alteração precisa dessa exigência. A decisão anterior fixava a versão 1 como exigida.

**Decisão.** Ao publicar uma versão, o gestor declara obrigatoriamente se ela exige novo aceite de quem já tem acesso. Não há resposta padrão. A primeira versão é sempre exigida; sua publicação é recusada se for declarado que ela não exige novo aceite. A versão exigida é a mais recente entre as versões publicadas com essa exigência, e seu número fica registrado.

A concessão só autoriza suas ações se a pessoa aceitou a versão exigida ou uma posterior, no uso ou no pedido. Uma versão nova que exige novo aceite deixa pendente quem só aceitou versões anteriores. Uma versão que não exige novo aceite mantém em dia quem já aceitou a versão exigida ou uma posterior. Quem está pendente aceita a versão vigente.

A versão fixada em um pedido em andamento não muda. Se a concessão nascer de um pedido fixado em versão anterior à exigida, ela nasce com aceite pendente.

**Consequências.** A pendência não revoga nem suspende a concessão, que continua contando para o mínimo de gestores e para a proteção do último Representante do controlador, além de permanecer sujeita aos avisos e à revisão. A publicação não gera evento nem aviso por e-mail.

**Trecho substituído.** No resultado da decisão, a frase “Nesta decisão, a versão exigida é a 1.” é substituída pela definição desta emenda.
