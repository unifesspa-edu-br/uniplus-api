---
status: "accepted"
date: "2026-12-24"
decision-makers:
  - "Líder técnico"
---

# ADR-0199: A unidade cadastra as bancas de cada análise, fora da publicação do edital

## Contexto e enunciado do problema

A configuração publicada declara as bancas, e mudar quantidade, nome, local ou horário de trabalho exige retificar o edital. São decisões de organização do trabalho, que mudam entre uma chamada e outra.

## Opções consideradas

- Manter quantidade, nome, local e horário de trabalho das bancas só na configuração publicada, mudados por retificação do edital.
- Cadastrar esses dados na unidade que cuida das bancas, fora da publicação do edital.

## Resultado da decisão

A unidade que cuida das bancas cadastra esses dados fora da publicação do edital:

1. A unidade que cuida das bancas cadastra outras bancas de uma análise, com nome, local e períodos de trabalho, e informa a duração da entrevista, a tolerância de atraso da pessoa candidata, a tolerância de atraso da banca e a antecedência mínima de aviso da análise. Muda esses dados e encerra banca sem trabalho pendente, sem retificar o edital. Cada mudança guarda autor, instante, valor anterior e novo. Ao cadastrar uma banca, a unidade pode trazer os integrantes de outra banca da mesma análise; a composição fica em montagem até a unidade conferir e confirmar.
2. A banca cadastrada aponta a banca declarada de origem e segue as regras publicadas dela, inclusive as das bancas paralelas. Ela não entra no documento de configuração nem na versão publicada.
3. A leitura das bancas para a operação acrescenta as cadastradas à configuração publicada, num só ponto do código.
4. Os períodos de trabalho são gravados por banca, com o número da chamada. A duração da entrevista, as duas tolerâncias de atraso e a antecedência mínima de aviso são por análise e não têm valor padrão. A tolerância da pessoa candidata é quanto se espera por ela antes de indicar a falta; a da banca, quanto se espera pela banca antes de poder remarcar; a antecedência, o tempo mínimo entre o aviso e a nova entrevista, em horas seguidas, inclusive à noite e no fim de semana. Sem antecedência informada, nenhuma é exigida. Mudar uma tolerância não altera a sessão já marcada. O período de trabalho da banca precisa caber no período da etapa no cronograma do edital ou, quando a etapa não tem período próprio, no da fase; fora dele, o cadastro é recusado, com a indicação do período permitido.
5. A banca encerrada não recebe pessoas nem recursos; o registro permanece. A banca declarada também pode ser encerrada.
6. Onde a distribuição segue a ordem das bancas, vêm primeiro as do edital e depois as cadastradas, na ordem do cadastro.
7. A publicação não confere a quantidade de bancas. Quando o tipo de banca pede duas ou mais e só há uma, o cadastro das bancas avisa a unidade. O aviso não impede nenhum trabalho.
8. A banca cadastrada usa a lista de conferência escolhida para a análise ([ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md)).

## Consequências

A quantidade de bancas muda sem retificação. A banca declarada que tem bancas cadastradas com designação ou ato não é retirada por retificação.
