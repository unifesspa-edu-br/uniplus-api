---
status: "accepted"
date: "2026-10-26"
decision-makers:
  - "Tech Lead"
consulted: []
informed:
  - "Equipe Uni+"
---

# ADR-0149: A nota de cada etapa é apurada por inscrição a partir de lançamentos, qualquer que seja a origem

## Contexto e enunciado do problema

A classificação precisa da nota de cada etapa para cada inscrição. Essa nota chega de formas diferentes conforme a etapa:

- a do ENEM vem do arquivo do INEP, com cinco áreas e a situação em cada prova;
- a da redação e a da carta de intenção vêm de dois ou mais corretores, consolidados pela regra de dupla correção (UNI-REQ-0097);
- a da entrevista vem da banca, às vezes por critério;
- a da prova objetiva vem de um arquivo ou do gabarito.

Se cada origem gravar a nota do seu jeito, a classificação e o recurso ficam obrigados a conhecer todas elas. Além disso, a dupla correção e o recurso precisam guardar cada nota individual, inclusive a que a consolidação descarta.

## Drivers da decisão

- A classificação lê a nota da etapa sem saber de onde ela veio.
- Toda nota individual (de cada corretor, de cada área, de cada arquivo) fica registrada, com autor ou lote, e não é apagada.
- A apuração (média dos corretores, cálculo pelas áreas do ENEM) é reprodutível a partir do que foi lançado.
- Do arquivo importado, só é gravado o que a avaliação usa e o que a conferência com o INEP exige.

## Opções consideradas

- **A.** Uma tabela de notas por origem: ENEM, banca, corretores.
- **B.** Uma linha por inscrição e etapa com a nota final, sobrescrita a cada correção.
- **C.** Lançamentos como evidência e uma avaliação apurada por inscrição e etapa.

## Resultado da decisão

**Escolhida:** "C".

Cada nota individual é um **lançamento**. Ele registra:

- a inscrição e a etapa;
- o item, quando houver: a área do ENEM, o critério da entrevista ou o bloco da prova;
- a nota e a situação do candidato;
- de onde veio: o avaliador e a ordem da correção, ou o lote de importação.

O lançamento só é acrescentado, nunca apagado (ADR-0063). Corrigir um lançamento é acrescentar outro que o substitui, com motivo.

A **avaliação** é a nota da etapa para a inscrição: uma por inscrição e etapa, com a situação e a nota apurada. A apuração pode depender da oferta que a inscrição concorre. É o caso da nota do ENEM, que usa os pesos do grupo de área do curso. Nesse caso, há uma avaliação por oferta concorrida, e a segunda opção de curso tem a sua própria avaliação. Ela é calculada a partir dos lançamentos vigentes, por uma função pura (ADR-0013) que segue a forma de avaliação e a regra de consolidação congeladas na etapa. A avaliação expõe, além da nota da etapa, a nota e a situação de cada item, que as regras de eliminação por área e por falta usam. A classificação lê só a avaliação.

O **lote de importação** registra o processo, a etapa, a edição do ENEM quando o lote é do INEP, o leiaute usado (ADR-0148), o hash do arquivo, quem importou e quando. O que não virou nota fica como ocorrência do lote, com o número da linha e sem o CPF de quem não é inscrito: inscrito sem linha no arquivo, linha de CPF sem inscrito e conflito.

Na etapa do ENEM, vale o lote mais recente de cada processo, etapa e edição, por inteiro, porque o retorno do INEP é o retrato completo da edição: o inscrito que não aparece no lote novo fica sem nota, mesmo que tivesse no anterior. Reimportar o arquivo do lote vigente (mesmo hash, no mesmo processo, etapa e edição) não cria outro lote. Reimportar o arquivo de um lote que já foi substituído cria um lote novo, que volta a valer. **As regras de lote vigente por inteiro e de reimportação deste parágrafo foram substituídas pela Emenda 2.**

