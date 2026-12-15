# PREVITA API

> Prevenir hoje. Proteger o futuro.

API REST SaaS multi-tenant de gestão de saúde ocupacional, com mercado inicial em Angola. Liga empregadores, prestadores SHST e profissionais autorizados, mantendo a ficha clínica separada dos dados laborais. Não há frontend nesta fase.

**Estado:** Fase 2 (Fundação) concluída; Fase 3 (identidade e isolamento entre tenants) com a primeira parte feita. Ver [`docs/fases`](docs/fases).

## Stack

.NET 10 / ASP.NET Core (Minimal APIs), C#, PostgreSQL, Entity Framework Core, Docker e Docker Compose. Arquitectura hexagonal (ports and adapters) com DDD pragmático, num monólito modular. Logs Serilog em JSON, OpenTelemetry, OpenAPI 3.1, xUnit, Testcontainers e NetArchTest.

## Estrutura

```
src/
  Previta.Domain           agregados, value objects, Result/Error (sem dependências externas)
  Previta.Application      casos de uso, portas, validação (FluentValidation)
  Previta.Infrastructure   adaptadores: EF Core + PostgreSQL, migrations
  Previta.Api              composition root, endpoints, ProblemDetails, health, OpenAPI
  Previta.Worker           processo de jobs (outbox, alertas; jobs chegam nas fases seguintes)
  Previta.Migrator         job one-shot: migrations e seeder de produção (administrador de plataforma e dados base)
deploy/
  postgres/ prometheus/ grafana/   configuração do Compose
tests/
  Previta.UnitTests          domínio e casos de uso
  Previta.ArchitectureTests  dependências entre camadas e projectos
  Previta.IntegrationTests   API real contra PostgreSQL real
  Previta.SecurityTests      fuga de erros, headers, correlation ID, privacidade dos logs
docs/
  adr/            decisões de arquitectura (ADR-001 a ADR-020)
  security/       matriz de autorização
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

Ordem: `postgres` fica saudável, `migrator` aplica as migrations e corre o seeder de produção (cria o administrador de plataforma e carrega o catálogo clínico base nas organizações sem catálogo; não cria organizações), depois arrancam `api` e `worker`.

| Serviço | Endereço |
| --- | --- |
| API | http://localhost:8080 |
| Swagger UI | http://localhost:8080/swagger |
| OpenAPI | http://localhost:8080/openapi/v1.json |
| Health | http://localhost:8080/health/live e /health/ready |
| Prometheus | http://localhost:9090 |
| Grafana (dashboard PREVITA API) | http://localhost:3000 |
| Mailpit (emails da API e alertas em desenvolvimento) | http://localhost:8025 |

Passwords, chave JWT, administrador inicial e SMTP vêm de um ficheiro `.env` (ver `.env.example`). Sem `SMTP_HOST`, os emails (ex.: código de recuperação de password) ficam no Mailpit; ver [`docs/fases/recuperacao-password.md`](docs/fases/recuperacao-password.md). Os valores por omissão do Compose são só para desenvolvimento.

Guia para a equipa de frontend (CORS, utilizadores de demonstração, autenticação, listagens e erros): [`docs/frontend/integracao.md`](docs/frontend/integracao.md).

### Primeiros passos na API

1. `POST /api/v1/auth/login` com o administrador do `.env` (por omissão `admin@previta.local`). Copie o `accessToken` para o botão **Authorize** do Swagger.
2. `POST /api/v1/platform/tenants` cria um tenant; `POST /api/v1/platform/tenants/{id}/members` cria o primeiro `TENANT_ADMIN`.
3. Faça login com esse administrador e use `/api/v1/companies` e `/api/v1/members`.
4. Quem tem várias memberships indica o tenant activo no header `X-Tenant-Id`.

## Desenvolvimento local sem Compose

```bash
dotnet tool restore
dotnet build Previta.slnx
# PostgreSQL local com o dono "previta" e o utilizador da aplicação "previta_api" (ver deploy/postgres/init):
DOTNET_ENVIRONMENT=Development Bootstrap__AdminEmail=admin@previta.local Bootstrap__AdminPassword='Altere-esta-password-1' \
  dotnet run --project src/Previta.Migrator
dotnet run --project src/Previta.Api --environment Development
```

A API recusa arrancar sem `Auth:Jwt:SigningKey` (mínimo 32 bytes). Em Development existe uma chave só para desenvolvimento.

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

## Segurança e multi-tenancy

- Login com email e password (Argon2id). Access token JWT de 10 minutos; refresh token opaco de uso único, com rotação. Reutilizar um refresh token revoga a sessão.
- Sessão, utilizador, membership e permissões são verificados na base de dados em cada pedido: logout e mudanças de papel têm efeito imediato.
- Isolamento em quatro camadas: contexto autenticado, filtro global do EF Core, constraints por tenant e Row-Level Security no PostgreSQL. A aplicação liga-se com um utilizador sem privilégios de superutilizador.
- Autorização nos casos de uso: permissão do papel (RBAC) mais tenant e âmbito de empresas (ABAC). Matriz em [`docs/security/authorization-matrix.md`](docs/security/authorization-matrix.md).
- Auditoria append-only de logins, reutilização de tokens, sessões, membros, empresas e tenants.

## Alertas

O Grafana avalia cinco regras a cada minuto e envia email para `ALERT_EMAIL_TO`:

| Alerta | Dispara quando | Gravidade |
| --- | --- | --- |
| API sem métricas (em baixo) | A API não envia métricas há 2 minutos | critical |
| Muitos erros 5xx | Mais de 5% de 5xx em 5 minutos, com pelo menos 5 erros, durante 2 minutos | critical |
| Muitas respostas 4xx | Mais de 25% de 4xx em 10 minutos, com pelo menos 50 pedidos, durante 10 minutos | warning |
| Muitas falhas de login | Mais de 30 logins recusados (401 ou 429) em 5 minutos | warning |
| API lenta | p95 acima de 1 segundo durante 10 minutos | warning |

Em desenvolvimento os emails ficam no Mailpit. Em produção configure `SMTP_*` no `.env`. As regras estão em `deploy/grafana/provisioning/alerting/previta-api.yml`.

## Listagens

Todos os endpoints de listagem aceitam `page`, `pageSize` (máx. 100), `sort` (`campo` ou `-campo`) e `q`, mais filtros próprios, e respondem `{ items, page, pageSize, totalCount, totalPages, hasNextPage }` (ADR-016).

## Convenções

- IDs UUIDv7 gerados na aplicação; instantes `timestamptz` em UTC; enums gravados como texto; tabelas e colunas em `snake_case`; um schema PostgreSQL por contexto.
- Erros em ProblemDetails com `code` estável, `traceId` e `correlationId` ([catálogo](docs/api/error-codes.md)).
- Endpoints só traduzem HTTP para casos de uso; regras ficam em Domain e Application.
- Avisos de compilação são erros; `dotnet format --verify-no-changes` corre no CI.
- Nada de segredos, tokens, dados clínicos ou dados pessoais em logs.

## Facturação

A plataforma não guarda preços nem custos: só estados de subscrição e de factura, com a factura anexada obrigatória em cada pagamento e geração de boletim de cobrança (ADR-017, épico E11).
