# Instalação dos perfis de operação

Na instalação do Uni+ em um ambiente novo, os perfis de operação (conjuntos de permissões que as unidades usam no dia
a dia) precisam existir antes de qualquer pedido de acesso. O roteiro `scripts/instalacao-dos-perfis-de-operacao.sh`
cria esses perfis pela API, no mesmo caminho da tela de perfis, e depois confere o que ficou em vigor. Serve à
homologação (com documento de teste) e à produção (com o documento real).

O roteiro **só cria perfis**. Ele não pede acesso, não aprova nada, não cria unidade e não acessa o banco de dados.
Roda só quando a liderança técnica autorizar e é executado por ela; em produção, só com ordem expressa dela.

## Quem executa e como entra

Executa um dos dois gestores de acessos instalados (têm a permissão `autorizacao:perfis:manter`). O roteiro não
recebe senha: o login é por código de dispositivo. Ele mostra um endereço e o gestor entra com a própria conta no
navegador. O token fica só na memória do processo e some ao fim.

Isso exige um cliente público no Keycloak do ambiente, só com o login por código de dispositivo ligado (sem fluxo do
navegador nem login por senha) e com o mapeador de audiência `uniplus`. O nome do cliente vai no parâmetro `KC_CLIENT_ID`.

## Parâmetros

Todos obrigatórios e sem valor padrão; chegam do cofre de segredos ou são informados por quem executa. Nada fica gravado
no roteiro nem no repositório.

| Parâmetro | O que é |
|---|---|
| `API_URL` | Endereço da API, em https |
| `KC_URL` | Endereço do Keycloak, em https |
| `KC_REALM` | Realm do Keycloak |
| `KC_CLIENT_ID` | Cliente público com o login por código de dispositivo |
| `DOCUMENTO_INSTITUIDOR` | Caminho do PDF que institui os perfis (só em `criar`); um só para todos, de até 10 MB |
| `PROTOCOLO_DO_DOCUMENTO` | Número do processo ou protocolo desse documento (só em `criar`) |

Opcional: `ARQUIVO_DOS_PERFIS` aponta outro arquivo de perfis, no formato de `scripts/perfis-de-operacao.json`.

## Etapa `criar`

1. Confere os perfis que já existem, sem gravar nada. Se algum não pode seguir, o roteiro para antes de gravar qualquer
   perfil e diz qual perfil e por quê.
2. Cria os perfis que faltam como versões pendentes, envia o documento e espera a confirmação.
3. Mostra, para cada perfil, a etapa que falta, se a proteção de dados também aprova, a situação do documento e o prazo.

| Situação do perfil | O que o roteiro faz |
|---|---|
| Não existe | cria |
| Em vigor, com as mesmas permissões | nada |
| Em vigor, com permissões diferentes | informa o que falta e o que sobra e para |
| Versão pendente igual, com documento | informa que aguarda aprovação e o prazo |
| Versão pendente igual, sem documento | envia o documento |
| Versão pendente com permissões diferentes | para |
| Última versão expirada | cria nova versão |
| Última versão recusada ou cancelada, desativado ou suspenso | para |

O alcance de cada perfil (instituição ou unidade) não é enviado: a API o deriva das permissões. Se o arquivo misturar
permissões dos dois alcances, a API recusa com `alcance_misto` e o roteiro para nesse erro. A API só valida as
permissões de um perfil novo ao criá-lo; por isso, se um perfil novo for recusado, os criados antes dele ficam criados,
e rodar `criar` de novo, depois de corrigir o arquivo, não duplica nenhum deles.

## Perfil que já está em vigor e muda de composição

O arquivo `scripts/perfis-de-operacao.json` não tem campo de versão: ele diz como cada perfil deve ficar, e a versão nasce na
API quando o perfil é criado ou alterado. Por isso o roteiro só cria perfis que faltam. Num ambiente em que o perfil já está em
vigor com outras permissões, o roteiro informa o que falta e o que sobra e para; a mudança entra como **versão nova** do perfil,
proposta pela tela de perfis (ou por `POST /api/autorizacao/perfis/{id}/versoes`) com o documento que a institui, e segue a
[ADR-0157](adrs/0157-perfis-de-acesso-versionados-e-aprovados.md):

