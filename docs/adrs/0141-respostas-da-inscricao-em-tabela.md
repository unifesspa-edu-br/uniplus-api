---
status: "proposed"
date: "2026-11-29"
decision-makers:
  - "Tech Lead"
consulted:
  - "CEPS (dono do processo)"
  - "Administração do banco de dados"
informed:
  - "Equipe Seleção"
  - "Equipe Frontend"
---

# ADR-0141: Respostas e documentos da pessoa candidata em todas as fases, com um valor vigente por dado, ligado ao preenchimento, e histórico só de inserção

> **Emendada em 2026-12-06** (Emenda 1, no fim deste documento) quanto à correção pelo recurso.
>
> **Emendada em 2026-12-13** (Emenda 3, no fim deste documento) quanto à conclusão da fase pela inscrição.
>
> **Emendada pela [ADR-0187](0187-cada-convocacao-tem-a-propria-habilitacao.md)** quanto à unicidade e à versão do preenchimento de formulário de fase organizada em chamadas. Os valores e documentos vigentes continuam por inscrição.

## Contexto e enunciado do problema

A pessoa candidata responde formulários em várias fases: inscrição, habilitação, recurso e outros que o processo configura (ADR-0171). A classificação e as bancas filtram pessoas por dado e valor. Dentro do prazo de cada formulário, a pessoa pode alterar o que enviou numa correção pendente, separada do enviado, que só vale quando ela envia de novo. A alteração pode acrescentar ou retirar pessoa da família e trocar ou retirar documento. Quando o prazo termina, os documentos passam a ser apresentados e seguem a guarda legal. Depois disso, só o pedido de correção, o reenvio pedido e a correção pelo recurso mudam algo. Cada mudança precisa de prova de quem a fez.

Hoje a gravação apaga todas as linhas da inscrição que não vieram no envio (`SincronizacaoDasLinhasDaInscricao`), e nada diz de que formulário veio cada valor. As tabelas de respostas ficam vazias até a abertura das inscrições; a estrutura entra na migration `Inicial`, gerada de novo antes de 02/12/2026 (ADR-0170).

## Drivers da decisão

- Consulta entre pessoas por dado e valor, com índice, sem filtro de vigente.
- Uma forma de resposta para todas as fases, sem fase fixa no banco.
- Cada valor diz de que preenchimento veio: formulário, fase, versão, motivo e quem.
- Prova de toda mudança feita depois do primeiro envio; sem a prova, a mudança não acontece.
- O enviado e o comprovante nunca ficam inválidos: só um novo envio completo os muda.
- Menos dado pessoal guardado: o que a pessoa remove dentro do prazo sai de vez.
- Guarda legal do documento apresentado (UNI-REQ-0131).
- Número de documento cifrado em repouso (ADR-0121).
- A tabela de registro não pode afetar o desempenho da aplicação.

## Opções consideradas

- Dicionário em jsonb na inscrição.
- Tabelas de respostas por fase.
- Valores substituídos marcados na própria tabela de respostas.
- Event sourcing.
- Histórico enviado pelo Kafka a outra aplicação.
- Um valor vigente por dado, mais tabelas de histórico só de inserção no próprio banco.

## Resultado da decisão

**Escolhida:** um valor vigente por dado, ligado ao preenchimento, com tabelas de histórico só de inserção no próprio banco, sem chave estrangeira para não afetar o desempenho da aplicação.

### Inscrição e preenchimento

- A inscrição é a participação da pessoa no processo e é a dona de todas as respostas, em todas as fases.
- Cada preenchimento registra:
  - o formulário, obrigatório quando o motivo é `FORMULARIO`;
  - a fase do ato (no pedido de correção, a fase de quem pediu);
  - a versão da configuração;
  - o motivo: `FORMULARIO`, `CORRECAO_PEDIDA`, `CORRECAO_PELO_RECURSO`, `REENVIO_PEDIDO` ou `IMPORTACAO`;
  - o recurso e o pedido, opcionais;
  - a situação: `RASCUNHO` ou `ENVIADO`;
  - quem enviou e quando.
- Há um preenchimento de motivo `FORMULARIO` por inscrição, formulário e recurso.

### Valor vigente

