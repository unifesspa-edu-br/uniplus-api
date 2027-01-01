# Guia de configuração de cifragem (`UniPlus:Encryption`)

A `uniplus-api` cifra dados sensíveis (cursor de paginação, payload de Idempotency-Key e, futuramente, outros campos do Domínio) por meio de `IUniPlusEncryptionService`. A mesma seção de configuração também escolhe o provider de `IUniPlusBlindIndexService` — o índice cego (HMAC) usado para buscar ou garantir unicidade de um valor cifrado sem decifrá-lo (ADR-0121), cujo primeiro consumidor é a unicidade de CPF na inscrição do candidato (Seleção). A escolha do provider e suas credenciais entram via configuração `IConfiguration` / variáveis de ambiente, sob a seção `UniPlus:Encryption`.

A combinação de provider + campos dependentes é validada **no boot**. Configurações incoerentes derrubam o pod no startup com mensagem específica, em vez de retornar `500 Internal Server Error` silencioso na primeira requisição que toca cifragem. A validação combinada está em `EncryptionOptionsValidator` (registrado por `AddUniPlusEncryption`).

## Matriz de campos por provider

| Campo | `local` | `vault` | Observação |
|---|:---:|:---:|---|
| `Provider` | obrigatório | obrigatório | Valores aceitos: `"local"`, `"vault"` (case-insensitive). |
| `LocalKey` | **obrigatório** | ignorado | Chave AES-GCM 256 em Base64 (32 bytes após decode). |
| `VaultAddress` | ignorado | **obrigatório** | URL absoluta `http`/`https`. Em standalone: `http://platform-vault-uniplus-standalone.vault.svc.cluster.local:8200`. |
| `KubernetesRole` | ignorado | obrigatório (produção) | Role Kubernetes auth registrada no Vault. **Mutuamente exclusivo** com `VaultToken`. |
| `VaultToken` | ignorado | obrigatório (dev/CI) | Token estático para testes de integração — **nunca usar em produção**. **Mutuamente exclusivo** com `KubernetesRole`. |
| `VaultTransitMount` | ignorado | opcional | Mount do engine `transit`. Default: `"transit"`. |
| `KubernetesJwtPath` | ignorado | opcional | Path do JWT do Service Account. Default: `/var/run/secrets/kubernetes.io/serviceaccount/token`. |
| `TempoLimiteDaChamadaAoVault` | ignorado | opcional | Tempo limite de **cada chamada** ao Vault (cifra, decifra, índice cego e login), no formato `00:00:10` — um valor só de segundos como `10` é lido como dias. Default: `00:00:10`; máximo `00:00:30` (pior caso são 4 chamadas, 4 × 30 s = 2 min, igual a `PrazoDeRecuperacao`). Zero, negativo ou acima do máximo impedem a subida. |
| `BlindIndexKeyVersion` | ignorado | opcional | Versão **fixa** da chave HMAC do índice cego (`transit/hmac/<keyName>/sha2-256`) para a chave que não consta em `BlindIndexKeyVersions`. Default: `1`. Não tem efeito no provider `local` — a derivação por HKDF não versiona. |
| `BlindIndexKeyVersions` | ignorado | opcional | Mapa `nome da chave no Vault → versão fixa` (ex.: `UniPlus:Encryption:BlindIndexKeyVersions:<keyName>=2`). A chave listada usa a versão do mapa; a não listada usa `BlindIndexKeyVersion`. Cada nome e cada versão (>= 1) são validados na inicialização. |

Quando `Provider=vault`, exatamente um entre `KubernetesRole` e `VaultToken` precisa estar definido. A exclusividade é deliberada: o auth method de `VaultTransitEncryptionService` é determinado pela configuração — `KubernetesRole` ativa Kubernetes auth (lê o JWT do Service Account em `KubernetesJwtPath`); `VaultToken` ativa token auth. Não há escolha silenciosa de outro método de autenticação. Se a configuração disser "K8s" mas o JWT não estiver disponível em disco (ou estiver vazio), o serviço falha no primeiro resolve com mensagem específica citando o path esperado, em vez de cair para outro auth method.