O arquivo importado não é guardado, só o hash dele, porque traz nome e CPF de todos os candidatos. Do retorno do INEP, entram as notas, a situação de cada prova e o nº de inscrição no ENEM, este para conferência com o INEP num recurso.

As notas ficam sem cifra individual. O parecer do Encarregado de dados de 13/10/2026 exige cifra individual para dado pessoal sensível, e a nota é dado pessoal, mas não sensível. A proteção da nota está no acesso restrito e na regra de que a nota não vai para log, e a classificação ordena e filtra por ela no banco.

## Consequências

### Positivas

- A classificação e o recurso tratam todas as etapas da mesma forma.
- Toda nota descartada pela consolidação continua registrada, com autor e data.
- Uma origem nova (outro arquivo, outra forma de correção) entra sem mexer na classificação.

### Negativas

- A avaliação precisa ser recalculada a cada lançamento novo.
- Há dois níveis de dado, o lançamento e a avaliação, que precisam ficar coerentes. A coerência é garantida porque a avaliação é sempre derivada dos lançamentos.

## Confirmação

- O teste da apuração parte dos lançamentos e chega à avaliação nos casos da UNI-REQ-0097 e no cálculo pelas áreas do ENEM.
- A classificação não referencia lançamento, lote nem leiaute.
- Nenhum caminho apaga ou altera um lançamento.

## Prós e contras das opções

### A. Uma tabela por origem

- Bom, porque cada origem tem a forma exata que precisa.
- Ruim, porque a classificação e o recurso precisam conhecer cada tabela, e cada origem nova muda os dois.

### B. Nota final sobrescrita

- Bom, porque é o modelo mais simples.
- Ruim, porque perde as notas individuais que a dupla correção e o recurso precisam guardar.

### C. Lançamentos e avaliação apurada

- Bom, porque separa a evidência da nota que vale, e a nota que vale é reprodutível.
- Ruim, porque é preciso manter a avaliação recalculada.

## Mais informações

- [ADR-0148](0148-leiautes-versionados-dos-arquivos-do-inep.md): leiautes dos arquivos de notas.
- [ADR-0150](0150-parametros-de-avaliacao-da-etapa.md): forma de avaliação e regra de consolidação da etapa.
- Issues #1602 (importação das notas do ENEM), #1046 (dupla correção) e #55 (lançamento manual).

## Emenda 1 (2026-11-12) — origem decisão de recurso, precedência e leitura do lançamento vigente

A decisão permanece: a nota é apurada por inscrição, a partir de lançamentos acrescentados e nunca apagados, qualquer que seja a origem. A ADR já admite o avaliador como origem, o critério como item e a correção como lançamento que substitui. Esta emenda decide só o que ela não dizia.

- **Origem decisão de recurso.** Passa a haver a origem **decisão de recurso**: o lançamento é do **componente consolidado** (a nota que a consolidação produziu), e não de um corretor individual, e **não tem lote**. A forma física da origem é da issue do lançamento genérico, sem coluna nula e sem tabela de efeito.
- **Precedência.** O lançamento de recurso **prevalece** sobre a consolidação original do mesmo componente. Entre ciclos do mesmo item, vale o **maior** lançamento de recurso por componente: o recurso nunca piora o item contestado.
- **Leitura do lançamento vigente.** O lançamento vigente de um componente é o de recurso, quando houver, e a leitura **não exige lote vigente**. A avaliação por oferta é reapurada a partir dos lançamentos vigentes pelos pesos da oferta, e **não é filha do lote**.
- **Escala e casas decimais** seguem a UNI-REQ-0175 e são da implementação.

Nenhum outro trecho desta ADR muda: a regra do lote vigente do ENEM continua valendo para os lançamentos que vêm de lote.

## Emenda 2 (2026-12-14) — o retorno do INEP acumula por pessoa