- Cada valor, endereço, pessoa da família, aceite de termo e documento aponta o preenchimento da última mudança.
- O valor vigente é único por inscrição, dado, ocorrência, posição e recurso.
- A classificação e as bancas leem a tabela sem filtro.

### Regra de gravação

- Gravar um formulário só mexe nos dados que esse formulário produz na versão (ADR-0171), nunca nos de outro.
- Exceção: a correção autorizada (pedida ou pelo recurso).
  - Ela acha a linha vigente do dado corrigido pela chave única, sem o preenchimento na chave.
  - Grava o valor novo e troca o preenchimento da linha pelo da correção.
  - O valor e o preenchimento anteriores ficam no histórico.

### Dados calculados

- São gravados como respostas de origem `CALCULADA`, com a data de referência usada (ADR-0181).
- Só são calculados de novo quando uma resposta de que dependem muda, pelo novo envio da correção pendente ou por correção, e sempre com a data de referência gravada. Para a idade e a maioridade, essa resposta é a data de nascimento (ADR-0181); a retificação da data de referência e a passagem do tempo não recalculam nada.

### Histórico das respostas

- Só inserção. Os identificadores ficam como valores, sem chave estrangeira: inscrição, preenchimento, ocorrência, grupo, membro e recurso. Guarda também a fase do ato.
- Cada linha tem a operação `GRAVADO` ou `REMOVIDO` e o valor gravado:
  - em jsonb;
  - ou os bytes cifrados copiados da resposta, de modo que o número de documento nunca fica em claro.
- Registra a autoria (pessoa candidata, servidor ou sistema), a conta de quem fez quando houver (o identificador da conta no login, texto de até 255 caracteres), e quando.
- Começa no primeiro envio de cada formulário; o rascunho não entra.
- Grava só quando o valor mudou; a comparação é feita em claro, antes de cifrar.

### Documentos

- Há um documento vigente por inscrição, recurso, exigência e pessoa da família.
- O documento aponta a pessoa da família por chave estrangeira composta (inscrição, grupo e pessoa), que **não apaga em cascata**: quem remove a pessoa remove antes os documentos dela.
- O arquivo tem situação. O arquivo apresentado que sai do enviado tem duas:
  - `SUBSTITUIDO`, quando outro arquivo entrou no lugar (troca por correção autorizada ou pelo novo envio num prazo reaberto por retificação);
  - `RETIRADO`, quando saiu sem outro no lugar (retirada do documento ou da pessoa da família, num prazo reaberto).
- Os dois ficam guardados, com `apresentado_em`, solto do documento, com cópias da exigência, do recurso, do grupo e do membro, sem chave estrangeira. O documento enviado só tem arquivos que valem, e a pessoa da família e o documento enviado podem ser apagados.
- A marca `constou_de_envio` sai.
- O arquivo aponta para o documento enviado ou para o documento de uma correção pendente, exatamente um dos dois; o `SUBSTITUIDO` e o `RETIRADO` não apontam para nenhum. O banco confere.

### Correção pendente

- Depois do primeiro envio, o que a pessoa altera fica numa correção pendente, uma por preenchimento enviado.
- O estado editado fica num conteúdo cifrado único: respostas, pessoas da família, aceites, opções e a lista de arquivos retirados. A alteração nunca é lida por valor nem por outra pessoa, por isso não tem colunas por dado.
- O arquivo novo fica ligado ao documento da alteração, na mesma tabela de arquivos e com a mesma verificação de hoje. A pessoa da família nova é identificada pela chave do formulário, porque ainda não existe no enviado.
- A retirada de um arquivo enviado fica só como marca na alteração.
- O enviado, os documentos e o comprovante não são tocados.

### Novo envio

