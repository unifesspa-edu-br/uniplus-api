---
status: "accepted"
date: "2026-12-26"
decision-makers:
  - "Tech Lead"
consulted:
  - "Arquiteto sênior"
informed:
  - "Equipe Seleção"
  - "Equipe Configuração"
---

# ADR-0198: O vínculo ativo de graduação é consultado pelo servidor e guardado por chamada

## Contexto e enunciado do problema

Quando o edital exigir, na habilitação, o requerimento de cancelamento de vínculo ativo de graduação na Unifesspa, o documento só pode ser pedido a quem tem esse vínculo ([api#3964](https://github.com/unifesspa-edu-br/uniplus-api/issues/3964)).

A pessoa convocada precisa saber, ao abrir a habilitação, se o documento é exigido dela. A unidade precisa ver quem tem vínculo na lista que confere antes de publicar a chamada e na da confirmação de interesse, quando a pessoa não está conectada.

A resposta da própria pessoa não basta, porque ela pode não saber que o vínculo antigo continua ativo, e a importação dos aprovados no SIGAA recusa quem o tem. A cópia diária dos vínculos que o módulo Discentes mantém também não serve, porque pode estar desatualizada no dia da habilitação.

A [ADR-0130](0130-integracao-com-o-sigaa-por-consulta-http-paginada.md) pede uma ADR específica para cada integração, e a [ADR-0116](0116-origem-ponto-resolucao-binding-fato-valor-dominio.md) reservou a origem Integração e, na emenda de 2026-12-22, admitiu cadastrar o dado antes desta consulta.

## Drivers da decisão

- O documento é pedido a quem tem o vínculo, e só a quem tem.
- A condição é do edital: muda de um processo para outro e não pode virar regra fixa no código.
- A falta de resposta da API acadêmica não pode dispensar ninguém da exigência.
- Publicar e retificar um edital não podem depender de outro sistema estar no ar.
- O resultado usado na habilitação é um só para a chamada inteira.
- A consulta usa dado pessoal: a resposta traz o mínimo, o CPF consultado nunca vem de quem faz o pedido, e nem ele nem a credencial são guardados.

## Opções consideradas

- Dado do catálogo com origem Integração, consultado pelo servidor e guardado por chamada
- Consulta com o token da própria pessoa, quando ela abre a habilitação
- Consulta geral de discentes por CPF
- Guardar o vínculo de todos os interessados
- Campo próprio na exigência de documento
- Pergunta à pessoa no formulário
- Consulta na leitura da lista ou do formulário
- Consulta só no envio

## Resultado da decisão

**Escolhida:** "Dado do catálogo com origem Integração, consultado pelo servidor e guardado por chamada", porque aproveita a condição que a exigência de documento já tem, mantém a regra no edital e atende com uma só consulta à habilitação e às listas que a unidade confere.

O vínculo é o dado de sistema `VINCULO_ATIVO_GRADUACAO_UNIFESSPA`, de sim ou não, conhecido na fase de habilitação. A condição da exigência de documento passa a aceitar dado de origem Integração.

A Seleção consulta a API acadêmica com o cliente de serviço do Uni+, numa rota que recebe os CPFs no corpo e responde só sim ou não. Consulta a pessoa convocada ainda sem resultado, quando ela abre a habilitação, e os convocados da chamada publicada, quando a unidade da fase pede. Guarda o resultado e o instante por inscrição e chamada, sem o CPF. Só consulta processo cujo edital cita o dado.

O comprovante de cada envio guarda uma cópia da resposta que aquele envio usou, com o resultado e o instante da consulta, coberta pelo código de integridade. Sem resposta na leitura feita pelo envio, o comprovante registra «não verificado até o envio», mesmo que ela chegue depois. O comprovante nunca é completado com a resposta guardada para a chamada.

A mesma consulta atende a lista que a unidade confere antes de publicar a chamada, um curso por vez, e a da confirmação de interesse, uma página por vez. Nessas listas o resultado é consultado na hora e exibido, mas não é guardado; só o da convocação é guardado, por chamada. Sem resposta, a pessoa aparece como «Ainda não verificado», e a publicação não é impedida.

Publicada a chamada, a unidade da fase pode verificar os convocados ainda sem resultado. A verificação usa a mesma consulta, a mesma tabela e a permissão de consultar os convocados, na unidade responsável pela fase, e informa só quantos foram verificados e quantos seguem pendentes, nunca quantos têm vínculo. Vale desde a publicação, mesmo antes de o prazo de envio abrir, até o fim dele. Cada pedido consulta um grupo de até 500 pessoas, registra antes o acesso a cada inscrição e guarda a resposta; a tela repete o pedido enquanto houver pendentes.

O resultado vem somente do sistema acadêmico; não há registro manual. Admiti-lo exige emenda que defina origem, autoria e correção. O resultado guardado serve à habilitação e não dispensa nova consulta antes do envio dos novos estudantes ao SIGAA.

Sem resposta, a situação é «não verificado», nunca «sem vínculo»: não impede publicar a chamada, mas impede concluir o envio da habilitação quando depende dela um documento obrigatório que ainda falta. Publicar e retificar não consultam.

As duas verificações, a da pessoa e a da unidade, leem o prazo de envio sem travar o processo, como exceção à Emenda 2 da [ADR-0187](0187-cada-convocacao-tem-a-propria-habilitacao.md). A trava exige transação aberta, e nenhuma delas a mantém enquanto espera a API acadêmica ([ADR-0003](0003-wolverine-como-backbone-cqrs.md), emenda de 2026-12-23). A exceção não muda o resultado guardado, que não depende do prazo: no instante de uma prorrogação, quem pede pode receber a recusa por prazo encerrado, e basta pedir de novo. O envio do formulário continua travando o processo.

Sem o endereço da API acadêmica configurado, a consulta fica desligada e a situação é «não verificado».

## Consequências

### Positivas

- O edital decide se pede o documento, com a mesma condição usada nas demais exigências.
- O documento publicado guarda de onde o dado vem, e a decisão usa a versão publicada, não o cadastro atual.
- A pessoa vê a exigência antes de enviar.
- Há um só resultado guardado por inscrição e chamada, e a habilitação inteira o usa.
- Com o resultado já guardado, a habilitação não depende de a API acadêmica estar no ar.
- A rota responde o mínimo e só aceita a conta do Uni+, e o Uni+ nunca recebe de fora o CPF a consultar.

### Negativas

- Sem resultado guardado e com a API acadêmica fora do ar, a pessoa não conclui o envio da habilitação quando depende do resultado um documento obrigatório que ainda falta.
- O resultado é o do dia da consulta, mesmo que ela ocorra antes de o prazo abrir, e vale para a chamada inteira, mesmo que a pessoa cancele o vínculo depois. O vínculo que surgir depois da consulta só aparece na importação dos aprovados no SIGAA.
- O dado não pode ser citado em formulário nem em critério de desempate.

### Neutras

- Quais situações do SIGAA contam como vínculo ativo é regra da API acadêmica, não do Uni+.
- O vínculo com outra instituição continua a ser pergunta do formulário, com a sua própria exigência.

## Confirmação

- Teste de unidade: a exigência da habilitação que cita o dado é aceita, a de fase anterior é recusada, e o desempate e o campo de formulário continuam a recusar o dado.
- Teste de unidade: sem o valor, a exigência aguarda o dado e nunca é dispensada.
- Teste de unidade: a versão publicada, lida de volta, mantém a origem Integração.
- Teste de arquitetura: só o serviço comum da consulta usa o cliente da API acadêmica.
- Teste de integração: publicar e retificar não fazem chamada nenhuma à API acadêmica.

## Prós e contras das opções

### Dado do catálogo com origem Integração, consultado pelo servidor e guardado por chamada

- Bom, porque a exigência, a publicação e a avaliação dos documentos já tratam a condição sobre um dado.
- Bom, porque funciona antes da convocação, sem a pessoa conectada.
- Ruim, porque o dado precisa ter a proteção aprovada antes de o edital o citar.

### Consulta com o token da própria pessoa

- Bom, porque cada pessoa só consulta a si mesma.
- Ruim, porque não atende às listas, vistas quando a pessoa não está conectada, e deixaria dois resultados que podem divergir.

### Consulta geral de discentes por CPF

- Bom, porque a rota já existe.
- Ruim, porque devolve dados pessoais que não são necessários e deixa de fora quem não tem matrícula ou curso gravado.

### Guardar o vínculo de todos os interessados

- Bom, porque evitaria consultar de novo a cada página aberta.
- Ruim, porque mantém dado pessoal de quem pode nunca ser convocado e permite à habilitação usar resultado antigo.

### Campo próprio na exigência de documento

- Bom, porque diria no próprio documento que há uma consulta.
- Ruim, porque repete o que a condição já faz e muda o formato da configuração do processo.

### Pergunta à pessoa no formulário

- Bom, porque não depende de outro sistema.
- Ruim, porque a resposta pode estar errada, e o erro só apareceria na importação dos aprovados.

### Consulta na leitura da lista ou do formulário

- Bom, porque dispensa uma rota própria.
- Ruim, porque a leitura passaria a gravar e a esperar outro sistema.

### Consulta só no envio

- Bom, porque consulta uma única vez.
- Ruim, porque a pessoa descobriria a exigência no último momento, e a unidade não a veria nas listas.

## Mais informações

- [ADR-0116](0116-origem-ponto-resolucao-binding-fato-valor-dominio.md): origem e ponto de resolução do dado do candidato.
- [ADR-0130](0130-integracao-com-o-sigaa-por-consulta-http-paginada.md): integração com o SIGAA por consulta HTTP.
- [ADR-0136](0136-catalogo-de-fatos-do-candidato-administravel.md): catálogo de dados do candidato.
- [ADR-0153](0153-projecao-por-protecao.md): aprovação da proteção do dado.
- [ADR-0187](0187-cada-convocacao-tem-a-propria-habilitacao.md): cada convocação tem a própria habilitação.
- [ADR-0194](0194-consulta-restrita-de-conta-pelo-cpf-para-designar-na-banca.md): CPF só no corpo do pedido, fora dos registros técnicos.
- UNI-REQ-0084 e UNI-REQ-0089: fontes da condição da exigência e do formulário.
