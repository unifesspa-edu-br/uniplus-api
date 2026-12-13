# Retrato de atualização

O retrato pretendido é um SQL somente de dados, para verificar a atualização de dois processos publicados e suas inscrições. Deve ser regenerado quando mudar a migration de origem ou faltar um caso representativo. Deve conter apenas cadastros e inscrições fictícios, nunca dados pessoais reais, credenciais ou conteúdo de filas. Os percentuais da referência demográfica são fictícios.

O relógio é 2026-12-16T12:00:00Z. O gerador publica os dois documentos e envia uma inscrição por processo para Fernanda Drumond, persona fictícia do catálogo. O cabeçalho registra commit, migration, relógio, versão do PostgreSQL e SHA-256 de cada JSON.

Os JSON permanecem fora do repositório. Com Docker disponível e `UNIPLUS_JSON_DOS_PROCESSOS` apontando para a pasta absoluta que contém `psr-2027.configuracao.json` e `medicina-2027.configuracao.json`, execute:

```bash
export UNIPLUS_JSON_DOS_PROCESSOS=/caminho/absoluto/dos/documentos
bash tests/Unifesspa.UniPlus.Selecao.IntegrationTests/Migrations/RetratoDeAtualizacao/gerar-retrato.sh 4aed9ab815 20261210185401_DesativaOpcaoNaoInformadoDeCorOuRaca
```

O comando confere a última migration no commit, cria uma worktree descartável e grava o SQL em `Migrations/Dados/`. A lista explícita em `TabelasDoRetrato.cs` limita as tabelas; a única sequência exportada é `selecao.numero_inscricao_seq`. O cabeçalho informa a contagem de cada tabela, inclusive as vazias. Ao fim, o SQL compara contagens e resumos das linhas completas e falha em caso de divergência. A restauração deve manter as restrições ativas e interromper na primeira falha.

Somente as tabelas `configuracao.categorias_de_documento`, `configuracao.dados_do_candidato`, `configuracao.modalidades`, `configuracao.opcoes_dos_dados`, `configuracao.precedencias_entre_fases`, `configuracao.tipos_de_documento`, `configuracao.tipos_de_fase` e `selecao.regras_do_catalogo` usam `ON CONFLICT DO NOTHING`: são preenchidas pelas migrations no banco parado. A verificação final impede que uma linha diferente ou adicional seja aceita silenciosamente. Nas outras tabelas, qualquer conflito interrompe a restauração.

Os cadastros usam os códigos, nomes, turnos e municípios dos documentos. Cursos e unidades ofertantes são fictícios, com identificadores próprios; o local recebe o código IBGE da lista de municípios do FADA. A referência usa percentuais fictícios de 50%, 1% e 5%. Modalidades são conferidas na semente da aplicação; tipos de ato, motivo, atendimento e base legal ausentes são criados pelas fábricas.

Como os documentos não informam o grupo de área de cada curso, todos recebem ficticiamente o primeiro grupo do quadro de pesos do PSR, para permitir a conferência de publicação; essa atribuição não representa o cadastro real.

A publicação usa uma conta de teste com concessão na unidade CEPS, um edital fictício confirmado e Kevin Carvalho, do catálogo de personas, como assinante. O Geo de teste reconhece os municípios declarados no FADA. A importação cria identificadores novos; por isso este retrato não substitui a conferência dos bytes e resumos originais em HML autorizado.

As inscrições usam a primeira oferta de cada processo, ensino médio privado, ENEM 2026 e ampla concorrência. A cifra e o índice cego usam o provedor local com a chave de 32 bytes zerados da fixture de inscrição; a leitura do retrato deve usar a mesma chave de teste.

Os termos são lidos de todos os formulários dos dois JSON. Versões ausentes são promovidas pelas fábricas do domínio; novos termos usam texto e base legal fictícios. Os aceites pertencem ao formulário de inscrição e suas condições são avaliadas para as respostas da persona, com modalidade ampla concorrência; uma condição indeterminada interrompe a geração.