- Passa pelas mesmas conferências do envio (UNI-REQ-0028), sobre o conjunto que resultaria: os arquivos enviados que não foram retirados, mais os arquivos da alteração já verificados.
- Recusado, nada muda: o envio anterior continua valendo e a alteração continua, para a pessoa corrigir.
- Aceito, tudo é aplicado numa transação só:
  - as respostas, os endereços e os aceites que mudaram são gravados como valor vigente, com histórico;
  - pessoa da família retirada: os arquivos dela já apresentados (só em prazo reaberto) ficam `RETIRADO`, soltos e guardados; os outros são apagados de vez, com histórico, e vão para a limpeza. Depois saem os documentos, as respostas e a pessoa;
  - a pessoa da família nova entra no enviado;
  - o arquivo novo passa ao documento enviado da mesma exigência e da mesma pessoa, com `ENVIADO` no histórico;
  - arquivo retirado: se ainda não foi apresentado, é apagado, com `REMOVIDO` no histórico, ou `SUBSTITUIDO` se outro entrou no lugar, e vai para a limpeza. Se já foi apresentado, o que só acontece em prazo reaberto por retificação, não é apagado: passa a `SUBSTITUIDO`, se outro entrou no lugar, ou a `RETIRADO`, se não entrou, solto do documento, com cópias da exigência, do recurso, do grupo e do membro, sem chave estrangeira; o histórico registra `SUBSTITUIDO` ou `REMOVIDO`;
  - os dados calculados cuja resposta de origem mudou são calculados de novo, com a data de referência gravada (ADR-0181);
  - sai um comprovante novo;
  - a alteração é apagada, salvo quando tem arquivo de documento não obrigatório ainda em verificação: nesse caso a alteração continua, só com esses arquivos, e eles contam no envio seguinte (UNI-REQ-0030).
- No primeiro envio, o arquivo do rascunho em verificação passa para uma correção pendente criada pelo envio. O documento obrigatório continua esperando a verificação (UNI-REQ-0028).
- Se o histórico falha, nada muda.
- A concorrência usa a revisão da inscrição, como hoje (ADR-0119).
- O comprovante anterior não recebe marca gravada, porque os comprovantes não mudam depois de emitidos (UNI-REQ-0029). Vale o último emitido, e os anteriores aparecem como substituídos, por cálculo.

### Descarte ou fim do prazo sem novo envio

- A pessoa candidata pode descartar a alteração até o encerramento do processo seletivo. No descarte, ela é apagada de vez, como o descarte do rascunho, sem histórico; os documentos e os arquivos dela saem junto, e os arquivos são agendados na limpeza antes de apagar.
- Por decisão do líder técnico de 01/12/2026, o fim do prazo mantém guardados a correção pendente e seus arquivos. Se o prazo for reaberto por retificação, a correção volta a valer para a pessoa continuar. Ela também é apagada no novo envio aceito, ressalvada a permanência dos arquivos em verificação, ou no encerramento do processo seletivo.
- Vale o último envio.

### Antes do primeiro envio

- O rascunho fica nas próprias tabelas do preenchimento, e a remoção e o descarte são físicos e sem histórico, como hoje.

### Documento apresentado

- No fim do prazo do formulário que a exigência cita, o documento vigente passa a apresentado, pelo encerramento do prazo (abaixo). O prazo é lido da versão atual do processo. A exigência e o formulário vêm da versão registrada no preenchimento enviado daquele formulário: a do primeiro envio dele, que no formulário de fase posterior pode ser mais nova que a da inscrição (UNI-REQ-0212).
- Só conta arquivo de um envio, e o envio espera a verificação dos obrigatórios.
- Depois de apresentado, o arquivo nunca é apagado pela pessoa nem pela limpeza; segue a guarda legal.
- A retificação que reabre o prazo não desfaz a apresentação: no prazo reaberto, o novo envio deixa o arquivo apresentado que saiu como `SUBSTITUIDO` ou `RETIRADO`, solto e guardado, sem apagá-lo.
- No pedido de correção e no reenvio pedido, o arquivo anterior passa a `SUBSTITUIDO`, solto, e o arquivo novo é apresentado no envio da correção.
<!-- Item substituído pela Emenda 1 (2026-12-06), no fim deste documento: o arquivo reenviado pelo recurso e deferido vale no lugar do apresentado na fase. -->
- A correção pelo recurso não substitui o documento da fase: o documento do recurso pertence ao recurso, e o apresentado na fase continua valendo, sem mudar de situação.

### Encerramento do prazo