`TempoLimiteDaChamadaAoVault` vale **por chamada**: cada chamada ao Vault (cifra, decifra, índice cego e login) precisa responder dentro desse tempo, e para trocar o valor usa-se a variável `UniPlus__Encryption__TempoLimiteDaChamadaAoVault`. Ele não se confunde com `UniPlus:Idempotency:PrazoDaCifra` (ADR-0027), que limita a espera total da cifra na idempotência: os dois limites são independentes e vale o que vencer primeiro; em qualquer um dos casos a transação é desfeita e a resposta não traz detalhe do Vault. O login esgotado não fica guardado — a operação seguinte tenta um login novo.

## Variáveis de ambiente equivalentes

ASP.NET Core mapeia `:` em settings para `__` em env vars:

```bash
UNIPLUS__ENCRYPTION__PROVIDER=local
UNIPLUS__ENCRYPTION__LOCALKEY=<base64-32-bytes>
# ou
UNIPLUS__ENCRYPTION__PROVIDER=vault
UNIPLUS__ENCRYPTION__VAULTADDRESS=http://platform-vault-uniplus-standalone.vault.svc.cluster.local:8200
UNIPLUS__ENCRYPTION__KUBERNETESROLE=uniplus-api
```

## Gerar uma chave local para dev/CI

```bash
head -c 32 /dev/urandom | base64
```

A chave gerada nunca deve ser commitada. Em CI vive como segredo do runner; em ambientes Kubernetes, custodiada no Vault em `secret/<env>/uniplus-api/encryption-local` e materializada como Secret K8s via External Secrets Operator.

## Diagnóstico — os erros de configuração estouram no boot

Qualquer config inválida derruba o pod com `CrashLoopBackOff` no startup, antes do app aceitar tráfego. Dois mecanismos cooperam para isso:

1. **`EncryptionOptionsValidator` + `ValidateOnStart()`** — checa as settings que não dependem de recursos externos (provider conhecido, LocalKey 32 bytes Base64, VaultAddress como URL absoluta http/https, exclusividade KubernetesRole vs VaultToken). Falha → `OptionsValidationException` no `IStartupValidator.Validate()`.
2. **`EncryptionWarmupHostedService`** — força a resolução do singleton `IUniPlusEncryptionService` no `Host.StartAsync`, propagando qualquer falha do construtor (JWT do ServiceAccount ausente, conteúdo whitespace, `KubernetesJwtPath` em branco) como exceção que aborta o boot.

| Sintoma no log | Mecanismo | Causa |
|---|---|---|
| `UniPlus:Encryption:LocalKey é obrigatório quando Provider = 'local'` | Validator | `Provider=local` (default) mas chave ausente. Provavelmente faltou `ExternalSecret` no chart Helm. |
| `UniPlus:Encryption:LocalKey não é uma string Base64 válida` | Validator | Chave contém caracteres inválidos. Regere com o comando acima. |
| `UniPlus:Encryption:LocalKey deve ter 32 bytes (256 bits) após decode Base64` | Validator | Chave com tamanho errado — AES-GCM-256 exige exatamente 32 bytes. |
| `UniPlus:Encryption:Provider inválido: '...'` | Validator | Valor digitado não está em `{local, vault}`. |
| `UniPlus:Encryption:VaultAddress é obrigatório quando Provider = 'vault'` | Validator | Esqueceu de plugar o endereço do Vault nos values do environment. |
| `UniPlus:Encryption:VaultAddress inválido: '...' Deve ser uma URL absoluta com scheme http ou https` | Validator | Endereço sem scheme ou com scheme inesperado (ex.: `file://`). |
| `UniPlus:Encryption:TempoLimiteDaChamadaAoVault deve ser maior que zero e até 00:00:30` | Validator | Tempo limite fora do intervalo ou em formato errado (ex.: `10`, lido como 10 dias). Informe `00:00:10` (horas, minutos e segundos). |
| `UniPlus:Encryption: KubernetesRole e VaultToken são mutuamente exclusivos` | Validator + construtor | Ambos definidos simultaneamente. Em produção, manter apenas `KubernetesRole`. |
| `UniPlus:Encryption: nem KubernetesRole nem VaultToken estão definidos` | Validator + construtor | Authentication method não configurado. |
| `JWT do ServiceAccount não encontrado em '...'` | Warmup hosted service | `Provider=vault` + `KubernetesRole` definido, mas o arquivo do JWT não existe no path configurado. Verificar `automountServiceAccountToken=true` e volume projetado do SA. |
| `JWT do ServiceAccount em '...' está vazio` | Warmup hosted service | Arquivo presente mas sem conteúdo. O kubelet costuma re-popular automaticamente; verificar logs e estado do volume projetado. |
| `UniPlus:Encryption:KubernetesJwtPath está vazio` | Warmup hosted service | Path não configurado. Default é `/var/run/secrets/kubernetes.io/serviceaccount/token`; raramente precisa ser override. |

