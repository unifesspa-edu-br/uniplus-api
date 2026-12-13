# Retrato de atualização

O retrato é um SQL somente de dados, para verificar a atualização de dois processos publicados e suas inscrições. Deve ser regenerado quando mudar a migration de origem ou faltar um caso representativo. Deve conter apenas cadastros e inscrições fictícios, nunca dados pessoais reais, credenciais ou conteúdo de filas. Os percentuais da referência demográfica são fictícios.

O relógio é 2026-12-16T12:00:00Z. O gerador publica os dois documentos e envia uma inscrição por processo para Fernanda Drumond, persona fictícia do catálogo. O cabeçalho registra commit, migration, relógio, versão do PostgreSQL e SHA-256 de cada JSON.

Os JSON permanecem fora do repositório. Com Docker disponível e `UNIPLUS_JSON_DOS_PROCESSOS` apontando para a pasta absoluta que contém `psr-2027.configuracao.json` e `medicina-2027.configuracao.json`, execute:

```bash
export UNIPLUS_JSON_DOS_PROCESSOS=/caminho/absoluto/dos/documentos
bash tests/Unifesspa.UniPlus.Selecao.IntegrationTests/Migrations/RetratoDeAtualizacao/gerar-retrato.sh 4aed9ab815 20261210185401_DesativaOpcaoNaoInformadoDeCorOuRaca
```

O comando confere a última migration no commit, cria uma worktree descartável e grava o SQL em `Migrations/Dados/`. A lista explícita em `TabelasDoRetrato.cs` limita as tabelas; a única sequência exportada é `selecao.numero_inscricao_seq`. O cabeçalho informa a contagem de cada tabela, inclusive as vazias. Ao fim, o SQL compara contagens e resumos das linhas completas e falha em caso de divergência. A restauração deve manter as restrições ativas e interromper na primeira falha.

O gerador marca apenas as oito tabelas já semeadas pelas migrations com `ON CONFLICT DO NOTHING`. O restaurador substitui essa cláusula por atualização de todas as colunas não pertencentes à chave primária, consultada no catálogo do banco. Assim preserva o estado do retrato, inclusive alterações posteriores à migration; conflitos nas demais tabelas continuam sendo erro. A conferência final das linhas completas também detecta linhas adicionais.


Os cadastros usam os códigos, nomes, turnos e municípios dos documentos. Cursos e unidades ofertantes são fictícios, com identificadores próprios; o local recebe o código IBGE da lista de municípios do FADA. A referência usa percentuais fictícios de 50%, 1% e 5%. Modalidades são conferidas na semente da aplicação; tipos de ato, motivo, atendimento e base legal ausentes são criados pelas fábricas.

Como os documentos não informam o grupo de área de cada curso, todos recebem ficticiamente o primeiro grupo do quadro de pesos do PSR, para permitir a conferência de publicação; essa atribuição não representa o cadastro real.

A publicação usa uma conta de teste com concessão na unidade CEPS, um edital fictício confirmado e Kevin Carvalho, do catálogo de personas, como assinante. O Geo de teste reconhece os municípios declarados no FADA. A importação cria identificadores novos; por isso este retrato não substitui a conferência dos bytes e resumos originais em HML autorizado.

As inscrições usam a primeira oferta de cada processo, ensino médio privado, ENEM 2026 e ampla concorrência. A cifra e o índice cego usam o provedor local com a chave de 32 bytes zerados da fixture de inscrição; a leitura do retrato deve usar a mesma chave de teste.

Os formulários são obtidos pelo endpoint da inscrição, na versão publicada; a consulta simples do processo não carrega formulários nem vagas. A oferta vem da configuração completa. Fernanda nasceu em 2000, usa RG, não solicita o FADA nem cotas e informa os dados básicos do cenário de teste; o CPF coincide com o da conta. Os dois documentos aceitam ENEM 2026 e não exigem grupos. A segunda opção é opcional; quando o processo exige indicação para a lista de espera, o pedido indica a própria primeira oferta. O PSR exige essa indicação; Medicina não a prevê. O relógio é conferido contra o prazo de inscrição dos dois documentos antes da geração.

Os dois documentos não oferecem recursos de acessibilidade e a persona declara não ter deficiência; os dados condicionais de atendimento e reserva permanecem ocultos. A modalidade ampla é calculada a partir da escolaridade informada, e os aceites visíveis usam as versões publicadas.