- Não há gatilho de horário. Uma rotina de minuto em minuto, no padrão da reconciliação da verificação que já existe, acha os preenchimentos enviados cujo prazo, lido da versão atual do processo, já passou e ainda não foi encerrado neles (`prazo_encerrado_no_fim` diferente desse fim).
- Por decisão do líder técnico de 01/12/2026, para cada preenchimento, numa transação que disputa a `revisao` da inscrição (ADR-0119), a rotina grava `apresentado_em` com o fim do prazo nos arquivos verificados cujo SHA-256 consta do item do último comprovante identificado por exigência e pessoa. Um instante já gravado permanece. Em seguida, grava `prazo_encerrado_no_fim`.
- A rotina mantém os demais arquivos e a correção pendente como estão, sem agendar limpeza nem gravar histórico.
- O encerramento e o novo envio da mesma inscrição disputam a `revisao`: um vence, e o outro tenta de novo. Depois do fim, o novo envio é recusado pelo prazo, mesmo com a rotina atrasada.
- A rotina pode ser repetida sem efeito novo. Não há estado fora do banco: depois de uma falha, a seguinte acha os preenchimentos ainda não encerrados e continua de onde a anterior parou.
- A retificação que muda um prazo já vencido é recusada enquanto ele não estiver encerrado em todas as inscrições.
- O banco recusa apagar arquivo com `apresentado_em` enquanto a inscrição existe; só o expurgo o apaga. É a última proteção se alguma ordem falhar.

### Arquivo que deixou de ser exigido

- Por decisão do líder técnico de 01/12/2026, o fim do prazo mantém o arquivo como está, mesmo quando a exigência deixou de se aplicar. Ele pode voltar a contar em um novo envio se a exigência voltar a se aplicar.

### Histórico dos documentos

- Só inserção, sem chave estrangeira.
- Operações: `ENVIADO`, `SUBSTITUIDO`, `REMOVIDO` e `ARQUIVO_ELIMINADO`.
- Guarda:
  - a inscrição, o preenchimento e a fase;
  - o documento, o arquivo, a exigência, o tipo e o nome do documento na exigência;
  - a ocorrência, o grupo, o membro e o recurso;
  - o formato, o tamanho e o resumo de conferência (SHA-256);
  - a autoria, quem e quando.
- Não guarda o conteúdo nem o nome original do arquivo, que a API não recebe.

### Proteção dos históricos

- O banco recusa alterar, apagar e esvaziar os históricos para todos.
- O tratamento dos históricos no expurgo será definido em issue própria.

### Gravação na mesma transação

- Os históricos são gravados na mesma transação da operação, com um índice cada (inscrição e data).
- Não há evento nem Kafka para eles.

### Uso de jsonb

- jsonb fica reservado ao que é congelado: a versão publicada, os comprovantes e o valor guardado no histórico.

## Consequências

### Positivas

- Todas as fases usam a mesma estrutura, sem tabela por fase.
- As consultas de classificação e das bancas não filtram vigente.
- Toda mudança depois do primeiro envio tem prova de quem a fez, quando e o quê.
- O que a pessoa remove dentro do prazo sai de vez do banco e do armazenamento.
- O comprovante sempre corresponde ao que está gravado.
- O documento apresentado fica guardado pelo marco gravado, mesmo depois de retificação ou correção.
- Motivos, tabelas do recurso e do pedido e fluxos de correção entram depois só com acréscimos.

### Negativas

- Ler uma pessoa remonta respostas de vários preenchimentos.
- O banco não confere a ligação do histórico com a inscrição; o caminho único de gravação a garante, e o teste a confere.
- O fim do prazo depende de uma rotina de minuto em minuto, e a retificação que muda um prazo vencido espera o encerramento em todas as inscrições.
- O arquivo solto guarda cópias da exigência e da pessoa, sem chave estrangeira; o caminho único de gravação as garante.
- Toda operação que muda dado enviado grava também o histórico.
- A correção pendente é lida e gravada inteira, decifrada a cada abertura.
- A tabela de arquivos passa a apontar para o documento enviado ou para o da alteração.

### Neutras

- O histórico é classificado como sensível e só será lido com permissão efetiva, em issue própria (ADR-0081, ADR-0153).

## Confirmação

