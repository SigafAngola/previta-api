# Fase 2 — Fundação técnica

Data: 11/12/2026. Corresponde à Fase 2 do Documento Mestre e ao seu *Prompt 3 — Fundação .NET 10 e arquitectura hexagonal* (épico E1, histórias E1-1, E1-2 e E1-3).

## Resultado

Solução .NET 10 modular, compilável sem avisos, com 76 testes a passar, migrations que aplicam numa base vazia e três imagens Docker (api, worker, migrator) verificadas contra PostgreSQL.

## Critérios de aceitação

| Critério | Como foi verificado |
| --- | --- |
| `dotnet build` passa | `dotnet build Previta.slnx -c Release`: 0 avisos, 0 erros (avisos são erros) |
| Testes passam | Unit 24, Architecture 31, Security 11, Integration 10: 76 passam, 0 falham |
| Domain não referencia Infrastructure/API/EF | `LayerDependencyTests` e `ProjectReferenceTests`; verificado que as regras falham quando há violação |
| Endpoints sem regras de domínio | Teste impede `Previta.Api.Endpoints` de usar tipos de Domain ou Infrastructure |
| Health e OpenAPI | `/health/live`, `/health/ready` (503 sem base de dados), `/openapi/v1.json` (OpenAPI 3.1.1) |
| ProblemDetails | Testes de 400, 404, 409 e 500 com `code` e `traceId`; 500 sem mensagem nem stack trace |
| Migrations numa base vazia | `MigrationTests`: aplicam, são idempotentes e o modelo não tem alterações por migrar |
| Logs sem PII | `LogPrivacyTests`: query string e corpo não aparecem no log do pedido |

## O que foi criado

- `Previta.slnx`, `Directory.Build.props` (nullable, analyzers `latest-recommended`, warnings como erros), `Directory.Packages.props` (versões centrais), `.editorconfig`, `global.json`.
- Domain: `Entity`, `AggregateRoot` (datas, versão, eventos), `Result`/`Error` com códigos estáveis, agregado `Tenant` com `TenantCode`.
- Application: casos de uso `CreateTenantHandler` e `GetTenantHandler`, portas `ITenantRepository` e `IUnitOfWork`, validação FluentValidation, DI por módulo, sem MediatR.
- Infrastructure: `PrevitaDbContext` com snake_case e schema `platform`, interceptor de auditoria (datas e versão), unicidade e check constraint do código do tenant, `DatabaseMigrator`, migration `InitialPlatform`.
- Api: composition root, correlation ID, headers de segurança, ProblemDetails, handler global de excepções, Serilog JSON, OpenTelemetry (OTLP só quando configurado), health checks, OpenAPI.
- Worker e Migrator como processos separados.
- `Dockerfile` multi-stage com imagens chiseled não-root, `docker-compose.yml`, CI no GitHub Actions (format, build, testes, scan de dependências, script SQL idempotente, build das imagens).
- Documentação: 17 ADRs, arquitectura, catálogo de erros, README.

## Decisões tomadas nesta fase

- O exemplo vertical é o agregado `Tenant` (Platform), porque é o primeiro de que todos os outros dependem.
- Os endpoints de tenant ficam atrás de `Features:PlatformBootstrapEndpoints`, desligado por omissão, até existir autenticação (Fase 3).
- Um `PrevitaDbContext` para os contextos não clínicos; o contexto clínico terá DbContext próprio (ADR-005).
- Worker e Migrator usam o Serilog de hosting genérico para correrem na imagem runtime, sem ASP.NET Core.
- Object storage (MinIO ou alternativa) ainda não está no Compose: entra na fase de Documentos, quando houver código que o use. A imagem oficial do MinIO deixou de estar disponível no Docker Hub, por isso a escolha fica para essa fase.

## Riscos e limitações conhecidas

- Ainda não há autenticação, autorização, TenantContext nem RLS: é o âmbito da Fase 3. Não expor esta versão fora de desenvolvimento.
- O papel de base de dados é único (owner). Papéis separados (aplicação, clínico, auditoria) chegam com as Fases 3 e 6.
- Na imagem chiseled, o Npgsql escreve um aviso por não encontrar `libgssapi_krb5` (Kerberos). Não afecta a autenticação por password.
- A readiness só verifica a ligação à base de dados, não a versão do schema.
- Os testes de integração precisam de Docker (Testcontainers) ou de `PREVITA_TEST_POSTGRES`.

## Comandos executados e resultados

```
dotnet build Previta.slnx -c Release                 Build succeeded (0 avisos)
dotnet format Previta.slnx --verify-no-changes       sem alterações
dotnet test Previta.slnx -c Release                  76 passam, 0 falham
dotnet list package --vulnerable --include-transitive  nenhum pacote vulnerável
dotnet ef migrations script --idempotent             script gerado
docker build --target api|worker|migrator            3 imagens construídas
migrator + api + worker contra PostgreSQL            migration aplicada; POST tenant devolve 201
```

## Próximos passos (Fase 3)

1. Identity & Access: utilizadores, memberships, JWT de 10 min, refresh rotation com detecção de reutilização, MFA TOTP (ADR-006).
2. TenantContext a partir do token e da membership; filtros globais; FKs compostas `(tenant_id, id)`.
3. Row-Level Security com `SET LOCAL app.tenant_id` em transacção e testes negativos entre tenants.
4. Auditoria append-only (schema `audit`) e outbox no Worker.
5. Proteger ou remover os endpoints de arranque da plataforma.
