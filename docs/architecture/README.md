# Arquitectura

Resumo técnico da arquitectura aprovada (v0.1, Fases 0 e 1). O desenho completo, com personas, ERD, threat model e matriz de riscos, está no documento *PREVITA — Descoberta e Arquitectura (Fases 0 e 1) v0.1*. As decisões estão em [`docs/adr`](../adr/README.md).

## Contentores (C4 nível 2)

```mermaid
flowchart LR
    CLI[Clientes da API] --> RP[Reverse proxy<br/>TLS, rate limit]
    RP --> API[previta-api<br/>ASP.NET Core .NET 10<br/>REST /api/v1, OpenAPI]
    subgraph Data[Rede de dados privada]
        PG[(PostgreSQL<br/>schema por contexto)]
        OBJ[(Object storage S3<br/>fase de Documentos)]
    end
    API --> PG
    WK[previta-worker<br/>jobs, outbox] --> PG
    MIG[previta-migrator<br/>job one-shot] --> PG
    API -. URL pré-assinado .-> OBJ
    API & WK --> OTEL[Colector OpenTelemetry]
```

## Camadas e dependências (C4 nível 3)

```mermaid
flowchart TB
    Api[Previta.Api<br/>composition root, endpoints, ProblemDetails, health]
    Worker[Previta.Worker]
    Migrator[Previta.Migrator]
    App[Previta.Application<br/>casos de uso, portas, validação]
    Dom[Previta.Domain<br/>agregados, value objects, Result/Error]
    Infra[Previta.Infrastructure<br/>EF Core, PostgreSQL, adaptadores]
    Api --> App
    Api --> Infra
    Worker --> App
    Worker --> Infra
    Migrator --> Infra
    Infra --> App
    App --> Dom
```

Regras verificadas por `tests/Previta.ArchitectureTests`:

- Domain não depende de nada (nem EF Core, nem ASP.NET Core, nem pacotes NuGet).
- Application não depende de Infrastructure, Api, EF Core nem ASP.NET Core.
- Infrastructure não depende de Api nem de ASP.NET Core.
- Endpoints não usam tipos de Domain nem de Infrastructure: só chamam casos de uso.
- Repositórios são internos a Infrastructure; agregados são `sealed`.

## Módulos (bounded contexts) e schemas

| Contexto | Schema | Estado no código |
| --- | --- | --- |
| Platform | `platform` | Agregado `Tenant` (Fase 2, exemplo da fundação) |
| Identity & Access | `identity` | Fase 3 |
| Organization | `org` | Fase 4 |
| Provider Network | `provider` | Fase 5 |
| Occupational Health | `clinical` | Fase 6, DbContext e papel de BD próprios (ADR-005) |
| Safety & Risk | `safety` | Fase 8 |
| Compliance | `compliance` | Fase 7 |
| Scheduling & Operations | `ops` | Fase 9 |
| Documents & Notifications | `docs` | Fases 6/9 |
| Reporting & Audit | `audit` | Fase 3 |

Cada módulo vive em pastas próprias dentro de cada camada (`Domain/Platform`, `Application/Platform`, `Infrastructure/Persistence/Configurations/Platform`, `Api/Endpoints/Platform`).

## Fluxo de um pedido

1. `CorrelationIdMiddleware` aceita `X-Correlation-Id` seguro ou gera um, e devolve-o na resposta.
2. `SecurityHeadersMiddleware` acrescenta `nosniff`, `DENY`, `no-referrer`, `no-store`.
3. Log de pedido (Serilog): só método, rota, estado e duração; nunca query string, headers ou corpo.
4. Endpoint (Minimal API) converte o pedido num comando e chama o caso de uso.
5. Caso de uso valida (FluentValidation), aplica regras do agregado e grava via `IUnitOfWork`.
6. `AuditingInterceptor` preenche `created_at`, `updated_at` e incrementa `version`.
7. O resultado (`UseCaseResult<T>`) é traduzido para HTTP; erros saem em ProblemDetails com `code` estável.
8. Excepções não tratadas: 500 genérico, detalhe só no log ligado pelo `traceId`.
