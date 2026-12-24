# Guia de banco de dados — uniplus-api

Referência canônica para devs que tocam persistência: naming convention, tipos PostgreSQL preferidos, soft delete, audit, value objects, migrations EF Core e troubleshooting.

> Decisões binding em [ADR-0054](adrs/0054-naming-convention-e-strategy-migrations.md). Aqui são as instruções operacionais.

## Sumário

1. [Topologia](#1-topologia)
2. [Naming convention](#2-naming-convention)
3. [Tipos PostgreSQL preferidos](#3-tipos-postgresql-preferidos)
4. [Soft delete](#4-soft-delete)
5. [Audit trail](#5-audit-trail)
6. [Value Objects](#6-value-objects)
7. [Workflow de migration](#7-workflow-de-migration)
8. [Fases das migrations](#8-fases-das-migrations)
9. [Nome da migration](#9-nome-da-migration)
10. [Constraints e índices](#10-constraints-e-índices)
11. [FKs e cascade](#11-fks-e-cascade)
12. [Rodar local](#12-rodar-local)
13. [Inspecionar schema](#13-inspecionar-schema)
14. [Cifragem at-rest](#14-cifragem-at-rest)
15. [FAQ](#15-faq)
16. [Promoção de enum → entidade](#16-promoção-de-enum--entidade)

---

## 1. Topologia

Uni+ usa um **banco único `uniplus`** com **schema por módulo** ([ADR-0097](adrs/0097-topologia-de-deploy-em-tres-apis-monolito-modular.md)). Os módulos internos coabitam a API UniPlus num processo único e compartilham **um só contexto** (`MonolitoDbContext`, [ADR-0170](adrs/0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md)): cada módulo contribui com as suas configurações e o esquema dos seus tipos, e há uma só connection string (`UniPlusDb`).

| Schema | Contribuição | Cobertura |
|---|---|---|
| `selecao` | `SelecaoContribuicao` | Processos seletivos, Editais, Candidatos, Inscrições, Cotas, Etapas |
| `ingresso` | `IngressoContribuicao` | Chamadas, Convocações, Matrículas, DocumentosMatricula |
| `configuracao` | `ConfiguracaoContribuicao` | Catálogos cross-cutting: Modalidade, NecessidadeEspecial, TipoDocumento, Endereco |
| `organizacao` | `OrganizacaoInstitucionalContribuicao` | Unidade, Instituição |
| `publicacoes` | `PublicacoesContribuicao` | Registro central dos atos normativos ([ADR-0105](adrs/0105-modulo-publicacoes-registro-central-dos-atos.md)). Nasce vazio |
| `wolverine` | — | Outbox/envelopes/dead-letters, uma única instância ([ADR-0039](adrs/0039-provisioning-schema-wolverine-via-deploy.md)) |

**Geo** (repositório dedicado, `uniplus_geo` com PostGIS) e **Portal** (`uniplus_portal`) permanecem deployables autônomos, com banco próprio.

> ⚠️ **O banco não impede mais uma chave estrangeira cross-módulo.** Com bancos separados, uma chave estrangeira não atravessava banco — o banco garantia o isolamento. Com schema por módulo, `REFERENCES selecao.processos_seletivos(id)` a partir de outro schema **funciona**. A referência cross-módulo continua sendo **por valor** ([ADR-0061](adrs/0061-referencia-cross-modulo-via-snapshot-copy.md)), mas agora quem a defende é o modelo, não o PostgreSQL. O teste de integração `IsolamentoCrossSchemaTests` planta um canário — cria a chave estrangeira cross-schema, exige que a consulta de detecção a encontre, remove-a — e só então assere que nenhuma existe.

Extensões habilitadas:

- `uuid-ossp`, `pg_trgm` — em todos os bancos de aplicação.
- `btree_gist` — pré-requisito das exclusion constraints GIST sobre intervalos temporais ([ADR-0060](adrs/0060-junction-tables-por-entidade-com-view-unificada.md)) e sobre a ordem dos nós da estrutura de exigências. Existe **uma vez só**, no script compartilhado `Infrastructure.Core/Persistence/Scripts/Pre/001_extensao_btree_gist.sql` (idempotente, `CREATE EXTENSION IF NOT EXISTS`), que roda antes de tudo e antes dos scripts dos módulos. Os containers efêmeros dos testes de integração não executam o `init-db`, então esse script é a única fonte. A aplicação viva é a constraint `ex_tipos_de_ato_publicado_codigo_vigencia`, no schema `publicacoes`, que impede duas versões vivas do mesmo tipo de ato de valerem no mesmo dia. Como a constraint vive em script SQL e não no modelo do EF, `TipoAtoPublicadoPersistenceTests` consulta o `pg_constraint` para garantir que ela existe.
- `pg_trgm` — índices GIN de trigramas da busca textual; declarada no modelo (`HasPostgresExtension`), e a migration a cria. A busca sem acento e sem caixa não usa `unaccent`: compara o termo, normalizado pela aplicação, com colunas geradas pelo banco com a função da plataforma `plataforma.normalizar_para_comparacao` (exemplo: `unidades.nome_para_busca`, cada uma com o seu índice trigrama no modelo). O `unaccent` fica só nos bancos do Portal e do Geo.

Há **uma migration inicial**, `Inicial`, do `MonolitoDbContext`, que fica fixa; cada mudança de modelo entra numa migration nova, somada às existentes, preservando os dados (ADR-0170, emendas 2 e 3). Há **um histórico** (`plataforma.__EFMigrationsHistory`). O que o EF não representa vive em scripts SQL idempotentes dentro de cada módulo, e a subida roda: bloqueio consultivo do banco → scripts `Pre` → `MigrateAsync` → scripts pós → etapa posterior de cada módulo (§ 7). A subida roda antes do runtime Wolverine (ordem verificada por `MigrationBeforeWolverineRuntimeOrderTests`).

## 2. Naming convention

Aplicada automaticamente via NuGet `EFCore.NamingConventions` + `UseSnakeCaseNamingConvention()` no helper `UseUniPlusNpgsqlConventions` (`Infrastructure.Core/Persistence/UniPlusDbContextOptionsExtensions.cs`). Cobre:

| Elemento | Regra | Exemplo |
|---|---|---|
| Tabela | `snake_case`, núcleo no plural pt-BR, até 30 caracteres (definido via `ToTable("...")`) | `editais`, `inscricoes`, `processos_seletivos`, `aceites_do_termo` |
| Coluna | `snake_case` automático (sem `HasColumnName`) | `created_at`, `numero_edital`, `nome_civil` |
| PK | `pk_<tabela>` | `pk_editais` |
| FK | `fk_<tabela>_<referenciada>_<coluna>` | `fk_etapas_editais_edital_id` |
| Índice | `ix_<tabela>_<coluna>` | `ix_inscricoes_candidato_id_edital_id` |
| Unique index | `ux_<tabela>_<coluna>` (`IsUnique()` com `HasDatabaseName`; sem nome explícito o EF deriva `ix_`) | `ux_candidatos_cpf` |
| Qualquer identificador (tabela, coluna, chave, FK, índice, restrição) | até 63 bytes, o limite do PostgreSQL; o nome que o EF deriva e passa disso recebe nome explícito, e a verificação reprova | `fk_vinculos_do_ato_com_entidade_ato` |

**Regras práticas**:

- ✅ **Não usar `HasColumnName`** para mapear `CreatedAt` → `created_at`. A convention faz.
- ✅ Tabelas em `ToTable("editais")` — a convention **não pluraliza**, então é manual.
- ✅ **O núcleo da tabela é o primeiro termo, o substantivo que nomeia a linha, e fica no plural**; o complemento fica como a língua o pede: `aceites_do_termo`, `decisoes_do_pedido`, `tipos_processo`. Singular como núcleo (`ato_normativo`, `tipo_banca`) está fora do padrão, mesmo com o complemento no plural.
- ✅ **Até 30 caracteres, sem abreviação**: o nome se explica sozinho, e o mesmo conceito tem o mesmo nome em todos os módulos. Passou de 30, o nome muda; abreviar não resolve.
- ✅ Os nomes de PK, FK, índice, unique e check são derivados do nome da tabela, inclusive os escritos à mão (`HasDatabaseName`, `HasCheckConstraint`) e os literais que traduzem uma violação em erro nomeado: renomear a tabela renomeia todos, no mesmo commit. O nome usado para traduzir a violação vem de `RestricoesDoBanco` (em `Application/Persistence` do módulo), a mesma constante que a `Configuration` informa a `HasDatabaseName`.
- ✅ **Verificação**: `RegraDeNomeDeTabela` (`tests/Shared`) decide o nome, sem lista de exceções por tabela. `NomesDeTabelaDoModeloTests` (Contratos.UnitTests, roda no CI) confere o modelo de cada `DbContext`; `NomesDeTabelaDoCatalogoIntegrationTests` (`Infrastructure.Core.IntegrationTests`, roda localmente) confere o catálogo do banco subido, com uma tabela canária no singular que prova a recusa. A regra só decide o que é decidível sem dicionário: o núcleo termina em `s`; abreviação e concordância ficam para a revisão.
- ✅ **Identificador de banco até 63 bytes**: o PostgreSQL corta o que passa disso, sem aviso, e dois nomes longos com o mesmo começo ficam iguais. O nome que o EF gera para FK e índice (`fk_<tabela>_<referenciada>_<colunas>`) fica longo em tabela de nome composto; nesse caso a `Configuration` dá nome explícito, por extenso, que se explica sozinho: `HasConstraintName` na FK, `HasDatabaseName` no índice, o nome no `HasCheckConstraint`. Padrão: `fk_<tabela_filha>_<o_que_referencia>` (referenciada no singular, com o papel quando a tabela tem duas FKs para a mesma: `fk_janelas_de_migracao_versao_nova`). O nome que um handler lê para traduzir violação continua vindo de `RestricoesDoBanco`. **Verificação**: `RegraDeTamanhoDeIdentificador` (`tests/Shared`) decide o tamanho, sem lista de exceções; `TamanhoDosIdentificadoresDoModeloTests` (Contratos.UnitTests, roda no CI) confere os nomes de tabela, coluna, chave, FK, índice e restrição de verificação do modelo relacional de cada `DbContext`. O modelo é construído sem o limite de 63 bytes (`ModelosSemTruncamento`), porque o EF e o plugin de `snake_case` cortam em silêncio o nome que derivam; assim o nome derivado aparece inteiro e a conferência reprova FK ou índice longo sem `HasConstraintName`/`HasDatabaseName`, com o nome e a tabela na mensagem.
- ❌ **Não criar identificadores `PascalCase` quoted** (`"CreatedAt"`) — quebra padrão e gera fricção em scripts manuais.

## 3. Tipos PostgreSQL preferidos

| Conceito C# | Tipo PG | Comentário |
|---|---|---|
| `Guid` (Id) | `uuid` | Sempre Guid v7 ([ADR-0032](adrs/0032-guid-v7-para-identidade-de-entidades.md)) |
| `DateTimeOffset` (audit) | `timestamp with time zone` | UTC always — interceptor garante |
| `string` (limite explícito) | `varchar(N)` | Sempre defina limite via `HasMaxLength` |
| `string` (texto longo) | `text` | Quando o conteúdo varia muito (>1000 chars) |
| `decimal` (dinheiro/nota) | `numeric(p,s)` | Sempre `HasPrecision(p, s)` explícito |
| Enum com código de contrato | `text` ou `varchar(N)` | Gravado pelo código declarado, com conversão por convenção ([ADR-0176](adrs/0176-codigo-de-contrato-dos-enums-declarado-por-atributo-e-lido-por-catalogo-no-kernel.md)) |
| Restrição ou filtro de enum com código de contrato | SQL | Montado por `SqlDosCodigosDeContrato` |
| Enum ainda sem código de contrato | `int4` | Conversão para inteiro conforme o mapeamento existente |
| JSON estruturado | `jsonb` | Sempre `jsonb`, nunca `json` |
| Bool | `boolean` | EF padrão |
| `byte[]` | `bytea` | Para payloads cifrados (Idempotency, etc.) |

**Anti-patterns proibidos**:

- ❌ `char(N)` — Postgres faz padding com espaços; corrompe strings.
- ❌ `text` sem necessidade — sempre defina limite quando aplicável.
- ❌ `timestamp without time zone` — perde fuso, gera bugs em deploy multi-região.
- ❌ `numeric` sem precisão — fica com precisão padrão variável.

## 4. Soft delete

Padrão obrigatório em **todas as entidades de domínio** (herdam de `EntityBase`):

```
public abstract class EntityBase
{
    public Guid Id { get; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset UpdatedAt { get; }
    public bool IsDeleted { get; }
    public DateTimeOffset? DeletedAt { get; }
    public string? DeletedBy { get; }
    // …
}
```

Aplicado automaticamente via:

- `SoftDeleteInterceptor` (`Infrastructure.Core/Persistence/Interceptors/SoftDeleteInterceptor.cs`): converte `DELETE` em `UPDATE` (`is_deleted=true`, `deleted_at=NOW()`, `deleted_by=<user>`).
- `HasQueryFilter(e => !e.IsDeleted)` em cada `IEntityTypeConfiguration` — consultas LINQ ignoram registros soft-deletados automaticamente.

**Para acessar registros soft-deletados** (admin, audit, restore):

```
context.Editais.IgnoreQueryFilters().Where(e => e.IsDeleted).ToListAsync();
```

**Nunca remover fisicamente** registros de domínio — `Remove` no DbContext + SaveChanges aciona o interceptor, que converte para `UPDATE`. Hard delete só em casos LGPD (direito ao esquecimento) com Story dedicada e revisão de compliance.

## 5. Audit trail

`AuditableInterceptor` (`Infrastructure.Core/Persistence/Interceptors/AuditableInterceptor.cs`) popula automaticamente:

| Campo | Quando | Fonte |
|---|---|---|
| `created_at` | Insert | `DateTimeOffset.UtcNow` |
| `updated_at` | Insert + Update | `DateTimeOffset.UtcNow` |
| `created_by`, `updated_by` | Apenas se entity implementa `IAuditableEntity` | `IUserContext.UserId` (token JWT) |

**Para opt-in de `created_by`/`updated_by`** em uma entidade:

```csharp
public sealed class MinhaEntidade : EntityBase, IAuditableEntity
{
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
    // …
}
```

Sem implementar `IAuditableEntity`, audit fica nos 4 campos default do `EntityBase` (`created_at`, `updated_at`, `is_deleted`, `deleted_at`, `deleted_by`).

## 6. Value Objects

**Padrão atual: `OwnsOne` para todos os VOs**. A migração para `ComplexProperty` (EF 10 nativo) está **diferida** em [#397](https://github.com/unifesspa-edu-br/uniplus-api/issues/397) por limitação técnica do EF 10 (`HasIndex` em ComplexProperty não suportado; necessário para Cpf — inscrição única por CPF e nível, UNI-REQ-0031).

### Quando criar VO

- Tipo de valor com **invariantes** (CPF validado, Email com regex, NotaFinal com precisão).
- **Imutável** (record).
- Factory `Criar()` retorna `Result<T>` (validação na construção).

### Mapeamento em Configurations

```csharp
// VO de 1 campo (Cpf, Email, NotaFinal, ProtocoloConvocacao):
builder.OwnsOne(c => c.Cpf, cpf =>
{
    cpf.Property(v => v.Valor).HasColumnName("cpf").HasMaxLength(11).IsRequired();
    cpf.HasIndex(v => v.Valor).IsUnique(); // unique constraint funciona em OwnsOne
});

// VO composto (NumeroEdital, PeriodoInscricao, FormulaCalculo, NomeSocial):
builder.OwnsOne(e => e.NumeroEdital, ne =>
{
    ne.Property(n => n.Numero).HasColumnName("numero_edital").IsRequired();
    ne.Property(n => n.Ano).HasColumnName("ano_edital").IsRequired();
});
```

**Por que `HasColumnName` aqui** (contradiz §2): convention default geraria `cpf_valor` (verbose). Para VOs 1-campo, manter o nome da coluna semântico (`cpf`, `email`, `protocolo`). VOs compostos seguem convention com prefixo (`numero_edital_numero`...).

### Conversor na propriedade

Não há convenção que aplique um conversor a todas as propriedades de um tipo de Value Object. Quando um Value Object de um só campo é gravado como coluna simples, a configuração da entidade declara o conversor na própria propriedade, junto com o tipo da coluna:

```csharp
builder.Property(r => r.PpiPercentual)
    .HasConversion<PercentualValueConverter>()
    .HasPrecision(5, 2)
    .IsRequired();
```

A leitura refaz o Value Object pelo `Criar` dele: dado gravado que não passa na regra falha na hora, com o nome do valor e o código do erro, sem o conteúdo gravado, em vez de virar um valor inválido. Para documentos JSON, também informa todos os códigos distintos na ordem das recusas, sem texto nem caminho. JSON inválido falha com motivo fixo, sem a exceção da biblioteca como causa. A regra vive em `ObjetoDeValorGravado`, usada por todo conversor de Value Object e por toda tradução de registro que refaz Value Object fora de conversor, inclusive o CPF decifrado.

## 7. Workflow de migration

### Cenário: Story altera entity (campo novo, índice novo, FK nova)

A `Inicial` fica fixa: preserve as migrations existentes e os dados. Edite o modelo e gere uma migration nova, com nome que diz o que ela muda, sem apagar a pasta nem o snapshot; revise a migration para garantir a preservação dos dados e execute as verificações correspondentes (ADR-0170, emendas 2 e 3).

```bash
# 1. Editar a entity em src/<modulo>/Unifesspa.UniPlus.<Modulo>.Domain/Entities/
# 2. Editar a Configuration em src/<modulo>/Unifesspa.UniPlus.<Modulo>.Infrastructure/Persistence/Configurations/
# 3. Compilar o Host (o `--no-build` lê o assembly já compilado):
dotnet build src/host/Unifesspa.UniPlus.Host -c Release

# 4. Gerar a migration nova, com o nome do que ela muda (--startup-project aponta para o Host — ver nota abaixo):
dotnet ef migrations add AdicionaCampoDeInscricao \
  --project src/host/Unifesspa.UniPlus.Monolito.Persistencia \
  --startup-project src/host/Unifesspa.UniPlus.Host \
  --context MonolitoDbContext \
  --output-dir Migrations

# 5. Recompilar e conferir que o modelo não tem mudança pendente:
dotnet build src/host/Unifesspa.UniPlus.Host -c Release
dotnet ef migrations has-pending-model-changes \
  --project src/host/Unifesspa.UniPlus.Monolito.Persistencia \
  --startup-project src/host/Unifesspa.UniPlus.Host \
  --context MonolitoDbContext --no-build --configuration Release

# 6. Testes de integração dos módulos afetados (precisam de Docker)
dotnet test tests/Unifesspa.UniPlus.<Modulo>.IntegrationTests

# 7. Commit migration + snapshot + Configuration juntos no MESMO PR
```

**Ao rebasear**, mantenha as migrations já integradas e regenere apenas a migration própria ainda fora da `main`, a partir do snapshot atualizado; migration que já está na `main` nunca é descartada. O snapshot é um só e concentra os conflitos entre branches. O `has-pending-model-changes` do CI recusa o PR em que o modelo mudou e a migration correspondente não foi gerada.

Estrutura que uma migration anterior deixou no banco sem mapeamento sai por operação tipada escrita à mão na migration, nunca por SQL.

### O que o EF não representa: scripts SQL por módulo

Extensões, funções, gatilhos, exclusion constraints, índices de expressão e sementes por SQL ficam em `Persistence/Scripts/` do `{Modulo}.Infrastructure`:

- `Persistence/Scripts/Pre/NNN_assunto.sql` roda **antes** da migration (o que a migration precisa já existir: extensão, função usada em coluna gerada);
- `Persistence/Scripts/NNN_assunto.sql` roda **depois** dela (o que referencia tabela: constraint, gatilho, índice de expressão, semente).

Os arquivos são recursos embutidos (`<EmbeddedResource Include="Persistence\Scripts\**\*.sql" />` no `.csproj`), aplicados em ordem ordinal do nome, **cada um numa transação própria**, e **precisam ser idempotentes**. Os scripts rodam em toda subida, com a versão anterior ainda no ar: reaplicar não pode mudar nada nem esperar quem usa as tabelas.

| Objeto | Como declarar |
|---|---|
| função | `CREATE OR REPLACE FUNCTION` |
| gatilho | `SELECT plataforma.garantir_gatilho('esquema.tabela', 'nome', $definicao$CREATE TRIGGER ...$definicao$)` |
| restrição | `SELECT plataforma.garantir_restricao('esquema.tabela', 'nome', $definicao$UNIQUE (...)$definicao$)` |
| índice | `SELECT plataforma.garantir_indice('esquema.tabela', 'nome', $definicao$CREATE INDEX ...$definicao$)` |
| restrição aposentada | `SELECT plataforma.retirar_restricao('esquema.tabela', 'nome')` |
| gatilho ou índice aposentado | `DROP TRIGGER IF EXISTS` ou `DROP INDEX IF EXISTS` |
| semente | `INSERT ... SELECT ... WHERE NOT EXISTS (...) ON CONFLICT DO NOTHING` |

As funções comparam o objeto com o catálogo e só o criam ou trocam se ele faltar, diferir, estiver desabilitado ou inválido. Não use `DROP` seguido de `CREATE` ou `ADD`, nem `CREATE INDEX IF NOT EXISTS`: os dois esperam as transações abertas na tabela mesmo quando nada mudou, e as leituras novas podem parar atrás dessa espera. Na semente, só o `ON CONFLICT` não basta: a inserção que colide espera quem estiver alterando a linha.

**A definição é escrita como o PostgreSQL a devolve** em `pg_get_triggerdef`, `pg_get_constraintdef` ou `pg_get_indexdef`, com os nomes completos (rode a função com `SET search_path = pg_catalog`). Se o texto diferir do que o banco devolve, a subida registra um aviso e o objeto é trocado de novo a cada vez; o teste `ProtecoesDoBancoNaSubidaTests` falha nesse caso.

Cada espera de um script por uma tabela em uso dura no máximo `UniPlus:Migrations:EsperaMaximaPorTabelaEmUso` (padrão `00:00:01`, limite de 5 segundos). Esgotado o prazo, o script inteiro é desfeito e tentado de novo, até cinco vezes, com 2 segundos entre elas. O registro traz o script, o comando e as transações abertas há mais tempo.

Ao mudar o tipo de uma coluna citada em gatilho, remova e recrie o gatilho na própria migration: bancos em uso já têm os gatilhos criados pelos scripts.

Os objetos compartilhados existem **uma vez só**, no conjunto `Infrastructure.Core/Persistence/Scripts/Pre`, que roda primeiro: `btree_gist`, a função `plataforma.normalizar_para_comparacao` e as funções `plataforma.garantir_*` e `plataforma.retirar_restricao`. **Script de um módulo não referencia o esquema de outro.** Sementes por código (as que dependem de regra da aplicação) ficam na etapa posterior do módulo (`IContribuicaoDoModulo.ExecutarEtapaPosteriorDaMigrationAsync`), depois dos scripts pós.

Para subir um banco de teste por inteiro (scripts `Pre`, migration e scripts pós), as fixtures chamam `UniPlusDbContext.PrepararOBancoAsync()`.

### Em produção / standalone

`MigrationHostedService<MonolitoDbContext>` sobe o banco no `StartAsync` do host (bloqueio, scripts `Pre`, migration, scripts pós, etapas posteriores), antes do `WolverineRuntime` iniciar (ordem garantida por fitness test — ver [ADR-0039](adrs/0039-provisioning-schema-wolverine-via-deploy.md) e [#419](https://github.com/unifesspa-edu-br/uniplus-api/issues/419)). Pod restart → banco subido → app pronto. O bloqueio consultivo (`pg_advisory_lock`) serializa réplicas que subam ao mesmo tempo: a segunda espera a primeira terminar por até `UniPlus:Migrations:EsperaMaximaPorOutraInstancia` (padrão `00:04:00`, limite de 9 minutos) e, esgotado o prazo, falha dizendo o motivo. O valor deve ficar abaixo do tempo que o ambiente dá para subir: hoje, 5 minutos no `startupProbe` do pod e 10 no `activeDeadlineSeconds` do Job; acima de 5 minutos ele só serve ao Job.

### `dotnet ef` exige `--startup-project` apontando para o Host

Sem `--startup-project`, o `dotnet ef` falha com `FileNotFoundException` em assemblies de runtime versão `10.0.0.0` (`System.Runtime`, `Microsoft.Extensions.DependencyInjection.Abstractions`, `Microsoft.AspNetCore.Http.Abstractions`, conforme o comando). **Não é bug do EF tool nem do .NET 10** — o design-time factory do contexto (`MonolitoDbContextDesignTimeFactory`) resolve dependências que só existem num projeto executável com `FrameworkReference Microsoft.AspNetCore.App` e `runtimeconfig.json`. Rodar só com `--project ...Infrastructure` executa o tool num contexto sem esse framework, e as assemblies não resolvem.

**Desde o [ADR-0097](adrs/0097-topologia-de-deploy-em-tres-apis-monolito-modular.md), os `.Infrastructure`/`.API` dos módulos internos (Selecao, Ingresso, Configuracao, OrganizacaoInstitucional, Publicacoes, Autorizacao, Discentes) são class libraries puras — sem `Program.cs` nem `runtimeconfig.json`.** `src/host/Unifesspa.UniPlus.Host` é o único executável com o setup design-time do EF para esses módulos; **sempre passar `--startup-project src/host/Unifesspa.UniPlus.Host`** em qualquer comando `dotnet ef` (`migrations add`, `migrations list`, `migrations has-pending-model-changes`, `dbcontext info`, etc.) para essa família de módulos. **Geo (repositório dedicado) e Portal são exceção**: são *deployables* autônomos com `Program.cs` próprio — para eles, `--startup-project` aponta para o próprio projeto (`src/portal/Unifesspa.UniPlus.Portal.API`, por exemplo), não para o Host.

Com isso roda no host, sem container e sem workaround. Verificação útil de que o snapshot está consistente com o modelo:

```bash
dotnet ef migrations has-pending-model-changes \
  --project src/host/Unifesspa.UniPlus.Monolito.Persistencia \
  --startup-project src/host/Unifesspa.UniPlus.Host \
  --context MonolitoDbContext
# Esperado: "No changes have been made to the model since the last migration."
```

> `has-pending-model-changes` opera sobre o modelo vs. snapshot e **não acessa o banco** — não exige Postgres rodando. Já `dotnet ef migrations list` tenta conectar ao banco design-time (`Host=design-time-stub`) para exibir o status de aplicação de cada migration; passe **`--no-connect`** para listar só as migrations do código sem essa tentativa. Sem a flag, a falha de conexão é inofensiva (as migrations ainda são listadas, apenas o "pending status" fica indisponível), mas `--no-connect` é o caminho limpo.

**Convention snake_case ativa no runtime e no design-time** ([ADR-0054](adrs/0054-naming-convention-e-strategy-migrations.md)). Tanto `UseUniPlusNpgsqlConventions` (helper de runtime consumido por `AddXxxInfrastructure`) quanto `BuildDesignTimeOptions` chamam `UseSnakeCaseNamingConvention()`, então tabelas, colunas, índices e FKs ficam em snake_case e as migrations geradas batem com o modelo em runtime (`has-pending-model-changes` retorna "No changes"). O nome de `__EFMigrationsHistory` é pinado para não sofrer a convention, evitando drift em rollouts mistos com pods sem ela.

### Quem aplica a migration no deploy

O papel do processo é declarado por `UniPlus:Migrations:Mode` (ADR-0127):

| Valor | Papel | Onde é usado |
|---|---|---|
| ausente ou `OnStartup` | aplica no boot do host | default; ambiente que não declara nada |
| `ApplyAndExit` | aplica e encerra, sem servir requisições | Job de deploy |
| `Skip` | não aplica | pod, quando o Job já cuidou |

Em `ApplyAndExit` o processo devolve `0` se aplicou, `1` se a migration falhou e `2` se não havia
contexto algum registrado — é por esse código que o Job de deploy decide se o rollout prossegue.
Os dois erros são separados de propósito: o primeiro é schema ou dado, o segundo é o Job montado
errado, e confundi-los custaria tempo no pior momento. Só os hosted services de migration são
executados: mensageria e pipeline HTTP não chegam a iniciar.

Valor fora do domínio é recusado no boot, com a lista dos aceitos. Não há default silencioso, de
propósito: um pod destinado a `Skip` que caísse em `OnStartup` aplicaria migration por conta
própria, anulando a separação.

O Job cobre também o schema do **Wolverine**: as tabelas do outbox são provisionadas pelo próprio
framework no start do runtime, e não pelas migrations EF. Em `ApplyAndExit` elas entram junto; em
`Skip` o provisionamento automático fica desligado no pod. Cobrir só o EF deixaria o DDL do outbox
acontecendo depois do rollout — o mesmo problema, por outra porta.

**O que isso não resolve:** o Job garante que uma migration quebrada falhe *antes* de qualquer pod
ser tocado. Não garante que o schema novo seja compatível com a versão anterior da aplicação —
para migration destrutiva promovida sem indisponibilidade, a resposta continua sendo expandir e
contrair em duas releases.

<a id="8-migration-regerada-não-sucessora"></a>

## 8. Fases das migrations

As [Emendas 2](adrs/0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md#emenda-2-2026-11-23--migrations-somadas-à-inicial-a-partir-do-fim-de-2511) e [3](adrs/0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md#emenda-3-2026-11-29--a-migration-única-vale-até-a-primeira-implantação-em-produção-em-02122026) da ADR-0170 definem a regra que vale:

- **Migration nova somada:** a `Inicial` fica fixa. Cada mudança de modelo entra numa migration nova, somada às existentes, que preserva os dados existentes: por exemplo, uma coluna é renomeada, sem apagar e criar outra. Ao rebasear, descarte e gere de novo apenas a migration própria que ainda não está na `main`; nunca descarte uma migration que já esteja nela. A estrutura das tabelas do processo e as chaves do documento da versão publicada só mudam por migration nova e com o veredito do arquiteto. `Down()` não é usado.

A base local pronta (`docker/base-local`) é gerada de novo no último commit do PR que muda o modelo. O CI continua usando `dotnet ef migrations has-pending-model-changes` para detectar mudanças de modelo sem migration. Defaults de coluna, índices e constraints devem ser declarados no modelo ou em um script do módulo.

## 9. Nome da migration

A primeira migration chama-se **`Inicial`** e fica fixa. Cada migration nova recebe um nome que diz o que ela muda, conforme as [Emendas 2](adrs/0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md#emenda-2-2026-11-23--migrations-somadas-à-inicial-a-partir-do-fim-de-2511) e [3](adrs/0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md#emenda-3-2026-11-29--a-migration-única-vale-até-a-primeira-implantação-em-produção-em-02122026) da ADR-0170. As migrations ficam em `src/host/Unifesspa.UniPlus.Monolito.Persistencia/Migrations`.

O nome do script SQL segue `NNN_assunto_no_indicativo_ou_substantivo.sql` (`001_vigencia_unica_do_calendario.sql`): o número ordena a aplicação dentro do módulo, e o assunto diz o que o script garante.

## 10. Constraints e índices

### Quando criar índice

- ✅ Coluna usada em `WHERE` recorrente (>10% dos queries do endpoint).
- ✅ FK (índice automático recomendado para JOIN).
- ✅ Unique constraint (`IsUnique()`).
- ❌ Coluna usada apenas em `INSERT`/`UPDATE` sem `WHERE` por ela.

### Sintaxe

```csharp
// Index simples
builder.HasIndex(i => i.NumeroInscricao).IsUnique();

// Index composto
builder.HasIndex(i => new { i.CandidatoId, i.EditalId });

// Em OwnsOne sub-prop
builder.OwnsOne(c => c.Cpf, cpf =>
{
    cpf.Property(v => v.Valor).HasColumnName("cpf");
    cpf.HasIndex(v => v.Valor).IsUnique();
});
```

### Script SQL (quando o EF não basta)

Se precisar de índice especial (parcial, GIN sobre jsonb, de expressão) ou de qualquer objeto que o EF não modela, escreva um script idempotente em `Persistence/Scripts/` do módulo:

```sql
-- Persistence/Scripts/001_busca_por_metadados_do_edital.sql
SELECT plataforma.garantir_indice('selecao.editais', 'ix_editais_metadata_gin',
    $definicao$CREATE INDEX ix_editais_metadata_gin ON selecao.editais USING gin (metadata jsonb_path_ops)$definicao$);
```

A migration somada que muda dado semeado pode usar SQL escrito à mão, localizando a linha pelo código, conforme a Emenda 4 da ADR-0170 (§ 16). A migration que converte dado já gravado também pode usar `migrationBuilder.Sql` escrito à mão, desde que mude só o que a conversão pede, sem apagar nem reescrever outras partes da linha; possa rodar duas vezes sem repetir o efeito, de modo que a segunda execução não mude nada (ADR-0170, Emenda 9).

A `20261208042154_RenomeiaFaseDaListaDeEsperaParaConfirmacaoDeInteresse` troca o código da fase em processos em rascunho, documentos de rascunho e modelos de formulário, e também no catálogo de tipos de fase, nas precedências e na disponibilidade de dados do candidato, e aumenta a revisão apenas dos documentos de rascunho alterados.

## 11. FKs e cascade

| Cenário | `OnDelete` | Justificativa |
|---|---|---|
| Aggregate root → child (Edital → Etapa) | `Cascade` | Deletar agregado leva os children junto |
| Cross-aggregate (Inscricao → Candidato) | `Restrict` (default) | Não deletar agregado se há referência |
| Audit/log fields | `SetNull` ou `Restrict` | Preservar audit mesmo após delete |

**Lembre que soft delete é o padrão** — `Cascade` físico raramente é exercido. `HasQueryFilter` esconde soft-deletados em consultas, mas a integridade referencial física ainda vale.

### Exemplo: identidade única das bancas (`selecao.bancas`)

Cada banca do processo, de fase ou de etapa, tem uma linha em `selecao.bancas`. A declaração da banca do edital continua na tabela da fase ou da etapa ([ADR-0170](adrs/0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md), Emenda 5).

| Tabela | Colunas principais | Chaves e restrições |
|---|---|---|
| `selecao.bancas` | `id` (uuid, o UUID permanente da banca), `processo_seletivo_id`, `chave_local`, `lugar` (`FASE` ou `ETAPA`), `banca_de_origem_id` (só na banca que a unidade cadastra: a banca do edital ao lado da qual ela foi criada) | Chave primária `id`; único `(processo_seletivo_id, chave_local)` no processo inteiro; chave alternativa `(id, processo_seletivo_id, lugar)`; chave estrangeira `(banca_de_origem_id, processo_seletivo_id, lugar)` para a própria tabela; exclusão em cascata a partir do processo |
| `selecao.bancas_requeridas` (fase) | mesmo `id` da banca, vínculo com a fase, declaração; `lugar` gerado e armazenado = `FASE` | Chave estrangeira `(id, processo_seletivo_id, lugar)` para `bancas`, `NO ACTION DEFERRABLE INITIALLY DEFERRED` |
| `selecao.bancas_da_etapa` (etapa) | mesmo `id` da banca, vínculo com a etapa, declaração; `lugar` gerado e armazenado = `ETAPA` | Chave estrangeira `(id, processo_seletivo_id, lugar)` para `bancas`, `NO ACTION DEFERRABLE INITIALLY DEFERRED` |

As chaves estrangeiras adiadas e o gatilho de restrição adiado `trg_bancas_uma_declaracao` (exatamente uma declaração por banca do edital e nenhuma na banca cadastrada pela unidade, conferida ao confirmar a transação) ficam no script pós-migration `Persistence/Scripts/010_identidade_unica_das_bancas.sql`, e não no mapeamento do EF. O script pode ser reaplicado e, se achar colisão de UUID ou de chave local entre fase e etapa, recusa sem gravar nada. Por serem adiadas, a identidade e a declaração podem ser gravadas ou removidas em qualquer ordem dentro da mesma transação.

## 12. Rodar local

### PostgreSQL via docker compose

```bash
# do root do uniplus-api/
docker compose -f docker/docker-compose.yml up postgres -d

# Bancos criados automaticamente via docker/init-db.sql:
# uniplus_selecao, uniplus_ingresso, uniplus_portal (usuário uniplus)
# uniplus_configuracao, uniplus_organizacao (usuários _app dedicados)
```

### Aplicar a migration local

Não é necessário aplicar manualmente — o `MigrationHostedService` do host sobe o banco (scripts, migration, etapas) no `StartAsync` da API. Apenas:

```bash
docker compose -f docker/docker-compose.yml -f docker/docker-compose.override.yml up -d
```

Sobe APIs + Postgres + Kafka + Redis + MinIO + Keycloak.

### Reset local

```bash
docker compose down -v        # apaga volumes (perde dados)
docker compose up postgres -d # recria bancos vazios; a API sobe o banco no próximo start
```

## 13. Inspecionar schema

```bash
# Conectar via psql
docker compose exec postgres psql -U postgres -d uniplus_selecao

# Listar tabelas
\dt

# Inspecionar tabela
\d+ editais

# Listar indices
\di

# Listar FKs
SELECT conname, conrelid::regclass, confrelid::regclass
  FROM pg_constraint WHERE contype = 'f';

# Conferir a migration aplicada
SELECT * FROM plataforma."__EFMigrationsHistory";
```

## 14. Cifragem at-rest

Dados sensíveis (Idempotency-Key requests, PII) são cifrados **antes** de gravar no banco via `IUniPlusEncryptionService` (Vault Transit em prod/standalone, AES-GCM local em dev).

- **Path canônico**: `Idempotency-Key` ([ADR-0027](adrs/0027-idempotency-key-store-postgresql.md)).
- **Não criar criptografia ad-hoc** em entity — use `IUniPlusEncryptionService` se a Story exigir.
- **Não cifrar campos como PK/FK** — quebra índices.
- **CPF e demais PII em logs**: mascarados via `PiiMaskingEnricher` do Serilog (regra de domínio, não banco).

## 15. FAQ

### Preciso `ALTER COLUMN` para mudar tipo?

Mude o modelo (a Configuration) e crie uma migration nova, somada às existentes; planeje a alteração de coluna e a preservação dos dados, inclusive validação ou cópia quando necessárias.

### Como adiciono enum value?

Declare o novo membro com seu código de contrato e rótulo, conforme a [ADR-0176](adrs/0176-codigo-de-contrato-dos-enums-declarado-por-atributo-e-lido-por-catalogo-no-kernel.md). O banco grava esse código em texto; confira as restrições. Enums ainda não migrados podem usar inteiro conforme seu mapeamento existente; para um enum PostgreSQL, altere o modelo. Se o modelo mudar, crie uma migration nova, somada às existentes, preservando os dados.

### Como mudo tipo de coluna?

Mude a propriedade na Configuration e crie uma migration nova, somada às existentes, planejando a conversão e a preservação dos dados.

### Posso indexar uma subpropriedade de VO?

- Com `OwnsOne`: ✅ sim — `cpf.HasIndex(v => v.Valor).IsUnique()`.
- Com `ComplexProperty` (EF 10): ❌ ainda não — usar um script SQL do módulo com `CREATE UNIQUE INDEX IF NOT EXISTS ...`.

### Quando criar um IDesignTimeDbContextFactory?

Já existe um só, `MonolitoDbContextDesignTimeFactory`, no projeto de composição `Monolito.Persistencia`. Usado pelo `dotnet ef` CLI; o Portal tem o dele, e um módulo novo do monólito contribui com o contexto único em vez de criar outro.

### Como restauro um registro soft-deleted?

```csharp
var entity = await context.Editais
    .IgnoreQueryFilters()
    .FirstOrDefaultAsync(e => e.Id == id);

if (entity is not null && entity.IsDeleted)
{
    entity.Restaurar(); // método no domínio que zera IsDeleted/DeletedAt/DeletedBy
    await context.SaveChangesAsync();
}
```

Confira se a entidade expõe método de restauração (não é padrão — implementar caso-a-caso).

### Onde vejo o schema atual em produção/standalone?

Procedimentos de cluster (SSH, `psql` no host, troubleshooting) vivem no repositório `uniplus-infra`, fora deste repo. Consulte RUNBOOKS lá ou peça acesso ao SRE/DevOps.

## 16. Promoção de enum → entidade

Quando um enum modelado como `int4` em coluna de tabela (`HasConversion<int>`) precisa ser substituído por uma **entidade plena** (com aggregate próprio, código strongly-typed, atributos extensíveis), a FK `<nome>_id uuid` substitui a coluna `<nome>_<enum>` (`int`). Crie migration nova somada às existentes e planeje a migração e a preservação dos dados, inclusive eventuais etapas preparatórias e aplicação posterior de `NOT NULL`.

- A entidade nasce com `Codigo` strongly-typed (substitui o enum), `Descricao` e audit fields; o enum legado é removido na mesma mudança.
- DTOs e schemas OpenAPI são regerados — a baseline `contracts/openapi.<modulo>.json` muda (veja o procedimento de aprovação de referências no CONTRIBUTING.md).
- **O caminho da carga depende da natureza do dado**, per [ADR-0062](adrs/0062-seed-de-catalogos-via-newman-e-endpoints-admin.md) Emenda 2. Promoção de enum para entidade cai quase sempre no primeiro caso, porque o que era enum é vocabulário:

| Natureza | Caminho | Autor |
|---|---|---|
| vocabulário normativo — ninguém o escolheu | `HasData` no modelo (entra na migration) ou script SQL do módulo com `INSERT … ON CONFLICT DO NOTHING`, ou semente por código na etapa posterior | `created_by` nulo, honesto |
| dado que a instituição administra | endpoints admin, via Newman (CSV/JSON sob `seeds/`) | `sub` real do JWT |

- **Não usar os dois** para o mesmo vocabulário: numa base recém-subida, a collection Newman faria `POST` de códigos que a semente já inseriu, recebendo conflito onde espera 200/201 — e o passo pós-deploy falha.
- Escolhida a semente num catálogo **administrável**, ela só acrescenta (`INSERT … ON CONFLICT DO NOTHING`): nunca sobrescreve a edição do operador nem apaga a linha fisicamente, sem o soft-delete auditado da API.
- **Item semeado que nasceu errado** se corrige no modelo ou no script. Se houver mudança de modelo, registre a mudança em migration nova, somada às existentes, preservando os dados. Na migration somada, o dado semeado se localiza pelo código, com SQL escrito à mão: inserção com `WHERE NOT EXISTS`, linha de mesmos eixos adotada, eixo diferente faz a migration falhar, e o dado que sai é desativado, nunca apagado (ADR-0170, Emenda 4). Num banco que já tem a linha, a semente não a sobrescreve (a correção é ato administrativo, com autor).
- **Ausência de CRUD não basta:** havendo regime de congelamento, ele vem antes. `RegraCatalogo` é seed-governado e somente-leitura, mas a [ADR-0112](adrs/0112-fronteira-append-only-do-catalogo-de-regras.md) só admite substituir enquanto nenhuma `VersaoConfiguracao` referenciar a entrada. O caminho de escrita responde *quem* altera; o congelamento responde *se* ainda pode.

### Anti-patterns proibidos

- ❌ **Manter o enum em `Domain.Enums` depois da promoção**: causa risco de devs continuarem instanciando `<Nome>Id` a partir do enum legado, gerando GUIDs hardcoded sem entrada no agregado real.
- ❌ **Semear o mesmo vocabulário por semente e por Newman.**
