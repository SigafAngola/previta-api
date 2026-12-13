# ADR-003: Shared database / shared schema com tenant_id e RLS

- Estado: Proposto
- Data: 2026-12-11

## Contexto

Isolamento entre tenants é requisito crítico; queremos um único cluster PostgreSQL no MVP.

## Decisão

Coluna `tenant_id` em todas as tabelas tenant-owned, filtros globais do EF Core, FKs e unicidades compostas `(tenant_id, ...)` e Row-Level Security desde a Fase 3.

## Alternativas rejeitadas

Base de dados por tenant no MVP (fica como opção Enterprise, DP-3).

## Consequências

Testes negativos entre tenants bloqueiam a release.
