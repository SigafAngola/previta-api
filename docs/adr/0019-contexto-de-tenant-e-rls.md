# ADR-019: Contexto de tenant por pedido e RLS por ligação

- Estado: Proposto
- Data: 2026-12-11

## Contexto

O ADR-003 pede isolamento em quatro camadas. Faltava decidir como o tenant chega à base de dados com connection pooling, e como o utilizador escolhe o tenant quando tem várias memberships.

## Decisão

- O `TenantContextMiddleware` constrói o `ITenantContext` depois de validar o JWT: sessão activa, utilizador activo e membership activa lidos da base de dados. O header `X-Tenant-Id` só escolhe entre as memberships do utilizador; sem header, usa a única membership, se houver só uma. Um tenant forjado devolve 403 `TENANT.NOT_MEMBER`.
- Entidades `ITenantOwned` recebem um filtro global do EF Core (`tenant_id = tenant activo`); sem tenant activo não devolvem nada. As memberships ignoram o filtro de propósito, porque são lidas para resolver o tenant, e filtram sempre por utilizador ou tenant.
- O `TenantSessionInterceptor` executa `set_config('app.tenant_id', ...)` em cada abertura de ligação (vazio quando não há tenant). O Npgsql faz reset ao estado da sessão ao devolver a ligação ao pool. Esta escolha substitui o `SET LOCAL` por transacção proposto na v0.1: tem o mesmo efeito e não obriga a abrir transacção explícita em cada consulta.
- Tabelas com dados de tenant têm `ENABLE` e `FORCE ROW LEVEL SECURITY` com a política `tenant_isolation`. A aplicação liga-se com um utilizador sem superutilizador nem `BYPASSRLS`, membro do papel `previta_app` criado pela migration. Só o migrator usa o dono do schema.
- O papel `previta_app` só tem `INSERT` em `audit.events`.
- O TenantId nunca vem do corpo dos pedidos: os comandos de criação não têm esse campo.

## Alternativas rejeitadas

- `SET LOCAL` em transacção explícita por pedido: mais intrusivo, sem ganho real com o reset do pool.
- Tenant no JWT: obrigaria a novo token para mudar de tenant e atrasaria revogações.

## Consequências

- Cada tabela nova com dados de tenant precisa de `ITenantOwned`, política RLS e GRANTs na sua migration. Os testes `TenantIsolationTests` mostram o padrão.
- Jobs do Worker têm de inicializar o contexto com o tenant guardado no registo do job antes de tocar em dados.
- O suporte da plataforma não vê dados de tenants (não tem membership). O acesso excepcional just-in-time terá ADR próprio.
