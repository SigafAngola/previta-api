# ADR-016: Convenções de API e erros

- Estado: Proposto
- Data: 2026-12-11

## Contexto

Contratos previsíveis para frontends futuros.

## Decisão

ProblemDetails (RFC 9457) com `code` estável, `traceId` e `correlationId`; paginação por cursor; versionamento na URL (`/api/v1`); ETag/If-Match.

## Alternativas rejeitadas

Versionamento por header.

## Consequências

Catálogo de códigos mantido em `docs/api/error-codes.md`.
