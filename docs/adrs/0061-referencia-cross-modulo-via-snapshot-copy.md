---
status: "accepted"
date: "2026-05-14"
decision-makers:
  - "Tech Lead (CTIC)"
consulted: []
informed:
  - "Equipe Uni+"
---

# ADR-0061: Referência cross-módulo via snapshot-copy (não FK)

## Contexto e enunciado do problema

[ADR-0056](0056-modulo-configuracao-e-read-side-via-reader.md) estabelece o desmembramento read-side cross-módulo: módulos consomem dados de referência uns dos outros via `IXxxReader` em assemblies `.Contracts`. A ADR deixou implícita uma questão crítica sobre **semântica de escrita** quando uma entidade de domínio em um módulo referencia um catálogo em outro módulo.

Exemplo concreto: `Selecao.LocalProva` (local de prova) precisa do endereço físico. Per [ADR-0056](0056-modulo-configuracao-e-read-side-via-reader.md), o endereço vive em `Parametrizacao.Endereco`. Pergunta: `LocalProva.EnderecoId` carrega referência viva por foreign key para `Endereco` em outro banco, ou tira snapshot dos dados do endereço no momento do binding?

A restrição é firme: per [ADR-0054](0054-naming-convention-e-strategy-migrations.md) e `docs/guia-banco-de-dados.md`, a plataforma usa **bancos PostgreSQL isolados por módulo** (connection strings e usuários separados). Não há schema compartilhado; **FK cross-banco não é exequível** no PostgreSQL.

Diretriz do sponsor durante o brainstorming do TechSpec (2026-05-13): "Não pretendo fazer FK cross-db, podemos apenas usar os dados para evitar ficar cadastrando manual toda vez e usar os dados com snapshot no destino".

Isso é coerente com dois patterns já binding no projeto:

- **RN08** de `docs/visao-do-projeto.md` — congelamento de parâmetros no `Edital.Publicar()`: cada parâmetro que influencia a classificação é snapshotado no edital para que auditoria retrospectiva reproduza exatamente o estado da publicação.
- **Pattern 1 do [ADR-0057](0057-areas-rbac-snapshot-historia-invariantes.md)** — snapshot do `Proprietario` + `AreasDeInteresse` de cada item de catálogo referenciado por um edital, persistido em `EditalGovernanceSnapshot`.

Esta ADR estende a mesma disciplina ao binding cross-módulo de dados de referência: quando uma entidade de domínio do módulo A se vincula a um catálogo do módulo B, a operação copia os dados relevantes para dentro da entidade consumidora como value object imutável.

## Drivers da decisão

- **Reprodutibilidade legal**: RN08 e [ADR-0057](0057-areas-rbac-snapshot-historia-invariantes.md) já estabelecem snapshot como disciplina do projeto.
- **Isolation de bancos**: FK cross-banco não é opção técnica.
- **UX admin**: admin não quer redigitar o mesmo endereço de Marabá toda vez (validado pelo protótipo).
- **Operacionalidade**: evitar projection machinery (consumers Kafka, replay, reconciliação) para um caso 1-DB → 1-consumer.
- **Defensibilidade em mandado de segurança**: "qual endereço foi comunicado ao candidato?" deve ser respondível independentemente de edições posteriores no catálogo.

## Opções consideradas

- **A**: Validação síncrona cross-DB via `IXxxReader.ExisteAsync` no handler, sem snapshot.
- **B**: Projeção Kafka — réplica local read-only de `Endereco` em `Selecao`.
- **C**: Nenhuma referência — admin redigita endereço a cada `LocalProva`.
- **D**: Re-resolução ao vivo na leitura, sem snapshot.
- **E**: Snapshot-copy (value object embedded) com `OrigemId` opcional para rastreabilidade (escolhida).

## Resultado da decisão

**Escolhida:** "E — snapshot-copy via value object embedded, com `{Catalogo}OrigemId` opcional como rastreabilidade sem FK", porque entrega o ganho de UX (admin escolhe de catálogo) sem perder a defensibilidade do snapshot, e respeita a isolation entre bancos.

### Regras do pattern