A decisão permanece: a nota é apurada por inscrição, a partir de lançamentos acrescentados e nunca apagados. Muda a regra do retorno do INEP, que o texto original tratava como retrato completo da edição.

O envio ao INEP é feito em partes de até 1000 CPFs, e cada parte volta em um arquivo próprio, com só os CPFs dela. Um arquivo com só parte da edição, ou com uma só pessoa, não pode apagar o resultado de quem ficou de fora. Por isso:

- **Acumula por pessoa e por edição.** Cada arquivo importado atualiza só as pessoas que ele traz. Para cada pessoa vale a linha do último arquivo novo aceito, no mesmo processo, etapa e edição. Quem não está no arquivo novo mantém a nota que já tinha.
- **O lote é o registro de uma importação.** Cada importação fica guardada, sem alteração. A nota que vale para cada inscrição é a da última linha aceita para ela, por processo, etapa, edição e inscrição. Não há uma tabela de nota atual: a leitura deriva a nota dos registros existentes. A precedência da decisão de recurso, da Emenda 1, não muda.
- **Repetir o arquivo não cria efeito novo.** Reimportar um arquivo já importado (mesmo conteúdo, no mesmo processo, etapa, edição e versão divulgada do edital) devolve a importação existente e não altera nenhuma nota. O arquivo repetido não conta como recebido de novo: se o arquivo A foi importado, depois o B, e A é importado outra vez, continua valendo o B para quem o B atualizou.
- **Linhas diferentes para a mesma pessoa.** Se um arquivo novo traz linhas divergentes para uma pessoa, só ela fica pendente de decisão; a decisão anterior continua no histórico. As demais pessoas do arquivo seguem normalmente.
- **«Sem linha» só depois da consulta completa.** Uma parte isolada atualiza as notas de quem veio nela, mas não conclui a consulta da edição e não faz de ninguém um ausente do retorno. A consulta só é concluída quando todas as partes do último envio foram recebidas; só então se pode dizer que uma pessoa não consta no retorno. A pessoa que tem nota anterior e não veio na consulta completa mais recente passa a constar como sem linha: a nota anterior continua registrada, com a sua origem, mas não habilita a pessoa, porque vale a presença na última consulta válida (UNI-REQ-0231).
- **Nenhum dado pessoal no registro do sistema.** A resposta da importação e o registro do sistema informam só quantas pessoas o arquivo atualizou, sem CPF, nome nem nota.

A forma de provar de qual parte do envio veio cada arquivo, já que o leiaute v1 não traz essa informação (ADR-0148), é decidida à parte e não faz parte desta emenda.

## Emenda 3 (2026-12-15) — repetição do arquivo sem a versão do edital, recebimento por parte e envio superado

A Emenda 2 permanece, com três ajustes decididos pelo líder técnico em 14/12/2026:

- **A repetição é identificada pelo conteúdo, não pela versão do edital.** Importar de novo um arquivo já importado, no mesmo processo, etapa e edição, não cria efeito novo e não altera nenhuma nota, qualquer que seja a versão divulgada do edital, inclusive depois de uma retificação. Isso substitui o trecho da Emenda 2 que incluía a versão divulgada na identificação da repetição. Na sequência A, B, A, continua valendo o B para quem o B atualizou. Arquivo de conteúdo diferente segue como importação nova. A versão do edital sob a qual o arquivo foi aceito continua registrada na importação e não muda.
- **O recebimento de cada parte é um registro próprio, separado da nota.** Cada envio guarda as inscrições de cada parte (até 1000), e o retorno é associado ao envio e à parte a que responde. A forma de comprovar esse vínculo depende do formato real do retorno, a confirmar com a operação, e não é decidida nesta emenda. O recebimento nunca altera nota nem decisão e é a evidência de que a parte foi recebida. A Emenda 2, ao dizer que o arquivo repetido não conta como recebido de novo, trata da nota: o recebimento da parte é registro separado. O arquivo de conteúdo idêntico a um anterior, recebido como resposta de uma parte do envio atual, registra só o recebimento. A ausência de uma pessoa só é apurada quando todas as partes do último envio têm recebimento. O último envio é o de maior ordem de registro (ADR-0165).
- **Retorno de envio superado.** O retorno novo de uma parte de um envio que já foi superado por outro mais novo é recusado, com erro nomeado e mensagem que pede o retorno do envio atual. Se o mesmo arquivo já estava registrado, o sistema devolve o mesmo resultado, sem efeito novo.

