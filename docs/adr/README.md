# Registo de decisões de arquitectura (ADR)

Formato MADR resumido. Origem: documento *PREVITA — Descoberta e Arquitectura (Fases 0 e 1) v0.1*, secção 8.

| Nº | Decisão | Estado |
| --- | --- | --- |
| [ADR-001](0001-monolito-modular-hexagonal.md) | Monólito modular hexagonal | Proposto |
| [ADR-002](0002-minimal-apis.md) | ASP.NET Core Minimal APIs agrupadas por contexto | Proposto |
| [ADR-003](0003-multi-tenancy-shared-schema.md) | Shared database / shared schema com tenant_id e RLS | Proposto |
| [ADR-004](0004-tenant-organizacao-contratante.md) | Tenant = organização contratante | Aceite (dono do produto, 11/12/2026) |
| [ADR-005](0005-separacao-clinica.md) | Separação clínica física | Proposto |
| [ADR-006](0006-autenticacao-propria.md) | Autenticação própria com JWT e refresh rotation | Proposto |
| [ADR-007](0007-autorizacao-rbac-abac.md) | Autorização RBAC + ABAC em C# | Proposto |
| [ADR-008](0008-outbox-transaccional.md) | Outbox transaccional em PostgreSQL | Proposto |
| [ADR-009](0009-motor-de-regras.md) | Motor de regras como dados versionados | Proposto |
| [ADR-010](0010-object-storage.md) | Documentos em object storage S3-compatível | Proposto |
| [ADR-011](0011-redis-opcional.md) | Redis opcional | Proposto |
| [ADR-012](0012-auditoria-append-only.md) | Auditoria append-only com hash encadeado | Proposto |
| [ADR-013](0013-dependencias-minimas.md) | Dependências mínimas e justificadas | Proposto |
| [ADR-014](0014-convencoes-de-dados.md) | Convenções de identificadores, datas e enums | Proposto |
| [ADR-015](0015-migrations-job-dedicado.md) | Migrations por job dedicado | Proposto |
| [ADR-016](0016-convencoes-de-api.md) | Convenções de API e erros | Proposto |
| [ADR-017](0017-facturacao-por-estados.md) | Cobrança por adesão anual (200 000 Kz + valor por colaborador), preços configuráveis e estados | Aceite, revisto pelo dono do produto em 13/12/2026 |
| [ADR-018](0018-gateway-de-notificacoes.md) | Gateway de notificações externo atrás de uma porta | Proposto |
| [ADR-019](0019-contexto-de-tenant-e-rls.md) | Contexto de tenant por pedido e RLS por ligação | Proposto |
| [ADR-020](0020-observabilidade-prometheus-grafana.md) | Métricas com Prometheus e Grafana | Aceite (dono do produto, 11/12/2026) |
| [ADR-021](0021-suporte-por-tickets.md) | Área de suporte por tickets | Proposto |
| [ADR-022](0022-recuperacao-de-password-por-otp.md) | Recuperação de password por código OTP enviado por email | Aceite (dono do produto, 13/12/2026) |
