# Uni+ API

Backend da plataforma **Uni+** da [UNIFESSPA](https://unifesspa.edu.br) — Universidade Federal do Sul e Sudeste do Pará.

## Sobre

Sistema que gerencia o ciclo de vida completo dos processos seletivos e ingresso de estudantes na UNIFESSPA. Desenvolvido pelo Departamento de Sistemas Acadêmicos (DISI/CTIC).

## Módulos

| Módulo | Namespace | Descrição |
|---|---|---|
| **Seleção** | `Unifesspa.UniPlus.Selecao` | Processos seletivos — editais, inscrições, classificação, resultados |
| **Ingresso** | `Unifesspa.UniPlus.Ingresso` | Matrícula — homologação de documentos, chamadas de vagas |
| **SharedKernel** | `Unifesspa.UniPlus.SharedKernel` | Value objects, interfaces e eventos compartilhados |

## Stack

- **Runtime:** C# 14 / .NET 10
- **Banco de dados:** PostgreSQL 18
- **Mensageria:** Apache Kafka
- **Cache:** Redis
- **ORM:** Entity Framework Core
- **CQRS/messaging:** Wolverine 5.x (`ICommandBus`, `IQueryBus`) + FluentValidation 12 — pipeline de validação e logging por middleware nativo do Wolverine
- **Autenticação:** Keycloak (SSO UNIFESSPA) + Gov.br (Login Único)
- **Observabilidade:** OpenTelemetry → Grafana

## Arquitetura

Cada módulo segue **Clean Architecture** com camadas:

```
Domain        → Entidades, value objects, domain events
Application   → Use cases (commands/queries via Wolverine), DTOs, validações (FluentValidation)
Infrastructure→ EF Core, Kafka, Redis, MinIO, Keycloak
API           → Controllers, middleware, filtros
```

Os módulos são **independentes** — cada um compila e faz deploy como serviço separado no Kubernetes. Comunicação exclusivamente via eventos Kafka.

## Gerenciamento de Dependências

O projeto utiliza **Central Package Management (CPM)** via `Directory.Packages.props` para centralizar versões e **NuGet Lockfiles** para garantir builds reprodutíveis.

### Fluxo de Atualização de Pacotes

Sempre que uma dependência for adicionada ou atualizada, o arquivo `packages.lock.json` de cada projeto afetado deve ser atualizado. O CI utiliza o modo `--locked-mode`, o que significa que o build falhará se houver divergência entre o código e o lockfile.

Para atualizar as dependências localmente:

1. Altere a versão no arquivo `Directory.Packages.props`.
2. Execute o comando para forçar a reavaliação do grafo de dependências:
   ```bash
   dotnet restore UniPlus.slnx --force-evaluate
   ```
3. Commit os arquivos `packages.lock.json` modificados junto com a alteração do pacote.

## Pré-requisitos

- .NET 10 SDK 10.0.400 ou um patch da mesma feature band (`10.0.4xx`) — `global.json` usa `rollForward: latestPatch`, então bands anteriores não satisfazem
- Docker e Docker Compose v2

## Como executar

```bash
# Criar arquivo de variáveis de ambiente
cp docker/.env.example docker/.env

# Subir só a infraestrutura (PostgreSQL, Redis, Kafka, MinIO, Keycloak, verificador de arquivos), sem a
# API do compose, para rodar a API com dotnet run. Para subir tudo, inclusive a API e a instalação dos
# gestores de acessos, use `cd docker && docker compose up --build`.
(cd docker && docker compose up -d postgres redis kafka kafka-init minio minio-init rabbitmq mailpit apicurio keycloak clamd-verificador verificador)

# Executar a API (processo único: o Host compõe Seleção, Ingresso,
# Configuração e Organização — os módulos internos são class libraries)
dotnet run --project src/host/Unifesspa.UniPlus.Host
```

No Compose, a consulta local de conta usa a imagem `python:3.13-alpine` e o arquivo
`docker/keycloak/consulta-de-conta/servico.py`, montado somente para leitura. O serviço compartilha
a rede da API e atende em `127.0.0.1:8091`, nas rotas `/token` e `/consulta`.

Para o guia completo com troubleshooting, veja [docs/setup-ambiente-local.md](docs/setup-ambiente-local.md).

## Testes

```bash
# Testes unitários
dotnet test

# Testes de integração (requer Docker)
dotnet test --filter "FullyQualifiedName~IntegrationTests"

# Mutation testing (domain layer)
dotnet stryker
```

## Contribuindo

1. Crie uma branch: `feature/{slug}`, `fix/{slug}`
2. Commits em conventional commits (pt-BR): `feat(selecao): adicionar endpoint de inscrição`
3. Abra um Pull Request para `main`
4. Aguarde revisão e aprovação

## Licença

[MIT](LICENSE)
