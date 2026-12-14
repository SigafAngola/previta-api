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
    Api[Previta.Api<br/>adaptadores de entrada: endpoints, middleware<br/>composition root, ProblemDetails, health]
    Worker[Previta.Worker]
    Migrator[Previta.Migrator]
    App[Previta.Application<br/>mediador e pipeline, casos de uso,<br/>portas de entrada e de saída]
    Dom[Previta.Domain<br/>agregados, value objects, eventos e serviços de domínio]
    Infra[Previta.Infrastructure<br/>adaptadores de saída: EF Core, PostgreSQL, JWT, Argon2, notificações]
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
- A Api só conhece o mediador (`ISender`) e os contratos: nunca portas de saída nem agregados (só `Domain.Common`).
- Cada pedido tem exactamente um handler, é um `record` imutável, é comando ou consulta e declara a política de acesso.
- Handlers, autorizadores e behaviors são `internal sealed`; portas de saída vivem em `<Módulo>.Ports` ou `Abstractions`.
- Eventos de domínio são `record` selados; value objects e agregados não têm setters públicos.

## Hexagonal com mediador (ADR-021)

```mermaid
flowchart LR
    subgraph In[Adaptadores de entrada - Previta.Api]
        EP[Endpoints Minimal API]
        MW[TenantContextMiddleware]
    end
    subgraph Core[Previta.Application]
        S[ISender]
        P[Pipeline: Telemetry → Authorization → Validation]
        H[Handler do caso de uso]
        PO[[Portas de saída<br/>Ports / Abstractions]]
    end
    subgraph D[Previta.Domain]
        AG[Agregados, value objects, eventos]
    end
    subgraph Out[Adaptadores de saída - Previta.Infrastructure]
        RE[Repositórios EF Core]
        UW[UnitOfWork + publicação de eventos]
        AD[Auditoria, JWT, Argon2, Provision]
    end
    EP --> S
    MW --> S
    S --> P --> H
    H --> AG
    H --> PO
    RE -. implementa .-> PO
    UW -. implementa .-> PO
    AD -. implementa .-> PO
```

Cada caso de uso vive na sua pasta, por módulo:

```
Application/Organization/Companies/
  Ports/ICompanyRepository.cs              porta de saída (implementada em Infrastructure)
  CompanyDto.cs                            contrato de saída
  CreateCompany/
    CreateCompanyCommand.cs                pedido (record imutável, ICommand<CompanyDto>)
    CreateCompanyCommandAuthorizer.cs      quem pode (RBAC + âmbito)
    CreateCompanyCommandValidator.cs       entrada bem formada (FluentValidation)
    CreateCompanyCommandHandler.cs         orquestra o domínio e grava pela unidade de trabalho
```

Política de acesso de cada pedido: um ou mais `IAuthorizer<T>`; ou `IRequireAuthenticatedUser` (dados do próprio utilizador); ou `IAllowAnonymous` (login, refresh, resolução do contexto). Sem nenhuma, o pipeline recusa o pedido (fail closed). A métrica `previta_use_case_duration_seconds` (etiquetas `use_case` e `outcome`) chega ao Prometheus pelo mesmo exportador OTLP.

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
4. `TenantContextMiddleware` envia `ResolveRequestContextCommand` ao mediador: sessão, utilizador e membership confirmados na base de dados.
5. Endpoint (Minimal API) converte o pedido HTTP num comando ou consulta e envia-o ao `ISender`.
6. Pipeline: telemetria, autorização (recusas auditadas), validação (FluentValidation); só depois o handler.
7. Handler aplica as regras do agregado e grava via `IUnitOfWork`, que publica os eventos de domínio na mesma transacção.
8. `AuditingInterceptor` preenche `created_at`, `updated_at` e incrementa `version`.
9. O resultado (`UseCaseResult<T>`) é traduzido para HTTP; erros saem em ProblemDetails com `code` estável.
10. Excepções não tratadas: 500 genérico, detalhe só no log ligado pelo `traceId`.