| Mudança | O que acontece |
|---|---|
| Perfil só perde permissão (por exemplo, a «Equipe de inscrições» deixa de importar as notas do ENEM) | vale na hora para todas as concessões, sem aprovação, com motivo e aviso |
| Perfil ganha permissão pessoal, identificador ou sensível (por exemplo, o «Intercâmbio de dados com o INEP» ganha importar o retorno e consultar lotes e envios; a «Equipe de inscrições» ganha emitir o comprovante de inscrição; a «Banca de avaliação» ganha emitir o parecer sobre as inscrições na homologação das inscrições e na classificação; a «Análise dos convocados» ganha revelar o CPF completo da pessoa candidata) | outra pessoa da gestão de acessos aprova e, depois, o Representante do controlador; as concessões existentes só passam à versão nova por migração em lote, em até 72 horas, e quem não migrar perde o acesso |

Quem hoje importa as notas do ENEM pelo perfil «Equipe de inscrições» precisa receber o perfil «Intercâmbio de dados com o INEP»
antes de a versão sem essa permissão entrar em vigor, e continua dependendo de ser designado à banca que consulta o INEP.

Os perfis «Publicação de chamadas», «Conferência da lista de convocados», «Publicação de documentos da fase», «Manifestação de interesse na lista de espera», «Banca de avaliação», «Classificação das inscrições», «Análise dos convocados», «Indicação da banca dos convocados» e «Agenda das bancas» são perfis novos: o roteiro
`criar` os cria como os demais. Conceda a «Classificação das inscrições» na unidade responsável pela fase que publica o resultado da
classificação, que pode não ser a proprietária do processo.
Quem publica chamadas precisa dos três primeiros perfis, na unidade responsável pela fase: sem qualquer um deles, a publicação é recusada
e a resposta diz qual permissão falta. Quem só confere a lista recebe apenas o de conferência. Ele libera nome, CPF mascarado
e o pedido do FADA, que é dado sensível, e por isso o perfil e cada concessão dele exigem também a aprovação do Representante do controlador.
O perfil «Manifestação de interesse na lista de espera» se concede na unidade responsável pela fase organizada em chamadas, e só tem
permissões de dados públicos e internos: basta a aprovação de outra pessoa da gestão de acessos.
A «Banca de avaliação» e a «Classificação das inscrições» têm permissão pessoal e por isso também exigem a aprovação do Representante do controlador. Num ambiente em
que a «Banca de avaliação» já está em vigor só com a consulta das avaliações, a permissão para emitir o parecer sobre as inscrições na homologação das inscrições entra como versão nova, pelo caminho da tabela
acima.

A «Análise dos convocados» é o perfil de quem avalia os cadastros dos convocados e de quem conduz a banca: permite assumir os cadastros que a
banca da etapa recebeu, atribuí-los e redistribuí-los, com justificativa, e consultar a avaliação deles, só enquanto a pessoa está designada à
banca. A permissão de atribuir e redistribuir só vale para a presidência e a vice-presidência da banca e para quem substitui uma delas; quem
tem o perfil e outra função na banca continua sem poder fazê-lo. Cada banca cuida dos próprios cadastros: para passar os da pré-análise a
outra pessoa, o perfil vai à presidência e à vice-presidência da própria pré-análise, ou a quem as substitui, na unidade responsável pela fase
dela; a presidência da banca de análise não os redistribui. O perfil também permite, a quem tem designação vigente numa banca de
avaliação biopsicossocial, inclusive como suplente, consultar os convocados para essa avaliação, com o tipo de deficiência informado.
O perfil também permite, a quem está designado à banca, ver as sessões dela, com os nomes e os links, e, à presidência, à vice-presidência e a
quem as substitui, marcar e alterar as sessões e registrar a presença e a falta.
O perfil permite ainda revelar, um por vez, o CPF completo da pessoa candidata,
só do cadastro que a pessoa pode abrir. É como as bancas que não recebem o CPF no cadastro, a exemplo da heteroidentificação e da avaliação
biopsicossocial, chegam a ele; cada pedido fica registrado, sem o número. Essa permissão sozinha não abre a consulta das inscrições nem os demais documentos de
identificação. Somada, na mesma unidade, às permissões de outro perfil que consulte as inscrições e os identificadores, ela vale também para
revelar lá. Assumir e atribuir cadastros e consultar esses convocados são permissões sensíveis, e revelar o CPF é permissão de dado identificador; por isso o perfil
também exige a aprovação do Representante do controlador. Num ambiente em que a «Análise dos convocados» já está em vigor sem a permissão de
revelar ou a de consultar esses convocados, elas entram numa versão nova, pelo caminho da tabela acima.