- Integração: gravar a habilitação não muda nem apaga resposta da inscrição.
- Integração: dois termos de ordem 1 em formulários diferentes e duas justificativas de recursos diferentes, com o mesmo código, são aceitos.
- Integração: o documento de pessoa da família não gravada é recusado.
- Integração: o banco recusa apagar pessoa da família com documento.
- Integração: alterar depois do envio não muda o enviado, os documentos nem o comprovante.
- Integração: o novo envio com documento obrigatório faltando é recusado, e o anterior continua valendo.
- Integração: no prazo reaberto, retirar a pessoa da família com documento apresentado apaga a pessoa e o documento enviado. O arquivo apresentado fica `RETIRADO`, solto e achável pela exigência e pelo membro.
- Integração: o novo envio completo, numa transação só, apaga a pessoa da família retirada, com os documentos e os arquivos dela ainda não apresentados (os já apresentados ficam `RETIRADO`), grava o histórico com autoria da pessoa candidata e emite comprovante novo.
- Integração: se o histórico falha no novo envio, nada muda.
- Integração: o descarte apaga a alteração e os arquivos dela sem histórico; o fim do prazo os mantém guardados.
- Banco: o arquivo que aponta para os dois documentos é recusado; o que não aponta para nenhum só é aceito como `SUBSTITUIDO` ou `RETIRADO`, com `apresentado_em` e a exigência preenchidos.
- Banco: apagar arquivo com `apresentado_em` é recusado enquanto a inscrição existe.
- Integração: depois do prazo, troca e remoção são recusadas.
- Integração: o arquivo não obrigatório em verificação no envio fica na correção pendente, não consta do comprovante e só conta no envio seguinte; se o prazo termina antes, continua guardado.
- Integração: a exigência acrescentada por retificação antes do primeiro envio da habilitação vale para quem envia depois e entra na marcação do fim do prazo.
- Integração: no fim do prazo, a correção pendente e os arquivos cujo documento não consta do último comprovante permanecem intactos; os arquivos verificados cujos códigos constam dos itens correspondentes recebem `apresentado_em`.
- Integração: prazo reaberto, novo envio que faz a exigência de um arquivo apresentado deixar de se aplicar e novo encerramento: o arquivo permanece como estava, e o encerramento termina sem erro.
- Integração: a prorrogação antes do fim adia a marcação; a reabertura depois do fim deixa o anterior `SUBSTITUIDO` e guardado.
- Integração: com a rotina atrasada, o novo envio depois do fim é recusado e nada é apagado. Quando a rotina roda, `apresentado_em` recebe o instante do fim.
- Integração com duas conexões: o encerramento e o novo envio da mesma inscrição ao mesmo tempo. Um vence pela `revisao`, e nenhum arquivo apresentado é apagado.
- Integração: duas execuções da rotina ao mesmo tempo não duplicam histórico nem marcação.
- Integração: a rotina interrompida no meio continua na execução seguinte sem repetir o que já fez.
- Integração: a retificação que muda um prazo vencido ainda não encerrado é recusada. Depois do encerramento, é aceita.
- Integração: a correção de uma resposta troca o preenchimento da linha, e o histórico guarda o valor e o preenchimento anteriores.
- Integração: o número de documento trocado fica cifrado no histórico, nunca em claro.
- Banco: alterar e esvaziar o histórico são recusados; apagar com a inscrição existindo é recusado; `apresentado_em` não muda depois de gravado.
- Integração: o descarte do rascunho é físico e não grava histórico.

## Prós e contras das opções

- **jsonb na inscrição:** simples de gravar; ruim para consulta por valor, para a cifra campo a campo e para o histórico.
- **Tabelas por fase:** cada fase isolada; ruim porque a fase é configuração e cada fase nova pediria tabela nova.
- **Substituídos na mesma tabela:** tudo num lugar; ruim porque toda consulta precisa filtrar o vigente, e esquecer o filtro mistura valores.
- **Event sourcing:** histórico completo; ruim pela infraestrutura nova e porque o registro não se apaga no expurgo.
- **Histórico pelo Kafka:** tira o registro do banco; ruim porque não há consumidor nem destino, o Kafka não apaga o registro de uma inscrição, e a entrega garantida custa no banco o mesmo que a tabela.
- **Vigente mais histórico no banco:** consulta sem filtro e prova na mesma transação; custa uma inserção por valor mudado.

## Mais informações

- ADR-0063, 0081, 0119, 0121, 0124, 0136, 0138, 0153, 0170, 0171 e 0181.
- O código, as telas e as mensagens usam o termo correção pendente do UNI-REQ-0165.
- UNI-REQ-0028, 0029, 0084, 0131, 0132, 0144, 0146, 0165, 0168 e 0169; os textos da 0132, 0165, 0168 e 0169 foram ajustados em 29/11/2026.