Os termos são lidos de todos os formulários dos dois JSON. Versões ausentes são promovidas pelas fábricas do domínio; novos termos usam texto e base legal fictícios. Os aceites pertencem ao formulário de inscrição e suas condições são avaliadas para as respostas da persona, com modalidade ampla concorrência; uma condição indeterminada interrompe a geração.

Para os aceites, o código usado nas regras serve à avaliação de exibição; o código do termo, a versão e o hash vêm da apresentação publicada. Os três termos incondicionais se aplicam às respostas escolhidas; os termos condicionais de FADA e reserva não se aplicam.

O calendário vigente é fictício: considera fins de semana e apenas três datas nacionais não úteis, em dezembro de 2026 e janeiro e dezembro de 2027. Cobre o relógio e os prazos dos documentos até 2027, sem representar o calendário institucional. Os pesos, cortes e bases legais são lidos dos quadros de ambos os JSON; o cadastro do texto livre da justificativa do recurso é fictício e tem sua proteção aprovada pelas operações do domínio. Calendário, dias e pesos são incluídos no SQL.


A prova de atualização restaura o recurso embutido diretamente com Npgsql e inicia a API de teste com a migração na partida, executando scripts prévios, migrations, scripts posteriores e a etapa posterior dos módulos na ordem da implantação. O host usa a mesma chave local de teste da geração e o relógio fixo do retrato. Cada teste parte de um banco restaurado. As linhas de processos, versões, inscrições, comprovantes, vagas e declarações de bancas são comparadas antes e depois. A API é consultada para ler a versão vigente, a exportação, as inscrições e seus comprovantes; Kevin Carvalho, outra persona do catálogo, é usado para novos envios. A análise e a retificação usam os mesmos pedidos dos testes de retificação.

O histórico de migrations desse banco fica em `plataforma`, como na API. Antes da partida, o teste confere que somente a migration de destino está pendente; depois, confere todo o histórico. Os pré-requisitos do auxiliar criam a extensão e a função compartilhadas; os scripts prévios atuais dos módulos apenas recusam dados incompatíveis e são executados pela API na partida. A preparação até a origem não executa os scripts posteriores nem as etapas dos módulos da versão de origem: portanto, o banco restaurado não reproduz integralmente os objetos e dados que essas etapas teriam criado em uma implantação anterior. Na partida são executados os scripts posteriores e as etapas da versão atual.

Na leitura após a atualização, o esperado é registrado no banco restaurado antes de iniciar a API: o preenchimento relaciona respostas, endereços e aceites em tabelas próprias; o comprovante guarda respostas, aceites, número e hash do envio. Os códigos informados e calculados são conferidos separadamente, assim como os valores em claro e cada aceite. O endereço é comparado com o documento do comprovante do mesmo envio. Número e hash são comparados com o comprovante gravado, e o comprovante deve continuar válido.

A leitura é projetada conforme a permissão (ADR-0081 e ADR-0153). Respostas calculadas saem em `derivados`, não em `respostas`; opções múltiplas são agrupadas em lista e município recebe código e rótulo. O endereço sai como objeto, embora ocupe várias colunas. Respostas cifradas, incluindo CPF, número do documento e dados sensíveis, devem estar presentes na leitura da dona, mas não são comparadas ao texto cifrado do banco: a leitura pode fornecer o valor completo ou mascarado conforme a permissão. O comprovante mascara o CPF e apresenta seus itens em estrutura própria. Nenhum código de resposta informada é dispensado: uma omissão na leitura da dona fará a comparação falhar e precisa ser investigada; não foi demonstrada omissão legítima entre os campos gravados deste retrato. Condições de exibição afetam o preenchimento anterior ao envio; não justificam excluir respostas já gravadas desta comparação.

O instante do gerador, dos cadastros e do host de atualização vem de `InstanteDoRetrato.Valor`. O teste confere o instante no cabeçalho já gravado; mudar o instante exige regenerar o retrato. A reversão da migration remove primeiro os objetos do script 010, inclusive quando o script ainda não foi aplicado, antes de restaurar os índices anteriores.

Sem `UNIPLUS_GERAR_RETRATO_DE_ATUALIZACAO`, o atributo do gerador marca o teste como pulado na descoberta.
