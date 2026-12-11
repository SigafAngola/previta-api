# ADR-016: Convenções de API e erros

- Estado: Proposto (secção de listagens aceite pelo dono do produto)
- Data: 2026-12-11

## Contexto

Contratos previsíveis para frontends futuros.

## Decisão

ProblemDetails (RFC 9457) com `code` estável, `traceId` e `correlationId`; versionamento na URL (`/api/v1`); ETag/If-Match.

Listagens (actualizado em 11/12/2026, a pedido do dono do produto, para facilitar o frontend): todas usam os mesmos parâmetros e a mesma resposta.

- `page` (a partir de 1, omissão 1), `pageSize` (1 a 100, omissão 20), `sort` (campo da allow-list do endpoint, prefixo `-` para descendente), `q` (pesquisa de texto até 100 caracteres) e filtros específicos do endpoint (ex.: `status`, `role`).
- Resposta: `{ items, page, pageSize, totalCount, totalPages, hasNextPage }`.
- Ordenação sempre com desempate por `id`, para páginas estáveis. Parâmetros inválidos devolvem 400 com `PAGING.*` ou `FILTER.INVALID`.
- Implementação partilhada: `Application/Common/Paging.cs` (`PageRequest`, `SortOptions`, `PagedResult<T>`, `FilterParsing`) e `Infrastructure/Persistence/QueryableExtensions.cs` (`OrderBySpec`, `ToPagedAsync`, `ContainsPattern`). Todos os módulos novos usam estes tipos.
- A paginação por cursor fica reservada para tabelas muito grandes (ex.: auditoria), quando for necessária.

## Alternativas rejeitadas

Versionamento por header.

## Consequências

Catálogo de códigos mantido em `docs/api/error-codes.md`.