## Esboço das tabelas

```text
preenchimentos_do_formulario (nova; parte 1)
  id; inscricao_id FK cascata; formulario_codigo NULL (CHECK: obrigatório se motivo = FORMULARIO)
  fase_chave varchar(64); versao_configuracao_id; motivo; recurso_id NULL; pedido_id NULL
  situacao (RASCUNHO, ENVIADO); enviado_em; enviado_por varchar(255); prazo_encerrado_no_fim timestamptz NULL
  UNIQUE (inscricao_id, formulario_codigo, recurso_id) NULLS NOT DISTINCT WHERE motivo = 'FORMULARIO'

respostas_da_inscricao (parte 1)
  + preenchimento_id NOT NULL FK; + recurso_id NULL; + data_de_referencia date NULL (só em CALCULADA)
  UNIQUE (inscricao_id, ocorrencia_id, codigo_do_dado, posicao, recurso_id) NULLS NOT DISTINCT
enderecos_da_inscricao (parte 1)
  + preenchimento_id; + recurso_id; UNIQUE (inscricao_id, ocorrencia_id, codigo_do_dado, recurso_id) NULLS NOT DISTINCT
grupos_da_inscricao (parte 1): + preenchimento_id; único (inscricao_id, grupo_codigo, membro_id) como hoje
aceites_da_inscricao (parte 1): + preenchimento_id; sai formulario_codigo; UNIQUE (preenchimento_id, ordem)
apresentacoes_de_documento (parte 1)
  + preenchimento_id; + recurso_id; + tipo_documento_codigo; - ocorrencia_id texto; + grupo_codigo NULL, membro_id NULL (CHECK: os dois ou nenhum)
  FK (inscricao_id, grupo_codigo, membro_id) -> grupos_da_inscricao NO ACTION
  UNIQUE (inscricao_id, recurso_id, exigencia_id, grupo_codigo, membro_id) NULLS NOT DISTINCT
correcoes_pendentes_inscricao (nova; parte 1)
  id; inscricao_id FK cascata; preenchimento_id FK (o enviado que ela altera); UNIQUE (preenchimento_id)
  conteudo_cifrado bytea NOT NULL   -- respostas, pessoas da família, aceites, opções, arquivos retirados
  created_at, updated_at
apresentacoes_correcao (nova; parte 1)
  id; correcao_pendente_id FK cascata; exigencia_id; membro_id text NULL; nome_do_documento
  UNIQUE (correcao_pendente_id, exigencia_id, membro_id) NULLS NOT DISTINCT
arquivos_da_apresentacao (parte 1)
  apresentacao_id passa a NULL; + apresentacao_correcao_id NULL FK cascata
  + exigencia_id uuid NULL, recurso_id uuid NULL, grupo_codigo varchar NULL, membro_id text NULL (sem FK)
    (preenchidos só quando o arquivo fica SUBSTITUIDO ou RETIRADO)
  - constou_de_envio; + apresentado_em timestamptz NULL (não muda depois de gravado)
  situação + SUBSTITUIDO + RETIRADO
  CHECK: SUBSTITUIDO ou RETIRADO -> os dois apontamentos vazios, apresentado_em e exigencia_id preenchidos;
         outras situações -> num_nonnulls(apresentacao_id, apresentacao_correcao_id) = 1

historicos_das_respostas (nova; parte 2; sem FK)
  id; inscricao_id, preenchimento_id, ocorrencia_id, grupo_codigo, membro_id, recurso_id (valores)
  fase_chave text; dado_codigo, posicao, operacao (GRAVADO, REMOVIDO), origem, tipo
  valor_json jsonb NULL | valor_cifrado bytea NULL (GRAVADO: exatamente um; REMOVIDO: nenhum)
  autoria (PESSOA_CANDIDATA, SERVIDOR, SISTEMA), conta varchar(255) NULL (obrigatória para pessoa candidata ou servidor), registrado_em
  INDEX (inscricao_id, registrado_em)
historicos_dos_documentos (nova; parte 2; sem FK)
  id; inscricao_id, preenchimento_id, documento_id, arquivo_id, exigencia_id, ocorrencia_id, grupo_codigo, membro_id, recurso_id
  fase_chave text; operacao (ENVIADO, SUBSTITUIDO, REMOVIDO, ARQUIVO_ELIMINADO); tipo_documento_codigo; nome_do_documento
  formato, tamanho_bytes, hash_sha256; autoria, conta varchar(255) NULL (obrigatória para pessoa candidata ou servidor), registrado_em
  INDEX (inscricao_id, registrado_em)
gatilhos (parte 1), em arquivos_da_apresentacao:
  recusam mudar apresentado_em depois de gravado;
  recusam apagar arquivo com apresentado_em enquanto a inscrição existe
gatilhos (parte 2), nos históricos: recusam UPDATE, DELETE e TRUNCATE para todos
```

