# Guia de integração para o frontend

## Arrancar a API localmente

```bash
cp .env.example .env    # ajuste se precisar
docker compose up --build
```

| Serviço | Endereço |
| --- | --- |
| API | http://localhost:8080/api/v1 |
| Swagger UI | http://localhost:8080/swagger |
| OpenAPI (para gerar clientes) | http://localhost:8080/openapi/v1.json |
| Mailpit (emails enviados pela API) | http://localhost:8025 |

## CORS

O browser só pode chamar a API a partir das origens em `CORS_ALLOWED_ORIGINS` (`.env`), separadas por vírgula, com esquema, host e porto e sem caminho. Por omissão, em desenvolvimento: `http://localhost:3001`, `:4200`, `:5173` e `:8081`. A API não usa cookies: o token vai no header `Authorization`, por isso não é preciso `credentials: 'include'`.

Headers aceites: `Authorization`, `Content-Type`, `Accept`, `Accept-Language`, `X-Tenant-Id`, `X-Correlation-Id`. Headers que o frontend pode ler: `X-Correlation-Id`, `Retry-After`, `Location`.

## Dados de demonstração

O migrator cria-os quando `SEED_DEMO_DATA=true` (por omissão no Compose; nunca em produção). Password de todos: valor de `SEED_DEMO_PASSWORD` (por omissão `Demo-Previta-2026`).

| Email | Papel | O que vê |
| --- | --- | --- |
| `admin@demo.previta.local` | TENANT_ADMIN da Clínica Demo SHST | 4 empresas, todos os membros, 3 tickets |
| `rh@demo.previta.local` | HR_MANAGER, só da Construções Kwanza | 1 empresa |
| `medico@demo.previta.local` | OCCUPATIONAL_DOCTOR | Clínica Demo |
| `enfermeiro@demo.previta.local` | NURSE | Clínica Demo |
| `colaborador@demo.previta.local` | EMPLOYEE, Construções Kwanza | Os seus tickets |
| `multi@demo.previta.local` | TENANT_ADMIN na Clínica Demo e HR_MANAGER na Saúde Laboral Demo | Tem de enviar `X-Tenant-Id` |
| `admin-b@demo.previta.local` | TENANT_ADMIN da Saúde Laboral Demo | 2 empresas, 1 ticket |
| `suporte@demo.previta.local` | PLATFORM_SUPPORT | Tickets de todos os tenants |

O administrador de plataforma (`BOOTSTRAP_ADMIN_EMAIL`, por omissão `admin@previta.local`) não pertence a nenhuma organização: cria os tenants e o primeiro admin de cada um. Cada tenant nasce com o catálogo clínico base.

## Autenticação

1. `POST /auth/login` `{ email, password }` devolve `accessToken` (10 min), `refreshToken` (1 dia, uso único) e as datas de expiração.
2. Enviar `Authorization: Bearer <accessToken>` em cada pedido.
3. Antes de o access token expirar (ou ao receber 401 `AUTH.UNAUTHENTICATED`), `POST /auth/refresh` `{ refreshToken }` devolve um par novo. Guardar sempre o refresh token novo: reutilizar um antigo termina a sessão inteira (`AUTH.INVALID_REFRESH_TOKEN`). Evitar dois refresh em paralelo (ex.: vários separadores).
4. `GET /auth/me` devolve o utilizador, as memberships e as permissões efectivas no tenant activo: usar para montar menus e esconder acções.
5. Com mais de uma membership, enviar `X-Tenant-Id: <tenantId>` (escolhido de `/auth/me`). Sem ele, a API responde 403 `TENANT.REQUIRED`.
6. `POST /auth/logout`, `POST /auth/logout-all`, `GET /auth/sessions`, `DELETE /auth/sessions/{id}`.

Recuperação de password (3 passos, sem login): ver [recuperacao-password.md](../fases/recuperacao-password.md).

## Listagens

Todas as listagens aceitam `page` (desde 1), `pageSize` (1 a 100, por omissão 20), `sort` (campo; `-campo` para descendente) e `q` (pesquisa). Resposta: `{ items, page, pageSize, totalCount, totalPages, hasNextPage }`. Filtros próprios de cada listagem estão no Swagger.

## Erros

Todas as respostas de erro são `application/problem+json` com `code` estável, `title` em português, `traceId` e `correlationId`. Decidir sempre pelo `code` ([catálogo](../api/error-codes.md)); erros de validação trazem `errors` por campo (`{ "Email": ["..."] }`). Mostrar o `correlationId` em mensagens de erro ajuda o suporte a encontrar o pedido nos logs.

`429 REQUEST.RATE_LIMITED`: esperar os segundos de `Retry-After`.
