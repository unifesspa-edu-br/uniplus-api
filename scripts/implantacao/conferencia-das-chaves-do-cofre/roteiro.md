# Conferência das chaves do cofre

Objetivo: antes de subir a versão nova da API em um ambiente, confirmar que as três chaves do cadastro de assinantes existem no cofre desse ambiente e que a política `uniplus-api-host` as lista. Sem isso, o cadastro de assinante e o aceite do convite respondem erro interno na primeira pessoa que usar.

**Nada deste roteiro na PRD sem ordem expressa do líder técnico, dada no terminal de quem executa. No HML, a equipe de implantação faz a conferência antes de levar a versão.** Os passos 1 e 2 são somente leitura. Não registre valores de chaves, tokens ou segredos.

Pré-requisitos: use uma identidade com permissão para ler as chaves e a política no cofre do ambiente. O ambiente `hml` ou `prd` define o ponto de montagem (`mount`) do cofre, `uniplus-<ambiente>-transit`. A prova pelo uso no HML só vale se a API do HML já estiver na versão com o cadastro de assinantes.

## Passos

1. **Conferir as chaves.** Defina o ambiente como `hml` ou `prd` e execute os comandos abaixo. Cada consulta deve devolver `aes256-gcm96`, inclusive para a chave de índice. Se uma chave estiver ausente, a consulta falhar ou o tipo for diferente, **pare** a implantação antes de subir a versão nova.

   ```bash
   ambiente=hml # troque para prd quando for o caso
   mount="uniplus-${ambiente}-transit"
   vault read -field=type "$mount/keys/uniplus-configuracao-identificadores-aesgcm"
   vault read -field=type "$mount/keys/uniplus-configuracao-identificadores-hmac"
   vault read -field=type "$mount/keys/uniplus-configuracao-contatos-aesgcm"
   ```

2. **Conferir a política.** A política `uniplus-api-host` deve permitir `update` nos caminhos `encrypt` e `decrypt` das duas chaves de cifra e nos caminhos `hmac` e `hmac/.../*` da chave de índice, no mount do ambiente. Com o mesmo `mount` do passo 1, execute:

   ```bash
   if politica=$(vault policy read uniplus-api-host); then
       faltou=0
       for caminho in \
           "$mount/encrypt/uniplus-configuracao-identificadores-aesgcm" \
           "$mount/decrypt/uniplus-configuracao-identificadores-aesgcm" \
           "$mount/encrypt/uniplus-configuracao-contatos-aesgcm" \
           "$mount/decrypt/uniplus-configuracao-contatos-aesgcm" \
           "$mount/hmac/uniplus-configuracao-identificadores-hmac" \
           "$mount/hmac/uniplus-configuracao-identificadores-hmac/*"; do
           if ! printf '%s\n' "$politica" | grep -Fq "path \"$caminho\" { capabilities = [\"update\"] }"; then
               printf 'Não está na política: %s\n' "$caminho"
               faltou=1
           fi
       done
       if [ "$faltou" -eq 0 ]; then
           printf 'Todos os caminhos foram encontrados.\n'
       fi
   else
       printf 'Não foi possível ler a política.\n'
   fi
   ```

   Se algum caminho não for encontrado ou não for possível ler a política, **pare**. O comando procura o formato aplicado pela configuração do cofre; se a política tiver outra apresentação, peça à infraestrutura que confira as permissões.

3. **Corrigir o que faltar.** Se faltar uma chave ou uma linha da política, não suba a versão nova. Peça à infraestrutura que aplique novamente `scripts/servicos-no-host/configurar-vault.sh` do repositório de infraestrutura para o ambiente. O roteiro pode ser aplicado novamente sem criar cópias das chaves. Criar a chave à mão não basta, pois a política dá permissão para cada chave separadamente. Repita os passos 1 e 2.

4. **Provar pelo uso somente no HML.** Se a API do HML já estiver na versão com o cadastro de assinantes, cadastre um assinante de uma pessoa fictícia do portal, nunca uma pessoa real, e espere a resposta 201. Uma resposta 500 nesse cadastro indica possível falta de chave ou de permissão na política; **pare** e peça a verificação à infraestrutura. Na PRD, nunca faça cadastro para provar: valem somente as leituras dos passos 1 e 2.

## Condições de parada

- Uma chave não existe, não pode ser lida ou tem tipo diferente de `aes256-gcm96`.
- Uma linha necessária da política não é encontrada ou a política não pode ser lida.
- A prova pelo uso no HML, quando aplicável, não retorna 201.

## O que fica de fora

A conferência da existência de todas as chaves na subida da API não faz parte deste roteiro. A lista completa das chaves do cofre está em `docs/vault-caminhos.md` do repositório de infraestrutura.