Até a implantação em produção, as duas partes entram na única migration `Inicial`, gerada de novo a cada mudança de modelo (ADR-0170). A data de referência guardada na versão publicada é tratada na ADR-0181.

## Emenda 1 (2026-12-06) — a correção pelo recurso só vale no deferimento, e o arquivo reenviado substitui o da fase

A decisão permanece. Esta emenda **prevalece sobre o texto anterior** onde divergir, em especial sobre o último item de "Documento apresentado". Ela diz como gravar o que a [ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md), emenda 7, decide. Requisitos: UNI-REQ-0132, 0280 e 0632.

- **Antes do deferimento, a correção fica no recurso.** O dado corrigido no recurso é guardado com a versão do recurso, num conteúdo cifrado único, como a correção pendente, e nunca é lido por valor. Ele não entra na tabela de respostas, para que a consulta por dado e valor continue sem filtro. O arquivo reenviado é documento do recurso, ligado a ele. Recurso indeferido ou ainda não julgado não muda o valor vigente nem o documento da fase.
- **Depois do deferimento, a correção é aplicada como correção autorizada.** Depois da publicação do definitivo que traz o deferimento, em qualquer instância, a correção é aplicada à inscrição numa transação só, que disputa a revisão da inscrição ([ADR-0119](0119-padrao-concorrencia-otimista-handlers-wolverine.md)):
  - cria o preenchimento de motivo `CORRECAO_PELO_RECURSO`, ligado ao recurso, com a pessoa candidata que enviou o recurso como autora e o instante da versão do recurso aplicada;
  - grava o valor corrigido na linha vigente do dado, que passa a apontar esse preenchimento, pela regra de gravação da correção autorizada. O valor e o preenchimento anteriores vão para o histórico. É isso que o requisito chama de correção "gravada à parte": o valor corrigido tem preenchimento próprio, e o valor enviado na inscrição fica no histórico;
  - grava o mesmo valor na correção pendente da pessoa que contenha o dado, se houver, para que o novo envio num prazo reaberto por retificação não grave de novo o valor anterior;
  - calcula de novo os dados calculados que dependem do dado corrigido, com a data de referência gravada ([ADR-0181](0181-data-de-referencia-por-fase-e-idade-dos-membros.md)), e o valor anterior vai para o histórico;
  - o arquivo reenviado passa a valer no lugar do arquivo apresentado na fase, para a mesma exigência e a mesma pessoa, e o anterior passa a `SUBSTITUIDO`, solto e guardado, como no pedido de correção e no reenvio pedido. Nada é apagado, e o histórico dos documentos guarda o envio feito no recurso.
- **Aplicação uma vez só.** Cada recurso deferido é aplicado uma única vez, traga ele dado corrigido, arquivo reenviado ou os dois; a forma de reconhecer a aplicação já feita é da implementação. O conflito de revisão leva a nova tentativa.
- **Proteção.** O dado corrigido tem a classificação e a cifra do dado original, e o histórico segue a proteção já decidida nesta ADR.

**Confirmação.** Integração: antes do deferimento, a tabela de respostas e o documento da fase não mudam; recurso indeferido não muda nada; recurso deferido, depois do definitivo, troca o preenchimento da linha vigente, guarda o valor anterior no histórico, calcula de novo o dado calculado dependente e deixa o arquivo anterior `SUBSTITUIDO` e guardado; repetir a aplicação, mesmo depois de outra alteração do dado, não reaplica a correção nem duplica histórico; a aplicação grava o mesmo valor na correção pendente, e o novo envio no prazo reaberto mantém o valor corrigido; a aplicação concorrente com outra gravação da mesma inscrição resolve pela revisão sem perder a correção.