Ainda não decidido, e a cargo da operação: a evidência verificável da consulta ao INEP que ligue o arquivo de retorno à parte enviada, e o que o INEP devolve quando ninguém da parte consta.

## Emenda 4 (2026-12-15) — a edição de cada opção de curso é escolhida no cálculo, sem recálculo automático

Quem declara várias edições do ENEM tem, em cada opção de curso, a nota da edição de maior nota ponderada entre as edições válidas. Decisão do líder técnico de 14/12/2026:

- **A escolha acontece no cálculo da nota, com o edital vigente.** A edição escolhida não fica gravada na importação do arquivo. Em empate, valem, na ordem, os critérios de desempate de nota do edital vigente, a favor da pessoa candidata; persistindo o empate, vale a edição mais recente.
- **Não há recálculo automático por retificação.** As notas só chegam depois do fim das inscrições, e a retificação dos pesos e dos critérios de desempate de nota só vale enquanto as inscrições estão abertas (UNI-REQ-0212). Depois disso, a mudança é recusada com erro nomeado, e não há novo prazo de recurso por ela.
- **O arquivo do INEP de uma edição não muda.** A nota de cada pessoa continua vindo da última linha aceita para ela, por processo, etapa e edição (Emenda 2).

## Emenda 5 (2026-12-18) — fim da fase e conclusão da consulta ao INEP são fatos distintos; a escolha da edição vale depois da precisão

**Contexto.** O encerramento da fase que importa as notas do INEP e a conclusão da consulta são fatos distintos, e a importação das notas é independente da homologação das inscrições ([ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md), Emenda 20). A [ADR-0196](0196-o-calculo-da-classificacao-e-feito-por-processo-inteiro-e-fica-registrado-sem-mudar.md) define o cálculo da classificação, que lê a avaliação por inscrição.

**Decisão.** A evidência continua por inscrição, edição e partes do último envio válido. A ausência de nota só se conclui depois da consulta completa, e não pelo fim da fase. A leitura da avaliação entrega a edição e as notas por área. A classificação aplica a validade e escolhe a edição de cada oferta segundo a precisão da configuração: a comparação entre as edições é feita depois da precisão. Esta emenda complementa a Emenda 4 e não muda os critérios de empate dela.

**Consequências.** As tabelas de notas e de recebimentos são reutilizadas. A escolha da edição fica no cálculo registrado, e não na importação. O valor comparado entre as edições, quando houver o Fator de Atenuação das Desigualdades de Acesso, fica para decisão do líder técnico. O texto do UNI-REQ-0174 e o da Emenda 4 não dizem que a comparação é feita depois da precisão; a divergência está registrada na ADR-0196.

## Emenda 6 (2026-12-18) — a avaliação grava a soma ponderada e a soma dos pesos

A decisão permanece: a nota é apurada por inscrição a partir dos lançamentos, e a avaliação é sempre derivada deles. Muda só o que a avaliação grava e o que a leitura entrega à classificação.