1. A entidade consumidora armazena os dados do catálogo como **value object embedded** (EF Core `OwnsOne`), não apenas como ID por foreign key.
2. A entidade consumidora opcionalmente armazena `{Catalogo}OrigemId: Guid?` como **rastreabilidade** — aponta para a linha do catálogo de origem, mas **sem FK no banco**.
3. `IXxxReader.ObterPorIdAsync` e `ListarVisiveisAsync` suportam a **UI admin de seleção** (admin escolhe linha existente em vez de digitar campos).
4. A operação de escrita resolve os dados do catálogo via reader e **copia** os campos relevantes para o value object embedded.
5. Edições subsequentes na linha-fonte do catálogo **não** propagam para a entidade consumidora. Snapshot é imutável pela vida da entidade (sujeito a soft-delete ou re-bind explícito).
6. **Nenhuma declaração `FOREIGN KEY`** existe no banco consumidor apontando para o banco produtor.

> **Emenda (2026-09-01):** a [ADR-0129](0129-identidade-da-origem-decide-conformidade.md) promoveu `{Catalogo}OrigemId` de rastreabilidade **opcional** a **chave de decisão obrigatória** nas entidades cujo snapshot participe de decisão do sistema — a comparação que conclui "isto é aquilo" passa a ser por identidade, nunca pelo código congelado. O código continua persistido, exibido e publicado no envelope: ele é o que se mostra ao humano. O mecanismo não muda (segue sem FK cross-banco, regra 6); muda o papel do campo, e a regra 5 ganha a leitura de que a imutabilidade do snapshot é justamente o motivo de a identidade ser necessária — o código congelado envelhece por construção. A referência por `AreaCodigo` descrita em "Onde o pattern NÃO se aplica" segue legítima, porque ali o código é imutável por invariante do [ADR-0055](0055-organizacao-institucional-bounded-context.md). Motivo: comparar código editável fazia a verificação de conformidade legal aprovar edital satisfeito pelo documento errado quando o código era reciclado, e recusar publicação legítima quando o tipo era renomeado com a regra atualizada (`unifesspa-edu-br/uniplus-api#1372`).
>
> **Emenda (2026-12-08).** A exigência copia os formatos e o tamanho omitidos do tipo e identifica cada campo herdado. Na publicação, os campos herdados são atualizados a partir do tipo vigente; os valores finais ficam gravados na versão. Tanto na gravação direta quanto na aplicação de modelo, se o padrão contiver formatos não aceitos pelo envio, a exigência deve declarar formatos próprios aceitos.
>
> **Emenda (2026-12-13).** A política de arquivo do tipo de documento inclui o intervalo de arquivos por apresentação: mínimo e máximo. O tipo fornece o par, e a exigência pode substituir os dois valores juntos. Na primeira publicação e para as exigências novas de uma retificação, o par herdado é atualizado a partir do tipo vigente; a exigência mantida na retificação conserva o par congelado, inclusive a ausência histórica, e a reincluída com a mesma chave recupera a última configuração publicada. A versão publicada guarda os valores efetivos e sua origem, herdada ou declarada. Uma apresentação só conta quando atinge o mínimo de arquivos verificados. O máximo é conferido ao reservar o envio, contando os arquivos verificados, os em verificação e as reservas de envio ainda válidas, de modo que duas reservas simultâneas não ocupem o mesmo último lugar; na correção, conta o conjunto que ficará depois das retiradas propostas, e o arquivo cuja retirada foi proposta continua valendo até o envio da correção; o mínimo, ao concluir o formulário ou a correção. Uma exigência já publicada sem o par conserva a regra histórica: não há máximo configurado e uma apresentação conta com ao menos um arquivo verificado, sem alterar os bytes, o ETag ou a exportação da versão publicada. Para todo documento, a pessoa candidata pode baixar cada arquivo e, enquanto o período estiver aberto, excluir e enviar novo arquivo, nas condições de estado do documento e de correção já vigentes (por exemplo, o arquivo cuja retirada foi proposta continua valendo até o envio da correção). A tela mostra cada arquivo quando houver mais de um. Decisão do líder técnico de 13/12/2026; [uniplus-api#1220](https://github.com/unifesspa-edu-br/uniplus-api/issues/1220).

### Exemplo: `LocalProva` referenciando `Endereco`

`Selecao.LocalProva`:

```csharp
public sealed class LocalProva : EntityBase, IAuditableEntity
{
    public string Codigo { get; private set; }                     // "MARABA"
    public string Nome { get; private set; }                       // display
    public EnderecoSnapshot Endereco { get; private set; }         // OwnsOne — IMUTÁVEL
    public Guid? EnderecoOrigemId { get; private set; }            // rastreabilidade (sem FK)
    public int CapacidadeMaxima { get; private set; }
    public string? ResponsavelExame { get; private set; }
    public IReadOnlyList<string> CondicoesAcessibilidade { get; }
    // governança de áreas per ADR-0057
}

public sealed record EnderecoSnapshot(
    string CEP,
    string Logradouro,
    string Numero,
    string? Complemento,
    string Bairro,
    string Municipio,
    string MunicipioIbgeId,
    string UF);
```

Quando admin cria um `LocalProva` via `POST /api/admin/selecao/locais-prova`, o handler:

1. Chama `_enderecoReader.ObterPorIdAsync(command.EnderecoOrigemId)`.
2. Devolve `Result.Failure(DomainError("LocalProva.EnderecoOrigemNaoEncontrado", ...))` se nada vier.
3. Senão monta `EnderecoSnapshot` a partir da resposta do reader.
4. Cria o agregado `LocalProva` com o snapshot dentro.
5. Persiste.

Os campos de endereço ficam congelados em `selecao.locais_prova`. Se um admin de `Parametrizacao` editar o `Endereco` depois, o `LocalProva` mantém seu snapshot original — coerente com RN08 ("auditoria deve reproduzir o estado no momento do binding").

### Onde o pattern se aplica

- `Selecao.LocalProva.Endereco` ← `Parametrizacao.Endereco` (caso sponsor-clarified).
- `Selecao.Edital.ConfiguracaoModalidade.Modalidade` ← `Parametrizacao.Modalidade` no `Publicar()` (per RN08 + Pattern 1 de [ADR-0057](0057-areas-rbac-snapshot-historia-invariantes.md)).
- `Selecao.Edital.DocumentoExigido.TipoDocumento` ← `Parametrizacao.TipoDocumento` no `Publicar()`.
- `Selecao.Edital.AtendimentoEspecial.NecessidadeEspecial` ← `Parametrizacao.NecessidadeEspecial` no `Publicar()`.
- Futuro: qualquer `Ingresso.Matricula` referenciando `Modalidade`, `TipoDocumento` etc. segue o mesmo pattern.

### Onde o pattern NÃO se aplica

- Referências intra-módulo (ex.: `Selecao.Etapa.EditalId` → `Selecao.Edital.Id`) — FK normal no mesmo banco.
- Joins dentro do mesmo DbContext entre entidades de catálogo (ex.: `Parametrizacao.TipoDocumento` referenciando outra entidade `Parametrizacao`) — FK normal.
- Referência a `OrganizacaoInstitucional.AreaOrganizacional` via `AreaCodigo: string` — é por código (não por id) e `AreaCodigo` é imutável post-criação per Invariante 2 do [ADR-0055](0055-organizacao-institucional-bounded-context.md). Mesma disciplina por mecanismo diferente.

### Por que `OrigemId` opcional mas sem FK

`EnderecoOrigemId` serve para:

- **UX admin**: "este LocalProva veio do Endereco X — abre o original para comparar".
- **Relatórios de auditoria**: "todos os LocalProva criados a partir do Endereco X".

Não é garantia referencial. A linha-fonte pode ter sido soft-deletada; o ID de rastreabilidade permanece. Relatórios lidam com `IsDeleted` graciosamente via agregador de aplicação.

### Papel do reader

`IEnderecoReader` (e análogos) tem três usos:

1. **Listas de seleção admin** — `ListarVisiveisAsync` popula pickers.
2. **Validação na escrita** — `ObterPorIdAsync` resolve a linha-fonte para montar o snapshot.
3. **Workflow opcional de re-bind** — admin pode re-resolver `LocalProva.EnderecoOrigemId` e atualizar o snapshot (ação explícita, auditada).

O reader **não** materializa o valor continuamente na entidade consumidora. Não há tabela de projeção espelhando `Endereco` em `Selecao`. O cache distribuído Redis 5 minutos sobre o reader (Pattern 4 do [ADR-0056](0056-modulo-configuracao-e-read-side-via-reader.md)) atende as leituras.

## Consequências

### Positivas

- **Reprodutibilidade de auditoria**: `LocalProva` histórico preserva o endereço exato que foi comunicado ao candidato no binding. Defensável em juízo.
- **Sem FK cross-banco**: respeita isolation do [ADR-0054](0054-naming-convention-e-strategy-migrations.md); zero acoplamento de schema.
- **Sem projection machinery**: nada de consumer Kafka, sem período de eventual consistency no read-side, sem risco de replay storm.
- **Coerente com RN08 e Pattern 1**: a mesma disciplina de snapshot uniformemente aplicada a referência cross-módulo e a metadata de governança de áreas.
- **Papel do reader claro**: admin escolhe de catálogo existente (UX); write copia dado (integridade).
- **Custo de armazenamento negligível**: 8 campos de endereço × 6 LocalProvas × poucos editais/ano = trivial.

### Negativas

- Duplicação de dado: se admin corrigir typo no `Endereco`, snapshots existentes mantêm valor antigo.
  **Mitigação**: operação explícita "re-bind" re-resolve e atualiza o snapshot, auditada como ação de usuário.
- Schema do `LocalProva` cresce ~8 colunas. Aceitável.

### Neutras

- `EnderecoSnapshot` (e demais snapshots de catálogo) vive na Domain do **módulo consumidor**, não no `.Contracts` do produtor — fica claro quem é dono do shape.

## Confirmação

- **Risco**: admin assume que editar `Endereco` propaga; surpresa quando histórico não muda.
  **Mitigação**: UI admin avisa ao editar Endereco: "Mudanças aplicam apenas a futuros bindings. Para atualizar LocalProva existente, use a ação Re-bind." Documentado no runbook operacional.
- **Risco**: re-bind é usado descuidadamente, destrói trilha de auditoria.
  **Mitigação**: re-bind cria nova entrada de audit log; snapshot anterior preservado em `LocalProvaHistorico` (SCD Type 2, análogo ao Pattern 2 do [ADR-0057](0057-areas-rbac-snapshot-historia-invariantes.md)). Operação deliberada com confirmação.
- **Risco**: cresce o armazenamento se muitos catálogos adotarem o pattern.
  **Mitigação**: catálogos bounded; entidades consumidoras bounded. Negligível na escala esperada.
- **Risco**: `EnderecoOrigemId` é tratado como FK real por junior dev.
  **Mitigação**: comentário no código + fitness test ArchUnitNET — nenhuma config EF Core declara `HasOne()`; é `Guid?` puro. Linter check.

## Prós e contras das opções

### A — Validação síncrona cross-DB no handler, sem snapshot

- **Prós**: sem duplicação; economia de storage; updates de endereço propagam.
- **Contras**: sem integridade no banco; prazo TTL de cache permite criação órfã (admin deleta Endereco, write acontece durante stale cache). Auditoria "qual endereço foi usado em data X?" requer join cross-banco + lógica de soft-delete — frágil.
- **Por que rejeitada**: mesmos vícios das junctions polimórficas em [ADR-0060](0060-junction-tables-por-entidade-com-view-unificada.md) — sem integridade real, audit story depende de correção da aplicação. Sponsor rejeitou explicitamente.

### B — Projeção Kafka, réplica local read-only

- **Prós**: FK real; eventual consistency; padrão event-driven.
- **Contras**: caro operacionalmente: projection handler, replay logic, dead-letter handling, jobs de reconciliação, invalidação de cache, debug de projeção stale. Prematuro para 1-DB-1-consumer. Período de eventual consistency cria bugs visíveis para usuário ("acabei de criar Endereco X — por que LocalProva não vê?").
- **Por que rejeitada**: complexidade injustificada para V1; snapshot entrega o mesmo benefício de fluxo de dado sem a maquinaria.

### C — Sem referência alguma, admin redigita endereço

- **Prós**: o mais simples possível. Zero acoplamento cross-módulo.
- **Contras**: derrota o valor validado pelo protótipo: "admins não querem recadastrar Marabá toda vez que criamos um LocalProva". Duplicação leva a typos.
- **Por que rejeitada**: sponsor escolheu manter `Endereco` reutilizável; reduz atrito.

### D — Referência viva com re-resolução em toda leitura

- **Prós**: sem staleness; sempre dado atual.
- **Contras**: derrota RN08/audit por completo — LocalProva histórico mudaria silenciosamente o endereço quando o catálogo fonte fosse editado. Mandados de segurança seriam indefensáveis.
- **Por que rejeitada**: viola a disciplina de snapshot que existe especificamente para evidência legal reproduzível.

### E — Snapshot-copy + OrigemId opcional (escolhida)

- **Prós**: discussão acima.
- **Contras**: discussão acima.

## Mais informações

- [ADR-0056](0056-modulo-configuracao-e-read-side-via-reader.md) — Módulo Parametrizacao e desmembramento read-side (esta ADR clarifica a semântica do write).
- [ADR-0057](0057-areas-rbac-snapshot-historia-invariantes.md) — Pattern 1 é precedente para snapshot-on-bind de metadata de governança.
- [ADR-0058](0058-obrigatoriedade-legal-validacao-data-driven.md) — Snapshot-on-bind para regras legais.
- [ADR-0060](0060-junction-tables-por-entidade-com-view-unificada.md) — Mesmo raciocínio de isolation entre bancos.
- RN08 de `docs/visao-do-projeto.md` — Congelamento de parâmetros no `Publicar()` do edital.
- [ADR-0054](0054-naming-convention-e-strategy-migrations.md) — Política de isolation de bancos.
- [ADR-0028](0028-versionamento-per-resource-content-negotiation.md) — Snapshot-on-bind na classificação dos candidatos.

## Emenda (2026-11-13) — um contexto só, e a fronteira continua sendo o módulo

A premissa de bancos isolados por módulo já não vale, e "mesmo DbContext → FK normal" não autoriza chave estrangeira entre módulos: os módulos internos compartilham um contexto ([ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md)), e a referência entre módulos continua por valor, sem chave estrangeira entre esquemas de módulos, travada pelo catálogo do banco. Nenhum outro trecho desta ADR muda.

**Emenda (2026-12-04) — cadastro citado por identidade não se exclui.** Desde a ADR-0129, o `{Catalogo}OrigemId` decide conformidade; excluir a linha de origem e cadastrar outra com o mesmo código cria outra identidade, e o consumidor passa a apontar para um cadastro inexistente. O cadastro citado pela configuração de um processo seletivo não excluído recusa a exclusão (409 nomeado). O módulo dono do cadastro confere a citação por um leitor no `Contracts` do módulo que cita (ADR-0170), sem chave estrangeira. A cópia congelada continua sendo o que o processo usa. O documento de rascunho que ainda não foi publicado cita o cadastro pelo código, não pela identidade, e não impede a exclusão; a publicação confere o cadastro de novo e recusa o código que não existe mais. O processo seletivo já registrado em situação de rascunho, com distribuição definida, guarda a identidade do cadastro e impede a exclusão como os demais. A recusa identifica só os processos de leitura aberta (UNI-REQ-0177); os demais são contados sem identificação, porque o rascunho só é lido por quem configura na unidade dona (UNI-REQ-0327).

A emenda também vale para modalidade, tipo de documento, tipo de fase, base legal do FADA, referência demográfica, condição de atendimento, recurso de atendimento e unidade. Tipo de etapa já é protegido, pois só é desativado. Um único leitor recebe o cadastro como parâmetro, e recusas independentes se acumulam. A unidade dona de rascunho também recusa a exclusão: a coluna do rascunho determina o acesso e sua existência só é contada, sem identificação; o código citado dentro do documento continua sem impedir a exclusão.

A emenda também vale para tipo de deficiência, tipo de banca, categoria de documento e termo de consentimento. A categoria de documento é citada apenas por banca de fase. A citação do termo protege o termo, não a versão, e é conferida antes da recusa por versão promovida.

Não há recusa por citação para tipo de processo e modelo de formulário, pois sua exclusão apenas os desativa e o registro continua existindo; o processo recebe uma cópia do modelo ao ser criado. Também não há recusa para o quadro de pesos do ENEM, pois o processo guarda o código e uma cópia dos pesos, nem para o calendário de dias úteis, pois o processo guarda os dias por valor e a origem serve apenas para rastreio. A exclusão do calendário vigente continua recusada.

## Emenda (2026-12-18) — cobertura copiada com o calendário

A cópia por valor do calendário de dias úteis inclui a cobertura declarada no cadastro, e a Seleção a usa no lugar de qualquer releitura do cadastro. A decisão está na Emenda 21 da [ADR-0109](0109-envelope-canonico-v2-do-congelamento.md).
