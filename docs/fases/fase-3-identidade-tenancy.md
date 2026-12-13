# Fase 3 — Identidade, autenticação e isolamento (primeira parte)

Data: 11/12/2026. Prompts 4 (multi-tenancy) e 5 (identidade, JWT, RBAC e ABAC) do Documento Mestre, mais dois pedidos do dono do produto: padrão de filtros e paginação para o frontend, e Prometheus com Grafana no Docker Compose.

## Resultado

Login, sessões e isolamento entre tenants funcionam de ponta a ponta, com 136 testes a passar. A primeira entidade de tenant (Empresa) está protegida por filtro do EF Core e por Row-Level Security no PostgreSQL, testado com SQL directo.

## Critérios de aceitação

| Critério | Como foi verificado |
| --- | --- |
| Tenant A não lê nem altera dados de B por ID, pesquisa ou listagem | `TenantIsolationTests`: GET por id 404, listagem e pesquisa vazias |
| Header de tenant forjado é recusado | 403 `TENANT.NOT_MEMBER` |
| TenantId no corpo é ignorado | Empresa criada no tenant do token, não no do corpo |
| RLS sem tenant e com tenant errado | SQL directo com o utilizador da aplicação: 0 linhas sem tenant, só as do tenant definido, INSERT noutro tenant recusado |
| Tokens revogados não são reutilizáveis | Logout, logout-all e reutilização de refresh token invalidam o access token no pedido seguinte |
| Reutilização de refresh token | Sessão revogada e evento `auth.refresh_token_reuse` na auditoria |
| Escalada de privilégios e IDOR | COMPANY_ADMIN não gere membros; TENANT_ADMIN não usa plataforma nem atribui papéis de plataforma; sessão de outro utilizador 404 |
| Decisões testadas | Tabela de decisão em `AccessControlTests` |
| Listagens uniformes | `PagingTests`: páginas, totais, ordenação, pesquisa, filtros e erros 400 |

## Endpoints novos

| Método e rota | Permissão |
| --- | --- |
| `POST /api/v1/auth/login`, `/auth/refresh` | Anónimo, com rate limit por IP |
| `POST /api/v1/auth/logout`, `/auth/logout-all`; `GET /auth/me`, `/auth/sessions`; `DELETE /auth/sessions/{id}` | Autenticado |
| `POST /api/v1/platform/tenants`, `GET /platform/tenants/{id}`, `POST /platform/tenants/{id}/members` | `platform.tenants.manage` |
| `GET /api/v1/members`, `POST /api/v1/members` | `identity.members.read` / `identity.members.manage` |
| `GET /api/v1/companies`, `GET /companies/{id}`, `POST /companies` | `org.companies.read` / `org.companies.manage` |

## Também incluído

- Swagger UI em `/swagger` (ligado em Development ou com `Features:SwaggerUi=true`), com botão Authorize para o Bearer.
- Prometheus e Grafana no Compose, com dashboard provisionado (ADR-020). Os nomes das métricas e as consultas do dashboard foram verificados contra um Prometheus 3.5 real.
- Utilizador de base de dados `previta_api` sem privilégios para a API; o migrator usa o dono do schema e cria o primeiro administrador.
- CI adaptado ao repositório SHA-256 (checkout manual; SourceLink desligado).

## Ainda por fazer na Fase 3

- MFA TOTP e step-up para perfis clínicos e administradores.
- Recuperação de password e convites por email (dependem do gateway de notificações).
- Elevação just-in-time do suporte e break-glass auditado.
- Hash encadeado na auditoria (ADR-012) e outbox no Worker.
- Papéis configuráveis por tenant (hoje o catálogo está no código).

## Riscos e notas

- O NIF aceita 5 a 20 letras e dígitos: o formato oficial angolano não está validado [JUR].
- O rate limit é em memória e por IP: com várias réplicas ou atrás de proxy é preciso ForwardedHeaders e Redis (ADR-011).
- O Grafana e o Prometheus do Compose são para desenvolvimento: sem TLS e com credenciais do `.env`.
- 13/12/2026: Prometheus e Grafana arrancados com `docker compose up -d prometheus grafana`, a receber métricas da API. Datasource ligado, dashboard carregado e os 10 painéis com dados. O Grafana não faz chamadas a grafana.com (plugins em segundo plano e estatísticas desligados).

## Comandos executados

```
dotnet build Previta.slnx -c Release           0 avisos
dotnet format --verify-no-changes              sem alterações
dotnet test Previta.slnx                       136 passam (unit 53, arquitectura 31, segurança 17, integração 35)
dotnet list package --vulnerable               nenhum pacote vulnerável
migrator + API + Prometheus locais             login, tenant, membro, empresa e listagem; métricas recebidas por OTLP
```