## Emenda 2 (2026-12-13) — pedido de reenvio e preenchimento próprio

**Contexto.** A banca precisa identificar a versão recebida, e a pessoa candidata pode corrigir apenas o que lhe foi pedido.

**Decisão.** O pedido liga a análise ao preenchimento analisado. Seus itens de dado e documento referenciam o item do envio imutável. As tabelas filhas `documentos_pedidos_de_reenvio` e `dados_pedidos_de_reenvio`, com chave estrangeira para o item imutável do envio, entram quando estiver pronta a prova relacional das [uniplus-api#2211](https://github.com/unifesspa-edu-br/uniplus-api/issues/2211) e [#2252](https://github.com/unifesspa-edu-br/uniplus-api/issues/2252). O reenvio usa preenchimento próprio de motivo `REENVIO_PEDIDO`, com vínculo obrigatório ao pedido e unicidade por pedido. A substituição aceita atualiza o vigente por inscrição e acrescenta ao histórico a referência ao envio que a produziu. Arquivo confirmado dentro do prazo só substitui o vigente depois da verificação e da conferência da versão recebida. Sem substituição aceita, vale o anterior. O texto do pedido é obrigatório na pré-análise. O texto do pedido e a justificativa têm cifra individual desde a primeira gravação, em `bytea`, com a chave de dados sensíveis da Seleção no Vault; o limite de 500 caracteres é conferido antes da cifra. A leitura em claro exige autorização do recurso e permissão de leitura do item. Sem a chave, a operação falha sem gravar texto em claro. Texto, valores recusados e URLs assinadas ficam fora de eventos, logs, métricas e traces. A finalidade e o prazo de guarda aguardam a proteção de dados; a liberação do texto depende desse parecer.

**Consequências.** Aviso por consumidor próprio com referência opaca. A consulta autorizada mostra o motivo e identifica a substituição aceita. A prova distingue atualização comum, reenvio pedido e correção por recurso, e cobre envio concorrente, verificação tardia e preservação da evidência anterior.

A migration aditiva de dezembro inclui a FK validada de `pedido_id`, com `ON DELETE RESTRICT`, unicidade parcial para `REENVIO_PEDIDO` e `CHECK` que exige o pedido para esse motivo e reserva a FK a ele. O pedido guarda `preenchimento_analisado_id`; a remoção confere também esse vínculo de entrada. O preenchimento original conserva `PedidoId` nulo. O script `Pre` suspende a implantação se encontrar qualquer `pedido_id IS NOT NULL` antes da criação da FK, sem imprimir identificadores, e reconhece a FK já instalada e validada na reaplicação. Os escritores ficam suspensos desde a verificação até o fim do Job; a trava consultiva serializa as migrations. A verificação em produção é obrigatória.

A troca do vínculo, o histórico e a evidência do envio são gravados na mesma transação. O prazo pertence ao preenchimento em que o pedido foi feito, inclusive no reaproveitamento de envio de outro formulário ou chamada. A marca de reenvio deriva da substituição aceita por aquele pedido.

## Emenda 3 (2026-12-13) — conclusão da fase pela inscrição

**Contexto.** Um envio comprova um formulário, e uma fase pode exigir vários. A retificação que muda a obrigatoriedade não pode tratar como pendente uma fase que a pessoa já cumpriu.

**Decisão.** A primeira conclusão de cada fase por inscrição fica em `conclusoes_de_fase`, com chave `(inscricao_id, fase_chave)`, versão da configuração, instante e origem (`ENVIO` ou `RETIFICACAO`). A linha só é inserida, na mesma transação do envio ou da retificação que a produziu, e nunca muda nem se apaga. A conclusão gravada prevalece sobre os obrigatórios vigentes. É dado pessoal. Não há evento nem Kafka. As chaves estrangeiras não apagam em cascata, então o expurgo apaga as conclusões antes da inscrição. A fase organizada em chamadas (ADR-0187) continua tratada na api#2212.

**Consequências.** As retificações preservam as conclusões anteriores. A migration não copia conclusões: as anteriores à implantação não têm linha na tabela e são reconhecidas somente pelos envios comprovados, quando a consulta da conclusão da fase as lê.