## Por que validar no boot

A escolha do `IUniPlusEncryptionService` (`LocalAesEncryptionService` vs `VaultTransitEncryptionService`) é resolvida por factory delegate em `CryptographyServiceCollectionExtensions`. Sem o validator + warmup, `Provider=local` sem `LocalKey` só estouraria quando o serviço é instanciado pelo DI **na primeira requisição** que toca cifragem (rota de Idempotency-Key, por exemplo). O consumer receberia `500 Internal Server Error` e o operador precisaria correlacionar log da API com mudanças de configuração — diagnóstico caro em produção.

`OptionsValidationException` no `ValidateOnStart` + falha-no-construtor via `EncryptionWarmupHostedService` transformam todos esses cenários em `CrashLoopBackOff` claro: o pod nunca chega a aceitar tráfego com configuração inconsistente.

## Test factories

`ApiFactoryBase` (em `tests/Unifesspa.UniPlus.IntegrationTests.Fixtures/`) carrega `appsettings.Development.json` que já provê `UniPlus:Encryption:LocalKey` para dev/CI. Por isso o warmup hosted service roda normalmente nos integration tests do projeto. Caso uma fixture específica precise mockar o pipeline sem cifragem real (cenário raro), o pattern do `DisableWolverineRuntimeForTests` é o template para criar um filtro análogo via heurística estável de `ImplementationType`.

## Relação com Vault Transit

A trilha Vault Transit em produção depende de:

1. Mount do Transit do ambiente, chaves, política e role de autenticação no Vault. A lista completa das chaves do cofre está em `docs/vault-caminhos.md` do repositório de infraestrutura.
2. Valores do chart `uniplus-api-host` no repositório de infraestrutura. O portal não cifra e não depende do cofre.

O cadastro de assinantes usa estas três chaves:

- `uniplus-configuracao-identificadores-aesgcm`: cifra o CPF.
- `uniplus-configuracao-identificadores-hmac`: cria o índice que localiza o CPF sem decifrá-lo.
- `uniplus-configuracao-contatos-aesgcm`: cifra o e-mail e o telefone.

As portarias das bancas usam a chave `uniplus-selecao-contatos-aesgcm`, que cifra o telefone e o e-mail de contato de cada pessoa. Crie a chave no cofre e inclua os caminhos `encrypt` e `decrypt` dela na política `uniplus-api-host` antes de subir a versão que a usa.

