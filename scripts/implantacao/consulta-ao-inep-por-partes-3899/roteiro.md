# Implantação da versão com consulta ao INEP por partes

Objetivo: trocar a API e a web com segurança. Antes, conferir se há envios ao INEP ou importações de notas do ENEM gravados pela versão antiga, que não guardava as partes do envio.

**Nada deste roteiro roda na PRD sem ordem expressa do líder técnico, dada no terminal de quem executa. No HML, a equipe de DevOps ensaia o roteiro antes, até a primeira condição de parada; dali em diante ele só continua conforme a decisão do líder técnico.**

Pré-requisitos: imagens prontas da API nova e da web nova, que usa o contrato novo do envio e da importação. A API e a web entram na mesma operação; nenhuma mistura de versões funciona. Suspenda a geração de envios ao INEP e a importação de notas durante a troca e só as libere depois que as duas estiverem no ar e prontas.

A atualização do banco (migration) modifica as estruturas do banco para a versão nova. Banca resolvida pela configuração vigente significa que o sistema identifica a banca responsável a partir da configuração atual da edição.

## Passos

1. **Conferir antes.** Confirme com a equipe de DevOps o servidor e o banco do ambiente que está sendo implantado e, a partir da pasta deste roteiro, rode `psql -v ON_ERROR_STOP=1 -f 01-conferir-antes.sql` nessa conexão (o arquivo só lê) e anote os resultados. Confira no resultado 0 se todas as estruturas necessárias estão presentes; se faltarem, pare. Os resultados 3 e 4 podem indicar que as estruturas novas ainda não existem.
2. **Examinar os registros antigos.** Se o resultado 1 mostrar algum envio ou importação de notas antigo, pare e leve o resultado ao líder técnico. O envio antigo fica sem partes, a lista de edições que têm inscrições mostra a consulta ao INEP como «por fazer» e a importação de retorno informando o envio antigo é recusada com «A parte informada não foi encontrada.». Entre envios antigos, o considerado atual pode não ser o mais recente, pois a ordem foi atribuída pela ordem física da tabela. O líder técnico decide o tratamento, que pode ser gerar envio novo e receber o retorno de cada parte, ou outro. Se não houver nenhum, siga.
3. **Examinar os arquivos repetidos.** Se o resultado 2 mostrar arquivo importado mais de uma vez na mesma edição, pare e leve o resultado ao líder técnico: a atualização do banco cria uma regra de unicidade e falharia. Se o líder técnico decidir corrigir as importações repetidas, a correção é uma migration nova, desenhada pelo arquiteto sênior, que preserva os dados gravados e é aplicada antes do passo 4; nunca por ajuste direto no banco.
4. **Atualizar o banco.** Execute o job de atualização do banco do pipeline de implantação (ADR-0127) com `UniPlus:Migrations:Mode=ApplyAndExit` e espere sua conclusão com código zero. Mantenha a versão antiga ligada até conhecer o resultado; se houver falha ou não houver confirmação de sucesso, pare.
5. **Trocar a API e a web.** Troque as duas na mesma operação, com as réplicas novas da API em `UniPlus:Migrations:Mode=Skip`. Confirme que ambas estão prontas e mantenha suspensas a geração de envios ao INEP e a importação de notas até terminar a conferência seguinte.
6. **Conferir depois.** Antes de liberar essas ações, rode o SQL novamente. O resultado 3 deve mostrar as duas atualizações no histórico e as três colunas de origem presentes; o resultado 4 deve mostrar as estruturas de partes e recebimentos presentes. Como as estruturas ainda não existiam no passo 1, a quantidade de envios sem parte e a de importações sem recebimento devem ser iguais às quantidades de envios e de importações do resultado 1 daquele momento; se as estruturas já existiam, compare com o resultado 4 anotado. Se a conferência falhar, pare e leve o resultado ao líder técnico; se estiver correta, libere as ações suspensas.

## Ensaio no HML

Em 18/12/2026, o HML (API v0.107.0, nenhuma das duas atualizações do banco aplicada) tinha 3 envios ao INEP e 2 importações de notas, todos do mesmo processo seletivo e da mesma etapa, e nenhum arquivo importado mais de uma vez: edição 2024 com 1 envio e nenhuma importação; edição 2025 com 1 envio e 2 importações; edição 2026 com 1 envio e nenhuma importação. São dados de teste. Por isso o ensaio para no passo 2 e o líder técnico confirma o tratamento. A proposta é gerar, depois da troca, um envio novo para cada uma das três edições, baixar o arquivo de cada parte e, na edição 2025, importar um arquivo de retorno de teste para cada parte do envio novo, e então conferir na lista de edições que a situação da consulta ao INEP está correta. Nenhum registro é alterado ou apagado direto no banco.

## Condições de parada

- Faltam estruturas necessárias na conferência inicial.
- Há envio ou importação antigos, ou arquivo importado mais de uma vez na mesma edição.
- O job falhou ou não teve sucesso confirmado.
- A API ou a web não está pronta, ou a conferência posterior falhou.

## O que fica de fora

O tratamento de envios e importações antigos, se existirem, é decidido pelo líder técnico. A regra de unicidade já faz parte da atualização do banco.