- **Duas somas gravadas.** A avaliação do ENEM grava a soma ponderada das notas das áreas e a soma dos pesos da oferta. A nota gravada é a divisão da primeira pela segunda. As três ficam vazias juntas, só quando a avaliação não tem nota, e a falta nunca vira zero. A soma dos pesos é sempre maior que zero.
- **Vale para toda origem.** A avaliação da importação grava as duas somas. A reapuração por decisão de recurso (Emenda 1) também vai gravá-las, pela mesma conta. A avaliação da importação continua registrando de que importação veio, só como origem: a leitura não depende disso.
- **O que a leitura entrega.** Para cada inscrição, oferta e edição do ENEM: o código e o ano da edição, as duas somas, a nota, a situação e a nota e a situação de cada área, em ordem fixa. A leitura não entrega a importação de origem. A escolha da edição continua no cálculo (Emendas 4 e 5).
- **Precisão.** A nota final é calculada sobre as duas somas e cortada uma só vez, na precisão do edital, que admite no máximo 4 casas ([ADR-0196](0196-o-calculo-da-classificacao-e-feito-por-processo-inteiro-e-fica-registrado-sem-mudar.md), item 6). O valor com mais casas que a precisão é recusado, e não arredondado.

**Consequências.** A classificação faz a conta exata sem abrir a configuração da importação e sem repetir a fórmula da média. Cada avaliação grava duas colunas a mais. Os pesos copiados não mudam depois do fim das inscrições (Emenda 4), por isso a cópia não fica desatualizada.

## Emenda 7 (2026-12-19) — escolha da linha do retorno do INEP por curso

**Contexto.** O retorno do INEP pode trazer duas linhas da mesma pessoa, e os pesos por área mudam de curso para curso. A escolha da linha e a escolha da edição do ENEM precisam do mesmo critério.

**Decisão.** Vale uma linha por curso: a 1ª e a 2ª opção podem ficar com linhas diferentes.

- **Indicação.** É calculada na leitura e nunca gravada. Para cada linha e curso, a nota é a média ponderada com os pesos do curso, cortada na precisão do edital a partir da soma ponderada e da soma dos pesos, com uma só divisão. A função única `EscolhaDaNotaMaisVantajosa`, usada também na escolha da edição, escolhe a linha de maior nota e, no empate, desempata pelas áreas do ENEM na ordem do edital. Se nada desempata, não há indicação e quem decide é o avaliador; o número da linha nunca desempata. Se só uma linha tem notas, ela é a indicada.
- **Decisão por curso.** O avaliador designado da banca de importação das notas do INEP confirma a escolha de cada curso, com justificativa cifrada. A indicação nunca decide sozinha.
- **Eliminação.** A linha atingida por regra de eliminação num curso não concorre nesse curso. Sem linha restante, a pessoa fica sem nota válida nesse curso, e esse curso não conta como pendente. A escolha de uma linha eliminada no curso é recusada.
- **Validade e histórico.** A decisão só vale enquanto a importação a que se liga vale (Emenda 3). Um arquivo de conteúdo diferente reabre só a análise afetada. A decisão anterior fica no histórico, que só recebe acréscimos, e deixa de valer quando a importação dela deixa de valer. Na sequência A, B, A, vale o B. Isso ajusta a Emenda 2.
- **Novo curso.** A pessoa que passa a concorrer a outro curso depois da decisão fica pendente nesse curso.
- **Período.** Resolver só é aceito dentro do período da fase; consultar não depende do período (Emenda 23 da [ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md)).

**Consequências.** Há tabelas novas para as linhas, as avaliações por linha e curso e as decisões por curso, com migration própria. A leitura da classificação recebe, por curso, a linha decidida. O código de erro novo `uniplus.selecao.notas_do_enem.linha_eliminada_no_curso` recusa a escolha de linha eliminada no curso, além dos listados na issue.