A API sobe mesmo que falte uma chave no cofre ou que a política não permita usá-la. A falta aparece em `/health` (ver [Verificação das chaves do Vault](#verificação-das-chaves-do-vault)), e a operação que depende da chave falha: no cadastro de assinantes, o cadastro ou o aceite de convite. Antes de subir a versão nova, siga o [roteiro de conferência das chaves do cofre](../scripts/implantacao/conferencia-das-chaves-do-cofre/roteiro.md).

Enquanto o Transit não está disponível em um environment, o provider default `local` permanece adequado para dev/CI desde que a chave esteja presente.

## Verificação das chaves do Vault

Com `Provider=vault`, `/health` traz a verificação `chaves-do-vault`, que usa cada chave da API na operação para a qual ela existe: cifrar e decifrar, ou calcular o HMAC na versão fixa. O valor usado é fixo e sem dado pessoal, nada é gravado e a chave que falta não é criada. Com `Provider=local`, a verificação não existe.

- **Estado:** a falta de uma chave, a falta de permissão ou o Vault fora do ar deixam a verificação `Degraded`. `/health/ready` e `/health/live` não mudam.
- **Onde ver a chave que falhou:** a resposta pública traz só o nome da verificação e o estado. O registro da aplicação, em nível `Warning`, traz o nome da chave, o uso e o motivo.
- **Tempo:** cada chave tem 2 segundos para responder, e o resultado, bom ou ruim, é reaproveitado por 60 segundos. Criada a chave ou corrigida a política, a verificação volta a `Healthy` depois desse intervalo, sem reiniciar a API.

| Motivo no registro | Causa provável |
|---|---|
| `ausente ou sem permissão` | O Vault respondeu 403. Com a política da API, que só permite usar as chaves, a chave que não existe e a chave fora da política dão a mesma resposta: conferir as duas coisas. |
| `não encontrada` | A chave não existe no mount configurado. |
| `sem resposta no prazo` | O Vault não respondeu em 2 segundos. |
| `sem conexão com o Vault` | Endereço errado, rede ou Vault fora do ar. |
| `credencial de acesso ao Vault não lida` | O arquivo do JWT do ServiceAccount não pôde ser lido. |
| `resposta inválida` | A resposta não é a do Transit engine, ou o valor decifrado não é o que foi cifrado. |
| `falha HTTP nnn` | Outra recusa do Vault, como a versão da chave HMAC que não existe (400) ou o Vault selado (503). |

Os mesmos motivos aparecem no registro da aplicação das operações de cifra, em nível `Warning`: `Operação de cifra no Vault falhou para a chave '<nome>': <motivo>`. Lá, o prazo é o `TempoLimiteDaChamadaAoVault` (default `00:00:10`), não os 2 segundos da verificação.

### Declarar uma chave nova

A verificação reúne as constantes marcadas com `[ChaveDoVault]` em todos os projetos que a API alcança; não há lista à parte. Ao criar uma chave:

1. Declare a constante numa classe com nome terminado em `EncryptionKeys` ou, fora dela, com um destes nomes: `NomeDaChave`, `NomeDaChaveDeCifra` ou `EncryptionKeyName`. É por esses nomes que o teste de arquitetura `ChavesDoVaultMarcadasTests` acusa a constante sem a marca.
2. Marque a constante com o uso:

   ```csharp
   [ChaveDoVault(UsoDaChaveDoVault.CifrarEDecifrar)]
   public const string ContatosAesGcm = "uniplus-configuracao-contatos-aesgcm";

   [ChaveDoVault(UsoDaChaveDoVault.CalcularHmac)]
   public const string IdentificadoresHmac = "uniplus-configuracao-identificadores-hmac";
   ```

3. Acrescente a chave à lista esperada em `ChavesDoVaultVerificadasNoHostTests` e peça à infraestrutura a criação da chave e a permissão na política.

A chave do cursor de paginação é configurável (`UniPlus:Pagination:Cursor:KeyName`): a verificação usa o nome em uso, sem marca na constante padrão.

## Índice cego (`IUniPlusBlindIndexService`)

Mesma seção `UniPlus:Encryption`, mesmo `Provider` — escolher `vault` ou `local` troca os dois serviços (cifra e índice cego) juntos, nunca um sem o outro.

- **Provider `local`:** HMAC-SHA256 com uma subchave derivada de `LocalKey` por HKDF-SHA256, com `info = "uniplus-indice-cego:" + keyName`. A subchave nunca é `LocalKey` diretamente — cada `keyName` tem a sua, derivada; a mesma `LocalKey` com `keyName` diferentes produz índices diferentes e não comparáveis entre si.
- **Provider `vault`:** `transit/hmac/<keyName>/sha2-256`, com `key_version` fixado por `BlindIndexKeyVersion` (ver matriz acima). O HMAC devolvido pelo Vault vem prefixado com a versão (`vault:v1:<base64>`) — o serviço descarta esse prefixo antes de devolver o índice; o que é gravado no banco é só o valor HMAC.

### Por que a versão da chave é fixa, não "a mais recente"

O índice cego serve de chave de busca (ex.: unicidade de CPF por processo seletivo). Se o índice acompanhasse a versão mais recente da chave automaticamente, **girar a chave no Vault por qualquer motivo trocaria todos os índices já gravados em silêncio**, e nenhuma busca por um valor antigo encontraria a linha correspondente — a unicidade quebraria sem erro nenhum, só resultados que deixam de aparecer.

### Procedimento de rotação (ou troca de provider)

Rotacionar a chave HMAC no Vault, ou trocar `Provider` de `local` para `vault` (ou vice-versa), muda a função que produz o índice — os índices já gravados ficam órfãos (nenhuma busca por eles bate mais). Não é uma operação de "rodar e esquecer":

1. Girar a chave no Vault (`POST transit/keys/<keyName>/rotate`) ou preparar o novo provider — a versão antiga continua decifrável, só não é mais a versão corrente.
2. Decifrar (não o índice — o **valor original protegido**, via `IUniPlusEncryptionService`) cada linha que tem índice da versão antiga.
3. Recalcular o índice de cada uma com a chave/versão nova.
4. Só então atualizar `BlindIndexKeyVersion` (ou `Provider`) na configuração do deploy, depois que todas as linhas tiverem o índice novo gravado — nunca antes, senão o período de transição tem linhas com índices de duas gerações e nenhuma query cobre as duas ao mesmo tempo.

**Os passos 2-4 não convivem com escrita concorrente nem com deploy incremental.** Entre regravar a primeira linha (passo 3) e atualizar a configuração de todas as instâncias (passo 4), toda instância ainda calculando pela versão antiga deixa de encontrar as linhas já migradas — uma checagem de unicidade concorrente nesse intervalo pode admitir duplicata. Um deploy rolling piora isso: instâncias velha e nova convivem, cada uma calculando uma versão diferente, para a mesma tabela. Este procedimento só é seguro com escrita pausada durante o período de regravação **e** troca de configuração atômica em todas as instâncias (nunca rolling) — ou com um desenho que consulte as duas versões até a migração e o deploy terminarem, o que este plano ainda não detalha.

Sem um consumidor com volume de dados em produção ainda, este procedimento continua sendo plano, não ferramenta — a primeira aplicação real (unicidade de CPF na inscrição) é o gatilho para detalhá-lo e automatizá-lo.

### Versão da chave por nome (`BlindIndexKeyVersions`)

A ADR-0121 decide uma chave HMAC por módulo, nunca compartilhada. Por isso a versão fixa é resolvida por
`keyName`: `BlindIndexKeyVersions` é um mapa `keyName → versão`, e a chave que não consta nele usa
`BlindIndexKeyVersion`. Assim cada módulo gira a própria chave sem alterar o índice dos demais, e a
Seleção continua com a versão que já usa (nenhum índice gravado muda de valor). Nome vazio ou versão
menor que 1 em qualquer entrada do mapa recusa a inicialização com `Provider=vault`. O procedimento de
rotação acima vale para cada entrada do mapa, isoladamente.

## Referência cruzada

- ADR-0027 — Idempotency-Key (boundary validation completada por este fix).
- ADR-0010 — Estratégia de segredos via Vault + ESO.
- ADR-0121 — Cifra em repouso; emenda do índice cego (primeiro consumidor, versão fixa, rotação).
- ADR-0136 e ADR-0081 — classificação de proteção de dados; emenda da cifra só de `Identificador`.
- Story uniplus-infra#219 — stand-up do Vault Transit no standalone.
- Story uniplus-infra#220 — wire-up `uniplus-api → Vault Transit`.
