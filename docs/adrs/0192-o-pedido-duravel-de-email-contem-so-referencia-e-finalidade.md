---
status: "proposed"
date: "2026-12-14"
decision-makers:
  - "Líder técnico"
consulted:
  - "Proteção de dados"
informed:
  - "Equipe Seleção"
  - "Equipe Portal"
---

# ADR-0192: O pedido durável de e-mail contém só referência e finalidade

## Contexto e enunciado do problema

Todo e-mail do Uni+ passa por um único pedido de envio, guardado na fila mantida no banco até o aceite pelo servidor de e-mail da universidade ([ADR-0004](0004-outbox-transacional-via-wolverine.md)). Hoje esse pedido leva o endereço de quem recebe, o assunto e os dois textos da mensagem. O conteúdo fica gravado em claro nas tabelas do Wolverine (saída, fila, fila agendada, recebidos e mensagens mortas), e o processamento do pedido registra o destinatário mascarado no log. No e-mail de confirmação da instalação, o texto traz o código em claro.

O aceite pelo servidor de e-mail da universidade não prova a saída da mensagem ao destinatário. Confirmar essa saída depende da CTIC e fica na api#3771 (registro de entrega do servidor pelo identificador da mensagem, ou aviso de entrega pedido no envio).

Isso contraria a regra de que dado pessoal não aparece em registro técnico e fica restrito à guarda protegida ([ADR-0081](0081-lgpd-by-design-dto-por-permissao.md), [ADR-0121](0121-criptografia-de-dados-sensiveis-em-repouso.md)). Os e-mails à pessoa candidata (api#3766 e api#3681) herdariam o defeito por inteiro.

## Drivers da decisão

- Endereço e texto fora da fila, das mensagens mortas, do log, das métricas e das mensagens de erro.
- Gravação do conteúdo na mesma transação da operação que pediu o envio, sem perder nem duplicar aviso.
- Cifra em repouso com chave dedicada no Vault ([ADR-0121](0121-criptografia-de-dados-sensiveis-em-repouso.md)).
- Produtores com a menor mudança possível: a montagem do e-mail em memória continua igual.
- Envio único por pedido (UNI-REQ-0361), sem esconder o caso em que não se sabe se o servidor aceitou.

## Opções consideradas

- Tabela de conteúdo cifrado no banco, com a fila levando só a referência.
- Cifrar o próprio corpo da mensagem na fila.
- Reconstituir endereço e texto na hora do envio ao servidor a partir da origem.
- Reaproveitar a tabela de avisos emitidos de Autorizações para guardar o conteúdo.

## Resultado da decisão

**Escolhida:** "Tabela de conteúdo cifrado no banco, com a fila levando só a referência", porque é a única que tira o conteúdo da fila e das mensagens mortas sem perder a gravação na mesma transação.

- A tabela `plataforma.pedidos_de_email` guarda, por pedido e por destinatário, a referência opaca, a finalidade (catálogo fechado), a situação, os instantes e o conteúdo cifrado (destinatário, assunto, texto e HTML). A referência e a finalidade entram na parte autenticada pela cifra; o processamento confere o vínculo antes de usar o conteúdo. A cifra é individual por pedido, pelo serviço de cifra da [ADR-0121](0121-criptografia-de-dados-sensiveis-em-repouso.md), com chave dedicada ao envio de e-mail.
- `EnviarEmail.Para(...)` segue como montagem em memória. Uma porta de escrita grava o pedido na transação do chamador e devolve a referência. A fila carrega só `EntregarEmail(Referencia, Finalidade)`. O objeto com conteúdo não tem rota nem se serializa como mensagem.
- O processamento reserva o pedido por atualização condicional, decifra, envia ao servidor e grava o aceite antes de concluir a mensagem. No registro do aceite o conteúdo cifrado é apagado. Reentrega do mesmo pedido depois do aceite não lê nem envia de novo.
- Log, traces, métricas e exceções trazem só a referência, a finalidade, a tentativa e uma categoria fixa de falha: nunca endereço, nem mascarado, nem texto.
- Aceite incerto (o processo caiu depois de o servidor poder ter aceitado, ou a confirmação se perdeu): o pedido fica em situação de resultado incerto e **não é reenviado automaticamente**; segue para conciliação. A decisão está num único ponto do processamento, de fácil troca, caso o relay passe a permitir consulta do aceite pelo identificador. Só falha comprovadamente sem aceite é repetida automaticamente. O líder técnico decidiu em 14/12/2026 seguir assim, sem reenvio, e aguardar a resposta da CTIC sobre o registro do servidor de e-mail para melhorar depois (issue de melhoria filha da api#3767).
- Os prazos ficam em configuração da entrega (`Email:Entrega`), com estes valores padrão, validados pelo líder técnico em 14/12/2026:

  | Opção | Padrão | Significado |
  |---|---|---|
  | `PrazoMaximoPendente` | 2 h | Desde a gravação; passa a falho no esgotamento das tentativas ou no prazo, o que vier primeiro, quando há certeza de que o servidor não aceitou. |
  | `RetencaoDoConteudoFalho` | 7 dias | Desde a falha terminal; depois o conteúdo cifrado é apagado. |
  | `RetencaoDoConteudoComAceiteIncerto` | 72 h | Desde que o pedido ficou incerto; depois o conteúdo é apagado e segue sem reenvio automático. |
  | `GuardaDoRegistroAposAceite` | 30 dias | Desde o aceite; guarda só o registro, sem conteúdo, para não reenviar. |

  O código de confirmação vale 15 minutos para a banca (a validade é a gravada pelo emissor do código; a instalação mantém as 2 h que já tem).
- Mensagens já gravadas no formato antigo: a troca de versão espera a fila de e-mail esvaziar com a versão antiga e limpa o que sobrar por SQL versionado, numa etapa própria do pipeline, depois da migration que cria a estrutura nova (a migration não apaga dado de mensagem). A troca para se restar pedido ainda devido, aceite incerto, mensagem morta a reapresentar, ou se não se comprovar a pausa de todos os emissores; nesses casos usa-se uma conversão retomável dos pedidos antigos. Pausa, descarte e retomada em produção exigem ordem expressa do líder técnico. A expiração das mensagens mortas, hoje desligada, é tratada na issue api#3768.
- A implantação depende da chave `uniplus-email-aesgcm` no Vault (uniplus-infra#877).

A lista de finalidades aceitas é composta na subida pelos módulos que emitem e-mails; cada módulo declara as finalidades que emite. A subida falha se a lista estiver vazia ou contiver código em branco ou repetido entre módulos. O registro recusa finalidade fora da lista antes de gravar, e a entrega a confere novamente.

## Consequências

### Positivas

- A fila, as mensagens mortas, o log e as métricas deixam de ter dado pessoal e código de confirmação.
- Os produtores mantêm a montagem atual; muda só o ponto em que entregam a lista ao Wolverine.
- Os e-mails novos à pessoa candidata nascem no caminho certo.

### Negativas

- A criação do pedido depende da cifra: se o Vault estiver indisponível, a operação que pediu o aviso falha e desfaz (falha fechada).
- Uma tabela nova, uma chave nova e uma implantação que trata as mensagens antigas.
- Aceite incerto exige conciliação manual até haver consulta no relay.

### Neutras

- Registros técnicos históricos, cópias de segurança e WAL seguem a retenção do ambiente.

## Confirmação

- Testes de integração inspecionam os envelopes reais (saída, fila, agendada, recebidos, mortas) e a tabela nova: só referência e finalidade na mensageria, só cifra na tabela.
- Teste do processamento: nenhum registro técnico traz o endereço, nem mascarado; falha transitória e permanente com o dado na exceção do transporte não vaza.
- Teste de reprocessamento em paralelo e depois do aceite: um único e-mail.

## Prós e contras das opções

### Tabela de conteúdo cifrado, fila só com a referência

- Bom, porque cumpre a regra e mantém a atomicidade com a operação.
- Ruim, porque cria tabela, chave e conversão das mensagens antigas.

### Cifrar o corpo na fila

- Bom, porque não cria tabela.
- Ruim, porque o conteúdo cifrado continua na fila e nas mensagens mortas, e o contrato da api#3767 pede só a referência.

### Reconstituir no envio ao servidor

- Bom, porque a fila fica enxuta.
- Ruim, porque o e-mail muda se a origem mudar, e o código de confirmação não se recupera a partir do resumo gravado.

### Reaproveitar `avisos_emitidos`

- Bom, porque a tabela já existe.
- Ruim, porque mistura registro imutável de emissão com conteúdo de prazo curto e põe outros módulos sob a persistência de Autorizações.

## Mais informações

- [ADR-0004](0004-outbox-transacional-via-wolverine.md), [ADR-0005](0005-cascading-messages-para-drenagem-de-domain-events.md), [ADR-0081](0081-lgpd-by-design-dto-por-permissao.md), [ADR-0121](0121-criptografia-de-dados-sensiveis-em-repouso.md), [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md).
- Issue: unifesspa-edu-br/uniplus-api#3767.

## Emenda 1 (2026-12-15) — a referência dos avisos de Autorização é dado pessoal pseudonimizado

Nos avisos do módulo de Autorização (permissão removida, perfil suspenso, revisão das concessões e semelhantes), a referência do pedido não é sorteada: é o resumo calculado do tipo do aviso, do dado a que ele se refere, do marco e da identidade de quem recebe, o mesmo número que já identifica o aviso em `avisos_emitidos` e que vai no cabeçalho do e-mail enviado ao servidor da universidade. Por isso nesses avisos a referência é dado pessoal pseudonimizado: quem conhece o dado, o marco e uma identidade candidata consegue recalculá-la.

O líder técnico decidiu, em 15/12/2026, manter o número calculado, sem mudar o código. Valem, então: a coluna `id` de `plataforma.pedidos_de_email` é classificada como Pessoal, com o mesmo tratamento da tabela de avisos emitidos. A referência circula só dentro do ambiente da plataforma, como número opaco: na tabela do pedido, na fila, nos recebidos, nas mensagens mortas e nos registros de operação (logs), todos de acesso restrito ao suporte. O endereço, o assunto e o texto continuam só no conteúdo cifrado, e nunca vão à fila, às mensagens mortas, ao log nem a métrica. A promessa desta ADR de que a fila não carrega dado pessoal vale para o conteúdo do e-mail; para a referência dos avisos de Autorização vale esta emenda.

## Emenda 2 (2026-12-18) — a versão nova converte o pedido de e-mail do formato antigo que restar na fila

A conversão retomável dos pedidos antigos, citada na decisão, não existia no código. A versão nova descartava o pedido antigo que restasse na fila de envio e registrava apenas um aviso. A troca gradual de pods também poderia perder pedidos: um pod antigo não conhece a mensagem nova e a descarta.

Um tipo próprio do formato antigo, interno ao envio de e-mail e com a identidade de mensagem que a versão anterior gravava, recebe o pedido antigo lido da fila de envio. Nenhum módulo o conhece ou publica. Seu tratador grava o pedido cifrado pela mesma porta de escrita, com a `MensagemId` do pedido antigo como referência, e na mesma transação devolve `EntregarEmail`. `EnviarEmail` continua sem tratador, sem rota e sem serialização como mensagem. O texto principal desta ADR não muda.

O roteiro continua exigindo o esvaziamento da fila com a versão antiga antes da troca. A conversão trata apenas o que sobrar. Esta troca de versão não usa a troca gradual de pods.

Quando a contagem lida na primeira execução do tratador novo é maior que 1, considera-se que a versão antiga já tentou entregar a mensagem. Nesse caso, o pedido não é reenviado. Ele é gravado como aceite incerto e segue para conciliação. O conteúdo cifrado é preservado pelo prazo `RetencaoDoConteudoComAceiteIncerto`, contado da conversão. A decisão está isolada em `DestinoDoPedidoAntigo`. O líder técnico ratificou essa decisão em 18/12/2026: o pedido no formato antigo que já teve tentativa anterior não é reenviado e fica como aceite incerto, e se aceita a falsa suspeita de quando o tratador novo falhou uma vez antes de dar certo.

A política de falhas do tratador descarta a finalidade desconhecida e, esgotadas as tentativas, as demais falhas que ela cobre. Ela registra apenas a identificação da mensagem e a categoria, além da métrica de falha, sem encaminhar essas mensagens às mortas. O corpo antigo está em claro e as mensagens mortas ainda não expiram (api#3768). Não está comprovado o destino de falhas anteriores à execução do tratador, como falha ao ler a mensagem; isso precisa ser verificado antes da troca. A regra global do Wolverine para mensagem sem tratador não muda. Quando a confirmação da transação falha em todas as tentativas, nada é gravado nem enviado e a mensagem permanece registrada como recebida, sem ir às mortas; a marca de tratada entra na transação desfeita.

O pedido antigo pendente sem tentativa anterior pode ser enviado depois da troca. O texto antigo em claro desaparece com a limpeza dos recebidos já tratados, conforme o roteiro.

Pode haver falsa suspeita se o processo cair e a mensagem voltar com a tentativa já gravada maior que 1, embora a versão antiga não tenha enviado. Isso pode deixar de enviar um aviso; o conteúdo permanece para conciliação pelo prazo configurado, que por padrão é de 72 horas. Se a versão antiga cair depois de enviar e antes de gravar a tentativa, a mensagem volta como primeira entrega e pode ser enviada duas vezes, como já ocorria antes. O `Message-ID` do e-mail usa a mesma identificação da mensagem, o que ajuda a conciliar (api#3771). O servidor de e-mail da universidade tem comportamento padrão: a mensagem que ele aceitou está na fila dele e não se reenvia.

## Emenda 3 (2026-12-23) — a entrega do e-mail roda fora da transação automática do Wolverine

A entrega do e-mail roda fora da transação automática do Wolverine, com `[NonTransactional]`, para que cada etapa fique gravada antes da seguinte. A exceção está registrada na emenda de 2026-12-23 da [ADR-0003](0003-wolverine-como-backbone-cqrs.md). O funcionamento da entrega não muda.

## Emenda 4 (2026-12-25) — o cálculo da referência passa a ser compartilhado entre os módulos

O cálculo da referência, antes interno aos avisos de Autorização, passa a ser um só, `IdentificadorDoPedidoDeEmail`, usado também pelo aviso por e-mail da sessão da banca, do módulo de Seleção. A referência dos avisos de Autorização não muda.

No aviso da sessão, a referência é o resumo calculado do tipo do aviso, da participação da pessoa na sessão e do número do aviso. O endereço e a identidade de quem recebe não entram no cálculo, mas a participação é de uma pessoa: quem a conhece recalcula a referência. Vale, para quem calcular a referência, a mesma proteção da Emenda 1: ela circula só dentro do ambiente da plataforma, como número opaco, e o endereço, o assunto e o texto não vão à fila, às mensagens mortas, ao log nem a métrica.

## Emenda 5 (2027-01-01) — a referência do aviso de pré-análise sem conclusão

O aviso de pré-análise sem conclusão, do módulo de Seleção, tem a referência calculada com o tipo do aviso, a banca, a chamada, o fim do prazo, o momento (48 ou 24 horas) e a designação de quem recebe. A mesma situação não gera dois avisos, e a prorrogação gera novos. A quantidade de cadastros fica fora do cálculo. O texto não traz dado da pessoa candidata.

A designação é de uma pessoa, e a referência tem a mesma proteção descrita na Emenda 4. Como a rotina volta a montar o mesmo aviso a cada execução, o pedido que já existe, em qualquer situação, não é gravado de novo: o que falhou ou venceu sem entrega não se refaz.