A «Indicação da banca dos convocados» é o perfil de quem, na unidade que cuida das bancas, diz a que banca cada pessoa vai quando a
distribuição é manual. Conceda-o na unidade declarada na etapa para as bancas dela ou, sem declaração, na unidade responsável pela fase.
Quem o recebe vê o número da inscrição, o nome e a situação das pessoas convocadas de cada análise e, na avaliação biopsicossocial, o tipo de deficiência, com registro de cada acesso. A permissão é sensível, e por isso o perfil e cada
concessão exigem também a aprovação do Representante do controlador. Quem solicita e quem aprova avaliam se a pessoa tem outros perfis ou
integra banca.

A «Agenda das bancas» é o perfil de quem, na unidade que cuida das bancas, marca e altera as sessões sem conduzir a banca. Conceda-o na
mesma unidade da indicação. Quem o recebe vê, de cada pessoa, o número da inscrição, o nome, o Gmail que recebe o convite, o curso, o local
de oferta, a modalidade e o tipo de deficiência, para escolher a data, o lugar e o apoio. Não vê documentos, laudos nem os links das salas.
As duas permissões são sensíveis, e por isso o perfil e cada concessão exigem também a aprovação do Representante do controlador.
A permissão de ver dados sensíveis não abre outra consulta sozinha; somada, na mesma unidade, a um perfil que consulte inscrições,
classificação ou resultado, mostra os dados sensíveis também ali. Quem solicita e quem aprova avaliam que outros perfis a pessoa tem.

O perfil «Julgamento de recursos» também é novo, com alcance de unidade, e o roteiro `criar` o cria como os demais. Ele reúne julgar
e presidir o julgamento dos recursos: quem conduz o julgamento é decidido pela designação na banca, não pelo perfil. Conduzem a
presidência e a vice-presidência, inclusive por substituto, e o vice não depende de substituição registrada. Julgar é de dado
pessoal sensível, e presidir, de dado pessoal, então o Representante do controlador também aprova. A aprovação precisa estar feita antes do primeiro julgamento de
recursos, para a banca de recurso ter o acesso.

## Aprovação pela tela

As versões pendentes entram em vigor quando o outro gestor de acessos as aprova pela tela de perfis. Nos perfis com
permissão de dado pessoal, identificador ou sensível, o Representante do controlador também aprova. A versão pendente
expira em 15 dias; se expirar, rodar `criar` de novo cria uma nova versão.

## Etapa `conferir`

Depois das aprovações, confere cada perfil com o arquivo: o alcance (`escopo` em `GET /api/autorizacao/perfis-para-pedido`,
com o mesmo código do contrato, `INSTITUICAO` ou `UNIDADE`) e as permissões em vigor (`GET /api/autorizacao/perfis/{id}`).
Antes da aprovação o perfil não aparece na lista para pedido, e o roteiro orienta aguardar.

Saída: `0` tudo conforme; `1` há diferença; `2` há perfil ainda aguardando a aprovação.
