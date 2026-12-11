# PREVITA API

> Prevenir hoje. Proteger o futuro.

API REST SaaS multi-tenant de gestão de saúde ocupacional, com mercado inicial em Angola. Liga empregadores, prestadores SHST e profissionais autorizados, mantendo a ficha clínica separada dos dados laborais. Não há frontend nesta fase.

**Estado:** Fase 2 (Fundação) concluída. Ver [`docs/fases/fase-2-fundacao.md`](docs/fases/fase-2-fundacao.md).

## Stack

.NET 10 / ASP.NET Core (Minimal APIs), C#, PostgreSQL, Entity Framework Core, Docker e Docker Compose. Arquitectura hexagonal (ports and adapters) com DDD pragmático, num monólito modular. Logs Serilog em JSON, OpenTelemetry, OpenAPI 3.1, xUnit, Testcontainers e NetArchTest.

## Estrutura

```
src/
  Previta.Domain           agregados, value objects, Result/Error (sem dependências externas)
  Previta.Application      casos de uso, portas, validação (FluentValidation)
  Previta.Infrastructure   adaptadores: EF Core + PostgreSQL, migrations
  Previta.Api              composition root, endpoints, ProblemDetails, health, OpenAPI
  Previta.Worker           processo de jobs (outbox, alertas; a partir da Fase 3)
  Previta.Migrator         job one-shot que aplica as migrations
tests/
  Previta.UnitTests          domínio e casos de uso
  Previta.ArchitectureTests  dependências entre camadas e projectos
  Previta.IntegrationTests   API real contra PostgreSQL real
  Previta.SecurityTests      fuga de erros, headers, correlation ID, privacidade dos logs
docs/
  adr/            18 decisões de arquitectura
  architecture/   C4, camadas e fluxo de pedidos
  api/            catálogo de códigos de erro
  fases/          relatório de cada fase
```

## Pré-requisitos

- .NET SDK 10.0.100 ou superior (`global.json`)
- Docker (para o Compose e para os testes de integração)

## Arrancar com Docker Compose

```bash
docker compose up --build
```

Ordem: `postgres` fica saudável, `migrator` aplica as migrations e termina, depois arrancam `api` e `worker`.

- API: http://localhost:8080
- OpenAPI: http://localhost:8080/openapi/v1.json
- Health: http://localhost:8080/health/live e http://localhost:8080/health/ready

A password do PostgreSQL de desenvolvimento pode ser alterada num ficheiro `.env` (ver `.env.example`).

## Desenvolvimento local sem Compose

```bash
dotnet tool restore
dotnet build Previta.slnx
# com um PostgreSQL local (ver appsettings.Development.json):
dotnet run --project src/Previta.Migrator --environment Development
dotnet run --project src/Previta.Api --environment Development
```

Exemplo:

```bash
curl -X POST http://localhost:8080/api/v1/platform/tenants \
  -H 'content-type: application/json' \
  -d '{"name":"Clínica Exemplo","code":"clinica-exemplo"}'
```

Os endpoints `/api/v1/platform/tenants` só existem com `Features:PlatformBootstrapEndpoints=true` (ligado em Development). Estão desligados por omissão porque ainda não há autenticação: chega na Fase 3.

## Notificações

As notificações saem pelo gateway Provision (ADR-018). Por omissão estão desligadas (`Notifications:Provider=None`). Para ligar em desenvolvimento, sem pôr a chave em ficheiros do repositório:

```bash
dotnet user-secrets set "Notifications:Provider" "Provision" --project src/Previta.Api
dotnet user-secrets set "Notifications:Provision:ApiKey" "<chave>" --project src/Previta.Api
```

A API e o Worker partilham estes segredos. Com Docker Compose ou em servidor, use as variáveis `Notifications__Provider=Provision` e `Notifications__Provision__ApiKey` (no Compose: `NOTIFICATIONS_PROVIDER` e `NOTIFICATIONS_PROVISION_API_KEY` no `.env`). Nenhuma notificação pode levar conteúdo clínico.

## Testes

```bash
dotnet test Previta.slnx
```

Os testes de integração arrancam um PostgreSQL com Testcontainers (precisa de Docker). Para usar um servidor existente, defina uma connection string com permissão para criar bases de dados:

```bash
export PREVITA_TEST_POSTGRES="Host=localhost;Port=5432;Database=postgres;Username=previta;Password=..."
```

Cada teste cria uma base de dados vazia e aplica as migrations, por isso também prova que elas aplicam numa base vazia.

## Migrations

```bash
dotnet ef migrations add <Nome> --project src/Previta.Infrastructure --startup-project src/Previta.Infrastructure --output-dir Persistence/Migrations
dotnet ef migrations script --idempotent --project src/Previta.Infrastructure --startup-project src/Previta.Infrastructure
```

Nunca são aplicadas no arranque da API (ADR-015). Um teste falha se o modelo tiver alterações sem migration.

## Convenções

- IDs UUIDv7 gerados na aplicação; instantes `timestamptz` em UTC; enums gravados como texto; tabelas e colunas em `snake_case`; um schema PostgreSQL por contexto.
- Erros em ProblemDetails com `code` estável, `traceId` e `correlationId` ([catálogo](docs/api/error-codes.md)).
- Endpoints só traduzem HTTP para casos de uso; regras ficam em Domain e Application.
- Avisos de compilação são erros; `dotnet format --verify-no-changes` corre no CI.
- Nada de segredos, tokens, dados clínicos ou dados pessoais em logs.

## Facturação

A plataforma não guarda preços nem custos: só estados de subscrição e de factura, com a factura anexada obrigatória em cada pagamento e geração de boletim de cobrança (ADR-017, épico E11).