**Referências.** [api#2614](https://github.com/unifesspa-edu-br/uniplus-api/issues/2614), [api#2256](https://github.com/unifesspa-edu-br/uniplus-api/issues/2256), [api#2615](https://github.com/unifesspa-edu-br/uniplus-api/issues/2615).

## Emenda 8 (2026-12-20) — a leitura entrega uma linha que representa a pessoa quando nenhuma linha concorre no curso

**Situação.** Proposta, pendente de aprovação do líder técnico. Os pontos que dependem dele estão marcados abaixo.

**Contexto.** A Emenda 7 diz que a linha atingida por regra de eliminação não concorre no curso e que, sem linha restante, a pessoa fica sem nota válida nesse curso. A classificação inclui as pessoas eliminadas no resultado preliminar e registra a causa de cada eliminação ([ADR-0196](0196-o-calculo-da-classificacao-e-feito-por-processo-inteiro-e-fica-registrado-sem-mudar.md), itens 7 e 10). Para aplicar as regras de eliminação e registrar a causa, o cálculo precisa das notas de uma linha. A leitura que entregava a linha decidida sempre como apurada, sem conferir se ela ainda concorre no curso, escondia o problema: a linha decidida que deixou de concorrer saía como apurada.

**Decisão.** A leitura das avaliações da etapa resolve, para cada curso de uma inscrição com conflito do retorno do INEP, com a configuração publicada e a mesma regra de eliminação da Emenda 7:

- **A decisão concorre.** A avaliação sai apurada, com a média e as notas da linha decidida pela banca.
- **Há linha que concorre e falta decisão sobre ela.** A avaliação sai em conflito, sem média e sem notas: a pessoa aguarda a decisão da banca.
- **Nenhuma linha concorre no curso.** A pessoa não concorre nesse curso, e esse curso continua sem pendência (Emenda 7). A leitura entrega a avaliação como apurada, com a média e as notas de uma linha que representa a pessoa. Essa nota nunca concorre: serve só para o cálculo da classificação aplicar as regras de eliminação e registrar a causa. A linha que representa é a decidida pela banca, se houver. Sem decisão, é a linha indicada pela função única da Emenda 7, aplicada a todas as linhas, inclusive as eliminadas; essa indicação não decide quem concorre.
- **A indicação não fecha (empate sem desempate).** *Pendente do líder técnico:* a linha que representa a pessoa sai de uma regra fixa do sistema, que compara as notas de cada área na ordem oficial das áreas do ENEM, depois a situação da prova em cada área na mesma ordem. O número da linha nunca desempata. Linhas iguais em todas as notas e situações dão a mesma avaliação, e vale a primeira. A escolha só muda a causa registrada, porque a pessoa sai eliminada de qualquer modo. Se o líder técnico preferir que a banca escolha entre as linhas empatadas, a Emenda 7 muda para aceitar a escolha de linha eliminada nesse único caso, e isso vira outra mudança, com o contrato REST e o portal.
- **Curso que a pessoa passou a escolher depois da importação.** A avaliação desse curso é calculada na leitura, com os pesos do curso, pela mesma regra que a tela da banca usa; se falta decisão sobre linha que concorre, a pessoa fica pendente nesse curso (Emenda 7), e a avaliação sai em conflito.
- **Curso fora dos cursos atuais da inscrição, ou conflito sem linhas.** A leitura não entrega avaliação.

A ausência de avaliação na leitura continua sem significar nota zero: quer dizer que a inscrição aguarda importação ou que não concorre mais ao curso.

**Consequências.** Não há migration, evento, código de erro nem mudança no contrato REST. O contrato de leitura devolve as avaliações apuradas da importação e a lista de inscrições com conflito; o serviço da Seleção que resolve cada conflito é o único ponto que monta a avaliação a partir de uma linha do conflito. A classificação ([api#3930](https://github.com/unifesspa-edu-br/uniplus-api/issues/3930)) aplica a regra de eliminação a toda avaliação apurada, venha ela de arquivo ou de conflito.

**Referências.** [api#4000](https://github.com/unifesspa-edu-br/uniplus-api/issues/4000), [api#3930](https://github.com/unifesspa-edu-br/uniplus-api/issues/3930), [api#2614](https://github.com/unifesspa-edu-br/uniplus-api/issues/2614).
